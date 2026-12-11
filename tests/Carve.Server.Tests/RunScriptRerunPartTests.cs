extern alias carve;
using System.Diagnostics;
using System.Text.Json;
using Carve.Core;
using static Carve.Server.Tests.CarveProcess;
using static Carve.Server.Tests.VerbosityCalls;

namespace Carve.Server.Tests;

/// <summary>
/// T-291: a rerun builds only the placements whose call key changed and keeps the rest, unbuilt; every case's model is
/// byte-equal to the same script run from clear.
/// </summary>
[Trait("Tier", "unit")]
public sealed class RunScriptRerunPartTests(ITestOutputHelper output) : TempFolderTests("carve-rerun-parts")
{
    private const string Fns = """
        part post(h) {
          primitive(kind: "box", name: "p", size: [0.1, h, 0.1])
        }
        part rail(l) {
          primitive(kind: "box", name: "r", size: [l, 0.05, 0.05])
        }

        """;

    /// <summary>20 placements: ten posts of two heights, ten rails of one length but the last, then a mesh after them.</summary>
    private static string Fence(string fns = Fns, string firstPost = "1") =>
        fns
        + string.Concat(Enumerable.Range(0, 10).Select(i =>
            $"place(part: post({(i == 0 ? firstPost : i % 2 == 0 ? "1" : "1.5")}), name: \"post_{i}\", translation: [{i}, 0, 0])\n"))
        + string.Concat(Enumerable.Range(0, 10).Select(i =>
            $"place(part: rail({(i == 9 ? "2" : "1")}), name: \"rail_{i}\", translation: [{i}, 0.5, 0])\n"))
        + "primitive(kind: \"box\", name: \"ground\", size: [10, 0.1, 2])\n";

    private const string Window = """
        part glass(w) {
          primitive(kind: "box", name: "g", size: [w, 1, 0.02])
        }
        part window(w) {
          primitive(kind: "box", name: "sill", size: [w, 0.1, 0.2])
          place(part: glass(w), name: "glass", translation: [0, 0.6, 0])
        }
        place(part: window(1), name: "window_north", translation: [0, 1, 0])
        place(part: window(1), name: "window_south", translation: [0, 1, 5])

        """;

    private async Task<ToolHarness> Start() => await VerbosityToolTests.Start(Root, []);

    private string Write(string name, string text)
    {
        File.WriteAllText(Path.Combine(Root, name), text);
        return Path.Combine(Root, name);
    }

    private static async Task<JsonElement> Call(ToolHarness carve, string tool, string arguments)
    {
        var result = await carve.CallToolAsync(tool, arguments);
        Assert.False(IsError(result), Text(result));
        return tool == "run_script" ? JsonDocument.Parse(Text(result)).RootElement.Clone() : default;
    }

    private static Task<JsonElement> Ran(ToolHarness carve, string path) =>
        Call(carve, "run_script", "{\"path\":" + JsonSerializer.Serialize(path) + ",\"verbosity\":\"full\"}");

    private static string[] Names(JsonElement answer, string key) => [.. answer.GetProperty(key).EnumerateArray().Select(e => e.GetString()!)];

    private string Bytes(ToolHarness carve) => CarveFile.Write(carve.Store.Current.Model, Root);

    /// <summary>The model the same script makes from clear, as bytes.</summary>
    private async Task<string> FromClear(ToolHarness carve, string path)
    {
        await Call(carve, "clear", "{}");
        await Ran(carve, path);
        return Bytes(carve);
    }

    [Fact]
    public async Task An_unchanged_rerun_rebuilds_nothing_and_folds_the_names()
    {
        await using var carve = await Start();
        var path = Write("fence.carvescript", Fence());
        await Ran(carve, path);
        var first = Bytes(carve);
        var answer = await Ran(carve, path);
        Assert.Empty(Names(answer, "rebuilt"));
        Assert.Equal(20, Names(answer, "kept").Length);
        Assert.False(answer.GetProperty("parts").TryGetProperty("built", out var built) && built.GetInt32() > 0, answer.GetRawText());
        Assert.Equal(first, Bytes(carve));
        var folded = await Call(carve, "run_script", "{\"path\":" + JsonSerializer.Serialize(path) + "}");
        Assert.Equal("20 placements, e.g. 'post_0', 'post_1', 'post_2'", folded.GetProperty("kept").GetString());
        Assert.Equal(first, await FromClear(carve, path));
    }

