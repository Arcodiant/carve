extern alias carve;
using System.Security.Cryptography;
using System.Text.Json;
using Carve.Core.Scripts;
using static Carve.Server.Tests.CarveProcess;
using static Carve.Server.Tests.VerbosityCalls;
using RunScriptTool = carve::Carve.Server.RunScriptTool;
using ScriptsTopic = carve::Carve.Server.ScriptsTopic;

namespace Carve.Server.Tests;

/// <summary>T-246: run_script runs M-35's language with params, named results, a face budget and nested runs, journalled as one call.</summary>
[Trait("Tier", "unit")]
public sealed class RunScriptLanguageTests() : TempFolderTests("carve-run-language")
{
    private const string Cube =
        """{"vertices":[[0,0,0],[1,0,0],[1,1,0],[0,1,0],[0,0,1],[1,0,1],[1,1,1],[0,1,1]],"faces":[[0,3,2,1],[4,5,6,7],[0,1,5,4],[3,7,6,2],[0,4,7,3],[1,2,6,5]]}""";

    private const string Quad = "vertices: [[0, 0, 0], [1, 0, 0], [1, 1, 0], [0, 1, 0]], faces: [[0, 1, 2, 3]]";

    private async Task<ToolHarness> Start(params string[] setup) => await VerbosityToolTests.Start(Root, setup);

    private string Write(string relative, string text)
    {
        var full = Path.Combine(Root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, text);
        return full;
    }

    private static async Task<string> Say(ToolHarness carve, string tool, string arguments, bool refused = false)
    {
        var result = await carve.CallToolAsync(tool, arguments);
        Assert.True(refused == IsError(result), $"{tool} {arguments}: {Text(result)}");
        return Text(result);
    }

    private static string Run(string path, string? parameters = null) =>
        "{\"path\":" + JsonSerializer.Serialize(path) + (parameters is null ? "" : ",\"params\":" + parameters) + "}";

    private string Stairs(string relative = "stairs.carvescript") =>
        Write(relative, File.ReadAllText(Path.Combine(Paths.RepoRoot, "samples", "stairs.carvescript")));

    /// <summary>Each stair block is a closed box of 8 vertices and 6 faces, from the floor to its tread.</summary>
    private static void AssertStairs(string result, int steps)
    {
        var meshes = JsonDocument.Parse(result).RootElement.GetProperty("meshes").EnumerateArray().ToList();
        Assert.Equal(Enumerable.Range(1, steps).Select(i => "step" + i), meshes.Select(m => m.GetProperty("name").GetString()));
        for (var i = 0; i < steps; i++)
        {
            var m = meshes[i];
            Assert.Equal((8, 6, 12, true), (m.GetProperty("vertices").GetInt32(), m.GetProperty("faces").GetInt32(), m.GetProperty("edges").GetInt32(), m.GetProperty("closed").GetBoolean()));
            double[] min = [.. m.GetProperty("bounds").GetProperty("min").EnumerateArray().Select(v => v.GetDouble())];
            double[] max = [.. m.GetProperty("bounds").GetProperty("max").EnumerateArray().Select(v => v.GetDouble())];
            double[] wantMin = [i * 0.28, 0, 0], wantMax = [(i + 1) * 0.28, (i + 1) * 0.18, 1];
            for (var k = 0; k < 3; k++)
            {
                Assert.Equal(wantMin[k], min[k], 1e-5);
                Assert.Equal(wantMax[k], max[k], 1e-5);
            }
        }
    }

    [Fact]
    public async Task The_staircase_runs_at_its_default_and_at_4_and_12_steps_and_the_topics_examples_run_as_written()
    {
        await using var carve = await Start();
        Assert.Equal(ScriptsTopic.Stairs, File.ReadAllText(Path.Combine(Paths.RepoRoot, "samples", "stairs.carvescript")).ReplaceLineEndings("\n"));
        Assert.Contains(ScriptsTopic.Stairs, carve::Carve.Server.HelpTool.Topic("scripts"));
        Stairs();
        var eight = await Say(carve, "run_script", ScriptsTopic.StairsDefault);
        AssertStairs(eight, 8);
        Assert.Contains("\"name\":\"step8\",\"vertices\":8,\"faces\":6,\"edges\":12,\"closed\":true,\"bounds\":{\"min\":[1.96,0,0],\"max\":[2.24,1.44,1]}", eight);
        await Say(carve, "clear", "{}");
        AssertStairs(await Say(carve, "run_script", ScriptsTopic.StairsTwelve), 12);
        await Say(carve, "clear", "{}");
        AssertStairs(await Say(carve, "run_script", Run("stairs.carvescript", """{"steps":4}""")), 4);
        // The description's worked call, as written, from carve's folder.
        Stairs("samples/stairs.carvescript");
        await Say(carve, "clear", "{}");
        Assert.Contains("run_script " + RunScriptTool.StairsCall + " builds", RunScriptTool.Text);
        AssertStairs(await Say(carve, "run_script", RunScriptTool.StairsCall), 12);
    }

