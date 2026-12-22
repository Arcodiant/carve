using System.Text.Json;
using Carve.Core;
using Carve.Graphs;

namespace Carve.Server.Tests;

/// <summary>
/// M-47, T-390: a graph slot's <c>parameters</c> through define_material: set on the graph for its bake, kept in Carve file version 16,
/// listed by the reports only when there are some, refused in the graph's own words with the model unchanged, two labels on one graph
/// in one model baked once each, and the graph's notes as warnings.
/// </summary>
[Trait("Tier", "unit")]
public class GraphSlotParametersToolTests : FileToolTests
{
    public GraphSlotParametersToolTests() : base("slotparams")
    {
        Directory.CreateDirectory(Path.Combine(Root, "graphs"));
        Directory.CreateDirectory(Path.Combine(Root, "fonts"));
        var samples = Path.Combine(Paths.RepoRoot, "samples");
        File.Copy(Path.Combine(samples, "graphs", "legend.texgraph"), Path.Combine(Root, "graphs", "legend.texgraph"));
        File.Copy(Path.Combine(samples, "fonts", "IBMPlexSans-Bold.ttf"), Path.Combine(Root, "fonts", "IBMPlexSans-Bold.ttf"));
    }

    private static string Define(string name, string parameters, string field = "base_colour_texture")
    {
        var extra = parameters.Length == 0 ? "" : ",\"parameters\":" + parameters;
        return "{\"name\":\"" + name + "\",\"" + field + "\":{\"graph\":\"graphs/legend.texgraph\",\"output\":\"base_colour\",\"size\":64" + extra + "}}";
    }

    private static JsonElement Slot(string json, string field = "base_colour_texture") =>
        JsonDocument.Parse(json).RootElement.GetProperty("material").GetProperty(field);

    [Fact]
    public async Task A_slot_with_parameters_is_taken_reported_saved_as_version_16_and_opened()
    {
        var (carve, _) = await StartAsync();
        await using var _carve = carve;
        var made = Ok(await carve.CallToolAsync("define_material", Define("label-b", """{"label":"B"}""")));
        Assert.Equal("B", Slot(made).GetProperty("parameters").GetProperty("label").GetString());
        Assert.Equal(64, Slot(made).GetProperty("size").GetInt32());

        var mesh = Ok(await carve.CallToolAsync("get_mesh", "{}"));
        Assert.Contains("\"parameters\":{\"label\":\"B\"}", mesh);

        Ok(await carve.CallToolAsync("save", """{"path":"labelled.carve"}"""));
        var text = File.ReadAllText(Path.Combine(Root, "labelled.carve"));
        Assert.Contains("\"carve\": 16", text);
        Assert.Contains("\"parameters\": {\"label\": \"B\"}", text);

        Ok(await carve.CallToolAsync("clear", "{}"));
        Ok(await carve.CallToolAsync("open", """{"path":"labelled.carve"}"""));
        Assert.Contains("\"parameters\":{\"label\":\"B\"}", Ok(await carve.CallToolAsync("get_mesh", "{}")));
    }

    [Fact]
    public async Task A_slot_without_parameters_reads_exactly_as_before()
    {
        var (carve, _) = await StartAsync();
        await using var _carve = carve;
        var made = Ok(await carve.CallToolAsync("define_material", Define("plain", "")));
        Assert.False(Slot(made).TryGetProperty("parameters", out _));
        Assert.DoesNotContain("parameters", Ok(await carve.CallToolAsync("get_mesh", "{}")));
        Ok(await carve.CallToolAsync("save", """{"path":"plain.carve"}"""));
        Assert.Contains("\"carve\": 10", File.ReadAllText(Path.Combine(Root, "plain.carve")));
        // An empty object is no parameters.
        Assert.False(Slot(Ok(await carve.CallToolAsync("define_material", Define("empty", "{}")))).TryGetProperty("parameters", out _));
    }

