using Patina.Graphs.Imaging;
using Xunit;

namespace Carve.Server.Tests;

/// <summary>T-350: samples/textures/checker.png holds the checker look's texture, pixel for pixel.</summary>
[Trait("Tier", "unit")]
public class CheckerPngTests
{
    [Fact]
    public void The_committed_png_equals_the_checker_look_pixels()
    {
        var path = Path.Combine(Paths.RepoRoot, "samples", "textures", "checker.png");
        var image = PngReader.Decode(File.ReadAllBytes(path));
        Assert.Equal((CheckerTexture.Size, CheckerTexture.Size), (image.Width, image.Height));
        var first = Enumerable.Range(0, image.Rgba.Length).FirstOrDefault(i => CheckerTexture.Pixels.Span[i] != image.Rgba[i], -1);
        Assert.True(first < 0, $"texel ({first / 4 % CheckerTexture.Size}, {first / 4 / CheckerTexture.Size}) channel {first % 4} differs");
    }
}
