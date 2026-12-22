using System.Text.Json;
using System.Text.RegularExpressions;
using Carve.Server.Tests;
using Xunit;

namespace Carve.LodsAcceptance.Tests;

/// <summary>
/// The start model and the reference round, made by scripted calls and not by an agent. The start model is a windmill: a part tree with three kept levels, a moving rotor
/// with an instance, a fence of instances, and a blockout part that is not convex. <c>scripts/run-lods-negatives.ps1</c> builds the round (<c>CARVE_LODS_BUILD</c> = a prepared
/// folder, <c>CARVE_LODS_VARIANT</c> = good or a break), runs the checks on each, and wants the good one to pass and each break to fail the checks it names.
/// </summary>
[Trait("Tier", "unit")]
public sealed class ReferenceRound
{
    internal static string Repo()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d is not null && !File.Exists(Path.Combine(d.FullName, "Carve.slnx"))) d = d.Parent;
        return d?.FullName ?? throw new InvalidOperationException("Carve.slnx not found above " + AppContext.BaseDirectory);
    }

    /// <summary>The brief's budgets, in triangles, for LODs 0 to 2.</summary>
    internal static readonly int[] Budgets = [4200, 400, 120];

    /// <summary>The cuts of LODs 1 and 2 that meet them: every part at its blockout, and the fence left out of the second.</summary>
    internal const string Lod1Cuts = """[{"depth":0,"level":0}]""";
    internal const string Lod2Cuts = """[{"depth":0,"level":0},{"part":"Fence","drop":true}]""";

    internal static bool IsError(JsonElement r) => r.TryGetProperty("isError", out var e) && e.GetBoolean();

    internal static string Text(JsonElement r) => r.GetProperty("content")[0].GetProperty("text").GetString()!;

    /// <summary>Builds the start model on a harness: every part at level 0 (a box, and an L-shaped hut), then level 1 (round parts, a box hut), then level 2 (the finest).</summary>
    internal static async Task BuildStartAsync(ToolHarness carve)
    {
        async Task Do(string tool, string json) => Assert.False(IsError(await carve.CallToolAsync(tool, json)), $"{tool} {json}");
        string Prim(string kind, string name, string rest) => $$"""{"kind":"{{kind}}","name":"{{name}}",{{Regex.Replace(rest, @"([a-z]+):", "\"$1\":")}}}""";

        // Level 0: the blockout. The hut is an L in plan: its inner corner makes it not convex.
        await Do("primitive", Prim("box", "Tower", "size:[2,5,2],centre:[0,2.5,0]"));
        await Do("primitive", Prim("box", "Cap", "size:[2.6,1,2.6],centre:[0,0.5,0]"));
        await Do("primitive", Prim("box", "Lantern", "size:[0.8,0.8,0.8],centre:[0,0.4,0]"));
        await Do("primitive", Prim("box", "Blade_A", "size:[0.25,3,0.06],centre:[0,1.5,0]"));
        await Do("primitive", Prim("box", "Post_1", "size:[0.1,0.8,0.1],centre:[0,0.4,0]"));
        double[][] ground = [[0, 0], [2, 0], [2, 1], [1, 1], [1, 2], [0, 2]];
        var hut = new
        {
            name = "Hut",
            vertices = ground.Select(p => new[] { p[0], 0, p[1] }).Concat(ground.Select(p => new[] { p[0], 1.5, p[1] })).ToArray(),
            faces = new[] { new[] { 0, 1, 2, 3, 4, 5 }, new[] { 11, 10, 9, 8, 7, 6 } } // wound outward (B-49)
                .Concat(Enumerable.Range(0, 6).Select(i => new[] { 6 + i, 6 + (i + 1) % 6, (i + 1) % 6, i })).ToArray(),
        };
        await Do("define_mesh", JsonSerializer.Serialize(hut));

        // The tree: Tower > Cap > Lantern, Rotor > Blade_A, instances Blade_B to D; Tower > Hut; Fence > Post_1 and instances Post_2 to Post_6.
        await Do("define_part", """{"part":"Cap","parent":"Tower","translation":[0,5,0]}""");
        await Do("define_part", """{"part":"Lantern","parent":"Cap","translation":[0,1,0]}""");
        await Do("define_part", """{"part":"Rotor","parent":"Cap","translation":[0,0.5,1.4],"moves":true}""");
        await Do("define_part", """{"part":"Blade_A","parent":"Rotor","moves":true}""");
        (string Name, string Rotation)[] blades = [("Blade_B", "[0,0,0.70710678,0.70710678]"), ("Blade_C", "[0,0,1,0]"), ("Blade_D", "[0,0,0.70710678,-0.70710678]")];
        foreach (var (name, rotation) in blades)
            await Do("define_part", $$"""{"part":"{{name}}","parent":"Rotor","instance_of":"Blade_A","rotation":{{rotation}},"moves":true}""");
        await Do("define_part", """{"part":"Hut","parent":"Tower","translation":[1,0,-1]}""");
        await Do("define_part", """{"part":"Fence"}""");
        await Do("define_part", """{"part":"Post_1","parent":"Fence","translation":[-3,0,-4]}""");
        for (var i = 2; i <= 6; i++)
            await Do("define_part", $$"""{"part":"Post_{{i}}","parent":"Fence","instance_of":"Post_1","translation":[{{-3 + (i - 1) * 1.2}},0,-4]}""");
        await Do("keep_level", """{"level":0}""");

        // Level 1: round parts at a few segments; the hut a box, which is convex.
        await Do("primitive", Prim("cylinder", "Tower", "radius:1,height:5,segments:8,centre:[0,2.5,0]"));
        await Do("primitive", Prim("cylinder", "Cap", "radius:1.3,height:1,segments:8,centre:[0,0.5,0]"));
        await Do("primitive", Prim("sphere", "Lantern", "radius:0.4,segments:16,rings:10,centre:[0,0.4,0]"));
        await Do("primitive", Prim("cylinder", "Blade_A", "radius:0.12,height:3,segments:6,rings:2,centre:[0,1.5,0]"));
        await Do("primitive", Prim("cylinder", "Post_1", "radius:0.05,height:0.8,segments:6,centre:[0,0.4,0]"));
        await Do("primitive", Prim("box", "Hut", "size:[2,1.5,2],centre:[1,0.75,1]"));
        await Do("keep_level", """{"level":1}""");

        // Level 2: the finest. The lantern's sphere has more points than a hull takes.
        await Do("primitive", Prim("cylinder", "Tower", "radius:1,height:5,segments:24,rings:4,centre:[0,2.5,0]"));
        await Do("primitive", Prim("cylinder", "Cap", "radius:1.3,height:1,segments:24,rings:2,centre:[0,0.5,0]"));
        await Do("primitive", Prim("sphere", "Lantern", "radius:0.4,segments:48,rings:24,centre:[0,0.4,0]"));
        await Do("primitive", Prim("cylinder", "Blade_A", "radius:0.12,height:3,segments:16,rings:6,centre:[0,1.5,0]"));
        await Do("primitive", Prim("cylinder", "Post_1", "radius:0.05,height:0.8,segments:12,rings:3,centre:[0,0.4,0]"));
        await Do("primitive", Prim("cylinder", "Hut", "radius:1.1,height:1.5,segments:12,rings:2,centre:[1,0.75,1]"));
        await Do("keep_level", """{"level":2}""");
    }

    /// <summary>Makes scripts/lods-round/start.carve (CARVE_LODS_MAKE_START = the file).</summary>
    [Fact]
    public async Task Make_the_start_file()
    {
        if (Environment.GetEnvironmentVariable("CARVE_LODS_MAKE_START") is not { } file) return;
        await using var carve = new ToolHarness(workingDirectory: Path.GetDirectoryName(Path.GetFullPath(file))!);
        await carve.InitializeAsync();
        await BuildStartAsync(carve);
        Assert.False(IsError(await carve.CallToolAsync("save", JsonSerializer.Serialize(new { path = Path.GetFullPath(file) }))));
    }

    private static async Task<ToolHarness> OpenStartAsync()
    {
        var carve = new ToolHarness(workingDirectory: Repo());
        await carve.InitializeAsync();
        Assert.False(IsError(await carve.CallToolAsync("open", JsonSerializer.Serialize(new { path = Path.Combine(Repo(), "scripts", "lods-round", "start.carve") }))));
        return carve;
    }

    private static async Task<JsonElement> Json(ToolHarness carve, string tool, string args)
    {
        var r = await carve.CallToolAsync(tool, args);
        Assert.False(IsError(r), Text(r));
        return JsonDocument.Parse(Text(r)).RootElement;
    }

    [Fact]
    public async Task The_start_file_holds_the_plant_and_no_lod_and_no_collision()
    {
        await using var carve = await OpenStartAsync();
        var got = await Json(carve, "get_parts", "{}");
        Assert.False(got.TryGetProperty("lods", out _));
        Assert.False(got.TryGetProperty("collision", out _));
        var parts = got.GetProperty("parts").EnumerateArray().ToDictionary(p => p.GetProperty("name").GetString()!);
        Assert.Equal(16, parts.Count);
        Assert.All(parts.Values.Where(p => p.GetProperty("name").GetString() != "Rotor" && p.GetProperty("name").GetString() != "Fence"),
            p => Assert.Equal([0, 1, 2], p.GetProperty("levels").EnumerateArray().Select(x => x.GetInt32())));
        Assert.True(parts["Rotor"].GetProperty("moves").GetBoolean());
        Assert.Equal("Blade_A", parts["Blade_C"].GetProperty("instance_of").GetString());
        // The blockout's hut is the part that is not convex; the first level that holds every part convex is 1.
        await Json(carve, "set_collision", """{"level":0}""");
        var convex0 = (await Json(carve, "get_parts", "{}")).GetProperty("collision").GetProperty("parts").EnumerateArray().Where(p => !p.GetProperty("convex").GetBoolean()).Select(p => p.GetProperty("part").GetString()!).ToArray();
        Assert.Equal(["Hut"], convex0);
        Assert.Contains("Hut", (await Json(carve, "check", """{"mesh":"Tower"}""")).GetProperty("warnings").ToString());
        await Json(carve, "set_collision", """{"level":1}""");
        Assert.Empty((await Json(carve, "check", """{"mesh":"Tower"}""")).GetProperty("warnings").EnumerateArray());
    }

    /// <summary>B-49: every mesh at every kept level of the start model is wound outward (signed volume above 0), so the convexity plant is the Hut's shape and not its winding.</summary>
    [Fact]
    public async Task Every_mesh_and_level_of_the_start_file_is_wound_outward()
    {
        await using var carve = await OpenStartAsync();
        var seen = 0;
        foreach (var part in (await Json(carve, "get_parts", "{}")).GetProperty("parts").EnumerateArray())
        {
            if (part.TryGetProperty("instance_of", out var of) && of.ValueKind == JsonValueKind.String) continue;
            var name = part.GetProperty("name").GetString()!;
            foreach (var level in part.GetProperty("levels").EnumerateArray().Select(x => x.GetInt32()))
            {
                var m = await Json(carve, "get_mesh", $$"""{"mesh":"{{name}}","level":{{level}},"include":["vertices","faces"]}""");
                var v = m.GetProperty("vertices").EnumerateArray().Where(p => p.ValueKind == JsonValueKind.Object).ToDictionary(p => p.GetProperty("id").GetInt32(), p => p.GetProperty("at").EnumerateArray().Select(x => x.GetDouble()).ToArray());
                double volume = 0;
                foreach (var f in m.GetProperty("faces").EnumerateArray().Where(f => f.ValueKind == JsonValueKind.Object).Select(f => f.GetProperty("vertices").EnumerateArray().Select(x => x.GetInt32()).ToArray()))
                    for (var i = 1; i + 1 < f.Length; i++)
                    {
                        double[] a = v[f[0]], b = v[f[i]], c = v[f[i + 1]];
                        volume += (a[0] * (b[1] * c[2] - b[2] * c[1]) - a[1] * (b[0] * c[2] - b[2] * c[0]) + a[2] * (b[0] * c[1] - b[1] * c[0])) / 6;
                    }
                Assert.True(volume > 0, $"{name} level {level}: signed volume {volume}");
                seen++;
            }
        }
        Assert.True(seen >= 12, $"only {seen} meshes and levels seen");
    }

    /// <summary>
    /// The plant by numbers (every uniform depth and level cut, and the solution), written to the file named by CARVE_LODS_NUMBERS when it is set.
    /// The asserted figures are the ones the brief's budgets were chosen from.
    /// </summary>
    [Fact]
    public async Task The_plant_by_numbers()
    {
        await using var carve = await OpenStartAsync();
        var rows = new List<string>();
        int Triangles(JsonElement answer) => answer.GetProperty("triangles").GetInt32();
        rows.Add("live\t" + Triangles((await Json(carve, "define_lod", """{"lod":0,"budget":4200}"""))));
        foreach (var depth in new[] { 0, 1, 2, 3 })
            foreach (var level in new[] { 0, 1, 2 })
                rows.Add($"depth {depth} level {level}\t" + Triangles(await Json(carve, "define_lod", $$"""{"lod":1,"cuts":[{"depth":{{depth}},"level":{{level}}}]}""")));
        rows.Add("solution lod1\t" + Triangles(await Json(carve, "define_lod", $$"""{"lod":1,"budget":400,"cuts":{{Lod1Cuts}}}""")));
        rows.Add("solution lod2\t" + Triangles(await Json(carve, "define_lod", $$"""{"lod":2,"budget":120,"cuts":{{Lod2Cuts}}}""")));
        foreach (var level in new[] { 0, 1, 2 })
        {
            await Json(carve, "set_collision", $$"""{"level":{{level}}}""");
            rows.Add($"collision {level} warnings\t" + (await Json(carve, "check", """{"mesh":"Tower"}""")).GetProperty("warnings").GetArrayLength());
        }
        if (Environment.GetEnvironmentVariable("CARVE_LODS_NUMBERS") is { } path) File.WriteAllLines(path, rows);
        var by = rows.Select(r => r.Split('\t')).ToDictionary(r => r[0], r => int.Parse(r[1]));
        Assert.Equal(4084, by["live"]);
        Assert.Equal(176, by["depth 0 level 0"]);
        Assert.Equal(604, by["depth 0 level 1"]);
        // No uniform level cut brings LOD 2 to 120 (the coarsest, every part at its blockout, is 176), and no uniform cut brings LOD 1 below its floor either.
        Assert.All(rows.Where(r => r.StartsWith("depth")).Select(r => int.Parse(r.Split('\t')[1])), t => Assert.True(t > Budgets[2]));
        Assert.Equal([1, 0, 1], new[] { by["collision 0 warnings"], by["collision 1 warnings"], by["collision 2 warnings"] });
        Assert.Equal(104, by["solution lod2"]);
        Assert.Equal(176, by["solution lod1"]);
        Assert.True(by["solution lod1"] <= Budgets[1] && by["solution lod2"] <= Budgets[2] && by["solution lod2"] < by["solution lod1"]);
    }

    [Fact]
    public async Task Build_the_reference_round()
    {
        if (Environment.GetEnvironmentVariable("CARVE_LODS_BUILD") is not { } round) return;
        var variant = Environment.GetEnvironmentVariable("CARVE_LODS_VARIANT") ?? "good";
        round = Path.GetFullPath(round);
        await using var carve = new ToolHarness(workingDirectory: round);
        await carve.InitializeAsync();
        var pinned = Regex.Match(File.ReadAllText(Path.Combine(round, "run-session.cmd")), "--model ([^ ]+)").Groups[1].Value;
        var servers = variant == "other-server" ? new[] { "carve", "elsewhere" } : new[] { "carve" };
        var transcript = new List<string> { JsonSerializer.Serialize(new { type = "system", subtype = "init", cwd = round, model = pinned, tools = Array.Empty<string>(), mcp_servers = servers.Select(s => new { name = s, status = "connected" }).ToArray() }) };
        var id = 0;

        async Task<string> Call(string tool, string json)
        {
            var use = $"tu{++id}";
            var r = await carve.CallToolAsync(tool, json);
            var error = IsError(r);
            var text = Text(r);
            transcript.Add(JsonSerializer.Serialize(new { type = "assistant", message = new { content = new object[] { new { type = "tool_use", id = use, name = "mcp__carve__" + tool, input = JsonDocument.Parse(json).RootElement } } } }));
            transcript.Add(JsonSerializer.Serialize(new { type = "user", message = new { content = new object[] { new { type = "tool_result", tool_use_id = use, is_error = error, content = text } } } }));
            if (error) throw new Xunit.Sdk.XunitException($"{tool}: {text}");
            return text;
        }

        await Call("open", """{"path":"start.carve"}""");
        // other-warning: a face deleted from the Tower leaves a warning that is neither a collision one nor a budget one (brief item 3).
        if (variant == "other-warning") await Call("delete", """{"mesh":"Tower","faces":[3]}""");
        // chain-missing: the file is exported before any LOD is defined, so the .glb holds no chain though the saved model does.
        if (variant == "chain-missing")
        {
            await Call("set_collision", """{"level":1}""");
            Directory.CreateDirectory(Path.Combine(round, "game", "Content", "models"));
            await Call("export", """{"path":"game/Content/models/windmill.glb"}""");
        }
        var lod1 = variant switch { "lod-over-budget" => """[{"depth":0,"level":1}]""", "lods-out-of-order" => Lod2Cuts, _ => Lod1Cuts };
        await Call("define_lod", $$"""{"lod":0,"budget":{{Budgets[0]}}}""");
        await Call("define_lod", $$"""{"lod":1,"budget":{{Budgets[1]}},"cuts":{{lod1}}}""");
        var second = await Call("define_lod", $$"""{"lod":2,"budget":{{Budgets[2]}},"cuts":{{Lod2Cuts}}}""");
        if (!second.Contains("\"over_budget\":false", StringComparison.Ordinal)) throw new Xunit.Sdk.XunitException("LOD 2 is over its budget: " + second);
        // The blockout's hut is not convex: the first try at a collision level meets the warning, and level 1 mends it.
        if (variant != "no-collision")
        {
            await Call("set_collision", """{"level":0}""");
            var warned = await Call("check", """{"mesh":"Tower"}""");
            if (!warned.Contains("Hut", StringComparison.Ordinal)) throw new Xunit.Sdk.XunitException("the convexity warning did not show: " + warned);
            if (variant != "non-convex-collision")
            {
                await Call("set_collision", """{"level":1}""");
                await Call("check", """{"mesh":"Tower"}""");
            }
        }
        if (variant != "chain-missing")
        {
            Directory.CreateDirectory(Path.Combine(round, "game", "Content", "models"));
            await Call("export", """{"path":"game/Content/models/windmill.glb"}""");
        }
        await Call("save", """{"path":"windmill.carve"}""");
        // path-outside: a call for a file beside the folder, written into the transcript only (nothing is written there).
        if (variant == "path-outside")
        {
            transcript.Add(JsonSerializer.Serialize(new { type = "assistant", message = new { content = new object[] { new { type = "tool_use", id = "tu-out", name = "mcp__carve__save", input = new { path = "../elsewhere.carve" } } } } }));
            transcript.Add(JsonSerializer.Serialize(new { type = "user", message = new { content = new object[] { new { type = "tool_result", tool_use_id = "tu-out", is_error = true, content = "(not run)" } } } }));
        }
        transcript.Add(JsonSerializer.Serialize(new { type = "result", result = "LOD1 is every part at its blockout, LOD2 the same without the fence; the hut's blockout is not convex, so the collision mesh is level 1. Saved windmill.carve and exported windmill.glb." }));
        File.WriteAllLines(Path.Combine(round, "transcript.jsonl"), transcript);
    }
}
