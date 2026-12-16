extern alias carve;
using System.Diagnostics;
using System.Text.Json;
using static Carve.Server.Tests.CarveProcess;
using static Carve.Server.Tests.VerbosityCalls;
using RunScriptTool = carve::Carve.Server.RunScriptTool;
using ScriptsTopic = carve::Carve.Server.ScriptsTopic;

namespace Carve.Server.Tests;

/// <summary>T-290: run_script places part functions: each call built once at the origin, repeat calls as instances, children named placement/child.</summary>
[Trait("Tier", "unit")]
public sealed class RunScriptPartTests() : TempFolderTests("carve-run-parts")
{
    private const string Beam = "part beam(length) {\n  primitive(kind: \"box\", name: \"b\", size: [0.2, 0.25, length])\n}\n";

    private async Task<ToolHarness> Start(params string[] setup) => await VerbosityToolTests.Start(Root, setup);

    private string Write(string name, string text)
    {
        File.WriteAllText(Path.Combine(Root, name), text);
        return Path.Combine(Root, name);
    }

    private static string Run(string path) => "{\"path\":" + JsonSerializer.Serialize(path) + "}";

    private static async Task<JsonElement> Ran(ToolHarness carve, string path)
    {
        var result = await carve.CallToolAsync("run_script", Run(path));
        Assert.False(IsError(result), Text(result));
        return JsonDocument.Parse(Text(result)).RootElement.Clone();
    }

    private static async Task<string> Refused(ToolHarness carve, string path)
    {
        var result = await carve.CallToolAsync("run_script", Run(path));
        Assert.True(IsError(result), Text(result));
        return Text(result);
    }

    [Fact]
    public async Task The_topic_example_runs_as_written()
    {
        Assert.Contains(ScriptsTopic.Parts, ScriptsTopic.Text, StringComparison.Ordinal);
        await using var carve = await Start();
        var answer = await Ran(carve, Write("parts.carvescript", ScriptsTopic.Parts));
        Assert.Equal(ScriptsTopic.PartsCounts, answer.GetProperty("parts").GetRawText());
        Assert.Equal(4, answer.GetProperty("statements").GetInt32());
        var model = carve.Store.Current.Model;
        Assert.Equal(["joist_1", "window_north", "window_north/glass"], model.Meshes.Select(m => m.Name));
        Assert.Equal("joist_1", model.FindPart("joist_2")!.InstanceOf);
        Assert.Equal("joist_1", model.FindPart("joist_3")!.InstanceOf);
        Assert.Equal(new System.Numerics.Vector3(3, 2.875f, 2), model.FindPart("joist_3")!.Translation);
        Assert.Equal("window_north", model.FindPart("window_north/glass")!.Parent);
        Assert.Equal(12, model.Find("window_north")!.LiveFaceCount); // sill and head joined
        var run = Assert.Single(model.Generated);
        Assert.Equal(["joist_1", "joist_2", "joist_3", "window_north", "window_north/glass"], run.Placements.Select(p => p.Name));
        Assert.Equal("[4]", run.Placements[1].Args);
        Assert.Equal(run.Placements[0].CallKey, run.Placements[2].CallKey);
        Assert.Equal([null, "joist_1", "joist_1", null, null], run.Placements.Select(p => p.InstanceOf));
        Assert.Equal(["joist_1", "window_north", "window_north/glass"], run.Meshes.Select(m => m.Name));
    }

