using System.Numerics;
using Carve.Debug;
using Carve.Scenario.Cuts;

namespace Carve.Scenario.Room;

/// <summary>
/// What a frame of a part shows, worked from the geometry: every drawn part's own mesh (get_mesh) placed by <see cref="RoomSpec"/>'s tree,
/// not by the product's placement, one <see cref="Solid"/> in the room's coordinates; each face's colour (the sample's literals) and the part it belongs to.
/// </summary>
internal sealed record RoomSolid(Solid Solid, Dictionary<int, string> Colours, string[] Owners)
{
    private static readonly Dictionary<string, string> Hex = new()
    {
        ["wall_north"] = "#8A8D91", ["wall_south"] = "#8A8D91", ["wall_west"] = "#8A8D91", ["wall_east"] = "#8A8D91", ["niche_east"] = "#8A8D91",
        ["tile_0_0"] = "#55575B", ["window_north"] = "#7A5230", ["window_north/glass"] = "#A9D4EA", ["door_west"] = "#7A5230",
        ["door_west/handle"] = "#2B2B2E", ["ceiling_boards"] = "#7A5230", ["beam_1"] = "#4E3320",
    };

    public static async Task<RoomSolid> OfAsync(ScenarioDriver driver, string part)
    {
        var meshes = new Dictionary<string, Solid>();
        var (vertices, faces, colours, owners) = (new List<Vector3>(), new List<(int[] Loop, int[][] Holes)>(), new Dictionary<int, string>(), new List<string>());
        foreach (var spec in RoomSpec.Drawn(part))
        {
            var source = spec.InstanceOf ?? spec.Name;
            if (!meshes.TryGetValue(source, out var local))
            {
                meshes[source] = local = await Solid.ReadAsync(driver, source);
            }

            var first = vertices.Count;
            vertices.AddRange(local.Vertices.Select(v => RoomSpec.ToWorld(spec, v)));
            // The break reads the inward niche as if it faced out: its faces wound the other way.
            var flip = RoomSpec.Is("niche-outward") && spec.Name == "niche_east";
            var face = -1;
            foreach (var (loop, holes) in local.Faces)
            {
                face++;
                int[] Shift(int[] l) => [.. (flip ? l.Reverse() : l).Select(v => v + first)];
                colours[faces.Count] = source == "niche_east" && face == 1 ? "#B9B4A6" : Hex[source]; // the niche's back wall is plastered
                owners.Add(spec.Name);
                faces.Add((Shift(loop), [.. holes.Select(Shift)]));
            }
        }

        return new RoomSolid(new Solid([.. vertices], [.. faces]), colours, [.. owners]);
    }

    public int VertexCount => Solid.Faces.SelectMany(f => f.Loop.Concat(f.Holes.SelectMany(h => h))).Distinct().Count();

    public (Vector3 Min, Vector3 Max) Bounds => (Solid.Vertices.Aggregate(Vector3.Min), Solid.Vertices.Aggregate(Vector3.Max));
}
