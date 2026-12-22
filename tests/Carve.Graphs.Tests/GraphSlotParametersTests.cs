using Carve.Core;
using Patina.Graphs;
using Xunit;

namespace Carve.Graphs.Tests;

/// <summary>
/// A graph slot's parameters (M-47, T-390): the cross-process canary (carve's bake is patina's committed PNG, texel for texel), the
/// slot's parameters reaching the bake, and the content key carrying them (M-29's lesson: a key that leaves a part out serves one bake
/// for two slots).
/// </summary>
[Trait("Tier", "unit")]
public sealed class GraphSlotParametersTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("carve-slotparams-").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private static string Graphs => Path.Combine(MeshNodesTests.Root(), "samples", "graphs");

    private static GraphSlotParameters Label(string text) => GraphSlotParameters.Of([new("label", GraphSlotValue.Of(text))]);

    private static byte[] Bake(string graph, string output, int size, GraphSlotParameters parameters = default) =>
        GraphSlotBake.Png(new MaterialGraph(graph, output, size, parameters), GraphSlotBake.BaseColour, Model.Empty, null, TestContext.Current.CancellationToken);

    [Fact]
    public void The_legend_bake_is_patinas_committed_png_texel_for_texel()
    {
        var committed = File.ReadAllBytes(Path.Combine(Graphs, "legend", "base_colour.png"));
        Assert.Equal(committed, Bake(Path.Combine(Graphs, "legend.texgraph"), "base_colour", 256));
        // The default label is "A": naming it as a slot parameter changes nothing.
        Assert.Equal(committed, Bake(Path.Combine(Graphs, "legend.texgraph"), "base_colour", 256, Label("A")));
    }

    [Fact]
    public void The_screen_glow_bake_is_patinas_committed_png_texel_for_texel()
    {
        Assert.Equal(File.ReadAllBytes(Path.Combine(Graphs, "screen", "glow.png")), Bake(Path.Combine(Graphs, "screen.texgraph"), "glow", 512));
    }

    [Fact]
    public void A_slot_label_bakes_what_the_graph_with_that_label_written_in_it_bakes()
    {
        // The independent route: a copy of the graph whose own value is "B", its font copied beside it.
        File.Copy(Path.Combine(MeshNodesTests.Root(), "samples", "fonts", "IBMPlexSans-Bold.ttf"), Path.Combine(_dir, "IBMPlexSans-Bold.ttf"));
        var text = File.ReadAllText(Path.Combine(Graphs, "legend.texgraph")).Replace("\"value\": \"A\"", "\"value\": \"B\"").Replace("../fonts/IBMPlexSans-Bold.ttf", "IBMPlexSans-Bold.ttf");
        var copy = Path.Combine(_dir, "legend-b.texgraph");
        File.WriteAllText(copy, text);
        var written = Bake(copy, "base_colour", 256);

        var legend = Path.Combine(Graphs, "legend.texgraph");
        var viaSlot = Bake(legend, "base_colour", 256, Label("B"));
        Assert.Equal(written, viaSlot);
        Assert.NotEqual(Bake(legend, "base_colour", 256), viaSlot);
    }

    [Fact]
    public void A_slot_label_is_what_WithOverrides_sets()
    {
        var registry = GraphSlotBake.Unbound;
        var graph = TexGraphFile.ReadFile(Path.Combine(Graphs, "legend.texgraph"), registry).Graph!;
        var set = GraphSlotBake.WithParameters(graph, Label("B"), registry, out var error);
        Assert.Null(error);
        var expected = GraphParameters.WithOverrides(graph, new Dictionary<string, ParamValue> { ["label"] = ParamValue.Of("B") }, registry).Graph!;
        Assert.Equal(expected.Parameters["label"].Value, set!.Parameters["label"].Value);
        Assert.Equal(ParamValue.Of("B"), set.Parameters["label"].Value);
        Assert.Same(graph, GraphSlotBake.WithParameters(graph, default, registry, out _));
    }

    [Fact]
    public void A_wrong_value_is_refused_in_validations_words()
    {
        var registry = GraphSlotBake.Unbound;
        var graph = TexGraphFile.ReadFile(Path.Combine(Graphs, "legend.texgraph"), registry).Graph!;
        Assert.Null(GraphSlotBake.WithParameters(graph, GraphSlotParameters.Of([new("label", GraphSlotValue.Of(3))]), registry, out var error));
        Assert.Equal("parameters['label']: is 3, but must be a text of 1 to 512 UTF-16 code units", error);
        var slot = new MaterialGraph(Path.Combine(Graphs, "legend.texgraph"), "base_colour", 256, GraphSlotParameters.Of([new("label", GraphSlotValue.Of(3))]));
        Assert.Contains("is 3, but must be a text", Assert.Throws<GraphSlotException>(() => GraphSlotBake.Validate(slot, GraphSlotBake.BaseColour)).Message);
    }

    [Fact]
    public void The_key_carries_the_parameters()
    {
        var legend = Path.Combine(Graphs, "legend.texgraph");
        var files = GraphSlotBake.Read(legend);
        string Key(GraphSlotParameters p) => GraphSlotBake.Key(files, "base_colour", 256, GraphSlotBake.BaseColour, Model.Empty, null, p);
        Assert.Equal(Key(default), Key(GraphSlotParameters.Empty));
        Assert.Equal(Key(Label("B")), Key(Label("B")));
        Assert.NotEqual(Key(Label("A")), Key(Label("B")));
        Assert.NotEqual(Key(default), Key(Label("B")));
        Assert.NotEqual(Key(GraphSlotParameters.Of([new("label", GraphSlotValue.Of(1))])), Key(GraphSlotParameters.Of([new("label", GraphSlotValue.Of("1"))])));
    }

    [Fact]
    public void Slots_and_parameters_are_equal_by_value_in_name_order()
    {
        var a = GraphSlotParameters.Of([new("b", GraphSlotValue.Of(1)), new("a", GraphSlotValue.Of("x"))]);
        var b = GraphSlotParameters.Of([new("a", GraphSlotValue.Of("x")), new("b", GraphSlotValue.Of(1))]);
        Assert.Equal(a, b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
        Assert.Equal(["a", "b"], a.Items.Select(p => p.Key));
        Assert.Equal(new MaterialGraph("/g.texgraph", "o", 64, a), new MaterialGraph("/g.texgraph", "o", 64, b));
        Assert.NotEqual(new MaterialGraph("/g.texgraph", "o", 64), new MaterialGraph("/g.texgraph", "o", 64, a));
        Assert.Equal(new MaterialGraph("/g.texgraph", "o", 64), new MaterialGraph("/g.texgraph", "o", 64, GraphSlotParameters.Empty));
    }
}
