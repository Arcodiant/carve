using System.Globalization;
using Patina.Graphs.Evaluation;
using Patina.Graphs.Imaging;
using Patina.Graphs.Nodes;
using Patina.Graphs.Nodes.Drawing;
using StbImageSharp;
using Xunit;

namespace Patina.Graphs.Tests;

/// <summary>
/// T-379's <c>rounded_rect</c> node: a filled one against the rounded-box distance worked by hand, radius 0 equal to
/// <c>path</c>'s M L L L Z, rotation 90 equal to the size swapped, the radius held to half the shorter side, the clip, the
/// same bytes at every tile size and cap, broken copies (turned about the image's centre, the radius doubled) that must
/// differ, every fault, and the bezel sample: its PNG equal to the graph, a key clipped by its rect, and the sample at
/// 2048 box-filtered 4 x 4 within 4 levels of the sample at 512.
/// </summary>
[Trait("Tier", "unit")]
public class RoundedRectNodeTests
{
    private static string F(double v) => v.ToString("R", CultureInfo.InvariantCulture);

    private static string Graph(string type, string parameters, int size) =>
        $$"""{ "version": 1, "size": {{size}}, "seed": 0, "nodes": { "m": { "type": "{{type}}", "params": { {{parameters}} } }, "o": { "type": "output", "inputs": { "in": "m" }, "params": { "role": "occlusion" } } } }""";

    private static byte[] Grey(string parameters, int size, int? tileSize = null, long? cap = null, string type = "rounded_rect")
    {
        var read = TexGraphFile.Read(Graph(type, parameters, size));
        Assert.True(read.Loaded, read.Error?.ToString());
        Assert.Empty(read.Faults);
        var rgba = OutputImage.Rgba8(new GraphEvaluator(read.Graph!), OutputRole.Occlusion, size, tileSize, cap);
        return [.. rgba.Where((_, i) => i % 4 == 0)];
    }

    private static List<string> Faults(string parameters)
    {
        var read = TexGraphFile.Read(Graph("rounded_rect", parameters, 64));
        Assert.True(read.Loaded, read.Error?.ToString());
        return [.. read.Faults.Select(f => f.Message)];
    }

    /// <summary>The same rectangle made by hand and drawn by the core, turned by <paramref name="rotation"/> about the centre of rect (default rect: the image's centre) by the core.</summary>
    private static float[] Reference(int size, double cu, double cv, double w, double h, double r, double coreRotation, bool pretend = false, double handRotation = 0, bool fill = true, double width = 0.01)
    {
        var points = new List<(double U, double V)>();
        double hw = w / 2, hh = h / 2;
        (double, double, double)[] corners = [(hw - r, -hh + r, -90), (hw - r, hh - r, 0), (-hw + r, hh - r, 90), (-hw + r, -hh + r, 180)];
        foreach (var (a, b, start) in corners) Flattening.Arc(points, cu + a, cv + b, r, r, 0, start, 90, size);
        if (handRotation != 0)
        {
            var (s, c) = ShapeNode.SinCos(handRotation * Math.PI / 180);
            points = [.. points.Select(p => (cu + (p.U - cu) * c - (p.V - cv) * s, cv + (p.U - cu) * s + (p.V - cv) * c))];
        }
        var tile = new Tile(PortKind.Grey, new TexelRect(0, 0, size, size));
        var parameters = new NodeParameters(new RoundedRectNode(), new Dictionary<string, ParamValue>());
        new DrawingCore([new Polyline(points, true)], new DrawingFrame(0, 0, 1, 1, width, !fill, fill, coreRotation), size)
            .Fill(new NodeEvaluation("t", size, 0, parameters, tile.Rect, new Dictionary<string, TileRead>(), new Dictionary<string, Tile> { ["out"] = tile }));
        return tile.Data;
    }

    private static double MeanDiff(byte[] a, float[] b) => Enumerable.Range(0, a.Length).Average(i => Math.Abs(a[i] / 255.0 - b[i]));

    private const string Filled = "\"fill\": \"fill\", \"centre\": [0.5, 0.5], \"size\": [0.5, 0.5], \"radius\": 0.1";

    [Fact]
    public void AFilledOneMatchesTheRoundedBoxDistanceWorkedByHand()
    {
        const int N = 256;
        var a = Grey(Filled, N);
        // Exact texels the hand work fixes: well inside, well outside, on a straight edge that falls on a texel boundary.
        Assert.Equal(255, a[128 * N + 128]);
        Assert.Equal(0, a[10 * N + 10]);
        Assert.Equal(255, a[128 * N + 191]);
        Assert.Equal(0, a[128 * N + 192]);
        // Elsewhere: the mean of 8 x 8 samples of the ramp on the exact signed distance of a box of half side 0.25, corner
        // radius 0.1, in texels. The corners are chords at most a quarter texel inside the true arc.
        double Box(double x, double y)
        {
            double qx = Math.Abs(x - 128) - (64 - 25.6), qy = Math.Abs(y - 128) - (64 - 25.6);
            return Math.Sqrt(Math.Pow(Math.Max(qx, 0), 2) + Math.Pow(Math.Max(qy, 0), 2)) + Math.Min(Math.Max(qx, qy), 0) - 25.6;
        }
        double worst = 0, total = 0;
        for (var y = 0; y < N; y++)
            for (var x = 0; x < N; x++)
            {
                double sum = 0;
                for (var j = 0; j < 8; j++)
                    for (var i = 0; i < 8; i++)
                        sum += Math.Clamp(0.5 - 8 * Box(x + (i + 0.5) / 8, y + (j + 0.5) / 8) / 1, 0, 1);
                var diff = Math.Abs(sum / 64 - a[y * N + x] / 255.0);
                worst = Math.Max(worst, diff);
                total += diff;
            }
        Assert.True(worst < 0.05 && total / (N * N) < 0.002, $"worst {worst}, mean {total / (N * N)}");
    }