    [Theory]
    [InlineData("""{"stairs":3}""", "the script has no param 'stairs'; its params are steps, rise")]
    [InlineData("""{"steps":"4"}""", "line 3: the param 'steps' is a number, and the value given is a string")]
    [InlineData("""{"steps":[4]}""", "line 3: the param 'steps' is a number, and the value given is a list")]
    [InlineData("""{"rise":null}""", "line 4: the param 'rise' is a number, and the value given is null")]
    [InlineData("3", "params: must be an object of param names and values, not 3")]
    public async Task A_bad_param_is_refused_before_anything_runs(string parameters, string expected)
    {
        await using var carve = await Start("define_mesh " + Cube);
        var version = carve.Store.Current.Version;
        Stairs();
        Assert.Contains(expected, await Say(carve, "run_script", Run("stairs.carvescript", parameters), refused: true));
        Assert.Equal(version, carve.Store.Current.Version);
        Assert.Equal(["mesh"], carve.Store.Current.Model.Names);
    }

    [Fact]
    public async Task A_long_else_if_chain_runs_through_run_script()
    {
        // RV-114 Core F3: the reader, the interpreter and run_script's scan of a script's tool calls each walked an else-if chain by recursion.
        await using var carve = await Start();
        Write("s.carvescript", "let x = 0\nif x == 1 {\n}" + string.Concat(Enumerable.Repeat(" else if x == 1 {\n}", 100000)) + $" else {{\ndefine_mesh(name: \"a\", {Quad})\n}}\n");
        await Say(carve, "run_script", Run("s.carvescript"));
        Assert.Equal(["a"], carve.Store.Current.Model.Names);
    }

    [Fact]
    public async Task A_long_else_if_chain_in_a_part_body_runs_through_run_script()
    {
        // RV-159 T1: the scan for a part body that places walked an else-if chain by recursion.
        await using var carve = await Start();
        Write("s.carvescript", "part p(x) {\nif x == 1 {\n}" + string.Concat(Enumerable.Repeat(" else if x == 1 {\n}", 100000)) + $" else {{\ndefine_mesh(name: \"a\", {Quad})\n}}\n}}\nplace(part: p(0), name: \"q\", translation: [0, 0, 0])\n");
        await Say(carve, "run_script", Run("s.carvescript"));
        Assert.NotNull(carve.Store.Current.Model.FindPart("q"));
    }

    [Fact]
    public async Task A_named_result_is_the_full_one_whatever_verbosity_the_statement_passed()
    {
        await using var carve = await Start();
        Write("s.carvescript", $"let r = define_mesh(name: \"a\", {Quad}, verbosity: \"silent\")\nlet e = extrude(mesh: \"a\", faces: [0], distance: 1, verbosity: \"silent\")\n" +
            "define_mesh(name: \"faces\" + str(e.faces) + \"_\" + str(r.vertices), " + Quad + ")\n");
        await Say(carve, "run_script", Run("s.carvescript"));
        Assert.Equal(["a", "faces5_4"], carve.Store.Current.Model.Names);
        // A malformed verbosity is not made full: the tool refuses it as a direct call would.
        Write("s.carvescript", $"define_mesh({Quad}, verbosity: \"loud\")\n");
        Assert.StartsWith("line 1: define_mesh", await Say(carve, "run_script", Run("s.carvescript"), refused: true));
    }

    // Meshes of 4^k faces from a quad subdivided k times, summing to the budget exactly: 3 x 4^8 + 3 x 4^7 + 4^6 + 2 x 4^3 + 4^2.
    private static string Budget(string extra) => string.Concat(
        new (string Name, int[] Levels)[] { ("a1", [3, 3, 2]), ("a2", [3, 3, 2]), ("a3", [3, 3, 2]), ("b1", [3, 3, 1]), ("b2", [3, 3, 1]), ("b3", [3, 3, 1]), ("c", [3, 3]), ("d1", [3]), ("d2", [3]), ("e", [2]) }
            .Select(m => $"define_mesh(name: \"{m.Name}\", {Quad})\n" + string.Concat(m.Levels.Select(l => $"subdivide(mesh: \"{m.Name}\", levels: {l})\n")))) + extra;