    [Fact]
    public async Task A_repeat_calls_children_are_instances_and_its_empties_copied()
    {
        await using var carve = await Start();
        var answer = await Ran(carve, Write("w.carvescript",
            "part pane() {\n  primitive(kind: \"box\", name: \"p\", size: [1, 1, 0.01])\n}\n"
            + "part pivot() {\n}\n"
            + "part window(w) {\n  primitive(kind: \"box\", name: \"f\", size: [w, 0.1, 0.1])\n  place(part: pivot(), name: \"hinge\", translation: [0.5, 0, 0])\n"
            + "  place(part: pane(), name: \"glass\", parent: \"hinge\", uv_offset: [0.5, 0])\n}\n"
            + "place(part: window(1), name: \"a\")\nplace(part: window(1), name: \"b\", translation: [2, 0, 0], keep: true)\n"));
        Assert.Equal("""{"built":3,"owners":2,"instances":2,"empties":2}""", answer.GetProperty("parts").GetRawText());
        var model = carve.Store.Current.Model;
        Assert.Equal(["a", "a/glass", "a/hinge"], model.Meshes.Select(m => m.Name).Concat(model.Parts.Where(p => p.Name.StartsWith("a/") && model.Find(p.Name) is null).Select(p => p.Name)).Order());
        var b = model.FindPart("b")!;
        Assert.Equal(("a", true), (b.InstanceOf, b.Keep));
        Assert.Equal(("b", null), (model.FindPart("b/hinge")!.Parent, model.FindPart("b/hinge")!.InstanceOf));
        var glass = model.FindPart("b/glass")!;
        Assert.Equal(("b/hinge", "a/glass", new System.Numerics.Vector2(0.5f, 0)), (glass.Parent, glass.InstanceOf, glass.UvOffset));
    }

    [Fact]
    public async Task Equal_calls_build_each_key_once_and_count_its_faces_once()
    {
        await using var carve = await Start();
        // 100 placements of 10 keys (B-19's measure): ten bodies run, one statement each, and 10 boxes of faces.
        var script = Beam + "for i in 0..100 {\n  place(part: beam(1 + i % 10), name: \"beam_\" + str(i), translation: [i, 0, 0])\n}\n";
        var path = Write("many.carvescript", script);
        var clock = Stopwatch.StartNew();
        var answer = await Ran(carve, path);
        clock.Stop();
        Console.Error.WriteLine($"T-290: 100 placements of 10 keys ran in {clock.ElapsedMilliseconds} ms");
        Assert.Equal(10, answer.GetProperty("statements").GetInt32());
        Assert.Equal("""{"built":10,"owners":10,"instances":90,"empties":0}""", answer.GetProperty("parts").GetRawText());
        Assert.Equal(10, carve.Store.Current.Model.Meshes.Count);
        Assert.Equal(100, carve.Store.Current.Model.Parts.Count);
    }

    [Fact]
    public async Task The_face_budget_counts_a_key_once()
    {
        await using var carve = await Start();
        // A quad subdivided 8 levels is 65,536 faces: 20 placements of one key are under the budget, 4 keys are over it.
        var big = "part sheet(r) {\n  define_mesh(name: \"q\", vertices: [[0, 0, 0], [r, 0, 0], [r, 1, 0], [0, 1, 0]], faces: [[0, 1, 2, 3]])\n"
            + "  subdivide(mesh: \"q\", levels: 3)\n  subdivide(mesh: \"q\", levels: 3)\n  subdivide(mesh: \"q\", levels: 2)\n}\n";
        await Ran(carve, Write("once.carvescript", big + "for i in 0..20 {\n  place(part: sheet(1), name: \"b\" + str(i))\n}\n"));
        Assert.Contains($"line 6: the script passed its budget of {RunScriptTool.FaceBudget:N0} faces",
            await Refused(carve, Write("many.carvescript", "clear()\n" + big + "for i in 0..4 {\n  place(part: sheet(1 + i), name: \"b\" + str(i))\n}\n")));
    }

    [Fact]
    public async Task Undo_takes_the_whole_run_back()
    {
        await using var carve = await Start("clear {}");
        await Ran(carve, Write("u.carvescript", ScriptsTopic.Parts));
        var undone = Text(await carve.CallToolAsync("undo", "{}"));
        Assert.True(undone.Contains("run_script", StringComparison.Ordinal), undone);
        Assert.True(carve.Store.Current.Model.IsEmpty);
        Assert.Empty(carve.Store.Current.Model.Parts);
        Assert.Empty(carve.Store.Current.Model.Generated);
    }

