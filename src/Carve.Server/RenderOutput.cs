using ModelContextProtocol.Protocol;
using static Carve.Server.MeshToolSupport;

namespace Carve.Server;

/// <summary>
/// T-398: what <c>render</c> and <c>render_glb</c> share about a frame's size and where it goes. A frame of 256, 512 or 1024
/// is answered inline as before; 2048 and 4096 need <c>output</c>, a <c>.png</c> path the frame is written to at full size,
/// and the answer then shows it scaled down by size / 1024, each frame or tile at 1024 (each inline pixel the mean of a 2x2 or 4x4 block). With <c>output</c>
/// at 1024 or less the file holds the very PNG the answer shows. A sheet or a comparison takes tiles of at most 2048.
/// </summary>
internal static class RenderOutput
{
    /// <summary>The largest size answered inline at full size; a larger frame is shown scaled down to it.</summary>
    public const int InlineMax = 1024;

    /// <summary>The largest tile of a sheet (views) or a comparison (compare): six tiles at 2048 are 6146 x 4098.</summary>
    public const int MaxTile = 2048;

    /// <summary>The words that list the sizes, as the errors give them.</summary>
    public const string SizeList = "256, 512, 1024, 2048 or 4096";

    public const string ArgumentText =
        "A .png path to write the frame to, at full size, resolved as export's paths are (relative to the working directory; missing folders are made, a file there is replaced). Needed above size 1024; the answer then shows the image scaled down by size / 1024, each frame or tile at 1024.";

    /// <summary>The problem with <paramref name="size"/>, given whether an output was given, or null.</summary>
    public static string? SizeProblem(double size, bool output)
    {
        if (!RenderComposition.AllSizes.Any(s => s == size))
        {
            return $"size: {RenderTool.Join([size])} is not a size; use {SizeList}";
        }

        return size > InlineMax && !output
            ? $"size: {RenderTool.Join([size])} is above {InlineMax}, the largest render answers inline; give output, a .png path, to write it to a file (the answer shows each frame or tile scaled down to {InlineMax})"
            : null;
    }

    /// <summary>The problem with a sheet's or comparison's tile size, or null; a size that is no size at all is <see cref="SizeProblem"/>'s.</summary>
    public static string? TileProblem(string what, double size) =>
        RenderComposition.AllSizes.Any(s => s == size) && size > MaxTile ? $"{what}: size {RenderTool.Join([size])} is above {MaxTile}, the largest tile of a sheet or a comparison; use a size of {MaxTile} or less" : null;

    /// <summary>
    /// <paramref name="output"/> resolved, or null with the problem added (in the words export's path errors use, under
    /// <c>output:</c>); null with nothing added when no output was given.
    /// </summary>
    public static ToolPath? Resolve(string tool, string? output, string? baseDirectory, List<string> problems)
    {
        if (output is null) return null;
        var path = ToolPaths.Resolve(tool, output, ".png", out var error, baseDirectory);
        if (path is null && string.IsNullOrWhiteSpace(output))
        {
            problems.Add("output: the path is empty; give a file path ending in .png, or leave output out");
        }
        else if (path is null)
        {
            var head = $"{tool}: path ";
            problems.Add("output: " + (error!.StartsWith(head, StringComparison.Ordinal) ? error[head.Length..] : error[(tool.Length + 2)..]));
        }

        return path;
    }

    /// <summary>
    /// The answer for one composed image: written to <paramref name="output"/> at full size when given, and shown inline,
    /// scaled down by <c>size / 1024</c> when <paramref name="size"/> is above 1024. The caption gains a line saying where
    /// the PNG went and at what size. A failed write is a tool error naming the path.
    /// </summary>
    public static CallToolResult Answer(string tool, byte[] rgba, int width, int height, int size, ToolPath? output, string caption)
    {
        var full = RenderTool.EncodePng(rgba, width, height);
        if (output is not null)
        {
            if (!ToolPaths.Write(tool, output, full, out var replaced, out var error))
            {
                return Error(error!);
            }

            caption += $"\nwritten {width}x{height}: {output.Written(replaced)}";
        }

        var shown = full;
        if (size > InlineMax)
        {
            var (small, w, h) = Shrink(rgba, width, height, size / InlineMax);
            shown = RenderTool.EncodePng(small, w, h);
            caption += $"; shown here scaled down to {w}x{h}";
        }

        return new CallToolResult
        {
            Content =
            [
                ImageContentBlock.FromBytes(shown, "image/png"),
                new TextContentBlock { Text = caption },
            ],
        };
    }

    /// <summary>
    /// RGBA scaled down by a whole <paramref name="factor"/>: each pixel the rounded mean, per channel, of the block of
    /// <paramref name="factor"/> x <paramref name="factor"/> it covers, or of the part of it inside the image at a right or
    /// bottom edge (a sheet's width is not always a multiple of the factor).
    /// </summary>
    public static (byte[] Pixels, int Width, int Height) Shrink(byte[] rgba, int width, int height, int factor)
    {
        var w = (width + factor - 1) / factor;
        var h = (height + factor - 1) / factor;
        var small = new byte[w * h * 4];
        Parallel.For(0, h, y =>
        {
            Span<int> sum = stackalloc int[4];
            for (var x = 0; x < w; x++)
            {
                sum.Clear();
                var count = 0;
                for (var sy = y * factor; sy < Math.Min(height, (y + 1) * factor); sy++)
                {
                    for (var sx = x * factor; sx < Math.Min(width, (x + 1) * factor); sx++)
                    {
                        var at = (sy * width + sx) * 4;
                        for (var c = 0; c < 4; c++) sum[c] += rgba[at + c];
                        count++;
                    }
                }

                var to = (y * w + x) * 4;
                for (var c = 0; c < 4; c++) small[to + c] = (byte)((sum[c] + count / 2) / count);
            }
        });
        return (small, w, h);
    }
}
