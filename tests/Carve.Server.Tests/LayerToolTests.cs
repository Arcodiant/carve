extern alias carve;
using System.Text.Json;

namespace Carve.Server.Tests;

/// <summary>T-267 (Sonnet, claude-sonnet-5-5): define_layer, move_layer and delete_layer on the in-process harness.</summary>
[Trait("Tier", "unit")]
public class LayerToolTests : FileToolTests
{
    public LayerToolTests() : base("layer-tools")
    {
    }

    private static string Planks { get; } = Path.Combine(Paths.RepoRoot, "samples", "graphs", "planks.texgraph").Replace('\\', '/');

    private static JsonElement Body(string text) => JsonDocument.Parse(text).RootElement;

    private static string[] Layers(JsonElement body) => body.GetProperty("layers").EnumerateArray().Select(x => x.GetString()!).ToArray();

    /// <summary>The cube wearing material m, with a group g.</summary>
    private async Task<(ToolHarness Carve, JsonElement Tools)> Start()
    {
        var (carve, tools) = await StartAsync();
        Ok(await carve.CallToolAsync("define_material", """{"name":"m"}"""));
        Ok(await carve.CallToolAsync("set_material", """{"material":"m","faces":[0,1,2,3,4,5]}"""));
        Ok(await carve.CallToolAsync("define_group", """{"name":"g","faces":[0,1]}"""));
        return (carve, tools);
    }

    private static string State(ToolHarness carve) =>
        string.Join("|", carve.Store.Current.Model.Materials.Select(m => string.Join(",", m.Layers.Select(l => l.Name + l.Mask))))
        + "#" + string.Join(";", carve.Store.Current.Model.Meshes.SelectMany(n => n.Mesh.Style?.FaceMasks ?? []).Select(f => $"{f.Material}/{f.Layer}:{string.Join(",", f.Faces)}"));

    [Fact]
    public async Task The_worked_examples_run_as_written_on_the_layered_crate()
    {
        var (carve, tools) = await StartAsync(mesh: null);
        using var scope = carve;
        var graphs = Directory.CreateDirectory(Path.Combine(Root, "graphs")).FullName;
        foreach (var file in Directory.EnumerateFiles(Path.Combine(Paths.RepoRoot, "samples", "graphs")))
            File.Copy(file, Path.Combine(graphs, Path.GetFileName(file)));
        Ok(await carve.CallToolAsync("open", JsonSerializer.Serialize(new { path = Path.Combine(Paths.RepoRoot, "samples", "crate-layered.carve") })));
        var sample = carve.Store.Current.Model.FindMaterial("crate-wood")!.Layers.Single(l => l.Name == "paint");
        var sampleFaces = carve.Store.Current.Model.Find("crate")!.Style!.FacesOfMask("crate-wood", "paint")!.Order().ToArray();
        Assert.Equal(["dirt", "paint"], Layers(Body(Ok(await carve.CallToolAsync("move_layer", ToolList.Examples(tools, "move_layer").Single())))));
        var deleted = Body(Ok(await carve.CallToolAsync("delete_layer", ToolList.Examples(tools, "delete_layer").Single())));
        Assert.Equal(["paint"], Layers(deleted));
        var defined = Body(Ok(await carve.CallToolAsync("define_layer", ToolList.Examples(tools, "define_layer").Single())));
        Assert.True(defined.GetProperty("replaced").GetBoolean());
        Assert.Equal(["paint"], Layers(defined));
        var paint = carve.Store.Current.Model.FindMaterial("crate-wood")!.Layers.Single();
        Assert.Equal(0.6f, paint.Roughness!.Factor);
        // The example is the sample's own paint: its faces, breakup, colour and roughness (a later change to the sample fails here).
        Assert.Equal(sampleFaces, carve.Store.Current.Model.Find("crate")!.Style!.FacesOfMask("crate-wood", "paint")!.Order().ToArray());
        Assert.Equal([106, 110, 114, 118, 124, 128, 136, 140], sampleFaces);
        Assert.Equal(sample.Mask.Breakup!.Output, paint.Mask.Breakup!.Output);
        Assert.Equal("speckle", paint.Mask.Breakup.Output);
        Assert.Equal(sample.Mask.Breakup.Size, paint.Mask.Breakup.Size);
        Assert.Equal(Path.GetFileName(sample.Mask.Breakup.Path), Path.GetFileName(paint.Mask.Breakup.Path));
        Assert.Equal(sample.BaseColour, paint.BaseColour);
        Assert.Equal(sample.Roughness, paint.Roughness);
    }

