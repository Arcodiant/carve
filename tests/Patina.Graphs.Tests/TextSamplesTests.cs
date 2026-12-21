using Patina.Graphs.Evaluation;
using Patina.Graphs.Imaging;
using Xunit;

namespace Patina.Graphs.Tests;

/// <summary>
/// T-388's two text samples, <c>legend</c> (a key's legend: ink on plastic, and the roughness) and <c>screen</c> (a label
/// glowing on dark glass), each driven by a string parameter <c>label</c>: the committed PNGs equal the graphs. That they
/// check clean is <see cref="CheckSamplesTests"/>'.
/// </summary>
[Trait("Tier", "unit")]
public sealed class TextSamplesTests
{
    private static TextureGraph Load(string name)
    {
        var read = TexGraphFile.ReadFile(Path.Combine(PlexFont.RepoRoot, "samples", "graphs", name + ".texgraph"));
        Assert.True(read.Loaded, read.Error?.ToString());
        Assert.Empty(read.Faults);
        return read.Graph!;
    }

    [Theory]
    [InlineData("legend", "base_colour", "base_colour.png")]
    [InlineData("legend", "roughness", "roughness.png")]
    [InlineData("screen", "base_colour", "base_colour.png")]
    [InlineData("screen", "glow", "glow.png")]
    public void The_committed_png_equals_the_graph(string name, string output, string file)
    {
        var graph = Load(name);
        var made = OutputImage.Make(new GraphEvaluator(graph), output, graph.Size);
        var committed = File.ReadAllBytes(Path.Combine(PlexFont.RepoRoot, "samples", "graphs", name, file));
        Assert.True(made.Png.AsSpan().SequenceEqual(committed), $"{name}/{file} differs from the graph; run tools/Patina.SampleGraphs");
    }

    [Theory]
    [InlineData("legend", 256, "A", new[] { "base_colour", "roughness" })]
    [InlineData("screen", 512, "SATURN", new[] { "base_colour", "glow" })]
    public void Each_sample_is_its_size_with_its_label_and_outputs(string name, int size, string label, string[] outputs)
    {
        var graph = Load(name);
        Assert.Equal(size, graph.Size);
        Assert.Equal(label, graph.Parameters!["label"].Value.Text);
        Assert.Equal(outputs, new GraphEvaluator(graph).Outputs);
        Assert.Empty(GraphValidator.Notes(graph));
    }
}
