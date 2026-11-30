extern alias carve;
using System.Text.Json;
using Carve.Core;
using static Carve.Server.Tests.CarveProcess;
using static Carve.Server.Tests.VerbosityCalls;

namespace Carve.Server.Tests;

/// <summary>T-247: a rerun replaces only what its script made, ownership by line, hand edits overwritten with a warning, detach, and open's note.</summary>
[Trait("Tier", "unit")]
public sealed class RerunToolTests() : TempFolderTests("carve-rerun")
{
    private const string Quad = "vertices: [[0, 0, 0], [1, 0, 0], [1, 1, 0], [0, 1, 0]], faces: [[0, 1, 2, 3]]";
    private const string Landing = """{"name":"landing","vertices":[[3,0,0],[4,0,0],[4,0,1],[3,0,1]],"faces":[[0,1,2,3]]}""";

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

    private string Stairs() => Write("stairs.carvescript", File.ReadAllText(Path.Combine(Paths.RepoRoot, "samples", "stairs.carvescript")));

    private static string[] Names(string result, string key) =>
        JsonDocument.Parse(result).RootElement.TryGetProperty(key, out var list) ? [.. list.EnumerateArray().Select(e => e.GetString()!)] : [];

    private static string[] Steps(int from, int to) => [.. Enumerable.Range(from, to - from + 1).Select(i => "step" + i)];

    private static Model Model(ToolHarness carve) => carve.Store.Current.Model;

    [Fact]
    public async Task The_landing_survives_8_to_12_to_4_steps()
    {
        await using var carve = await Start("define_mesh " + Landing);
        var landing = Model(carve).Find("landing");
        var stairs = Stairs();
        Assert.Empty(Names(await Say(carve, "run_script", Run(stairs)), "replaced"));
        var twelve = await Say(carve, "run_script", Run(stairs, """{"steps":12}"""));
        Assert.Equal(Steps(1, 8), Names(twelve, "replaced"));
        Assert.Empty(Names(twelve, "removed"));
        var four = await Say(carve, "run_script", Run(stairs, """{"steps":4}"""));
        Assert.Equal(Steps(1, 4), Names(four, "replaced"));
        Assert.Equal(Steps(5, 12), Names(four, "removed"));
        Assert.Same(landing, Model(carve).Find("landing"));
        Assert.Equal(["landing", .. Steps(1, 4)], Model(carve).Meshes.Select(m => m.Name));
        var run = Assert.Single(Model(carve).Generated);
        Assert.Equal(stairs, run.Script);
        Assert.Equal(RunScriptHash(stairs), run.Sha256);
        Assert.Equal([new GeneratedParam("steps", 4.0), new GeneratedParam("rise", 0.18)], run.Params);
        Assert.Equal(Steps(1, 4), run.Meshes.Select(m => m.Name));
        Assert.All(run.Meshes, m => Assert.Equal(CarveFile.MeshHash(Model(carve), m.Name), m.Hash));
    }

