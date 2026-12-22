extern alias carve;
using System.Text.Json;
using Carve.Core.Tests;
using static Carve.Server.Tests.CarveProcess;

namespace Carve.Server.Tests;

/// <summary>T-315: the bevelled crate and the finished rover, made through the tools.</summary>
[Trait("Tier", "unit")]
public sealed class FinishSamplesTests() : TempFolderTests("carve-finish")
{
    private static JsonElement Ok(JsonElement result)
    {
        Assert.False(IsError(result), TextOf(result));
        return JsonDocument.Parse(TextOf(result)).RootElement;
    }

    private static async Task<JsonElement> Call(ToolHarness h, string tool, string json) => Ok(await h.CallToolAsync(tool, json));

    private static async Task<string> Edges(ToolHarness h, string mesh, string where)
    {
        var r = await Call(h, "select", $$"""{"mesh":"{{mesh}}","kind":"edges","where":"{{where}}"}""");
        return r.GetProperty("edges").GetRawText();
    }

    private static string SamplePath(string name)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(dir.FullName, "samples", "gatehouse.carve"))) dir = dir.Parent!;
        return Path.Combine(dir.FullName, "samples", name);
    }

    /// <summary>Saves the model and compares it with the sample; CARVE_WRITE_FINISH=1 rewrites the sample first.</summary>
    private async Task SaveAndCompare(ToolHarness h, string name)
    {
        Assert.False(IsError(await h.CallToolAsync("save", $$"""{"path":"{{name}}"}""")));
        var made = File.ReadAllText(Path.Combine(Root, name)).ReplaceLineEndings("\n");
        if (Environment.GetEnvironmentVariable("CARVE_WRITE_FINISH") == "1") File.WriteAllText(SamplePath(name), made);
        Assert.Equal(File.ReadAllText(SamplePath(name)).ReplaceLineEndings("\n"), made);
    }

    private static async Task<(int, int)> Counts(ToolHarness h, string mesh)
    {
        var m = await Call(h, "get_mesh", $$"""{"mesh":"{{mesh}}"}""");
        return (m.GetProperty("vertices").GetArrayLength(), m.GetProperty("faces").GetArrayLength());
    }

    /// <summary>B-38: every edge over 60 degrees is hard on a smooth mesh, as the bevels leave only their own edges so; returns how many were not already.</summary>
    private static async Task<int> HardenSharp(ToolHarness h, string mesh)
    {
        var before = (await Call(h, "set_shading", $$"""{"mesh":"{{mesh}}","shading":"smooth"}""")).GetProperty("hard_edges").GetArrayLength();
        var sharp = await Edges(h, mesh, "angle > 60");
        if (JsonDocument.Parse(sharp).RootElement.GetArrayLength() == 0) return 0;
        var after = (await Call(h, "mark_edges", $$"""{"mesh":"{{mesh}}","edges":{{sharp}},"hard":true}""")).GetProperty("hard_edges").GetArrayLength();
        return after - before;
    }

    /// <summary>B-38: the faces a bevel made, each named by its sorted corner positions (which later edits keep), with the round it belongs to: "c3" for the strips of its 4th chamfer (one bevelled edge), "corner" for a corner face.</summary>
    private static async Task<Dictionary<string, string>> MadeFaces(ToolHarness h, string mesh, JsonElement bevel)
    {
        var m = await Call(h, "get_mesh", $$"""{"mesh":"{{mesh}}"}""");
        var made = new Dictionary<string, string>();
        var n = 0;
        foreach (var c in bevel.GetProperty("chamfers").EnumerateArray()) { foreach (var f in c.GetProperty("faces").EnumerateArray()) made[FaceKey(m, f.GetInt32())] = $"c{n}"; n++; }
        foreach (var c in bevel.GetProperty("corners").EnumerateArray()) foreach (var f in c.GetProperty("faces").EnumerateArray()) made[FaceKey(m, f.GetInt32())] = "corner";
        Assert.NotEmpty(made);
        return made;
    }

    private static string FaceKey(JsonElement mesh, int face) => string.Join(" ", Ids(mesh.GetProperty("faces")[face].GetProperty("vertices"))
        .Select(v => string.Join(",", mesh.GetProperty("vertices")[v].GetProperty("at").EnumerateArray().Select(c => Math.Round(c.GetDouble(), 4).ToString("F4", System.Globalization.CultureInfo.InvariantCulture)))).Order());

    /// <summary>B-38: on the finished smooth mesh, at 2 or more segments no hard edge lies between two strips of one bevelled edge or between a strip and a corner face; a line where two different edges' strips meet (a mitre) may be hard only if it turns by more than 60 degrees.</summary>
    private static async Task NoHardEdgeInsideARound(ToolHarness h, string mesh, Dictionary<string, string> round)
    {
        var hard = (await Call(h, "set_shading", $$"""{"mesh":"{{mesh}}","shading":"smooth"}""")).GetProperty("hard_edges").EnumerateArray().Select(e => (A: e[0].GetInt32(), B: e[1].GetInt32())).ToArray();
        var sharp = JsonDocument.Parse(await Edges(h, mesh, "angle > 60")).RootElement.EnumerateArray().Select(e => (Math.Min(e[0].GetInt32(), e[1].GetInt32()), Math.Max(e[0].GetInt32(), e[1].GetInt32()))).ToHashSet();
        var m = await Call(h, "get_mesh", $$"""{"mesh":"{{mesh}}"}""");
        var faces = m.GetProperty("faces").EnumerateArray().Select((f, i) => (Loop: Ids(f.GetProperty("vertices")), Key: FaceKey(m, i))).ToArray();
        Assert.NotEmpty(hard);
        Assert.Equal(round.Count, faces.Count(f => round.ContainsKey(f.Key))); // every made face is still there, once
        var bad = new List<string>();
        foreach (var (a, b) in hard)
        {
            var both = faces.Where(f => round.ContainsKey(f.Key) && f.Loop.Contains(a) && f.Loop.Contains(b)).Select(f => round[f.Key]).ToArray();
            if (both.Length < 2) continue;
            var between = both.Distinct().Count() == 2 && !both.Contains("corner");
            if (!(between && sharp.Contains((Math.Min(a, b), Math.Max(a, b))))) bad.Add($"{a}-{b}: {string.Join(" | ", both)}");
        }
        Assert.True(bad.Count == 0, $"{mesh}: {bad.Count} hard edges inside a round: {string.Join(" || ", bad)}");
    }

    private static int[] Ids(JsonElement e) => [.. e.EnumerateArray().Select(i => i.GetInt32())];

    /// <summary>The two level (same y) edges of a face's loop, higher first: the slot's top and bottom.</summary>
    private static async Task<((int, int) Top, (int, int) Bottom)> TopAndBottom(ToolHarness h, int face)
    {
        var mesh = await Call(h, "get_mesh", "{}");
        var y = mesh.GetProperty("vertices").EnumerateArray().Select(v => v.GetProperty("at")[1].GetDouble()).ToArray();
        var loop = Ids(mesh.GetProperty("faces")[face].GetProperty("vertices"));
        var level = Enumerable.Range(0, loop.Length).Select(k => (A: loop[k], B: loop[(k + 1) % loop.Length]))
            .Where(e => Math.Abs(y[e.A] - y[e.B]) < 1e-6).OrderBy(e => y[e.A]).ToArray();
        Assert.Equal(2, level.Length);
        return (level[1], level[0]);
    }

    /// <summary>The crate as CrateBuild makes it: twelve calls, 72 vertices and 70 faces.</summary>
    private static async Task BuildCrate(ToolHarness h)
    {
        await Call(h, "define_mesh", """{"vertices":[[0,0,0],[1,0,0],[1,1,0],[0,1,0],[0,0,1],[1,0,1],[1,1,1],[0,1,1]],"faces":[[0,3,2,1],[4,5,6,7],[0,1,5,4],[3,7,6,2],[0,4,7,3],[1,2,6,5]]}""");
        await Call(h, "move", """{"faces":[3],"by":[0,-0.2,0]}""");
        await Call(h, "extrude", """{"faces":[0,1,2,3,4,5],"distance":0,"inset":0.12}""");
        await Call(h, "extrude", """{"faces":[0,1,2,3,4,5],"distance":-0.08}""");
        foreach (var (face, nv) in new[] { (4, 4), (5, 4) })
        {
            await Call(h, "extrude", $$"""{"faces":[{{face}}],"distance":0,"inset":0.05}""");
            var (top, bottom) = await TopAndBottom(h, face);
            await Call(h, "move", $$"""{"vertices":[{{top.Item1}},{{top.Item2}}],"by":[0,-0.17,0]}""");
            await Call(h, "move", $$"""{"vertices":[{{bottom.Item1}},{{bottom.Item2}}],"by":[0,0.17,0]}""");
            await Call(h, "extrude", $$"""{"faces":[{{face}}],"distance":0.1}""");
        }
    }

    [Fact]
    public async Task The_bevelled_crate_is_the_sample()
    {
        var h = new ToolHarness(workingDirectory: Root);
        await h.InitializeAsync();
        await BuildCrate(h);
        Assert.Equal((72, 70), await Counts(h, "mesh"));
        // The 12 outer box edges are the ones between the first 8 vertices.
        var box = await Edges(h, "mesh", "b < 8");
        Assert.Equal(12, JsonDocument.Parse(box).RootElement.GetArrayLength());
        await Call(h, "mark_edges", $$"""{"edges":{{box}},"hard":true}""");
        var b1 = await Call(h, "bevel", $$"""{"edges":{{box}},"width":0.02,"segments":2,"verbosity":"full"}""");
        Assert.True(b1.GetProperty("closed").GetBoolean());
        var round1 = await MadeFaces(h, "mesh", b1);
        var after1 = await Counts(h, "mesh");
        // The panel-mouth loops: each rim's inner ring, where it meets the recess wall.
        var mouths = await Edges(h, "mesh", "a >= 8 and b < 32 and angle > 30");
        Assert.Equal(24, JsonDocument.Parse(mouths).RootElement.GetArrayLength());
        await Call(h, "mark_edges", $$"""{"edges":{{mouths}},"hard":true}""");
        var b2 = await Call(h, "bevel", $$"""{"edges":{{mouths}},"width":0.01,"segments":1,"verbosity":"full"}""");
        Assert.True(b2.GetProperty("closed").GetBoolean());
        var round2 = await MadeFaces(h, "mesh", b2);
        Assert.Equal(87, await HardenSharp(h, "mesh"));
        await NoHardEdgeInsideARound(h, "mesh", round1); // segments 2; the mouths (round2) are 1-segment chamfers, whose mitre lines are hard as before
        var check = await Call(h, "check", "{}");
        Assert.True(check.GetProperty("ok").GetBoolean());
        Assert.Empty(check.GetProperty("problems").EnumerateArray());
        Assert.Empty(check.GetProperty("warnings").EnumerateArray()); // the crate has no UVs, so the bevel leaves nothing unmapped to warn of
        var stats = check.GetProperty("stats");
        Assert.Equal((136, 150, true), (stats.GetProperty("vertices").GetInt32(), stats.GetProperty("faces").GetInt32(), stats.GetProperty("closed").GetBoolean()));
        await SaveAndCompare(h, "crate-bevelled.carve");
    }

    private static readonly string MudguardStrip = MudguardStripJson();

    /// <summary>The mudguard's arc strip: samples/mudguard.carve's second shell (radius 0.46), with its first shell's faces.</summary>
    private static string MudguardStripJson()
    {
        var m = JsonDocument.Parse(File.ReadAllText(SamplePath("mudguard.carve"))).RootElement.GetProperty("meshes")[0];
        var vertices = m.GetProperty("vertices").EnumerateArray().Skip(18).Select(v => v.GetRawText());
        var faces = m.GetProperty("faces").EnumerateArray().Take(8).Select(f => f.GetRawText());
        return $$"""{"name":"Mudguard_FL","vertices":[{{string.Join(",", vertices)}}],"faces":[{{string.Join(",", faces)}}]}""";
    }

    [Fact]
    public async Task The_finished_rover_is_the_sample()
    {
        var h = new ToolHarness(workingDirectory: Root);
        await h.InitializeAsync();
        File.Copy(SamplePath("rover.carve"), Path.Combine(Root, "rover.carve"));
        await Call(h, "open", """{"path":"rover.carve"}""");
        var log = new System.Text.StringBuilder();
        var rounds = new Dictionary<string, Dictionary<string, string>>();
        async Task Round(string mesh, string where, double width, int segments)
        {
            var edges = await Edges(h, mesh, where);
            await Call(h, "mark_edges", $$"""{"mesh":"{{mesh}}","edges":{{edges}},"hard":true}""");
            var r = await Call(h, "bevel", $$"""{"mesh":"{{mesh}}","edges":{{edges}},"width":{{width}},"segments":{{segments}},"verbosity":"full"}""");
            Assert.True(r.GetProperty("closed").GetBoolean());
            rounds[mesh] = await MadeFaces(h, mesh, r);
            log.AppendLine($"{mesh}: {where} -> {edges}; bevel {width} x{segments}: {r.GetProperty("vertices")} vertices {r.GetProperty("faces")} faces");
        }
        await Round("Chassis", "all", 0.04, 3);
        await Round("Cab", "b < 8 and angle > 30", 0.03, 2);
        await Round("Wheel_FL", "b < 32 and angle > 30", 0.03, 3);
        await Call(h, "define_mesh", MudguardStrip);
        await Call(h, "solidify", """{"mesh":"Mudguard_FL","thickness":0.03,"offset":1}""");
        var made = (await Call(h, "get_mesh", """{"mesh":"Mudguard_FL"}""")).GetProperty("vertices").EnumerateArray().Select(v => v.GetProperty("at").EnumerateArray().Select(c => c.GetDouble()).ToArray()).ToArray();
        var sample = JsonDocument.Parse(File.ReadAllText(SamplePath("mudguard.carve"))).RootElement.GetProperty("meshes")[0].GetProperty("vertices").EnumerateArray().Select(v => v.EnumerateArray().Select(c => c.GetDouble()).ToArray()).ToArray();
        Assert.Equal(sample.Length, made.Length); // solidify through the tools makes samples/mudguard.carve's geometry (its vertices are rounded to 4 places)
        for (var i = 0; i < made.Length; i++) Assert.True(made[i].Zip(sample[i]).All(p => Math.Abs(p.First - p.Second) < 1e-4), $"vertex {i}");
        await Call(h, "set_colour", """{"mesh":"Mudguard_FL","colour":"#4B5320","faces":{"where":"all"}}""");
        // The lip: the 36 edges where the rims meet the two shells (both ends in one shell), not the 4 where two rims meet.
        await Round("Mudguard_FL", "(b < 18 or a >= 18) and angle > 30", 0.008, 2);
        await Call(h, "define_part", """{"part":"Mudguard_FL","parent":"Axle_F","translation":[0,0,0.72]}""");
        foreach (var (name, axle, z) in new[] { ("Mudguard_FR", "Axle_F", -0.72), ("Mudguard_RL", "Axle_R", 0.72), ("Mudguard_RR", "Axle_R", -0.72) })
            await Call(h, "define_part", $$"""{"part":"{{name}}","parent":"{{axle}}","translation":[0,0,{{z}}],"rotation":{{(z < 0 ? "[0,1,0,0]" : "[0,0,0,1]")}},"instance_of":"Mudguard_FL"}""");
        // Mast and Lamp are not bevelled: the angle recipe keeps their corners hard under smooth.
        foreach (var mesh in new[] { "Mast", "Lamp" })
        {
            var sharp = await Edges(h, mesh, "angle > 30");
            await Call(h, "mark_edges", $$"""{"mesh":"{{mesh}}","edges":{{sharp}},"hard":true}""");
        }
        // B-38: after the bevels and the solidify, every edge over 60 degrees is hard too, so flat faces shade flat.
        var newlyHard = new Dictionary<string, int>();
        foreach (var mesh in new[] { "Chassis", "Cab", "Mast", "Lamp", "Wheel_FL", "Mudguard_FL" })
            newlyHard[mesh] = await HardenSharp(h, mesh);
        Assert.Equal(new Dictionary<string, int> { ["Chassis"] = 0, ["Cab"] = 12, ["Mast"] = 0, ["Lamp"] = 0, ["Wheel_FL"] = 32, ["Mudguard_FL"] = 12 }, newlyHard);
        foreach (var (mesh, round) in rounds) await NoHardEdgeInsideARound(h, mesh, round);
        var parts = (await Call(h, "get_parts", "{}")).GetProperty("parts").EnumerateArray().ToDictionary(p => p.GetProperty("name").GetString()!);
        foreach (var n in new[] { "Mudguard_FL", "Mudguard_RL" })
        {
            var z = parts[n].GetProperty("world_bounds");
            log.AppendLine($"{n} world {z}");
            Assert.InRange(z.GetProperty("min")[2].GetDouble(), 0.605, 0.62);
            Assert.InRange(z.GetProperty("max")[2].GetDouble(), 0.88, 0.905);
        }
        foreach (var n in new[] { "Mudguard_FR", "Mudguard_RR" })
        {
            var z = parts[n].GetProperty("world_bounds");
            log.AppendLine($"{n} world {z}");
            Assert.InRange(z.GetProperty("min")[2].GetDouble(), -0.905, -0.88);
            Assert.InRange(z.GetProperty("max")[2].GetDouble(), -0.62, -0.605);
        }
        Dictionary<string, (int, int)> counts = new() { ["Chassis"] = (96, 98), ["Cab"] = (60, 66), ["Mast"] = (8, 6), ["Lamp"] = (16, 14), ["Wheel_FL"] = (160, 146), ["Mudguard_FL"] = (108, 106) };
        foreach (var n in new[] { "Chassis", "Cab", "Mast", "Lamp", "Wheel_FL", "Mudguard_FL" })
        {
            var c = await Call(h, "check", $$"""{"mesh":"{{n}}"}""");
            // rover.carve gives no warnings, so none may come: the bevel's unmapped faces are not a warning on an unmapped mesh.
            Assert.True(c.GetProperty("ok").GetBoolean(), n);
            Assert.Empty(c.GetProperty("warnings").EnumerateArray());
            var stats = c.GetProperty("stats");
            Assert.Equal(counts[n], (stats.GetProperty("vertices").GetInt32(), stats.GetProperty("faces").GetInt32()));
        }
        if (Environment.GetEnvironmentVariable("CARVE_FINISH_NOTES") is { } notes) File.WriteAllText(notes, log.ToString());
        await SaveAndCompare(h, "rover-finished.carve");
        Assert.Equal(File.ReadAllBytes(SamplePath("rover.carve")), File.ReadAllBytes(Path.Combine(Root, "rover.carve"))); // the source stays as it was
    }
}
