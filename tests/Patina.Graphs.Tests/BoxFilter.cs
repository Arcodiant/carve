namespace Patina.Graphs.Tests;

/// <summary>The export rule's check (RV-68), shared by the drawing tests: an image at 2048, box-filtered 4 x 4, against the same at 512.</summary>
internal static class BoxFilter
{
    /// <summary>Each 512-grid texel's channel, with how far the 4 x 4 mean of <paramref name="large"/> is from <paramref name="small"/>, in levels.
    /// <paramref name="stride"/> is bytes per texel (1 for grey, 4 for RGBA); <paramref name="channels"/> how many of them to compare.</summary>
    public static IEnumerable<(double Diff, int X, int Y, int C)> Diffs(byte[] small, byte[] large, int stride, int channels)
    {
        for (var y = 0; y < 512; y++)
            for (var x = 0; x < 512; x++)
                for (var c = 0; c < channels; c++)
                {
                    var sum = 0;
                    for (var dy = 0; dy < 4; dy++)
                        for (var dx = 0; dx < 4; dx++) sum += large[((y * 4 + dy) * 2048 + x * 4 + dx) * stride + c];
                    yield return (Math.Abs(sum / 16.0 - small[(y * 512 + x) * stride + c]), x, y, c);
                }
    }
}