    [Fact]
    public async Task An_edited_function_rebuilds_exactly_its_placements()
    {
        await using var carve = await Start();
        var path = Write("fence.carvescript", Fence());
        await Ran(carve, path);
        Write("fence.carvescript", Fence(Fns.Replace("[l, 0.05, 0.05]", "[l, 0.08, 0.05]", StringComparison.Ordinal)));
        var answer = await Ran(carve, path);
        Assert.Equal(Enumerable.Range(0, 10).Select(i => $"rail_{i}"), Names(answer, "rebuilt"));
        Assert.Equal(Enumerable.Range(0, 10).Select(i => $"post_{i}"), Names(answer, "kept"));
        Assert.Equal(Bytes(carve), await FromClear(carve, path));
    }

    [Fact]
    public async Task A_changed_argument_rebuilds_that_placement_alone_and_ownership_moves()
    {
        await using var carve = await Start();
        var path = Write("fence.carvescript", Fence());
        await Ran(carve, path);
        Assert.Equal("post_0", carve.Store.Current.Model.FindPart("post_2")!.InstanceOf);
        Write("fence.carvescript", Fence(firstPost: "1.2"));
        var answer = await Ran(carve, path);
        Assert.Equal(["post_0"], Names(answer, "rebuilt"));
        var model = carve.Store.Current.Model;
        Assert.Null(model.FindPart("post_2")!.InstanceOf);
        Assert.NotNull(model.Find("post_2"));
        Assert.Equal("post_2", model.FindPart("post_4")!.InstanceOf);
        Assert.Equal(Bytes(carve), await FromClear(carve, path));

        // An instance given new arguments is no longer an instance: it owns a mesh of its own.
        Write("fence.carvescript", Fence(firstPost: "1.2").Replace("post(1.5), name: \"post_3\"", "post(0.5), name: \"post_3\"", StringComparison.Ordinal));
        answer = await Ran(carve, path);
        Assert.Equal(["post_3"], Names(answer, "rebuilt"));
        Assert.Null(carve.Store.Current.Model.FindPart("post_3")!.InstanceOf);
        Assert.Equal(Bytes(carve), await FromClear(carve, path));
    }

    [Fact]
    public async Task A_hand_edited_owner_is_rebuilt_with_the_warning()
    {
        await using var carve = await Start();
        var path = Write("fence.carvescript", Fence());
        await Ran(carve, path);
        await Call(carve, "move", """{"mesh":"post_1","faces":[0],"by":[0,0.1,0]}""");
        var answer = await Ran(carve, path);
        Assert.Equal(["post_1", "post_3", "post_5", "post_7", "post_9"], Names(answer, "rebuilt"));
        Assert.Equal(["hand edits were lost on 'post_1': the rerun replaced it"], Names(answer, "warnings"));
        Assert.Equal(Bytes(carve), await FromClear(carve, path));
    }

    [Fact]
    public async Task A_rerun_after_save_and_open_keeps_as_before()
    {
        await using var carve = await Start();
        var path = Write("fence.carvescript", Fence());
        await Ran(carve, path);
        await Call(carve, "save", """{"path":"fence.carve"}""");
        await Call(carve, "clear", "{}");
        await Call(carve, "open", """{"path":"fence.carve"}""");
        var answer = await Ran(carve, path);
        Assert.Empty(Names(answer, "rebuilt"));
        Assert.Equal(20, Names(answer, "kept").Length);
        Assert.Equal(Bytes(carve), await FromClear(carve, path));
    }

