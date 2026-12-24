namespace Patina.Server.Tests;

/// <summary>T-380: <c>guide/patina/samples.md</c> has a row for each of M-48's drawing samples, linking its committed swatch sheet.</summary>
[Trait("Tier", "unit")]
public class DrawingSamplesDocTests
{
    [Theory]
    [InlineData("phosphor-trace")]
    [InlineData("orbits")]
    [InlineData("ringed-planet")]
    [InlineData("bezel")]
    public void The_sample_has_its_row_and_links_its_swatch(string name)
    {
        var lines = File.ReadAllLines(Path.Combine(Paths.RepoRoot, "guide", "patina", "samples.md"));
        var row = Assert.Single(lines, l => l.StartsWith($"`{name}` ", StringComparison.Ordinal));
        var link = $"(../../samples/graphs/{name}/swatch.png)";
        Assert.Contains(lines, l => l.Contains(link, StringComparison.Ordinal));
        Assert.True(File.Exists(Path.Combine(Paths.RepoRoot, "samples", "graphs", name, "swatch.png")), $"{name} has no swatch.png: {row}");
    }
}