    [Fact]
    public async Task A_layer_is_added_on_top_replaced_in_its_place_moved_and_deleted_each_in_one_undo_step()
    {
        var (carve, _) = await Start();
        using var scope = carve;
        async Task<string[]> Step(string tool, string args) => Layers(Body(Ok(await carve.CallToolAsync(tool, args))));
        var seen = new List<string> { State(carve) };
        Assert.Equal(["a"], await Step("define_layer", """{"material":"m","name":"a","base_colour":"#112233","mask":{"group":"g"}}"""));
        seen.Add(State(carve));
        Assert.Equal(["a", "b"], await Step("define_layer", """{"material":"m","name":"b","roughness":0.5,"mode":"multiply","opacity":0.5,"mask":{"faces":{"mesh":[2,3]}}}"""));
        seen.Add(State(carve));
        var replaced = Body(Ok(await carve.CallToolAsync("define_layer", """{"material":"m","name":"a","metallic":1,"mask":{"material":"m"}}""")));
        Assert.True(replaced.GetProperty("replaced").GetBoolean());
        Assert.Equal(["a", "b"], Layers(replaced));
        seen.Add(State(carve));
        Assert.Equal(["c", "a", "b"], await Step("define_layer", """{"material":"m","name":"c","index":0,"emissive":"#FFFFFF","mask":{"map":{"curvature":{"width":0.1},"range":[0.2,0.8],"invert":true}}}"""));
        seen.Add(State(carve));
        Assert.Equal(["a", "b", "c"], await Step("move_layer", """{"material":"m","name":"c","index":2}"""));
        seen.Add(State(carve));
        Assert.Equal(["a", "c"], await Step("delete_layer", """{"material":"m","name":"b"}"""));
        seen.Add(State(carve));
        string[] steps = ["define_layer", "define_layer", "define_layer", "define_layer", "move_layer", "delete_layer"];
        for (var i = steps.Length - 1; i >= 0; i--)
        {
            Assert.Equal(steps[i], Body(Ok(await carve.CallToolAsync("undo", "{}"))).GetProperty("undone").GetString());
            Assert.Equal(seen[i], State(carve));
        }
    }

    [Fact]
    public async Task A_layer_warns_for_a_mesh_that_cannot_feed_its_mask_and_is_kept()
    {
        var (carve, _) = await Start();
        using var scope = carve;
        var body = Body(Ok(await carve.CallToolAsync("define_layer", """{"material":"m","name":"a","mask":{"group":"nope"}}""")));
        var warnings = body.GetProperty("warnings").EnumerateArray().Select(x => x.GetString()!).ToArray();
        Assert.Contains(warnings, w => w.StartsWith("mask.group: mesh 'mesh' has no group 'nope'", StringComparison.Ordinal));
        Assert.Contains(warnings, w => w.StartsWith("layers['a']:", StringComparison.Ordinal));
        Assert.Equal(["a"], Layers(body));
    }

