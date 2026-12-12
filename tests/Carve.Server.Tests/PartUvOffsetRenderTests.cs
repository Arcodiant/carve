extern alias carve;
using System.Numerics;
using System.Text.Json;
using Carve.Scenario.Crate;
using StbImageSharp;
using static Carve.Server.Tests.CarveProcess;

namespace Carve.Server.Tests;

/// <summary>T-289: two instances of a tile with different UV offsets, drawn in render's checker look through the real <c>carve</c>.</summary>
[Trait("Tier", "regression")]
public sealed class PartUvOffsetRenderTests() : FileToolTests("carve-uv-offset")
{
    private static string Call(string reference, int n, string tool) =>
        reference.Split('\n').Single(l => l.StartsWith($"{n}. {tool} ", StringComparison.Ordinal))[($"{n}. {tool} ").Length..];

    /// <summary>The mean x of the white checker pixels in columns [from, to), or -1 when there are none.</summary>
    private static float WhiteX(ImageResult image, int from, int to)
    {
        float sum = 0, count = 0;
        for (var y = 0; y < image.Height; y++)
            for (var x = from; x < to; x++)
                if (CheckerLookTests.At(image, new Vector2(x, y)) is var (r, g, b) && CheckerColours.IsWhite(r, g, b)) { sum += x; count++; }
        return count == 0 ? -1 : sum / count;
    }

    private async Task<ImageResult> DrawAsync(CarveProcess carve, string offset, string keep)
    {
        Ok(await carve.CallToolAsync("define_part", $$"""{"part":"tile_b","uv_offset":{{offset}}}"""));
        return CheckerLookTests.Image(await carve.CallToolAsync("render", """{"mode":"checker","view":"front"}"""), "uv-offset-" + keep);
    }

    [Fact]
    public async Task A_whole_offset_runs_the_checker_on_and_a_half_offset_moves_the_white_cell_of_the_second_instance()
    {
        using var carve = new CarveProcess([], workingDirectory: Root);
        await carve.InitializeAsync();
        var reference = carve::Carve.Server.HelpTool.Entry("define_part")!;
        Ok(await carve.CallToolAsync("define_mesh", Call(reference, 1, "define_mesh")));
        Ok(await carve.CallToolAsync("set_uvs", Call(reference, 2, "set_uvs")));
        Ok(await carve.CallToolAsync("define_part", Call(reference, 3, "define_part")));
        var helped = CheckerLookTests.Image(await carve.CallToolAsync("render", Call(reference, 4, "render")), "uv-offset-help");
        var none = await DrawAsync(carve, "[0,0]", "zero");
        var half = await DrawAsync(carve, "[0.5,0]", "half");

        // The two tiles side by side: the second fills the right half of the frame.
        var mid = none.Width / 2;
        Assert.True(helped.Data.SequenceEqual(none.Data), "a whole-unit offset repeats the same cells, so the frame is as with none");
        Assert.False(half.Data.SequenceEqual(none.Data));
        Assert.Equal(WhiteX(none, 0, mid), WhiteX(half, 0, mid), 0.5f);
        var shift = WhiteX(half, mid, none.Width) - WhiteX(none, mid, none.Width);
        Assert.True(shift > none.Width / 8f / 2, $"the second tile's white cell moved {shift} px right; half a tile is about {none.Width / 4f} px");
    }
}