    [Fact]
    public async Task The_face_budget_counts_the_runs_own_meshes_and_passing_it_keeps_nothing()
    {
        Assert.Equal(250_000, RunScriptTool.FaceBudget);
        await using var carve = await Start("define_mesh " + Cube);
        var (model, version) = (carve.Store.Current.Model, carve.Store.Current.Version);
        // The cube from before the run is not counted.
        Write("s.carvescript", Budget(""));
        await Say(carve, "run_script", Run("s.carvescript"));
        Assert.Equal(250_006, carve.Store.Current.Model.Meshes.Sum(m => m.Mesh.LiveFaceCount));
        await Say(carve, "undo", "{}");
        var lines = Budget($"define_mesh(name: \"f\", {Quad})\n");
        Write("s.carvescript", lines);
        var error = await Say(carve, "run_script", Run("s.carvescript"), refused: true);
        Assert.StartsWith($"line {lines.Count(c => c == '\n')}: the script passed its budget of 250,000 faces; nothing of ", error);
        Assert.Same(model, carve.Store.Current.Model);
        Assert.Equal(version + 2, carve.Store.Current.Version);
        // T-247: define_mesh over a hand-made mesh from before the run is refused by ownership, before the budget.
        Write("s.carvescript", Budget($"define_mesh(name: \"mesh\", {Quad})\n"));
        Assert.Contains("define_mesh: 'mesh' was made by hand, not by this script", await Say(carve, "run_script", Run("s.carvescript"), refused: true));
    }

    [Fact]
    public async Task The_face_budget_counts_the_meshes_a_rerun_rebuilds_with_primitive()
    {
        await using var carve = await Start();
        // RV-118 F1: boxes of 98,304 faces; two pass, a rerun that rebuilds them and a third is held to the budget as a fresh run is.
        Write("p.carvescript", """
            param n = 2
            for i in 0..n {
                primitive(kind: "box", name: "b" + str(i))
                subdivide(mesh: "b" + str(i), levels: 3)
                subdivide(mesh: "b" + str(i), levels: 3)
                subdivide(mesh: "b" + str(i), levels: 1)
            }
            """);
        await Say(carve, "run_script", Run("p.carvescript"));
        var model = carve.Store.Current.Model;
        Assert.Contains("the script passed its budget of 250,000 faces", await Say(carve, "run_script", Run("p.carvescript", """{"n":3}"""), refused: true));
        Assert.Same(model, carve.Store.Current.Model);
    }

    [Fact]
    public async Task The_face_budget_counts_the_mesh_a_rerun_places_with_open_mesh()
    {
        await using var carve = await Start();
        await Say(carve, "define_mesh", "{\"name\":\"b0\"," + Quad.Replace("vertices", "\"vertices\"").Replace("faces", "\"faces\"") + "}");
        await Say(carve, "save", """{"path":"small.carve"}""");
        for (var k = 0; k < 3; k++) await Say(carve, "subdivide", """{"mesh":"b0","levels":3}""");
        await Say(carve, "save", """{"path":"big.carve"}""");
        await Say(carve, "delete_mesh", """{"mesh":"b0"}""");
        // RV-119 F1: a rerun that opens the 262,144-face piece over the small one it placed is held to the budget as a fresh run is.
        Write("o.carvescript", "param src = \"small.carve\"\nopen(path: src, mesh: \"b0\")\n");
        var model = carve.Store.Current.Model;
        Assert.StartsWith("line 2: the script passed its budget of 250,000 faces", await Say(carve, "run_script", Run("o.carvescript", """{"src":"big.carve"}"""), refused: true));
        Assert.Same(model, carve.Store.Current.Model);
        await Say(carve, "run_script", Run("o.carvescript"));
        model = carve.Store.Current.Model;
        Assert.StartsWith("line 2: the script passed its budget of 250,000 faces", await Say(carve, "run_script", Run("o.carvescript", """{"src":"big.carve"}"""), refused: true));
        Assert.Same(model, carve.Store.Current.Model);
    }

