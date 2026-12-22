extern alias carve;
using System.Text.Json;
using static Carve.Server.Tests.CarveProcess;

namespace Carve.Server.Tests;

/// <summary>T-328 through the tools: define_lod, delete_lod and set_collision, their worked examples, refusals, undo, script and file, and check's and get_parts' reports.</summary>
[Trait("Tier", "unit")]
public sealed class LodToolTests() : TempFolderTests("carve-lod")
{
    private static JsonElement Json(JsonElement result)
    {
        Assert.False(IsError(result), TextOf(result));
        return JsonDocument.Parse(TextOf(result)).RootElement;
    }

    private static void Done(JsonElement result) => Assert.False(IsError(result), TextOf(result));

    private static async Task<ToolHarness> StartAsync()
    {
        var carve = new ToolHarness(workingDirectory: Paths.RepoRoot);
        await carve.InitializeAsync();
        return carve;
    }

    private static async Task<ToolHarness> RoverAsync()
    {
        var carve = await StartAsync();
        Json(await carve.CallToolAsync("open", """{"path":"samples/rover.carve"}"""));
        return carve;
    }

    private static IEnumerable<(string Tool, string Args)> Steps(string tool) =>
        carve::Carve.Server.HelpTool.Entry(tool)!.Split('\n').Where(l => l.Length > 3 && char.IsDigit(l[0]) && l.Contains(". "))
            .Select(l => l[(l.IndexOf(". ", StringComparison.Ordinal) + 2)..]).Select(l => (l[..l.IndexOf(' ')], l[(l.IndexOf(' ') + 1)..]));

    private static async Task<string[]> CheckWarningsAsync(ToolHarness carve, string? mesh = null) =>
        [.. Json(await carve.CallToolAsync("check", mesh is null ? "{}" : JsonSerializer.Serialize(new { mesh }))).GetProperty("warnings").EnumerateArray().Select(w => w.GetString()!)];

    /// <summary>A closed mesh as a part with kept level 0 and the collision level 0.</summary>
    private static async Task CollisionPartAsync(ToolHarness carve, string name, double[][] vertices, int[][] faces)
    {
        Json(await carve.CallToolAsync("define_mesh", JsonSerializer.Serialize(new { name, vertices, faces })));
        Json(await carve.CallToolAsync("keep_level", """{"level":0}"""));
        Json(await carve.CallToolAsync("set_collision", """{"level":0}"""));
    }

    private static readonly double[][] Cube = [[0, 0, 0], [1, 0, 0], [1, 0, 1], [0, 0, 1], [0, 1, 0], [1, 1, 0], [1, 1, 1], [0, 1, 1]];

    private static readonly int[][] CubeFaces = [[0, 1, 2, 3], [4, 7, 6, 5], [3, 2, 6, 7], [0, 4, 5, 1], [0, 3, 7, 4], [1, 5, 6, 2]];

    /// <summary>A cone of <paramref name="ring"/> base points and an apex: ring + 1 points.</summary>
    private static (double[][] Vertices, int[][] Faces) Cone(int ring)
    {
        var v = Enumerable.Range(0, ring).Select(i => new[] { Math.Cos(2 * Math.PI * i / ring), 0, Math.Sin(2 * Math.PI * i / ring) }).Append([0, 1, 0]).ToArray();
        var f = Enumerable.Range(0, ring).Select(i => new[] { (i + 1) % ring, i, ring }).Append([.. Enumerable.Range(0, ring)]).ToArray();
        return (v, f);
    }