    [Theory]
    [InlineData("""{"label":3}""", "base_colour_texture.parameters['label']: is 3, but must be a text of 1 to 512 UTF-16 code units")]
    [InlineData("""{"label":""}""", "base_colour_texture.parameters['label']: is \"\", but must be a text")]
    [InlineData("""{"nope":1}""", "base_colour_texture.parameters['nope']: the graph has no such parameter; its parameters are label")]
    [InlineData("""{"label":true}""", "base_colour_texture.parameters['label']: expected a number, a text or two whole numbers [w, h]")]
    [InlineData("""{"label":[1,2.5]}""", "base_colour_texture.parameters['label']: expected a number, a text or two whole numbers [w, h]")]
    [InlineData("""{"label":1e400}""", "base_colour_texture.parameters['label']: expected a number, a text or two whole numbers [w, h]")]
    [InlineData("""{"label":"A","label":"B"}""", "base_colour_texture.parameters['label']: is given twice")]
    [InlineData("""[1]""", "base_colour_texture.parameters: expected an object of the graph's parameters by name")]
    [InlineData("""{"label":"WWWWWWWWWWWWWWWWWWWWWWWWWWWW"}""", "lines fall above the box, which cannot hold them")]
    public async Task Every_refusal_names_the_argument_and_changes_nothing(string parameters, string says)
    {
        var (carve, _) = await StartAsync();
        await using var _carve = carve;
        Ok(await carve.CallToolAsync("define_material", Define("keep", """{"label":"A"}""")));
        var before = Ok(await carve.CallToolAsync("get_mesh", "{}"));
        var error = Refused(await carve.CallToolAsync("define_material", Define("keep", parameters)));
        Assert.Contains(says, error.Replace("\u0027", "'"));
        Assert.Equal(before, Ok(await carve.CallToolAsync("get_mesh", "{}")));
        Assert.Contains("\"label\":\"A\"", before);
    }

    [Fact]
    public async Task Two_labels_on_one_graph_in_one_model_are_two_bakes_each_made_once()
    {
        var (carve, _) = await StartAsync();
        await using var _carve = carve;
        Ok(await carve.CallToolAsync("define_material", Define("a", """{"label":"A"}""")));
        Ok(await carve.CallToolAsync("define_material", Define("b", """{"label":"B"}""")));
        var bakes = new GraphBakes();
        var ct = TestContext.Current.CancellationToken;
        var first = bakes.Resolve(carve.Store.Current.Model, ct);
        Assert.Equal(2, first.Baked.Count);
        Assert.Equal(2, first.Baked.Select(b => b.Material).Distinct().Count());
        Assert.Empty(bakes.Resolve(carve.Store.Current.Model, ct).Baked);
        // A third material with a label already baked is served from the cache.
        Ok(await carve.CallToolAsync("define_material", Define("c", """{"label":"B"}""")));
        Assert.Empty(bakes.Resolve(carve.Store.Current.Model, ct).Baked);
        var png = (string Name) => ((MaterialTexture)bakes.Resolve(carve.Store.Current.Model, ct).Model.FindMaterial(Name)!.BaseColourTexture!).Png.ToArray();
        Assert.NotEqual(png("a"), png("b"));
        Assert.Equal(png("b"), png("c"));
    }

    [Fact]
    public async Task A_glyph_the_font_lacks_is_a_warning_on_define_material_and_open_and_never_a_refusal()
    {
        var (carve, _) = await StartAsync();
        await using var _carve = carve;
        var made = Ok(await carve.CallToolAsync("define_material", Define("zh", "{\"label\":\"中\"}")));
        var warnings = JsonDocument.Parse(made).RootElement.GetProperty("warnings").EnumerateArray().Select(w => w.GetString()!).ToArray();
        Assert.Contains(warnings, w => w.StartsWith("base_colour_texture: legend.texgraph: nodes['label'].params['text']: ") && w.Contains("drawn as .notdef"));
        // The same graph with its own label has none.
        Assert.Empty(JsonDocument.Parse(Ok(await carve.CallToolAsync("define_material", Define("ok", """{"label":"B"}""")))).RootElement.GetProperty("warnings").EnumerateArray());

        Ok(await carve.CallToolAsync("save", """{"path":"zh.carve"}"""));
        Ok(await carve.CallToolAsync("clear", "{}"));
        var opened = Ok(await carve.CallToolAsync("open", """{"path":"zh.carve"}"""));
        var material = JsonDocument.Parse(opened).RootElement.GetProperty("material_warnings").EnumerateArray().Select(w => w.GetString()!).ToArray();
        Assert.Contains(material, w => w.StartsWith("materials['zh']: base_colour_texture: legend.texgraph: nodes['label'].params['text']: "));
    }