    [Fact]
    public async Task A_faces_mask_that_covers_none_of_the_materials_faces_warns_and_is_kept()
    {
        var (carve, _) = await Start();
        using var scope = carve;
        Ok(await carve.CallToolAsync("define_material", """{"name":"other"}"""));
        Ok(await carve.CallToolAsync("set_material", """{"material":"other","faces":[4,5]}"""));
        async Task<string[]> Warned(string name, string faces)
        {
            var body = Body(Ok(await carve.CallToolAsync("define_layer", """{"material":"m","name":"NAME","mask":{"faces":{"mesh":FACES}}}""".Replace("NAME", name).Replace("FACES", faces))));
            Assert.Contains(name, Layers(body));
            return [.. body.GetProperty("warnings").EnumerateArray().Select(x => x.GetString()!).Where(w => w.StartsWith("mask.faces", StringComparison.Ordinal))];
        }
        Assert.Contains("mask.faces.mesh: no faces", Assert.Single(await Warned("none", "[]")));
        Assert.Contains("mask.faces.mesh: none of its faces wears 'm'", Assert.Single(await Warned("elsewhere", "[4,5]")));
        Assert.Empty(await Warned("some", "[0,4]"));
    }

    [Fact]
    public async Task A_script_saved_in_a_subfolder_writes_the_nested_breakup_path_relative_to_it_and_runs_again()
    {
        var (carve, _) = await Start();
        using var scope = carve;
        File.Copy(Planks, Path.Combine(Root, "planks.texgraph"));
        Directory.CreateDirectory(Path.Combine(Root, "sub"));
        Ok(await carve.CallToolAsync("define_layer", """{"material":"m","name":"b","mask":{"breakup":{"graph":"planks.texgraph","output":"occlusion"}}}"""));
        var expected = State(carve);
        var materials = carve.Store.Current.Model.Materials.ToArray();
        Ok(await carve.CallToolAsync("save_script", """{"path":"sub/layers.carvescript"}"""));
        var script = File.ReadAllText(Path.Combine(Root, "sub", "layers.carvescript"));
        Assert.Contains("\"graph\":\"../planks.texgraph\"", script.Replace(" ", ""));
        Ok(await carve.CallToolAsync("clear", "{}"));
        Ok(await carve.CallToolAsync("run_script", """{"path":"sub/layers.carvescript"}"""));
        Assert.Equal(expected, State(carve));
        Assert.Equal(materials, carve.Store.Current.Model.Materials.ToArray());
    }