    [Fact]
    public async Task The_examples_run_as_written_and_the_help_walk_is_reported_by_get_parts()
    {
        await using var carve = await RoverAsync();
        var lod = carve::Carve.Server.DefineLodTool.Text;
        var answer = await carve.CallToolAsync("define_lod", carve::Carve.Server.DefineLodTool.Example);
        Assert.EndsWith("\nOutput: " + TextOf(answer) + "\nMore: help {\"tool\":\"define_lod\"} gives the rule in full and a worked example of three LODs.", lod);
        Json(await carve.CallToolAsync("undo", "{}"));

        foreach (var (tool, args) in Steps("define_lod")) Json(await carve.CallToolAsync(tool, args));
        Assert.Equal([0, 1, 2], carve.Store.Current.Model.Lods.Select(l => l.Number));
        var set = Json(await carve.CallToolAsync("set_collision", carve::Carve.Server.SetCollisionTool.Example));
        Assert.EndsWith("\nOutput: " + set.GetRawText(), carve::Carve.Server.SetCollisionTool.Text);
        Assert.EndsWith("\nOutput: {\"removed\":2,\"lods\":[1]}", carve::Carve.Server.DeleteLodTool.Text);
        var gone = Json(await carve.CallToolAsync("delete_lod", carve::Carve.Server.DeleteLodTool.Example));
        Assert.Equal("""{"removed":2,"lods":[0,1]}""", gone.GetRawText());

        var parts = Json(await carve.CallToolAsync("get_parts", "{}"));
        var lods = parts.GetProperty("lods");
        Assert.Equal(2, lods.GetArrayLength());
        Assert.Equal(2000, lods[0].GetProperty("budget").GetInt32());
        Assert.False(lods[0].GetProperty("over_budget").GetBoolean());
        Assert.Equal(368, lods[1].GetProperty("triangles").GetInt32());
        Assert.Equal("Cab", lods[1].GetProperty("cuts")[0].GetProperty("part").GetString());
        Assert.Equal(0, parts.GetProperty("collision").GetProperty("level").GetInt32());
        Assert.All(parts.GetProperty("collision").GetProperty("parts").EnumerateArray(), p => Assert.True(p.GetProperty("convex").GetBoolean()));
        Assert.Empty(await CheckWarningsAsync(carve, "Chassis"));
    }

    [Fact]
    public async Task A_model_without_lods_reports_none_in_get_parts()
    {
        await using var carve = await RoverAsync();
        var parts = Json(await carve.CallToolAsync("get_parts", "{}"));
        Assert.False(parts.TryGetProperty("lods", out _));
        Assert.False(parts.TryGetProperty("collision", out _));
    }

    [Theory]
    [InlineData("define_lod", "{}", "lod: required")]
    [InlineData("define_lod", """{"lod":1.5}""", "lod: expected a whole number")]
    [InlineData("define_lod", """{"lod":-1}""", "lod: -1 is negative")]
    [InlineData("define_lod", """{"lod":0,"budget":0}""", "budget: 0 is not a budget")]
    [InlineData("define_lod", """{"lod":0,"cuts":[{"part":"Cab","level":0}]}""", "cuts: LOD 0 is the live model")]
    [InlineData("define_lod", """{"lod":2}""", "needs LOD 1")]
    [InlineData("define_lod", """{"lod":1,"cuts":[{"part":"Nope","level":0}]}""", "cuts[0].part: no part named 'Nope'")]
    [InlineData("define_lod", """{"lod":1,"cuts":[{"part":"Cab","depth":0,"level":0}]}""", "cuts[0].depth: a cut takes part or depth, not both")]
    [InlineData("define_lod", """{"lod":1,"cuts":[{"level":0}]}""", "cuts[0]: a cut needs part or depth")]
    [InlineData("define_lod", """{"lod":1,"cuts":[{"part":"Cab"}]}""", "cuts[0]: a cut needs level or drop")]
    [InlineData("define_lod", """{"lod":1,"cuts":[{"part":"Cab","level":0,"drop":true}]}""", "cuts[0].drop: a cut takes level or drop, not both")]
    [InlineData("define_lod", """{"lod":1,"cuts":[{"part":"Cab","drop":false}]}""", "cuts[0].drop: only true is taken")]
    [InlineData("define_lod", """{"lod":1,"cuts":[{"depth":-1,"level":0}]}""", "cuts[0].depth: depth -1 is negative")]
    [InlineData("define_lod", """{"lod":1,"cuts":[{"part":"Cab","level":-1}]}""", "cuts[0].level: level -1 is negative")]
    [InlineData("define_lod", """{"lod":1,"cuts":[{"part":"Cab","level":0,"x":1}]}""", "cuts[0].x: not a cut argument")]
    [InlineData("define_lod", """{"lod":1,"cuts":"Cab"}""", "cuts: expected a list")]
    [InlineData("define_lod", """{"lod":1,"extra":1}""", "extra")]
    [InlineData("delete_lod", "{}", "lod: required")]
    [InlineData("delete_lod", """{"lod":1}""", "the model has no LODs")]
    [InlineData("set_collision", "{}", "level: required")]
    [InlineData("set_collision", """{"level":-1}""", "level: -1 is negative")]
    [InlineData("set_collision", """{"level":"a"}""", "level: expected a whole number or null")]
    public async Task Every_refusal_names_its_argument_and_changes_nothing(string tool, string args, string expected)
    {
        await using var carve = await RoverAsync();
        var before = carve.Store.Current.Model;
        var result = await carve.CallToolAsync(tool, args);
        Assert.True(IsError(result));
        Assert.Contains(expected, TextOf(result));
        Assert.Same(before, carve.Store.Current.Model);
    }