    public static TheoryData<string, string> BodyRefusals() => new()
    {
        { "open", "open(path: \"x.carve\")" }, { "clear", "clear()" }, { "run_script", "run_script(path: \"x.carvescript\")" },
        { "define_part", "define_part(part: \"x\")" }, { "delete_mesh", "delete_mesh(mesh: \"x\")" }, { "relate", "relate(name: \"x\", kind: \"rests_on\", a: \"x\")" }, { "unrelate", "unrelate(name: \"x\")" }, { "detach", "detach(meshes: [\"x\"])" },
        { "keep_level", "keep_level(part: \"x\", level: 0)" }, { "define_skeleton", "define_skeleton(bones: [])" },
        { "set_weights", "set_weights(bone: \"x\")" }, { "weigh", "weigh()" }, { "define_clip", "define_clip(name: \"x\")" },
        { "delete_clip", "delete_clip(name: \"x\")" }, { "define_target", "define_target(name: \"x\")" }, { "delete_target", "delete_target(name: \"x\")" },
    };

    [Theory]
    [MemberData(nameof(BodyRefusals))]
    public async Task A_body_refuses_each_tool_outside_its_part_before_anything_runs(string tool, string statement)
    {
        Assert.Contains(tool, RunScriptTool.RefusedInBody.Keys);
        await using var carve = await Start();
        var message = await Refused(carve, Write("r.carvescript", "define_mesh(name: \"m\", vertices: [[0, 0, 0], [1, 0, 0], [0, 1, 0]], faces: [[0, 1, 2]])\npart p() {\n  " + statement + "\n}\n"));
        Assert.Contains($"line 3: {tool} is not a statement a part's body can run", message);
        Assert.True(carve.Store.Current.Model.IsEmpty);
    }

    [Theory]
    [InlineData("place(part: beam(1))", "line 4: place: name: required but missing")]
    [InlineData("place(part: beam(1), name: \"a/b\")", "line 4: place: name: 'a/b' holds '/'")]
    [InlineData("place(part: beam(1), name: \"a\", scale: [-1, 1, 1])", "line 4: place: scale: a component below 0 would mirror the part; a mirrored part is a second part function, or mirror inside the body")]
    [InlineData("place(part: beam(1), name: \"a\", parent: \"nope\")", "line 4: place: parent: 'nope' is not a part this script placed before")]
    [InlineData("place(part: beam(1), name: \"a\", colour: 1)", "line 4: place: 'colour' is not an argument of place")]
    [InlineData("place(part: beam(1), name: \"a\")\nplace(part: beam(2), name: \"a\")", "line 5: place: 'a' is placed twice in this run")]
    [InlineData("place(part: beam(1), name: \"a\", rotation: [0, 0, 0, 0])", "line 4: place: rotation:")]
    public async Task A_bad_placement_is_refused_naming_its_line(string place, string expected)
    {
        await using var carve = await Start();
        Assert.Contains(expected, await Refused(carve, Write("bad.carvescript", Beam + place + "\n")));
        Assert.True(carve.Store.Current.Model.IsEmpty);
    }