    [Theory]
    [InlineData("stroke")]
    [InlineData("fill")]
    [InlineData("both")]
    public void RadiusZeroIsPathsRectangle(string fill)
    {
        var rect = Grey($"\"fill\": \"{fill}\", \"width\": 0.02, \"size\": [0.5, 0.25], \"centre\": [0.5, 0.5], \"radius\": 0", 64);
        var path = Grey($"\"fill\": \"{fill}\", \"width\": 0.02, \"d\": \"M 0.75 0.375 L 0.75 0.625 L 0.25 0.625 L 0.25 0.375 Z\"", 64, type: "path");
        Assert.Equal(path, rect);
    }

    [Theory]
    [InlineData("stroke")]
    [InlineData("fill")]
    public void Rotation90OfANonSquareOneIsItsSizeSwapped(string fill)
    {
        var common = $"\"fill\": \"{fill}\", \"width\": 0.02, \"centre\": [0.4, 0.55], \"radius\": 0.05, \"rect\": [0.1, 0.05, 0.95, 0.9], ";
        var turned = Grey(common + "\"size\": [0.5, 0.2], \"rotation\": 90", 128);
        var swapped = Grey(common + "\"size\": [0.2, 0.5]", 128);
        Assert.True(Enumerable.Range(0, turned.Length).All(i => Math.Abs(turned[i] - swapped[i]) <= 1));
    }

    [Fact]
    public void ARadiusPastHalfTheShorterSideIsHeldThere()
    {
        const string Rest = "\"size\": [0.5, 0.2], \"fill\": \"both\"";
        var held = Grey(Rest + ", \"radius\": 0.1", 64);
        Assert.Equal(held, Grey(Rest + ", \"radius\": 0.4", 64));
        Assert.Equal(held, Grey(Rest + ", \"radius\": 0.5", 64));
        Assert.NotEqual(held, Grey(Rest + ", \"radius\": 0.08", 64));
    }

    [Fact]
    public void RectClipsAndOnlyClips()
    {
        const int N = 64;
        var whole = Grey(Filled, N);
        var clipped = Grey(Filled + ", \"rect\": [0.5, 0, 1, 1]", N);
        for (var y = 0; y < N; y++)
            for (var x = 0; x < N; x++)
                Assert.Equal(x >= 32 ? whole[y * N + x] : (byte)0, clipped[y * N + x]);
    }

    [Fact]
    public void TheSameBytesAtEveryTileSizeAndCap()
    {
        const string P = "\"fill\": \"both\", \"width\": 0.02, \"centre\": [0.45, 0.55], \"size\": [0.6, 0.4], \"radius\": 0.08, \"rotation\": 30";
        var whole = Grey(P, 256);
        Assert.Equal(whole, Grey(P, 256, tileSize: 32));
        Assert.Equal(whole, Grey(P, 256, tileSize: 64, cap: 1 << 16));
    }

    [Theory]
    [InlineData("\"fill\": \"stroke\", \"width\": 0.012, \"centre\": [0.45, 0.55], \"size\": [0.6, 0.4], \"radius\": 0.08")]
    [InlineData("\"fill\": \"fill\", \"width\": 0.012, \"centre\": [0.45, 0.55], \"size\": [0.6, 0.4], \"radius\": 0.08")]
    [InlineData("\"fill\": \"stroke\", \"width\": 0.012, \"centre\": [0.45, 0.55], \"size\": [0.6, 0.4], \"radius\": 0.08, \"rotation\": 20")]
    [InlineData("\"fill\": \"stroke\", \"width\": 0.012, \"centre\": [0.45, 0.55], \"size\": [0.6, 0.4], \"radius\": 0.08, \"rect\": [0.1, 0.2, 0.85, 0.9]")]
    public void At2048BoxFilteredItAgreesWith512WithinFourLevels(string P)
    {
        var small = Grey(P, 512);
        var large = Grey(P, 2048);
        var worst = 0.0;
        (int, int, byte) at = default;
        for (var y = 0; y < 512; y++)
            for (var x = 0; x < 512; x++)
            {
                var sum = 0;
                for (var dy = 0; dy < 4; dy++)
                    for (var dx = 0; dx < 4; dx++) sum += large[(y * 4 + dy) * 2048 + x * 4 + dx];
                { var d = Math.Abs(sum / 16.0 - small[y * 512 + x]); if (d > worst) { worst = d; at = (x, y, small[y * 512 + x]); } }
            }
        Assert.True(worst <= 4, $"worst {worst} levels at {at}");
    }