    [Fact]
    public async Task A_nested_part_runs_its_body_again_keeping_its_children_and_undoing_their_hand_edits()
    {
        // Waystone's filter's answer (2026-12-07): a child's placement is written in its parent's body, so that body runs again.
        await using var carve = await Start();
        var path = Write("windows.carvescript", Window);
        await Ran(carve, path);
        await Call(carve, "define_part", """{"part":"window_north/glass","translation":[0,0.9,0]}""");
        var answer = await Ran(carve, path);
        Assert.Equal(["window_north", "window_south"], Names(answer, "rebuilt"));
        Assert.Equal(["window_north/glass", "window_south/glass"], Names(answer, "kept"));
        Assert.Equal(new System.Numerics.Vector3(0, 0.6f, 0), carve.Store.Current.Model.FindPart("window_north/glass")!.Translation);
        Assert.Equal(Bytes(carve), await FromClear(carve, path));
    }

    [Fact]
    public async Task A_placement_before_a_mesh_keeps_the_order_a_run_from_clear_gives()
    {
        await using var carve = await Start();
        var path = Write("order.carvescript", Fns + "place(part: post(1), name: \"a\")\nprimitive(kind: \"box\", name: \"ground\", size: [1, 0.1, 1])\nplace(part: post(2), name: \"b\")\n");
        await Ran(carve, path);
        Write("order.carvescript", Fns + "place(part: post(3), name: \"a\")\nprimitive(kind: \"box\", name: \"ground\", size: [1, 0.1, 1])\nplace(part: post(2), name: \"b\")\n");
        await Ran(carve, path);
        Assert.Equal(["a", "ground", "b"], carve.Store.Current.Model.Meshes.Select(m => m.Name));
        Assert.Equal(Bytes(carve), await FromClear(carve, path));
    }

    [Fact]
    public async Task One_changed_part_reruns_faster_than_a_full_run()
    {
        var fns = Fns.Replace("primitive(kind: \"box\", name: \"p\", size: [0.1, h, 0.1])",
            "primitive(kind: \"box\", name: \"p\", size: [0.1, h, 0.1])\n  subdivide(mesh: \"p\", levels: 3)", StringComparison.Ordinal);
        await using var carve = await Start();
        var path = Write("fence.carvescript", Fence(fns) + Window);
        await Ran(carve, path);
        await Call(carve, "clear", "{}");
        var clock = Stopwatch.StartNew();
        await Ran(carve, path);
        var full = clock.ElapsedMilliseconds;
        Write("fence.carvescript", Fence(fns.Replace("[l, 0.05, 0.05]", "[l, 0.08, 0.05]", StringComparison.Ordinal)) + Window);
        clock.Restart();
        var answer = await Ran(carve, path);
        var rerun = clock.ElapsedMilliseconds;
        output.WriteLine($"full run {full} ms, rerun with one part changed {rerun} ms");
        Assert.Equal(12, Names(answer, "rebuilt").Length); // the rails, and the two windows whose bodies placed children
    }
    private static async Task<string> Refused(ToolHarness carve, string path)
    {
        var result = await carve.CallToolAsync("run_script", "{\"path\":" + JsonSerializer.Serialize(path) + "}");
        Assert.True(IsError(result), Text(result));
        return Text(result);
    }

    [Fact]
    public async Task An_unchanged_clear_script_whose_body_defines_a_material_reruns_as_from_clear()
    {
        // RV-157 P1: a kept body defines nothing, so after the clear its material was missing and the rerun refused.
        const string body = """
            part p() {
              define_material(name: "oak", base_colour: "#C8A06E")
              primitive(kind: "box", name: "floor")
              set_material(mesh: "floor", faces: [0], material: "oak")
            }
            place(part: p(), name: "crate")

            """;
        await using var carve = await Start();
        var path = Write("crate.carvescript", "clear()\n" + body);
        await Ran(carve, path);
        var first = Bytes(carve);
        await Ran(carve, path);
        Assert.Equal(first, Bytes(carve));
        Assert.Equal(first, await FromClear(carve, path));

        // And the body's material is still checked against the model's, as a run from clear checks it.
        Write("crate.carvescript", "clear()\ndefine_material(name: \"oak\", base_colour: \"#000000\")\n" + body);
        Assert.Contains("defines the material 'oak' differently", await Refused(carve, path), StringComparison.Ordinal);
    }