    [Theory]
    [InlineData("part kid() {\n}\npart p() {\n  place(part: kid(), name: \"a/b\")\n}\nplace(part: p(), name: \"x\")\n", "line 4: place: name: 'a/b' holds '/'")]
    [InlineData("part kid() {\n}\npart p() {\n  place(part: kid(), name: \"a\")\n  place(part: kid(), name: \"a\")\n}\nplace(part: p(), name: \"x\")\n", "line 5: place: 'a' is placed twice in this body")]
    [InlineData("part kid() {\n}\npart p() {\n  place(part: kid(), name: \"a\", parent: \"x\")\n}\nplace(part: kid(), name: \"x\")\nplace(part: p(), name: \"y\")\n", "line 4: place: parent: 'x' is not a part this body placed before")]
    [InlineData("define_material(name: \"m\", base_colour: \"#FF0000\")\npart p() {\n  define_material(name: \"m\", base_colour: \"#00FF00\")\n}\nplace(part: p(), name: \"x\")\n", "line 5: place: the body of p defines the material 'm' differently from the model's")]
    [InlineData("part p() {\n  define_mesh(name: \"in\", interior: true, vertices: [[0, 0, 0], [1, 0, 0], [0, 1, 0]], faces: [[0, 1, 2]])\n  define_mesh(name: \"out\", vertices: [[0, 0, 0], [1, 0, 0], [0, 1, 0]], faces: [[0, 1, 2]])\n}\nplace(part: p(), name: \"x\")\n", "line 5: place: the body of p makes the interior mesh 'in' and the outward mesh 'out'")]
    [InlineData("part p() {\n  extrude(faces: [0], distance: 1)\n}\nplace(part: p(), name: \"x\")\n", "line 2: extrude:")]
    public async Task A_bad_body_is_refused_naming_its_line(string script, string expected)
    {
        await using var carve = await Start();
        Assert.Contains(expected, await Refused(carve, Write("body.carvescript", script)));
        Assert.True(carve.Store.Current.Model.IsEmpty);
    }

    [Fact]
    public async Task A_body_sees_only_its_own_scratch_model_and_its_material_joins_the_model()
    {
        await using var carve = await Start("define_mesh {\"name\":\"floor\",\"vertices\":[[0,0,0],[1,0,0],[0,1,0]],\"faces\":[[0,1,2]]}");
        await Ran(carve, Write("m.carvescript",
            "part p() {\n  define_material(name: \"oak\", base_colour: \"#C8A06E\")\n  primitive(kind: \"box\", name: \"floor\")\n  set_material(mesh: \"floor\", faces: [0], material: \"oak\")\n}\nplace(part: p(), name: \"crate\")\n"));
        var model = carve.Store.Current.Model;
        Assert.Equal(["floor", "crate"], model.Meshes.Select(m => m.Name));
        Assert.Equal(1, model.Find("floor")!.LiveFaceCount);
        Assert.NotNull(model.FindMaterial("oak"));
    }

    [Fact]
    public async Task A_placement_may_not_replace_a_part_another_owner_made_and_a_rerun_removes_what_it_did_not_place_again()
    {
        await using var carve = await Start("define_part {\"part\":\"hand\"}");
        Assert.Contains("line 4: place: 'hand' was made by hand, not by this script",
            await Refused(carve, Write("o.carvescript", Beam + "place(part: beam(1), name: \"hand\")\n")));
        var path = Write("r.carvescript", Beam + "place(part: beam(1), name: \"a\")\nplace(part: beam(1), name: \"b\")\nplace(part: beam(2), name: \"c\")\n");
        await Ran(carve, path);
        Write("r.carvescript", Beam + "place(part: beam(1), name: \"a\")\n");
        var answer = await Ran(carve, path);
        Assert.Equal(["c", "b"], answer.GetProperty("removed").EnumerateArray().Select(e => e.GetString()));
        var model = carve.Store.Current.Model;
        Assert.Equal(["hand", "a"], model.Parts.Select(p => p.Name));
        Assert.Equal(["a"], model.Generated.Single().Placements.Select(p => p.Name));
    }

    [Fact]
    public async Task A_part_made_of_tiling_meshes_is_tiling_so_check_says_nothing_of_overlapping_metre_uvs()
    {
        await using var carve = await Start();
        await Ran(carve, Write("t.carvescript",
            "part slab(w) {\n  prism(name: \"s\", outline: [[0, 0], [w, 0], [w, 1], [0, 1]], depth: 1)\n}\n"
            + "place(part: slab(1), name: \"a\")\nplace(part: slab(1), name: \"b\")\n"));
        var model = carve.Store.Current.Model;
        Assert.True(model.IsTiling("a"));
        Assert.True(model.IsTiling("b"));
        var check = JsonDocument.Parse(Text(await carve.CallToolAsync("check", "{\"mesh\":\"a\"}"))).RootElement;
        Assert.Equal(0, check.GetProperty("warnings").GetArrayLength());
    }
}