    [Fact]
    public async Task A_middle_lod_cannot_be_removed_and_the_highest_can()
    {
        await using var carve = await RoverAsync();
        Json(await carve.CallToolAsync("define_lod", """{"lod":1}"""));
        Json(await carve.CallToolAsync("define_lod", """{"lod":2}"""));
        var refused = await carve.CallToolAsync("delete_lod", """{"lod":1}""");
        Assert.True(IsError(refused));
        Assert.Contains("only the highest LOD can be removed, and that is LOD 2", TextOf(refused));
        Json(await carve.CallToolAsync("delete_lod", """{"lod":2}"""));
        Assert.Equal([1], carve.Store.Current.Model.Lods.Select(l => l.Number));
    }

    [Fact]
    public async Task An_lod_without_cuts_draws_the_live_model_and_defining_again_replaces()
    {
        await using var carve = await RoverAsync();
        var live = carve.Store.Current.Model.LodTriangles(0);
        var first = Json(await carve.CallToolAsync("define_lod", """{"lod":1}"""));
        Assert.Equal(live, first.GetProperty("triangles").GetInt32());
        Assert.False(first.GetProperty("replaced").GetBoolean());
        Assert.Equal(JsonValueKind.Null, first.GetProperty("over_budget").ValueKind);
        var again = Json(await carve.CallToolAsync("define_lod", """{"lod":1,"budget":5,"cuts":[{"part":"Lamp","drop":true}]}"""));
        Assert.True(again.GetProperty("replaced").GetBoolean());
        Assert.True(again.GetProperty("over_budget").GetBoolean());
        Assert.Single(carve.Store.Current.Model.Lods[0].Cuts);
    }

    [Fact]
    public async Task Each_tool_is_one_undo_step()
    {
        await using var carve = await RoverAsync();
        Json(await carve.CallToolAsync("define_lod", carve::Carve.Server.DefineLodTool.Example));
        Json(await carve.CallToolAsync("set_collision", """{"level":0}"""));
        Json(await carve.CallToolAsync("delete_lod", """{"lod":1}"""));
        Assert.Empty(carve.Store.Current.Model.Lods);
        Json(await carve.CallToolAsync("undo", "{}"));
        Assert.Equal([1], carve.Store.Current.Model.Lods.Select(l => l.Number));
        Json(await carve.CallToolAsync("undo", "{}"));
        Assert.Null(carve.Store.Current.Model.CollisionLevel);
        Json(await carve.CallToolAsync("undo", "{}"));
        Assert.Empty(carve.Store.Current.Model.Lods);
        var cleared = Json(await carve.CallToolAsync("set_collision", """{"level":null}"""));
        Assert.Equal(0, cleared.GetProperty("parts").GetArrayLength());
    }