    [Fact]
    public async Task Check_lists_a_glyph_note_with_its_material_among_its_notes_and_ok_stays_true()
    {
        var (carve, _) = await StartAsync();
        await using var _carve = carve;
        Ok(await carve.CallToolAsync("define_material", Define("zh", "{\"label\":\"中\"}")));
        Ok(await carve.CallToolAsync("define_material", Define("fine", """{"label":"B"}""")));
        Ok(await carve.CallToolAsync("project_uvs", """{"method":"box"}"""));
        Ok(await carve.CallToolAsync("set_material", """{"material":"zh","faces":[0]}"""));
        Ok(await carve.CallToolAsync("set_material", """{"material":"fine","faces":[1]}"""));
        var report = JsonDocument.Parse(Ok(await carve.CallToolAsync("check", "{}"))).RootElement;
        var notes = report.GetProperty("notes").EnumerateArray().Select(n => n.GetString()!).ToArray();
        Assert.Contains(notes, n => n.StartsWith("materials['zh'].base_colour_texture: legend.texgraph: nodes['label'].params['text']: ") && n.Contains("drawn as .notdef"));
        Assert.DoesNotContain(notes, n => n.Contains("materials['fine']"));
        Assert.DoesNotContain(report.GetProperty("warnings").EnumerateArray(), w => w.GetString()!.Contains("notdef"));
        Assert.True(report.GetProperty("ok").GetBoolean(), report.ToString());
    }

    [Fact]
    public async Task A_layer_s_graph_channel_with_a_missing_glyph_is_noted_by_define_layer_check_and_open()
    {
        var (carve, _) = await StartAsync();
        await using var _carve = carve;
        Ok(await carve.CallToolAsync("define_material", """{"name":"m"}"""));
        Ok(await carve.CallToolAsync("project_uvs", """{"method":"box"}"""));
        Ok(await carve.CallToolAsync("set_material", """{"material":"m","faces":[0]}"""));
        var made = Ok(await carve.CallToolAsync("define_layer", """{"material":"m","name":"mark","mask":{"faces":{"mesh":[0]}},"base_colour":{"graph":"graphs/legend.texgraph","output":"base_colour","size":64,"parameters":{"label":"中"}}}"""));
        var warnings = JsonDocument.Parse(made).RootElement.GetProperty("warnings").EnumerateArray().Select(w => w.GetString()!).ToArray();
        Assert.Contains(warnings, w => w.StartsWith("layers['mark'].base_colour: legend.texgraph: nodes['label'].params['text']: ") && w.Contains("drawn as .notdef"));

        var report = JsonDocument.Parse(Ok(await carve.CallToolAsync("check", "{}"))).RootElement;
        Assert.Contains(report.GetProperty("notes").EnumerateArray(), n => n.GetString()!.StartsWith("materials['m'].layers['mark'].base_colour: legend.texgraph: "));
        Assert.True(report.GetProperty("ok").GetBoolean(), report.ToString());

        Ok(await carve.CallToolAsync("save", """{"path":"zl.carve"}"""));
        Ok(await carve.CallToolAsync("clear", "{}"));
        var opened = Ok(await carve.CallToolAsync("open", """{"path":"zl.carve"}"""));
        Assert.Contains(JsonDocument.Parse(opened).RootElement.GetProperty("material_warnings").EnumerateArray(),
            w => w.GetString()!.StartsWith("materials['m']: layers['mark'].base_colour: legend.texgraph: "));
    }