    [Fact]
    public void RotationIsAboutItsOwnCentreAndTheRadiusIsRead()
    {
        const int N = 128;
        const string P = "\"fill\": \"fill\", \"centre\": [0.35, 0.6], \"size\": [0.4, 0.2], \"radius\": 0.05, \"rotation\": 25";
        var real = Grey(P, N);
        var right = Reference(N, 0.35, 0.6, 0.4, 0.2, 0.05, 0, handRotation: 25);
        Assert.True(MeanDiff(real, right) < 1e-4, "the node differs from the hand-turned reference");
        // Broken copies, each of which must differ from the real one.
        var aboutImageCentre = Reference(N, 0.35, 0.6, 0.4, 0.2, 0.05, 25);
        var radiusDoubled = Reference(N, 0.35, 0.6, 0.4, 0.2, 0.1, 0, handRotation: 25);
        Assert.True(MeanDiff(real, aboutImageCentre) > 0.01);
        Assert.True(MeanDiff(real, radiusDoubled) > 0.0005);
    }

    [Theory]
    [InlineData("\"rect\": [0.5, 0, 0.5, 1]", "with u0 < u1 and v0 < v1")]
    [InlineData("\"centre\": [0.5, 1.5]", "each from 0 to 1")]
    [InlineData("\"centre\": [0.5]", "must be a list of 2 numbers")]
    [InlineData("\"size\": [0.5, 1.5]", "each from 0 to 1")]
    [InlineData("\"size\": [0.5, 0.5, 0.5]", "must be a list of 2 numbers")]
    [InlineData("\"radius\": 0.6", "a number from 0 to 0.5")]
    [InlineData("\"radius\": -0.1", "a number from 0 to 0.5")]
    [InlineData("\"width\": 0.3", "a number from 0 to 0.25")]
    [InlineData("\"fill\": \"solid\"", "one of stroke, fill, both")]
    [InlineData("\"rotation\": 400", "a number from -360 to 360")]
    public void EveryFaultNamesTheNodeAndWhatIsWrong(string parameters, string expected)
    {
        var fault = Assert.Single(Faults(parameters));
        Assert.Contains("node 'm'", fault);
        Assert.Contains(expected, fault);
    }

    private static string SampleFile { get; } = Path.Combine(Samples.Folder, "bezel.texgraph");

    private static TextureGraph Sample()
    {
        var read = TexGraphFile.ReadFile(SampleFile);
        Assert.True(read.Loaded, read.Error?.ToString());
        Assert.Empty(read.Faults);
        return read.Graph!;
    }

    [Fact]
    public void TheBezelPngEqualsTheGraph()
    {
        var g = Sample();
        Assert.Equal(512, g.Size);
        var png = ImageResult.FromMemory(File.ReadAllBytes(Path.Combine(Samples.Folder, "bezel", "base_colour.png")), ColorComponents.RedGreenBlueAlpha);
        Assert.Equal((512, 512), (png.Width, png.Height));
        Assert.True(OutputImage.Rgba8(new GraphEvaluator(g), "base_colour", 512).AsSpan().SequenceEqual(png.Data),
            "bezel/base_colour.png differs from the graph; run tools/Patina.SampleGraphs");
    }

    [Fact]
    public void TheTurnedKeyIsClippedAtItsRectsBottomEdge()
    {
        var rgba = OutputImage.Rgba8(new GraphEvaluator(Sample()), "base_colour", 512);
        int At(double u, double v) => rgba[((int)(v * 512) * 512 + (int)(u * 512)) * 4];
        // Below v = 0.84 the turned key (u 0.6) is the panel's dark; the untouched key beside it (u 0.4) runs on to 0.855.
        Assert.Equal(0x20, At(0.6, 0.845));
        Assert.True(At(0.4, 0.845) > 0x40);
        Assert.True(At(0.6, 0.8) > 0x40);
    }

    [Fact]
    public void TheBezelAt2048BoxFilteredAgreesWith512WithinFourLevels()
    {
        var evaluator = new GraphEvaluator(Sample());
        var small = OutputImage.Rgba8(evaluator, "base_colour", 512);
        var large = OutputImage.Rgba8(evaluator, "base_colour", 2048);
        var worst = 0.0;
        for (var y = 0; y < 512; y++)
            for (var x = 0; x < 512; x++)
                for (var c = 0; c < 3; c++)
                {
                    var sum = 0;
                    for (var dy = 0; dy < 4; dy++)
                        for (var dx = 0; dx < 4; dx++) sum += large[((y * 4 + dy) * 2048 + x * 4 + dx) * 4 + c];
                    worst = Math.Max(worst, Math.Abs(sum / 16.0 - small[(y * 512 + x) * 4 + c]));
                }
        Assert.True(worst <= 4, $"worst {worst} levels");
    }
}