    [Fact]
    public async Task A_script_and_the_file_carry_the_lods_and_the_collision_level()
    {
        await using var carve = await StartAsync();
        await CollisionPartAsync(carve, "box", Cube, CubeFaces);
        Json(await carve.CallToolAsync("define_part", """{"part":"top","parent":"box"}"""));
        Json(await carve.CallToolAsync("define_lod", """{"lod":0,"budget":50}"""));
        Json(await carve.CallToolAsync("define_lod", """{"lod":1,"budget":9,"cuts":[{"part":"top","drop":true},{"depth":0,"level":0}]}"""));
        Json(await carve.CallToolAsync("define_lod", """{"lod":2,"cuts":[{"part":"box","level":0}]}"""));
        var expected = carve.Store.Current.Model;
        var script = Path.Combine(Root, "lods.carvescript");
        Done(await carve.CallToolAsync("save_script", JsonSerializer.Serialize(new { path = script })));
        var text = File.ReadAllText(script);
        Assert.Contains("define_lod(", text);
        Assert.Contains("set_collision(", text);
        Done(await carve.CallToolAsync("clear", "{}"));
        Done(await carve.CallToolAsync("run_script", JsonSerializer.Serialize(new { path = script })));
        Assert.Equal(expected.Lods.Count, carve.Store.Current.Model.Lods.Count);
        Assert.Equal(expected.CollisionLevel, carve.Store.Current.Model.CollisionLevel);
        Assert.Equal(expected.Lods[2].Cuts, carve.Store.Current.Model.Lods[2].Cuts);

        var path = Path.Combine(Root, "lods.carve");
        Done(await carve.CallToolAsync("save", JsonSerializer.Serialize(new { path })));
        Assert.Contains("\"carve\": 16,", File.ReadAllText(path));
        Done(await carve.CallToolAsync("clear", "{}"));
        Done(await carve.CallToolAsync("open", JsonSerializer.Serialize(new { path })));
        Assert.Equal(expected.Lods.Count, carve.Store.Current.Model.Lods.Count);
        Assert.Equal(0, carve.Store.Current.Model.CollisionLevel);
    }

    [Fact]
    public async Task A_script_body_refuses_the_lod_tools()
    {
        await using var carve = await StartAsync();
        Assert.Contains("model", carve::Carve.Server.RunScriptTool.RefusedInBody["define_lod"]);
        Assert.Contains("set_collision", carve::Carve.Server.RunScriptTool.RefusedInBody.Keys);
        Assert.Contains("delete_lod", carve::Carve.Server.RunScriptTool.RefusedInBody.Keys);
    }

    [Theory]
    [InlineData(368, false)]
    [InlineData(367, true)]
    public async Task Check_warns_of_an_lod_over_budget_by_how_many_just_outside_its_rule(int budget, bool warns)
    {
        await using var carve = await RoverAsync();
        Json(await carve.CallToolAsync("define_lod", JsonSerializer.Serialize(new { lod = 1, budget, cuts = new object[] { new { part = "Cab", level = 0 }, new { part = "Axle_F", level = 0 } } })));
        var warnings = await CheckWarningsAsync(carve, "Chassis");
        if (warns) Assert.Equal(["lods[1]: 368 triangles against a budget of 367, 1 over; cut more with define_lod or raise the budget"], warnings);
        else Assert.Empty(warnings);
    }

    [Fact]
    public async Task A_cut_naming_a_deleted_part_is_warned_of_and_get_parts_copes()
    {
        await using var carve = await RoverAsync();
        Json(await carve.CallToolAsync("define_lod", """{"lod":1,"cuts":[{"part":"Lamp","drop":true}]}"""));
        Json(await carve.CallToolAsync("delete_mesh", """{"mesh":"Lamp"}"""));
        Assert.Contains("lods[1].cuts[0].part: no part named 'Lamp', so the cut covers nothing; define_lod again without it", await CheckWarningsAsync(carve, "Chassis"));
        var parts = Json(await carve.CallToolAsync("get_parts", "{}"));
        Assert.Equal("Lamp", parts.GetProperty("lods")[0].GetProperty("cuts")[0].GetProperty("part").GetString());
    }