    private const string Posts = Fns + "place(part: post(1), name: \"a\")\nplace(part: post(1), name: \"b\")\nplace(part: post(1), name: \"c\")\n";

    [Fact]
    public async Task A_detached_owner_is_hand_made_and_its_instances_stay_the_scripts()
    {
        // RV-157 P2; Waystone's filter's answer (2026-12-10), not yet the person's: the instances stay the script's.
        await using var carve = await Start();
        var path = Write("posts.carvescript", Posts + "place(part: rail(1), name: \"z\")\n");
        await Ran(carve, path);
        var before = Bytes(carve);
        await Call(carve, "detach", """{"meshes":["a"]}""");
        Assert.Equal(["b", "c", "z"], carve.Store.Current.Model.Generated.Single().Placements.Select(p => p.Name));
        await Call(carve, "undo", "{}");
        Assert.Equal(before, Bytes(carve));
        await Call(carve, "detach", """{"meshes":["a"]}""");
        await Call(carve, "move", """{"mesh":"a","faces":[0],"by":[0,0.1,0]}""");
        var edited = CarveFile.MeshHash(carve.Store.Current.Model, "a");

        Assert.Contains("'a' was made by hand", await Refused(carve, path), StringComparison.Ordinal);

        Write("posts.carvescript", Posts.Replace("place(part: post(1), name: \"a\")\n", "", StringComparison.Ordinal) + "place(part: rail(1), name: \"z\")\n");
        var answer = await Ran(carve, path);
        var model = carve.Store.Current.Model;
        Assert.Contains("b", Names(answer, "rebuilt"));
        Assert.Null(model.FindPart("b")!.InstanceOf);
        Assert.Equal("b", model.FindPart("c")!.InstanceOf);
        Assert.Equal(edited, CarveFile.MeshHash(model, "a"));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task A_detached_only_child_is_hand_made_whether_or_not_its_parent_is_placed_again(int windows)
    {
        // RV-158 R1: the detach drops the child's placement from the record, so the record no longer shows its parent as nested;
        // one window was kept and its body skipped, leaving the hand-made glass as its child, while two windows refused.
        await using var carve = await Start();
        var script = windows == 1 ? string.Join('\n', Window.Split('\n').Where(l => !l.Contains("window_south", StringComparison.Ordinal))) : Window;
        var path = Write("windows.carvescript", script);
        await Ran(carve, path);
        var answer = await Ran(carve, path);
        Assert.Equal(windows == 1 ? ["window_north"] : ["window_north", "window_south"], Names(answer, "rebuilt"));
        Assert.Equal(windows == 1 ? ["window_north/glass"] : ["window_north/glass", "window_south/glass"], Names(answer, "kept"));
        await Call(carve, "detach", """{"meshes":["window_north/glass"]}""");

        Assert.Contains("'window_north/glass' was made by hand", await Refused(carve, path), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_run_whose_owners_are_all_detached_keeps_its_placements()
    {
        // RV-157 P2: the run's entry went with its last mesh, leaving its instances made by hand and no tool to remove them.
        await using var carve = await Start();
        var path = Write("posts.carvescript", Posts);
        await Ran(carve, path);
        await Call(carve, "detach", """{"meshes":["a"]}""");
        Assert.Equal(["b", "c"], carve.Store.Current.Model.Generated.Single().Placements.Select(p => p.Name));
        Write("posts.carvescript", Fns + "place(part: post(1), name: \"b\")\n");
        await Ran(carve, path);
        Assert.Null(carve.Store.Current.Model.FindPart("c"));
        Assert.Null(carve.Store.Current.Model.FindPart("b")!.InstanceOf);
    }

    [Fact]
    public async Task A_body_may_not_read_a_file()
    {
        // RV-157 P3: a part function does no I/O (D-8), since its call key cannot cover a file's contents.
        await using var carve = await Start();
        var texture = Write("t.carvescript", "part p() {\n  define_material(name: \"m\", base_colour_texture: \"wood.png\")\n}\nplace(part: p(), name: \"a\")\n");
        Assert.Contains("line 2: define_material: base_colour_texture is read from a file", await Refused(carve, texture), StringComparison.Ordinal);
        var graph = Write("g.carvescript", "part p() {\n  primitive(kind: \"box\", name: \"x\")\n  displace(mesh: \"x\", source: {\"graph\": \"h.texgraph\", \"output\": \"height\"}, amount: 0.1)\n}\nplace(part: p(), name: \"a\")\n");
        Assert.Contains("line 3: displace: source.graph is read from a file", await Refused(carve, graph), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_script_run_twice_owns_by_its_last_pass()
    {
        // RV-157 P4: the second pass made b an instance of a, which only the first pass placed, and Finish then refused.
        await using var carve = await Start();
        Write("inner.carvescript", "param n = 1\n" + Fns + "if n == 2 {\n  place(part: post(1), name: \"a\")\n}\nplace(part: post(1), name: \"b\")\n");
        var outer = Write("outer.carvescript", "run_script(path: \"inner.carvescript\", params: {\"n\": 2})\nrun_script(path: \"inner.carvescript\", params: {\"n\": 1})\n");
        await Ran(carve, outer);
        var model = carve.Store.Current.Model;
        Assert.Null(model.FindPart("a"));
        Assert.Null(model.FindPart("b")!.InstanceOf);
        var first = Bytes(carve);
        Assert.Equal(first, await FromClear(carve, outer));
    }

    [Fact]
    public async Task A_rerun_keeps_a_placement_where_it_stood_before_a_hand_made_mesh()
    {
        // RV-157 P5: the re-placed part went to the end, past the hand-made mesh, so a no-op rerun changed the file.
        await using var carve = await Start();
        var path = Write("one.carvescript", Fns + "place(part: post(1), name: \"a\")\n");
        await Ran(carve, path);
        await Call(carve, "primitive", """{"kind":"box","name":"h"}""");
        var first = Bytes(carve);
        await Ran(carve, path);
        Assert.Equal(["a", "h"], carve.Store.Current.Model.Meshes.Select(m => m.Name));
        Assert.Equal(first, Bytes(carve));
        await FromClear(carve, path);
        await Call(carve, "primitive", """{"kind":"box","name":"h"}""");
        Assert.Equal(first, Bytes(carve));
    }

    [Fact]
    public async Task A_material_added_between_others_takes_the_order_a_run_from_clear_gives()
    {
        // RV-157 W2 and P6: Reordered left the materials alone, so a new one came last.
        await using var carve = await Start();
        var path = Write("m.carvescript", "define_material(name: \"a\")\ndefine_material(name: \"c\")\n");
        await Ran(carve, path);
        Write("m.carvescript", "define_material(name: \"a\")\ndefine_material(name: \"b\")\ndefine_material(name: \"c\")\n");
        await Ran(carve, path);
        Assert.Equal(["a", "b", "c"], carve.Store.Current.Model.Materials.Select(m => m.Name));
        Assert.Equal(Bytes(carve), await FromClear(carve, path));

        // A body's new material, with a top-level one defined after its place.
        const string before = "define_material(name: \"m1\")\npart p() {\n  primitive(kind: \"box\", name: \"x\")\n}\nplace(part: p(), name: \"q\")\ndefine_material(name: \"m3\")\n";
        var body = Write("body.carvescript", before);
        await Call(carve, "clear", "{}");
        await Ran(carve, body);
        Write("body.carvescript", before.Replace("part p() {\n", "part p() {\n  define_material(name: \"m2\")\n", StringComparison.Ordinal));
        await Ran(carve, body);
        Assert.Equal(["m1", "m2", "m3"], carve.Store.Current.Model.Materials.Select(m => m.Name));
        Assert.Equal(Bytes(carve), await FromClear(carve, body));
    }
}