    private static string RunScriptHash(string path) => Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(path)));

    [Fact]
    public async Task A_hand_edited_step_is_overwritten_with_the_warning()
    {
        await using var carve = await Start();
        var stairs = Stairs();
        await Say(carve, "run_script", Run(stairs));
        var made = CarveFile.MeshHash(Model(carve), "step3");
        await Say(carve, "move", """{"mesh":"step3","faces":[0],"by":[0,0.1,0]}""");
        await Say(carve, "move", """{"mesh":"step5","faces":[0],"by":[0,0.1,0]}""");
        var result = await Say(carve, "run_script", Run(stairs));
        Assert.Equal(["hand edits were lost on 'step3', 'step5': the rerun replaced them"], Names(result, "warnings"));
        Assert.Equal(Steps(1, 8), Names(result, "replaced"));
        Assert.Equal(CarveFile.MeshHash(Model(carve), "step3"), Assert.Single(Model(carve).Generated).Meshes[2].Hash);
        Assert.Equal(made, CarveFile.MeshHash(Model(carve), "step3"));
        // At full, one line per mesh; past three meshes, folded with e.g.
        await Say(carve, "undo", "{}");
        var full = await Say(carve, "run_script", """{"path":""" + JsonSerializer.Serialize(stairs) + ""","verbosity":"full"}""");
        Assert.Equal(["hand edits were lost on 'step3': the rerun replaced it", "hand edits were lost on 'step5': the rerun replaced it"], Names(full, "warnings"));
        Assert.Equal(["hand edits were lost on 4 meshes, e.g. 'a', 'b', 'c': the rerun replaced them"],
            carve::Carve.Server.RunScriptTool.LostLines(["a", "b", "c", "d"], full: false));
    }

    [Fact]
    public async Task A_detached_step_survives_and_a_rerun_that_would_make_it_is_refused()
    {
        await using var carve = await Start();
        var stairs = Stairs();
        await Say(carve, "run_script", Run(stairs));
        var step8 = Model(carve).Find("step8");
        Assert.Contains("\"detached\":[\"step8\"]", await Say(carve, "detach", """{"meshes":["step8"]}"""));
        Assert.Equal(["detach"], carve.Store.Journal.TakeLast(1).Select(e => e.Tool));
        Assert.Equal(Steps(1, 7), Assert.Single(Model(carve).Generated).Meshes.Select(m => m.Name));
        var four = await Say(carve, "run_script", Run(stairs, """{"steps":4}"""));
        Assert.Equal(Steps(5, 7), Names(four, "removed"));
        Assert.Same(step8, Model(carve).Find("step8"));
        var error = await Say(carve, "run_script", Run(stairs), refused: true);
        Assert.Matches(@"^line \d+: define_mesh: 'step8' was made by hand, not by this script; nothing of ", error);
        Assert.Contains("'step8' is not a generated mesh: no script run made it; the generated meshes are step1, step2, step3, step4",
            await Say(carve, "detach", """{"meshes":["step8"]}""", refused: true));
        // detach as a statement
        Write("d.carvescript", "detach(meshes: [\"step1\"])\n");
        await Say(carve, "run_script", Run(Path.Combine(Root, "d.carvescript")));
        Assert.DoesNotContain(Model(carve).Generated.SelectMany(r => r.Meshes), m => m.Name == "step1");
    }

    [Fact]
    public async Task A_script_may_not_detach_another_scripts_mesh_and_then_change_it()
    {
        // RV-114 server F2: detach freed any generated mesh, so the delete after it passed the ownership check.
        await using var carve = await Start();
        var stairs = Stairs();
        await Say(carve, "run_script", Run(stairs));
        var other = Write("other.carvescript", "detach(meshes: [\"step3\"])\ndelete_mesh(mesh: \"step3\")\n");
        Assert.StartsWith("line 2: delete_mesh: 'step3' was made by stairs.carvescript, not by this script", await Say(carve, "run_script", Run(other), refused: true));
        Assert.Contains(Model(carve).Generated.SelectMany(r => r.Meshes), m => m.Name == "step3");
    }

    [Fact]
    public async Task A_session_whose_script_detached_another_scripts_mesh_and_then_moved_it_replays_byte_for_byte()
    {
        // RV-116 F1: the detach in other.carvescript no longer freed step3 for the replay script that ran it, so its move was refused.
        await using var carve = await Start();
        await Say(carve, "run_script", Run(Stairs()));
        await Say(carve, "run_script", Run(Write("other.carvescript", "detach(meshes: [\"step3\"])\n")));
        await Say(carve, "move", """{"mesh":"step3","faces":[0],"by":[0,0.1,0]}""");
        await Say(carve, "save", """{"path":"a.carve"}""");
        await Say(carve, "save_script", """{"path":"replay/all.carvescript"}""");
        await Say(carve, "clear", "{}");
        await Say(carve, "run_script", Run(Path.Combine(Root, "replay", "all.carvescript")));
        await Say(carve, "save", """{"path":"b.carve"}""");
        Assert.Equal(File.ReadAllBytes(Path.Combine(Root, "a.carve")), File.ReadAllBytes(Path.Combine(Root, "b.carve")));
    }

    [Fact]
    public async Task A_whole_model_rerun_warns_of_the_hand_edit_it_overwrites()
    {
        // RV-114 server F3: the clear emptied the record Finish read, so replaced and the warning stayed empty.
        await using var carve = await Start();
        var clear = Write("clear.carvescript", $"clear()\ndefine_mesh(name: \"a\", {Quad})\n");
        await Say(carve, "run_script", Run(clear));
        await Say(carve, "define_mesh", """{"name":"a","vertices":[[0,0,0],[2,0,0],[2,2,0],[0,2,0]],"faces":[[0,1,2,3]]}""");
        var rerun = await Say(carve, "run_script", Run(clear));
        Assert.Equal(["a"], Names(rerun, "replaced"));
        Assert.Contains("warnings", rerun);
    }

    [Fact]
    public async Task A_script_run_twice_in_one_run_keeps_what_its_last_run_made()
    {
        // RV-114 W1: the two runs shared one frame, so step5 to step8 of the first survived the second, at 4 steps.
        await using var carve = await Start();
        var stairs = Stairs();
        var twice = Write("twice.carvescript", "run_script(path: \"stairs.carvescript\")\nrun_script(path: \"stairs.carvescript\", params: {\"steps\": 4})\n");
        await Say(carve, "run_script", Run(twice));
        Assert.Equal([(stairs, Steps(1, 4))], Model(carve).Generated.Select(r => (r.Script, r.Meshes.Select(m => m.Name).ToArray())));
        Assert.DoesNotContain(Steps(5, 8), n => Model(carve).Find(n) is not null);
    }

    [Fact]
    public async Task A_script_may_delete_a_mesh_a_script_it_ran_made()
    {
        // RV-114 W2: the caller owned only changes, so a session's run then delete_mesh did not replay.
        await using var carve = await Start();
        Stairs();
        var both = Write("both.carvescript", "run_script(path: \"stairs.carvescript\")\ndelete_mesh(mesh: \"step3\")\n");
        await Say(carve, "run_script", Run(both));
        Assert.Null(Model(carve).Find("step3"));
        Assert.DoesNotContain(Model(carve).Generated.SelectMany(r => r.Meshes), m => m.Name == "step3");
    }

    [Fact]
    public async Task A_piece_open_names_nothing_out_of_date()
    {
        // RV-114 server F5: a piece open keeps the session's record, and listed its stale scripts.
        await using var carve = await Start();
        var stairs = Stairs();
        await Say(carve, "run_script", Run(stairs));
        await Say(carve, "save", """{"path":"m.carve"}""");
        File.AppendAllText(stairs, "# changed\n");
        Assert.Contains("out_of_date", await Say(carve, "open", """{"path":"m.carve"}"""));
        Assert.DoesNotContain("out_of_date", await Say(carve, "open", """{"path":"m.carve","mesh":"step1"}"""));
    }

    /// <summary>detach as a statement may cut loose what the same run made, so an exported run_script then detach replays.</summary>
    [Fact]
    public async Task Detach_in_a_run_cuts_loose_a_mesh_the_same_run_made()
    {
        await using var carve = await Start();
        var stairs = Stairs();
        var both = Write("both.carvescript", "run_script(path: \"stairs.carvescript\")\ndetach(meshes: [\"step3\"])\n"
            + $"define_mesh(name: \"own\", {Quad})\ndetach(meshes: [\"own\"])\n");
        await Say(carve, "run_script", Run(both));
        Assert.Equal([(stairs, Steps(1, 8).Where(n => n != "step3").ToArray())],
            Model(carve).Generated.Select(r => (r.Script, r.Meshes.Select(m => m.Name).ToArray())));
        var step3 = Model(carve).Find("step3");
        var two = await Say(carve, "run_script", Run(stairs, """{"steps":2}"""));
        Assert.Equal(Steps(4, 8), Names(two, "removed"));
        Assert.Same(step3, Model(carve).Find("step3"));
        Assert.NotNull(Model(carve).Find("own"));
    }

    [Fact]
    public async Task Another_scripts_mesh_and_a_hand_made_mesh_are_each_refused_by_line()
    {
        await using var carve = await Start("define_mesh " + Landing);
        await Say(carve, "run_script", Run(Write("fence.carvescript", $"define_mesh(name: \"post_1\", {Quad})\n")));
        var (model, version) = (Model(carve), carve.Store.Current.Version);
        var gate = Write("gate.carvescript", $"define_mesh(name: \"gate\", {Quad})\nmove(mesh: \"post_1\", faces: [0], by: [0, 1, 0])\n");
        Assert.StartsWith("line 2: move: 'post_1' was made by fence.carvescript, not by this script; nothing of ", await Say(carve, "run_script", Run(gate), refused: true));
        Write("gate.carvescript", $"define_mesh(name: \"landing\", {Quad})\n");
        Assert.StartsWith("line 1: define_mesh: 'landing' was made by hand, not by this script; ", await Say(carve, "run_script", Run(gate), refused: true));
        Assert.Same(model, Model(carve));
        Assert.Equal(version, carve.Store.Current.Version);
    }

    [Fact]
    public async Task A_nested_pair_reruns_each_under_its_own_path_and_the_caller_may_change_its_callees_meshes()
    {
        await using var carve = await Start();
        var inner = Write("pair/inner/inner.carvescript", $"param n = 2\nfor i in 0..n {{\n  define_mesh(name: \"in\" + str(i), {Quad})\n}}\n");
        var outer = Write("pair/outer.carvescript",
            $"param n = 2\ndefine_mesh(name: \"top\", {Quad})\nrun_script(path: \"inner/inner.carvescript\", params: {{\"n\": n}})\nmove(mesh: \"in0\", faces: [0], by: [0, 0, 1])\n");
        await Say(carve, "run_script", Run(outer, """{"n":3}"""));
        Assert.Equal([Path.GetFullPath(outer) + ": top", Path.GetFullPath(inner) + ": in0 in1 in2"], Model(carve).Generated.Select(r => r.Script + ": " + string.Join(" ", r.Meshes.Select(m => m.Name))));
        // in0 stays the inner script's, at the hash it left it, so the caller's move reads as a hand edit.
        Assert.NotEqual(CarveFile.MeshHash(Model(carve), "in0"), Model(carve).Generated[1].Meshes[0].Hash);
        var one = await Say(carve, "run_script", Run(outer, """{"n":1}"""));
        Assert.Equal(["top", "in0"], Names(one, "replaced"));
        Assert.Equal(["in1", "in2"], Names(one, "removed"));
        Assert.Equal(["hand edits were lost on 'in0': the rerun replaced them"], Names(one, "warnings"));
        Assert.Equal(["top", "in0"], Model(carve).Meshes.Select(m => m.Name));
        Assert.Equal([new GeneratedParam("n", 1.0)], Model(carve).Generated[0].Params);
        Assert.Equal([new GeneratedParam("n", 1.0)], Model(carve).Generated[1].Params);
    }

    [Fact]
    public async Task A_whole_model_script_replaces_everything_and_records_what_it_made_after_that_point()
    {
        await using var carve = await Start("define_mesh " + Landing);
        await Say(carve, "save", """{"path":"start.carve"}""");
        var stairs = Stairs();
        await Say(carve, "run_script", Run(stairs));
        var clear = Write("clear.carvescript", $"define_mesh(name: \"before\", {Quad})\nclear()\ndefine_mesh(name: \"a\", {Quad})\n");
        await Say(carve, "run_script", Run(clear));
        Assert.Equal(["a"], Model(carve).Meshes.Select(m => m.Name));
        Assert.Equal([(clear, new[] { "a" })], Model(carve).Generated.Select(r => (r.Script, r.Meshes.Select(m => m.Name).ToArray())));
        // open(...) whole: the opened hand-made landing may be changed, and is the script's from then on.
        var open = Write("open.carvescript", "open(path: \"start.carve\")\nmove(mesh: \"landing\", faces: [0], by: [0, 1, 0])\n");
        await Say(carve, "run_script", Run(open));
        Assert.Equal([(open, new[] { "landing" })], Model(carve).Generated.Select(r => (r.Script, r.Meshes.Select(m => m.Name).ToArray())));
    }

    [Fact]
    public async Task A_save_open_and_rerun_round_trips_through_a_version_11_file_and_open_names_stale_scripts()
    {
        await using var carve = await Start("define_mesh " + Landing);
        var stairs = Stairs();
        await Say(carve, "run_script", Run(stairs));
        await Say(carve, "save", """{"path":"m.carve"}""");
        var text = File.ReadAllText(Path.Combine(Root, "m.carve"));
        Assert.Contains("\"carve\": 11,", text);
        Assert.Contains("\"script\": \"stairs.carvescript\"", text);
        var record = Model(carve).Generated;
        await Say(carve, "clear", "{}");
        Assert.DoesNotContain("out_of_date", await Say(carve, "open", """{"path":"m.carve"}"""));
        Assert.Equal(record, Model(carve).Generated);
        var landing = Model(carve).Find("landing");
        var four = await Say(carve, "run_script", Run(stairs, """{"steps":4}"""));
        Assert.Equal(Steps(5, 8), Names(four, "removed"));
        Assert.Same(landing, Model(carve).Find("landing"));

        File.AppendAllText(stairs, "# changed\n");
        var changed = JsonDocument.Parse(await Say(carve, "open", """{"path":"m.carve"}""")).RootElement.GetProperty("out_of_date");
        Assert.Equal($$"""[{"script":{{JsonSerializer.Serialize(stairs)}},"state":"changed","meshes":["step1","step2","step3","step4","step5","step6","step7","step8"]}]""",
            JsonSerializer.Serialize(changed));
        Assert.Equal(Steps(1, 8), Model(carve).Meshes.Where(m => m.Name != "landing").Select(m => m.Name)); // open reruns nothing
        File.Delete(stairs);
        Assert.Contains("\"state\":\"missing\"", await Say(carve, "open", """{"path":"m.carve"}"""));
    }

    [Fact]
    public async Task Undo_takes_a_whole_rerun_back_and_a_failed_rerun_keeps_the_old_record()
    {
        await using var carve = await Start();
        var stairs = Stairs();
        await Say(carve, "run_script", Run(stairs));
        var eight = carve.Store.Current.Model;
        await Say(carve, "run_script", Run(stairs, """{"steps":4}"""));
        Assert.Contains("\"undone\":\"run_script\"", await Say(carve, "undo", "{}"));
        Assert.Same(eight, Model(carve));
        // A failure at the last line, after the redefinitions, keeps nothing.
        File.AppendAllText(stairs, "move(mesh: \"step1\", faces: [99], by: [0, 1, 0])\n");
        Assert.Contains("99", await Say(carve, "run_script", Run(stairs, """{"steps":4}"""), refused: true));
        Assert.Same(eight, Model(carve));
    }

    [Fact]
    public async Task A_rerun_that_would_remove_a_mesh_a_part_points_at_is_refused()
    {
        await using var carve = await Start();
        var stairs = Stairs();
        await Say(carve, "run_script", Run(stairs));
        await Say(carve, "define_part", """{"part":"copy","instance_of":"step8","translation":[2,0,0]}""");
        var model = Model(carve);
        Assert.Contains("the rerun would remove 'step8', which it did not make again, but the part 'copy' points at it; detach 'step8' to keep it",
            await Say(carve, "run_script", Run(stairs, """{"steps":4}"""), refused: true));
        Assert.Same(model, Model(carve));
    }

    [Fact]
    public async Task Run_stairs_then_move_step1_by_hand_replays_to_the_same_model_and_record()
    {
        await using var carve = await Start();
        await Say(carve, "run_script", Run(Stairs()));
        await Say(carve, "move", """{"mesh":"step1","faces":[0],"by":[0,0.1,0]}""");
        await Say(carve, "save", """{"path":"a.carve"}""");
        var (meshes, record) = (Model(carve).Meshes.Select(m => CarveFile.MeshHash(Model(carve), m.Name)).ToList(), Model(carve).Generated);
        await Say(carve, "save_script", """{"path":"replay/all.carvescript"}""");
        await Say(carve, "clear", "{}");
        await Say(carve, "run_script", Run(Path.Combine(Root, "replay", "all.carvescript")));
        Assert.Equal(meshes, Model(carve).Meshes.Select(m => CarveFile.MeshHash(Model(carve), m.Name)));
        Assert.Equal(record, Model(carve).Generated);
        await Say(carve, "save", """{"path":"b.carve"}""");
        Assert.Equal(File.ReadAllBytes(Path.Combine(Root, "a.carve")), File.ReadAllBytes(Path.Combine(Root, "b.carve")));
    }

    /// <summary>T-261: delete_mesh removes a whole mesh and its record entry, undoes, and in a run follows ownership.</summary>
    [Fact]
    public async Task Delete_mesh_removes_one_mesh_refuses_the_unknown_and_the_used_and_follows_ownership()
    {
        await using var carve = await Start("define_mesh " + Landing);
        var stairs = Stairs();
        await Say(carve, "run_script", Run(stairs));
        var before = Model(carve);
        Assert.Contains("the meshes are landing, step1", await Say(carve, "delete_mesh", """{"mesh":"zz"}""", refused: true));
        await Say(carve, "define_part", """{"part":"copy","instance_of":"step8","translation":[2,0,0]}""");
        Assert.Contains("the part 'copy' points at it", await Say(carve, "delete_mesh", """{"mesh":"step8"}""", refused: true));
        Assert.Contains("\"deleted\":\"step7\"", await Say(carve, "delete_mesh", """{"mesh":"step7"}"""));
        Assert.Equal(["delete_mesh"], carve.Store.Journal.TakeLast(1).Select(e => e.Tool));
        Assert.Null(Model(carve).Find("step7"));
        Assert.Equal(Steps(1, 6).Append("step8"), Assert.Single(Model(carve).Generated).Meshes.Select(m => m.Name));
        await Say(carve, "undo", "{}");
        Assert.NotNull(Model(carve).Find("step7"));
        await Say(carve, "delete_mesh", """{"mesh":"landing"}""");
        Assert.Null(Model(carve).Find("landing"));
        // in a run: the script's own mesh goes, a hand-made one is refused with the ownership message
        await Say(carve, "undo", "{}");
        var own = Write("own.carvescript", $"define_mesh(name: \"mine\", {Quad})\ndelete_mesh(mesh: \"mine\")\n");
        await Say(carve, "run_script", Run(own));
        Assert.Null(Model(carve).Find("mine"));
        var hand = Write("hand.carvescript", "delete_mesh(mesh: \"landing\")\n");
        Assert.Contains("line 1: delete_mesh: 'landing' was made by hand, not by this script", await Say(carve, "run_script", Run(hand), refused: true));
        Assert.NotNull(Model(carve).Find("landing"));
    }

    /// <summary>RV-114 server F1: a mesh the session's whole-model open brought in as hand-made, untouched or edited, replays to the same model and record.</summary>
    [Theory]
    [InlineData("""{"name":"extra","vertices":[[5,0,0],[6,0,0],[6,0,1],[5,0,1]],"faces":[[0,1,2,3]]}""", "define_mesh")]
    [InlineData("""{"mesh":"landing","faces":[0],"by":[0,0.1,0]}""", "move")]
    public async Task A_session_begun_with_an_open_replays_to_the_same_model_and_record(string arguments, string tool)
    {
        await using var carve = await Start("define_mesh " + Landing);
        await Say(carve, "run_script", Run(Stairs()));
        await Say(carve, "save", """{"path":"start.carve"}""");
        await Say(carve, "clear", "{}");
        await Say(carve, "open", """{"path":"start.carve"}""");
        await Say(carve, tool, arguments);
        await Say(carve, "save", """{"path":"a.carve"}""");
        await Say(carve, "save_script", """{"path":"replay/all.carvescript"}""");
        await Say(carve, "clear", "{}");
        await Say(carve, "run_script", Run(Path.Combine(Root, "replay", "all.carvescript")));
        await Say(carve, "save", """{"path":"b.carve"}""");
        Assert.Equal(File.ReadAllText(Path.Combine(Root, "a.carve")), File.ReadAllText(Path.Combine(Root, "b.carve")));
    }
}