    [Fact]
    public async Task The_face_budget_does_not_count_an_opened_hand_made_mesh_a_whole_model_script_only_edits()
    {
        await using var carve = await Start();
        await Say(carve, "define_mesh", "{\"name\":\"big\"," + Quad.Replace("vertices", "\"vertices\"").Replace("faces", "\"faces\"") + "}");
        await Say(carve, "save", """{"path":"big.carve"}""");
        // RV-118 F1: the run did not create 'big' (it was there before the open), so its 262,144 faces after the edits are not the run's.
        Write("e.carvescript", """
            open(path: "big.carve")
            subdivide(mesh: "big", levels: 3)
            subdivide(mesh: "big", levels: 3)
            subdivide(mesh: "big", levels: 3)
            """);
        await Say(carve, "run_script", Run("e.carvescript"));
        Assert.Equal(262_144, carve.Store.Current.Model.Find("big")!.LiveFaceCount);
    }

    [Fact]
    public async Task A_nested_run_resolves_against_its_caller_and_shares_one_budget()
    {
        await using var carve = await Start();
        Write("a/outer.carvescript", "run_script(path: \"sub/inner.carvescript\", params: {\"n\": 2})\nmove(mesh: \"in2\", faces: [0], by: [0, 0, 1])\n");
        Write("a/sub/inner.carvescript", $"param n = 1\ndefine_mesh(name: \"in\" + str(n), {Quad})\n");
        var result = await Say(carve, "run_script", Run("a/outer.carvescript"));
        Assert.Contains("\"statements\":3", result);
        Assert.Equal(["in2"], carve.Store.Current.Model.Names);

        // Steps: 600,000 here and 600,000 in the script it runs pass the one budget of 1,000,000 inside it.
        Write("steps.carvescript", "for i in 0..600000 {\n}\nrun_script(path: \"more.carvescript\")\n");
        Write("more.carvescript", "for i in 0..600000 {\n}\n");
        Assert.StartsWith("line 3: run_script: more.carvescript: line 1: the script passed its budget of 1,000,000 steps", await Say(carve, "run_script", Run("steps.carvescript"), refused: true));
        // Faces: three quarters of the budget here, a quarter and more in the script it runs.
        Write("faces.carvescript", Budget("") + "run_script(path: \"plus.carvescript\")\n");
        Write("plus.carvescript", $"define_mesh(name: \"f\", {Quad})\n");
        Assert.Contains("run_script: plus.carvescript: line 1: the script passed its budget of 250,000 faces", await Say(carve, "run_script", Run("faces.carvescript"), refused: true));
        Assert.Equal(["in2"], carve.Store.Current.Model.Names);
    }

    [Fact]
    public async Task Scripts_nest_8_deep_and_not_9_and_a_cycle_is_refused_naming_the_chain()
    {
        await using var carve = await Start();
        for (var i = 1; i <= 9; i++)
            Write($"s{i}.carvescript", i < 9 ? $"run_script(path: \"s{i + 1}.carvescript\")\n" : $"define_mesh({Quad})\n");
        Write("s8.carvescript", $"define_mesh({Quad})\n");
        await Say(carve, "run_script", Run("s1.carvescript"));
        Write("s8.carvescript", "run_script(path: \"s9.carvescript\")\n");
        var error = await Say(carve, "run_script", Run("s1.carvescript"), refused: true);
        Assert.Contains("run_script: scripts nest at most 8 deep, and this is 9: s1.carvescript > s2.carvescript > s3.carvescript > s4.carvescript > s5.carvescript > s6.carvescript > s7.carvescript > s8.carvescript > s9.carvescript", error);
        Assert.StartsWith("line 1: run_script: s2.carvescript: line 1: run_script: s3.carvescript", error);

        Write("a.carvescript", "run_script(path: \"b.carvescript\")\n");
        Write("b.carvescript", "run_script(path: \"a.carvescript\")\n");
        Assert.Contains("run_script: the scripts run in a cycle: a.carvescript > b.carvescript > a.carvescript", await Say(carve, "run_script", Run("a.carvescript"), refused: true));
    }