    [Theory]
    [InlineData("define_layer", """{"material":"x","name":"a","mask":{"group":"g"}}""", "material: no material named 'x'; the materials are 'm'")]
    [InlineData("move_layer", """{"material":"x","name":"a","index":0}""", "material: no material named 'x'")]
    [InlineData("delete_layer", """{"material":"x","name":"a"}""", "material: no material named 'x'")]
    [InlineData("move_layer", """{"material":"m","name":"zz","index":0}""", "name: 'm' has no layer named 'zz'; its layers are 'a', 'b'")]
    [InlineData("delete_layer", """{"material":"m","name":"zz"}""", "name: 'm' has no layer named 'zz'; its layers are 'a', 'b'")]
    [InlineData("define_layer", """{"material":"m","name":"","mask":{"group":"g"}}""", "name: a layer name must not be empty")]
    [InlineData("define_layer", """{"material":"m","name":"n","mode":"overlay","mask":{"group":"g"}}""", "mode: 'overlay' is not one of")]
    [InlineData("define_layer", """{"material":"m","name":"n","opacity":2,"mask":{"group":"g"}}""", "opacity: ")]
    [InlineData("define_layer", """{"material":"m","name":"n","base_colour":"red","mask":{"group":"g"}}""", "base_colour: ")]
    [InlineData("define_layer", """{"material":"m","name":"n","roughness":2,"mask":{"group":"g"}}""", "roughness: ")]
    [InlineData("define_layer", """{"material":"m","name":"n","normal":"#FFFFFF","mask":{"group":"g"}}""", "normal: expected a graph output")]
    [InlineData("define_layer", """{"material":"m","name":"n","normal":{"graph":"PLANKS","output":"occlusion"},"mask":{"group":"g"}}""", "normal.output: ")]
    [InlineData("define_layer", """{"material":"m","name":"n","metallic":{"graph":"PLANKS","output":"base_colour"},"mask":{"group":"g"}}""", "metallic.output: ")]
    [InlineData("define_layer", """{"material":"m","name":"n","base_colour":{"graph":"PLANKS","output":"nope"},"mask":{"group":"g"}}""", "base_colour.output: the graph has no output 'nope'")]
    [InlineData("define_layer", """{"material":"m","name":"n","mask":{}}""", "mask: a mask has at least one term")]
    [InlineData("define_layer", """{"material":"m","name":"n","mask":{"group":"g","material":"m"}}""", "mask: a mask has at most one of group, material and faces")]
    [InlineData("define_layer", """{"material":"m","name":"n","mask":{"group":"g","faces":{"mesh":[0]}}}""", "mask: a mask has at most one of")]
    [InlineData("define_layer", """{"material":"m","name":"n","mask":{"faces":{"nomesh":[0]}}}""", "mask.faces: no mesh named 'nomesh'")]
    [InlineData("define_layer", """{"material":"m","name":"n","mask":{"faces":{"mesh":[99]}}}""", "mask.faces.mesh: ")]
    [InlineData("define_layer", """{"material":"m","name":"n","mask":{"map":{"occlusion":{"rays":8,"reach":0.1},"range":[0.9,0.1]}}}""", "mask.map.range: ")]
    [InlineData("define_layer", """{"material":"m","name":"n","mask":{"breakup":{"graph":"PLANKS","output":"normal"}}}""", "mask.breakup.output: ")]
    [InlineData("define_layer", """{"material":"m","name":"n","index":3,"mask":{"group":"g"}}""", "index: 3 is outside 0 to 2")]
    [InlineData("define_layer", """{"material":"m","name":"n","index":-1,"mask":{"group":"g"}}""", "index: ")]
    [InlineData("move_layer", """{"material":"m","name":"a","index":2}""", "index: 2 is outside 0 to 1")]
    [InlineData("define_layer", """{"material":"m","name":"n","colour":"#fff","mask":{"group":"g"}}""", "colour")]
    [InlineData("define_layer", """{"material":"m","name":"n","mask":{"foo":1,"group":"g"}}""", "mask.foo: a mask takes only faces, group, material, map, breakup")]
    [InlineData("define_layer", """{"material":"m","name":"n","mask":{"breakup":"PLANKS"}}""", "mask.breakup: expected {graph, output, size}")]
    [InlineData("define_layer", """{"material":"m","name":"n","mask":{"map":3}}""", "mask.map: expected an object")]
    [InlineData("define_layer", """{"material":"m","name":"n","mask":{"map":{"foo":1,"occlusion":{"rays":8,"reach":0.1},"range":[0,1]}}}""", "mask.map.foo: a map takes only occlusion, curvature, range, invert")]
    [InlineData("define_layer", """{"material":"m","name":"n","mask":{"map":{"occlusion":{"rays":8,"reach":0.1},"curvature":{"width":0.1},"range":[0,1]}}}""", "mask.map: give one of occlusion {rays, reach} or curvature {width}")]
    [InlineData("define_layer", """{"material":"m","name":"n","mask":{"map":{"range":[0,1]}}}""", "mask.map: give one of occlusion {rays, reach} or curvature {width}")]
    [InlineData("define_layer", """{"material":"m","name":"n","mask":{"map":{"occlusion":{"rays":8.5,"reach":0.1},"range":[0,1]}}}""", "mask.map.occlusion.rays: 8.5 is not a whole number")]
    [InlineData("define_layer", """{"material":"m","name":"n","mask":{"map":{"occlusion":{"rays":8,"reach":0.1},"range":[0,1],"invert":"yes"}}}""", "mask.map.invert: expected true or false")]
    [InlineData("define_layer", """{"material":"m","name":"n","mask":{"map":{"occlusion":{"rays":8,"reach":0.1},"range":[0.5]}}}""", "mask.map.range: expected [lo, hi]")]
    [InlineData("define_layer", """{"material":"m","name":"n","mask":{"map":{"occlusion":{"rays":8,"reach":0.1},"range":0.5}}}""", "mask.map.range: expected [lo, hi]")]
    [InlineData("define_layer", """{"material":"m","name":"n","mask":{"map":{"occlusion":{"rays":8,"reach":0.1},"range":["a","b"]}}}""", "mask.map.range[0]: ")]
    public async Task Each_refusal_names_its_argument_and_changes_nothing(string tool, string args, string expected)
    {
        var (carve, _) = await Start();
        using var scope = carve;
        Ok(await carve.CallToolAsync("define_layer", """{"material":"m","name":"a","mask":{"group":"g"}}"""));
        Ok(await carve.CallToolAsync("define_layer", """{"material":"m","name":"b","mask":{"faces":{"mesh":[4]}}}"""));
        var before = State(carve);
        var steps = carve.Store.Journal.Count;
        var message = Refused(await carve.CallToolAsync(tool, args.Replace("PLANKS", Planks)));
        Assert.Contains(expected, message);
        Assert.Equal(before, State(carve));
        Assert.Equal(steps, carve.Store.Journal.Count);
    }