    [Fact]
    public async Task Render_s_image_does_not_take_parameters_and_the_help_entry_does()
    {
        var (carve, tools) = await StartAsync();
        await using var _carve = carve;
        var error = Refused(await carve.CallToolAsync("render", """{"mode":"uvs","image":{"graph":"graphs/legend.texgraph","output":"base_colour","parameters":{"label":"B"}}}"""));
        Assert.Contains("image.parameters: an image graph takes only graph, output and size", error);
        var help = Ok(await carve.CallToolAsync("help", """{"tool":"define_material"}"""));
        Assert.Contains("parameters sets the graph's exposed parameters", help);
        Assert.Contains("Worked example of graph slots", help);
        var description = tools.EnumerateArray().First(t => t.GetProperty("name").GetString() == "define_material").GetProperty("description").GetString()!;
        Assert.DoesNotContain("Worked example of graph slots", description);
        Assert.Contains("parameters", description);
        Assert.True(description.Length <= 3686, description.Length.ToString());
        foreach (var name in new[] { "get_mesh", "render", "open", "export", "check", "define_layer" })
            Assert.True(tools.EnumerateArray().First(t => t.GetProperty("name").GetString() == name).GetProperty("description").GetString()!.Length <= 3686, name);
    }

    [Fact]
    public async Task A_layer_s_graph_channel_takes_parameters_and_the_file_is_version_16()
    {
        var (carve, _) = await StartAsync();
        await using var _carve = carve;
        Ok(await carve.CallToolAsync("define_material", """{"name":"m"}"""));
        Ok(await carve.CallToolAsync("define_layer", """{"material":"m","name":"mark","mask":{"faces":{"mesh":[0]}},"base_colour":{"graph":"graphs/legend.texgraph","output":"base_colour","size":64,"parameters":{"label":"Q"}}}"""));
        Assert.Contains("\"label\":\"Q\"", Ok(await carve.CallToolAsync("get_mesh", "{}")));
        Ok(await carve.CallToolAsync("save", """{"path":"layer.carve"}"""));
        Assert.Contains("\"carve\": 16", File.ReadAllText(Path.Combine(Root, "layer.carve")));
        var before = Ok(await carve.CallToolAsync("get_mesh", "{}"));
        foreach (var bad in new[] { """{"label":3}""", """{"label":"A","label":"B"}""" })
            Refused(await carve.CallToolAsync("define_layer", """{"material":"m","name":"bad","mask":{"faces":{"mesh":[0]}},"base_colour":{"graph":"graphs/legend.texgraph","output":"base_colour","parameters":""" + bad + "}}"));
        Assert.Equal(before, Ok(await carve.CallToolAsync("get_mesh", "{}")));
    }

    [Fact]
    public async Task A_breakup_takes_parameters_reported_saved_as_version_16_and_opened_and_a_repeat_is_refused()
    {
        var (carve, _) = await StartAsync();
        await using var _carve = carve;
        Ok(await carve.CallToolAsync("define_material", """{"name":"m"}"""));
        string Layer(string parameters) => """{"material":"m","name":"mark","mask":{"breakup":{"graph":"graphs/legend.texgraph","output":"base_colour","size":64,"parameters":""" + parameters + """}},"base_colour":"#112233"}""";
        var made = Ok(await carve.CallToolAsync("define_layer", Layer("""{"label":"Q"}""")));
        Assert.Contains("\"label\":\"Q\"", made);
        var shown = Ok(await carve.CallToolAsync("get_mesh", "{}"));
        Assert.Contains("\"label\":\"Q\"", shown);
        Ok(await carve.CallToolAsync("save", """{"path":"breakup.carve"}"""));
        Assert.Contains("\"carve\": 16", File.ReadAllText(Path.Combine(Root, "breakup.carve")));
        Ok(await carve.CallToolAsync("clear", "{}"));
        Ok(await carve.CallToolAsync("open", """{"path":"breakup.carve"}"""));
        Assert.Contains("\"label\":\"Q\"", Ok(await carve.CallToolAsync("get_mesh", "{}")));
        var again = Ok(await carve.CallToolAsync("get_mesh", "{}"));
        var error = Refused(await carve.CallToolAsync("define_layer", Layer("""{"label":"A","label":"B"}""")));
        Assert.Contains("mask.breakup.parameters['label']: is given twice", error);
        Assert.Equal(again, Ok(await carve.CallToolAsync("get_mesh", "{}")));
    }
}