    [Fact]
    public async Task A_box_is_convex_and_a_dented_one_is_caught()
    {
        await using var carve = await StartAsync();
        await CollisionPartAsync(carve, "box", Cube, CubeFaces);
        Assert.Empty(await CheckWarningsAsync(carve));

        await using var dented = await StartAsync();
        double[][] vertices = [.. Cube, [0.5, 0.7, 0.5]];
        int[][] faces = [CubeFaces[0], [8, 4, 7], [8, 7, 6], [8, 6, 5], [8, 5, 4], .. CubeFaces[2..]];
        await CollisionPartAsync(dented, "box", vertices, faces);
        Assert.Equal(["collision['box']: not convex, so its hull is bigger than the part; split it into convex parts or keep a simpler level"], await CheckWarningsAsync(dented));
        var parts = Json(await dented.CallToolAsync("get_parts", "{}"));
        var entry = parts.GetProperty("collision").GetProperty("parts")[0];
        Assert.Equal(9, entry.GetProperty("points").GetInt32());
        Assert.False(entry.GetProperty("convex").GetBoolean());
    }

    /// <summary>B-52 (RV-189): a box with every face wound inward is convex by its points, as the engine's hull is, and check names the winding instead of "not convex".</summary>
    [Fact]
    public async Task An_inward_wound_box_is_convex_and_named_as_wound_inward()
    {
        await using var carve = await StartAsync();
        await CollisionPartAsync(carve, "box", Cube, [.. CubeFaces.Select(f => f.Reverse().ToArray())]);
        Assert.Equal(["collision['box']: every face is wound inward (inside out); its hull is the part all the same, but the level draws inside out wherever it is shown; wind it outward or keep another level"], await CheckWarningsAsync(carve));
        var entry = Json(await carve.CallToolAsync("get_parts", "{}")).GetProperty("collision").GetProperty("parts")[0];
        Assert.True(entry.GetProperty("convex").GetBoolean());
    }

    [Theory]
    [InlineData(255, false)] // 256 points: the limit
    [InlineData(256, true)] // 257 points: one over
    public async Task Check_warns_of_a_collision_part_over_256_points(int ring, bool warns)
    {
        await using var carve = await StartAsync();
        var (vertices, faces) = Cone(ring);
        await CollisionPartAsync(carve, "cone", vertices, faces);
        var warnings = await CheckWarningsAsync(carve);
        if (warns) Assert.Equal(["collision['cone']: 257 points, over the hull limit of 256, so Empyrean makes no hull; keep a simpler level for it"], warnings);
        else Assert.Empty(warnings);
    }

    [Theory]
    [InlineData(0.001, false)] // above 1e-4 of the diagonal
    [InlineData(0.00001, true)]
    public async Task Check_warns_of_a_collision_part_that_spans_no_volume(double height, bool warns)
    {
        await using var carve = await StartAsync();
        await CollisionPartAsync(carve, "tet", [[0, 0, 0], [1, 0, 0], [0, 0, 1], [0.25, height, 0.25]], [[0, 1, 2], [0, 3, 1], [1, 3, 2], [2, 3, 0]]);
        var warnings = await CheckWarningsAsync(carve);
        if (warns) Assert.Contains(warnings, w => w.StartsWith("collision['tet']: 4 points that span no volume", StringComparison.Ordinal));
        else Assert.DoesNotContain(warnings, w => w.Contains("span no volume", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_flat_collision_part_and_an_empty_collision_level_are_warned_of()
    {
        await using var carve = await StartAsync();
        await CollisionPartAsync(carve, "sheet", [[0, 0, 0], [1, 0, 0], [1, 0, 1], [0, 0, 1]], [[0, 1, 2, 3]]);
        Assert.Contains(await CheckWarningsAsync(carve), w => w.StartsWith("collision['sheet']: 4 points that span no volume", StringComparison.Ordinal));
        await using var bare = await StartAsync();
        Json(await bare.CallToolAsync("define_mesh", JsonSerializer.Serialize(new { name = "box", vertices = Cube, faces = CubeFaces })));
        Json(await bare.CallToolAsync("set_collision", """{"level":0}"""));
        Assert.Contains("collision: no part has a kept level at or below 0, so there is no collision mesh; keep_level one or choose another level", await CheckWarningsAsync(bare));
    }
}