    [Fact]
    public async Task A_saved_script_runs_again_to_the_same_layers_and_masks()
    {
        var (carve, _) = await Start();
        using var scope = carve;
        string[] calls =
        [
            """define_layer {"material":"m","name":"a","base_colour":"#112233","mask":{"faces":{"mesh":[2,3]}}}""",
            """define_layer {"material":"m","name":"b","normal":{"graph":"PLANKS","output":"normal"},"mask":{"breakup":{"graph":"PLANKS","output":"occlusion"}}}""".Replace("PLANKS", "planks.texgraph"),
            """define_layer {"material":"m","name":"c","index":0,"mode":"add","opacity":0.25,"mask":{"map":{"occlusion":{"rays":8,"reach":0.2},"range":[0.1,0.9]}}}""",
            """move_layer {"material":"m","name":"c","index":2}""",
            """delete_layer {"material":"m","name":"b"}""",
        ];
        File.Copy(Planks, Path.Combine(Root, "planks.texgraph"));
        foreach (var call in calls)
        {
            var space = call.IndexOf(' ');
            Ok(await carve.CallToolAsync(call[..space], call[(space + 1)..]));
        }
        var expected = State(carve);
        var materials = carve.Store.Current.Model.Materials.ToArray();
        Ok(await carve.CallToolAsync("save_script", """{"path":"layers.carvescript"}"""));
        var script = File.ReadAllText(Path.Combine(Root, "layers.carvescript"));
        Assert.Contains("define_layer", script);
        Assert.Contains("move_layer", script);
        Assert.Contains("delete_layer", script);
        Ok(await carve.CallToolAsync("clear", "{}"));
        Ok(await carve.CallToolAsync("run_script", """{"path":"layers.carvescript"}"""));
        Assert.Equal(expected, State(carve));
        Assert.Equal(materials, carve.Store.Current.Model.Materials.ToArray());
    }

    [Fact]
    public async Task The_descriptions_hold_each_argument_and_a_help_entry_holds_the_rest()
    {
        var (carve, tools) = await StartAsync(mesh: null);
        using var scope = carve;
        var text = ToolList.Description(tools, "define_layer");
        foreach (var argument in new[] { "material", "name", "index", "base_colour", "metallic", "roughness", "emissive", "occlusion", "normal", "mode", "opacity", "mask" })
            Assert.Contains(argument, text);
        Assert.Contains("define_layer", carve::Carve.Server.HelpTool.Tools);
        Assert.Contains("map term", carve::Carve.Server.DefineLayerTool.Reference);
    }
}