    [Fact]
    public async Task A_run_journals_one_run_script_entry_with_its_params_and_hash_and_a_clear_restarts_there()
    {
        await using var carve = await Start("define_mesh " + Cube);
        var path = Stairs();
        await Say(carve, "run_script", Run("stairs.carvescript", """{"steps":4}"""));
        Assert.Equal(["define_mesh", "run_script"], carve.Store.Journal.Select(e => e.Tool));
        var entry = carve.Store.Journal[^1];
        Assert.Equal(["path=\"stairs.carvescript\"", "params={\"steps\":4}"], entry.Arguments.Select(a => a.Key + "=" + a.Value.GetRawText()));
        Assert.Equal(path, entry.Files["path"]);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path))), entry.Hash);
        Write("c.carvescript", "clear()\n" + RunScriptTool.WorkedFile);
        await Say(carve, "run_script", Run("c.carvescript"));
        Assert.Equal(["run_script"], carve.Store.Journal.Select(e => e.Tool));
        // A clear past the first statement restarts the list there too: the run replays it.
        Write("c.carvescript", RunScriptTool.WorkedFile + "clear()\n");
        await Say(carve, "define_mesh", Cube);
        await Say(carve, "run_script", Run("c.carvescript"));
        Assert.Equal(["run_script"], carve.Store.Journal.Select(e => e.Tool));
    }

    [Fact]
    public async Task Save_script_writes_the_run_script_line_relative_to_its_folder_and_warns_when_the_script_changed()
    {
        await using var carve = await Start();
        var path = Path.GetFullPath(Stairs("sub/stairs.carvescript"));
        await Say(carve, "run_script", Run("sub/stairs.carvescript", """{"steps":4}"""));
        var saved = await Say(carve, "save_script", """{"path":"out/all.carvescript"}""");
        Assert.DoesNotContain("warning", saved);
        Assert.Equal("run_script(path: \"../sub/stairs.carvescript\", params: {\"steps\": 4})\n", File.ReadAllText(Path.Combine(Root, "out", "all.carvescript")));
        File.AppendAllText(path, "# changed\n");
        Assert.EndsWith($"; warning: statement 1 runs {path}, which has changed since the run: a replay will not match until the script is put back",
            await Say(carve, "save_script", """{"path":"out/all.carvescript"}"""));
        File.Delete(path);
        Assert.Contains("which is gone since the run", await Say(carve, "save_script", """{"path":"out/all.carvescript"}"""));
    }

    public static TheoryData<string> Replays => new() { "gatehouse", "stairs", "nested" };

    [Theory]
    [MemberData(nameof(Replays))]
    public async Task Export_then_replay_from_clear_is_bit_exact(string which)
    {
        await using var carve = await Start();
        var call = which switch
        {
            "gatehouse" => Run(Write("gatehouse.carvescript", File.ReadAllText(Path.Combine(Paths.RepoRoot, "samples", "gatehouse.carvescript")))),
            "stairs" => Run(Stairs(), """{"steps":12}"""),
            _ => Run(Write("pair/outer.carvescript", "run_script(path: \"inner.carvescript\", params: {\"w\": 2.5})\nextrude(mesh: \"mesh\", faces: [0], distance: 0.5)\n")),
        };
        Write("pair/inner.carvescript", "param w = 1\ndefine_mesh(vertices: [[0, 0, 0], [w, 0, 0], [w, 1, 0], [0, 1, 0]], faces: [[0, 1, 2, 3]])\n");
        await Say(carve, "run_script", call);
        await Say(carve, "move", JsonSerializer.Serialize(new { mesh = carve.Store.Current.Model.Names.First(), faces = new[] { 0 }, by = new[] { 0, 0, 0.25 } }));
        await Say(carve, "save", """{"path":"a.carve"}""");
        await Say(carve, "save_script", """{"path":"replay/all.carvescript"}""");
        await Say(carve, "clear", "{}");
        await Say(carve, "run_script", """{"path":"replay/all.carvescript"}""");
        await Say(carve, "save", """{"path":"b.carve"}""");
        Assert.Equal(File.ReadAllBytes(Path.Combine(Root, "a.carve")), File.ReadAllBytes(Path.Combine(Root, "b.carve")));
    }

    [Fact]
    public async Task No_carve_tool_is_a_reserved_word_or_a_built_in()
    {
        await using var carve = await Start();
        var names = (await carve.ListToolsAsync()).EnumerateArray().Select(t => t.GetProperty("name").GetString()!).ToList();
        Assert.NotEmpty(names);
        Assert.DoesNotContain(names, n => ScriptReader.Reserved.Contains(n) || ScriptReader.Builtins.ContainsKey(n));
    }
}
