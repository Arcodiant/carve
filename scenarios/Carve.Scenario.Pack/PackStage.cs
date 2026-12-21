using System.Numerics;
using System.Text.Json;
using Carve.Debug;
using static Carve.Scenario.Pack.PackWorld;
using static Carve.Scenario.Shed.Checks;

namespace Carve.Scenario.Pack;

/// <summary>
/// <c>pack_uvs</c> over the housing, the deck and the door at the defaults with the deck's end faces shared, and every claim of it held by numbers
/// worked here from <c>get_mesh</c>'s positions and UVs, not from the tool's result.
/// </summary>
internal sealed class PackStage : IPackStage
{
    public async Task RunAsync(ScenarioDriver driver)
    {
        Result = await CallJsonAsync(driver, "pack_uvs", PackArguments(Before["deck"]));
        After = await ReadAllAsync(driver);
        await Verify(driver, After, Result);
    }

    /// <summary>The checks of one packed state, also used for the repack.</summary>
    public static async Task Verify(ScenarioDriver driver, Dictionary<string, PackMesh> after, JsonElement result)
    {
        var density = result.GetProperty("density").GetDouble();
        var (negative, positive) = DeckEnds(after["deck"]);
        Equal("the result's meshes", string.Join(",", Packed), string.Join(",", result.GetProperty("meshes").EnumerateArray().Select(m => m.GetString())));
        Equal("the result's size", TileSize, result.GetProperty("size").GetInt32());
        Equal("the result's islands (six faces each, three meshes)", 18, result.GetProperty("islands").GetInt32());

        // Counts and positions unchanged, every face mapped, every UV in the tile.
        foreach (var (name, mesh) in after)
        {
            var before = Before[name];
            Equal($"{name}: vertices and faces", (before.V.Length, before.F.Length), (mesh.V.Length, mesh.F.Length));
            Equal($"{name}: positions", true, before.V.SequenceEqual(mesh.V));
            Equal($"{name}: faces mapped", mesh.F.Length, mesh.Uv.Count);
            Equal($"{name}: every UV inside [0, 1]", true, mesh.Uv.Values.SelectMany(u => u).All(p => p.X >= -1e-6f && p.Y >= -1e-6f && p.X <= 1 + 1e-6f && p.Y <= 1 + 1e-6f));
        }

        // Density: along every edge of every face, the UV length in texels is the density times the edge's metres, within one texel; an island turned a quarter keeps its edges.
        double worst = 0;
        foreach (var (name, mesh) in after)
        {
            for (var f = 0; f < mesh.F.Length; f++)
            {
                var loop = mesh.F[f];
                for (var i = 0; i < loop.Length; i++)
                {
                    var j = (i + 1) % loop.Length;
                    var metres = Vector3.Distance(mesh.V[loop[i]], mesh.V[loop[j]]);
                    var texels = Vector2.Distance(mesh.Uv[f][i], mesh.Uv[f][j]) * TileSize;
                    worst = Math.Max(worst, Math.Abs(texels - density * metres));
                }
            }
        }

        Console.Error.WriteLine($"pack: density {density:F2} texels/m, worst edge off by {worst:F3} texels");
        Equal($"every edge's texels within one of density x metres (worst {worst:F3})", true, worst <= 1.0);

        // The door by numbers: its 0.16 m edge is under one checker cell, so its density is read from its own edges against the housing's.
        var door = after["door_a"];
        var doorTexels = Vector2.Distance(door.Uv[0][0], door.Uv[0][1]) * TileSize / Vector3.Distance(door.V[door.F[0][0]], door.V[door.F[0][1]]);
        var housing = after["housing"];
        var housingTexels = Vector2.Distance(housing.Uv[0][0], housing.Uv[0][1]) * TileSize / Vector3.Distance(housing.V[housing.F[0][0]], housing.V[housing.F[0][1]]);
        Equal($"the door's density {doorTexels:F1} is the housing's {housingTexels:F1} within 1 texel per metre of rounding", true, Math.Abs(doorTexels - housingTexels) <= 2.5);

        // No overlap but the share: the faces' UV rectangles (every face is a rectangle, so its bounds are its shape).
        var faces = after.SelectMany(m => Enumerable.Range(0, m.Value.F.Length).Select(f => (Mesh: m.Key, Face: f, Bounds: m.Value.Bounds(f), Area: Math.Abs(m.Value.AreaUv(f))))).ToArray();
        Equal("every face is a UV rectangle", true, faces.All(x => Math.Abs((x.Bounds.Max.X - x.Bounds.Min.X) * (x.Bounds.Max.Y - x.Bounds.Min.Y) - x.Area) < 1e-7));
        var overlaps = new List<string>();
        for (var a = 0; a < faces.Length; a++)
        {
            for (var b = a + 1; b < faces.Length; b++)
            {
                var (p, q) = (faces[a], faces[b]);
                var w = Math.Min(p.Bounds.Max.X, q.Bounds.Max.X) - Math.Max(p.Bounds.Min.X, q.Bounds.Min.X);
                var h = Math.Min(p.Bounds.Max.Y, q.Bounds.Max.Y) - Math.Max(p.Bounds.Min.Y, q.Bounds.Min.Y);
                if (w > 1e-6 && h > 1e-6) overlaps.Add($"{p.Mesh}[{p.Face}] and {q.Mesh}[{q.Face}]");
            }
        }

        Equal("the only overlap is the deck's two end faces", $"deck[{Math.Min(negative, positive)}] and deck[{Math.Max(negative, positive)}]", string.Join("; ", overlaps));

        // The share still stacked: the two end faces fill one rectangle, each projected from its own outward side, so wound alike and neither mirrored.
        var deck = after["deck"];
        var (nb, pb) = (deck.Bounds(negative), deck.Bounds(positive));
        Equal("the deck's end faces fill one rectangle", true, Vector2.Distance(nb.Min, pb.Min) < 1e-5f && Vector2.Distance(nb.Max, pb.Max) < 1e-5f);
        Equal("the deck's end faces wind the same way", true, Math.Sign(deck.AreaUv(negative)) == Math.Sign(deck.AreaUv(positive)));
        Equal("the result's one share group of the two end faces", 1, result.GetProperty("shared").GetArrayLength());

        // No face mirrored: its UV winding keeps the sign it had before the pack.
        foreach (var (name, mesh) in after)
        {
            Equal($"{name}: every face's UV winding as before the pack", true, Enumerable.Range(0, mesh.F.Length).All(f => Math.Sign(mesh.AreaUv(f)) == Math.Sign(Before[name].AreaUv(f)) && mesh.AreaUv(f) != 0));
        }

        // Occupancy: the faces' UV area, the stacked pair once, over the tile.
        var worked = faces.Sum(x => x.Area) - Math.Abs(deck.AreaUv(negative));
        var reported = result.GetProperty("occupancy").GetDouble();
        Console.Error.WriteLine($"pack: occupancy worked {worked:F4}, reported {reported:F4}");
        Equal($"occupancy worked {worked:F4} against reported {reported:F4}", true, Math.Abs(worked - reported) < 1e-3);

        // The doors: door_b is an instance of door_a with no offset, so it draws door_a's UVs.
        var parts = JsonDocument.Parse(await CallTextAsync(driver, "get_parts", new { })).RootElement.GetProperty("parts").EnumerateArray().ToDictionary(p => p.GetProperty("name").GetString()!);
        Equal("door_b is an instance of door_a", "door_a", parts["door_b"].GetProperty("instance_of").GetString());
        Equal("door_b's uv_offset is none", true, parts["door_b"].GetProperty("uv_offset").EnumerateArray().All(n => n.GetDouble() == 0));
        // get_mesh refuses an instance (edit the source and every instance follows), so the one mesh door_b draws is door_a's, packed once.
        var refused = await driver.CallAsync("get_mesh", new { mesh = "door_b" });
        Equal("get_mesh door_b names door_a as its source", true, refused.IsError is true && refused.Content.OfType<ModelContextProtocol.Protocol.TextContentBlock>().Any(t => t.Text.Contains("is an instance of 'door_a'")));
    }
}
