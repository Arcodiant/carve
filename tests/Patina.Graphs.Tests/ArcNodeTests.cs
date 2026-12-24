using System.Globalization;
using Patina.Graphs.Evaluation;
using Patina.Graphs.Imaging;
using StbImageSharp;
using Xunit;

namespace Patina.Graphs.Tests;

/// <summary>
/// T-378's <c>arc</c> node: a whole circle against texels worked from its distance, a half ellipse and tilt against points
/// worked by hand, tilt 90 as the radii swapped, a negative sweep as the start moved, the clip, the same bytes at every tile
/// and size, broken copies (tilt the wrong way, the sweep from 3 o'clock with v up) that must fail, every fault, and the
/// ringed-planet sample: its PNG equal to the graph and its ring behind the planet at the back and over it at the front.
/// </summary>
[Trait("Tier", "unit")]
public class ArcNodeTests
{
    private static string Graph(string p, string type, int size) =>
        $$"""{ "version": 1, "size": {{size}}, "seed": 0, "nodes": { "a": { "type": "{{type}}", "params": { {{p}} } }, "o": { "type": "output", "inputs": { "in": "a" }, "params": { "role": "occlusion" } } } }""";

    private static TextureGraph Read(string p, int size, string type = "arc")
    {
        var read = TexGraphFile.Read(Graph(p, type, size));
        Assert.True(read.Loaded, read.Error?.ToString());
        Assert.Empty(read.Faults);
        return read.Graph!;
    }

    private static byte[] Grey(string p, int size, int? tileSize = null, long? cap = null, string type = "arc")
    {
        var rgba = OutputImage.Rgba8(new GraphEvaluator(Read(p, size, type)), OutputRole.Occlusion, size, tileSize, cap);
        return [.. rgba.Where((_, i) => i % 4 == 0)];
    }

    private static List<string> Faults(string p)
    {
        var read = TexGraphFile.Read(Graph(p, "arc", 64));
        Assert.True(read.Loaded, read.Error?.ToString());
        return [.. read.Faults.Select(f => f.Message)];
    }

    private static string F(double v) => v.ToString("R", CultureInfo.InvariantCulture);

    private static int Differing(byte[] a, byte[] b, int tolerance = 0) => a.Zip(b).Count(p => Math.Abs(p.First - p.Second) > tolerance);

    /// <summary>The same ellipse arc as <c>path</c> lines, points worked here: tilt clockwise as seen, angles from +u toward +v.</summary>
    private static byte[] ByHand(double cu, double cv, double ru, double rv, double tilt, double start, double sweep, int size, string extra = "")
    {
        var t = tilt * Math.PI / 180;
        var points = Enumerable.Range(0, 241).Select(k =>
        {
            var a = (start + sweep * k / 240) * Math.PI / 180;
            double x = ru * Math.Cos(a), y = rv * Math.Sin(a);
            return $"{(cu + x * Math.Cos(t) - y * Math.Sin(t)).ToString("F5", CultureInfo.InvariantCulture)} {(cv + x * Math.Sin(t) + y * Math.Cos(t)).ToString("F5", CultureInfo.InvariantCulture)}";
        });
        return Grey($"\"d\": \"M {string.Join(" L ", points)}\", \"width\": 0.02{extra}", size, type: "path");
    }

    [Fact]
    public void AWholeCircleIsTheTexelsWorkedFromTheirDistance()
    {
        const int n = 64;
        const double r = 0.3, w = 0.04;
        var g = Grey($"\"radii\": [{r}, {r}], \"width\": {w}", n);
        var near = 0;
        for (var y = 0; y < n; y++)
            for (var x = 0; x < n; x++)
            {
                var d = Math.Abs(Math.Sqrt(Math.Pow(x + 0.5 - n / 2.0, 2) + Math.Pow(y + 0.5 - n / 2.0, 2)) - r * n);   // texels off the circle
                var hw = w * n / 2;
                if (d < hw - 1) Assert.Equal(255, g[y * n + x]);
                else if (d > hw + 1) Assert.Equal(0, g[y * n + x]);
                else { near++; Assert.InRange(g[y * n + x], 255 * Math.Clamp(0.05 + hw - d, 0, 1) - 3, 255 * Math.Clamp(0.95 + hw - d, 0, 1) + 3); }
            }
        Assert.True(near > 50);
    }

    [Fact]
    public void AHalfEllipseIsItsPointsWorkedByHand()
    {
        var node = Grey("\"centre\": [0.45, 0.55], \"radii\": [0.35, 0.15], \"tilt\": 20, \"start\": 200, \"sweep\": 180, \"width\": 0.02", 128);
        var hand = ByHand(0.45, 0.55, 0.35, 0.15, 20, 200, 180, 128);
        Assert.Contains(hand, b => b == 255);
        Assert.True(Differing(node, hand, 12) < 6, "the arc differs from its hand-worked points");
    }

    [Fact]
    public void AHalfEllipseEqualsPathsAForTheSameArc()
    {
        // T-378's scope: arc equals path's A drawing the same half ellipse; A with its sweep flag flipped (the other half,
        // the broken copy of an angle sense) must differ.
        double cu = 0.45, cv = 0.55, ru = 0.35, rv = 0.15, tilt = 20 * Math.PI / 180;
        (double U, double V) At(double degrees)
        {
            double a = degrees * Math.PI / 180, x = ru * Math.Cos(a), y = rv * Math.Sin(a);
            return (cu + x * Math.Cos(tilt) - y * Math.Sin(tilt), cv + x * Math.Sin(tilt) + y * Math.Cos(tilt));
        }
        var (from, to) = (At(200), At(380));
        string A(int sweep) => $"\"d\": \"M {F(from.U)} {F(from.V)} A {F(ru)} {F(rv)} 20 0 {sweep} {F(to.U)} {F(to.V)}\", \"width\": 0.02";
        var node = Grey("\"centre\": [0.45, 0.55], \"radii\": [0.35, 0.15], \"tilt\": 20, \"start\": 200, \"sweep\": 180, \"width\": 0.02", 128);
        Assert.Equal(0, Differing(node, Grey(A(1), 128, type: "path"), 1));
        Assert.True(Differing(node, Grey(A(0), 128, type: "path"), 12) > 200, "the other half must differ");
    }

    [Fact]
    public void TiltTurnsClockwiseAsSeenAndTheWrongSenseFails()
    {
        const string p = "\"radii\": [0.4, 0.1], \"width\": 0.02";
        var node = Grey(p + ", \"tilt\": 30", 128);
        Assert.True(Differing(node, ByHand(0.5, 0.5, 0.4, 0.1, 30, 0, 360, 128), 12) < 6);
        Assert.True(Differing(node, ByHand(0.5, 0.5, 0.4, 0.1, -30, 0, 360, 128), 12) > 200, "the broken copy (tilt the other way) must differ");
        // Clockwise as seen with v down: the right end of the major axis (0.846, 0.7) dips below the centre line.
        Assert.True(node[89 * 128 + 108] > 0 && node[38 * 128 + 108] == 0);
    }

    [Fact]
    public void TheSweepRunsFromPlusUTowardPlusVWithVDown()
    {
        var g = Grey("\"radii\": [0.3, 0.3], \"start\": 0, \"sweep\": 90, \"width\": 0.02", 64);
        for (var y = 0; y < 64; y++)
            for (var x = 0; x < 64; x++)
                if (g[y * 64 + x] > 0) { Assert.True(x >= 31 && y >= 31, $"({x}, {y}) lies outside the lower-right quadrant (v down)"); }
        Assert.True(g[(32 + 19) * 64 + 32] > 0 || g[(32 + 19) * 64 + 31] > 0, "the end of the sweep (6 o'clock) is missing"); // (0.5, 0.8) -> v texel 51
        Assert.True(g[32 * 64 + 32 + 19] > 0 || g[31 * 64 + 32 + 19] > 0, "the start of the sweep (3 o'clock) is missing");
        // A broken copy that took v up draws the upper-right quadrant instead.
        var broken = ByHand(0.5, 0.5, 0.3, 0.3, 0, 0, -90, 64);
        Assert.True(Differing(g, broken, 40) > 30);
    }

    [Fact]
    public void Tilt90IsTheRadiiSwapped()
    {
        var turned = Grey("\"radii\": [0.4, 0.15], \"tilt\": 90, \"width\": 0.02", 128);
        var swapped = Grey("\"radii\": [0.15, 0.4], \"width\": 0.02", 128);
        Assert.Contains(swapped, b => b > 0 && b < 255);
        Assert.True(Differing(turned, swapped, 3) < 4);
        Assert.True(Differing(turned, Grey("\"radii\": [0.4, 0.15], \"width\": 0.02", 128), 3) > 100);
    }

    [Fact]
    public void ANegativeSweepIsTheStartMovedAndTheSweepTurnedPositive()
    {
        var negative = Grey("\"radii\": [0.35, 0.2], \"tilt\": 10, \"start\": 30, \"sweep\": -100, \"width\": 0.02", 128);
        var positive = Grey("\"radii\": [0.35, 0.2], \"tilt\": 10, \"start\": -70, \"sweep\": 100, \"width\": 0.02", 128);
        Assert.Contains(positive, b => b > 0 && b < 255);
        Assert.True(Differing(negative, positive, 2) < 4);
    }

    [Fact]
    public void RectClipsAndNothingWraps()
    {
        var g = Grey("\"radii\": [0.45, 0.45], \"width\": 0.03, \"fill\": \"both\", \"rect\": [0.5, 0.25, 1, 0.75]", 64);
        for (var y = 0; y < 64; y++)
            for (var x = 0; x < 64; x++)
                if (x < 32 || y < 16 || y >= 48) Assert.Equal(0, g[y * 64 + x]);
        Assert.Equal(255, g[32 * 64 + 40]);
        Assert.True(g[32 * 64 + 50] == 255 && g[32 * 64 + 32] == 255);
    }

    [Fact]
    public void FillOnAnOpenArcFillsTheChordsSegment()
    {
        var g = Grey("\"radii\": [0.4, 0.4], \"start\": 0, \"sweep\": 180, \"fill\": \"fill\"", 64);   // the lower half disc
        Assert.Equal(255, g[40 * 64 + 32]);
        Assert.Equal(0, g[24 * 64 + 32]);
    }

    [Fact]
    public void TheSameBytesAtEveryTileSizeAndCap()
    {
        const string p = "\"centre\": [0.45, 0.5], \"radii\": [0.4, 0.2], \"tilt\": -25, \"start\": 40, \"sweep\": 250, \"width\": 0.01, \"fill\": \"both\", \"rotation\": 17, \"rect\": [0.05, 0.1, 0.95, 0.8]";
        var whole = Grey(p, 256, tileSize: 256);
        Assert.Contains(whole, b => b > 0 && b < 255);
        foreach (var side in new[] { 16, 64, 128 })
            foreach (var cap in new[] { 0L, GraphEvaluator.DefaultCacheBytes })
                Assert.Equal(whole, Grey(p, 256, side, cap));
    }

    [Theory]
    [InlineData("\"radii\": [0.42, 0.12], \"tilt\": -15, \"start\": 180, \"sweep\": 180, \"width\": 0.012")]
    [InlineData("\"radii\": [0.22, 0.22], \"fill\": \"fill\"")]
    [InlineData("\"radii\": [0.3, 0.2], \"tilt\": 33, \"start\": 10, \"sweep\": -200, \"width\": 0.02, \"fill\": \"both\", \"rect\": [0.2, 0.2, 0.9, 0.8]")]
    public void At2048BoxFilteredItAgreesWith512WithinFourLevels(string p)
    {
        var small = Grey(p, 512);
        var large = Grey(p, 2048);
        var worst = BoxFilter.Diffs(small, large, 1, 1).Max(d => d.Diff);
        Assert.True(worst <= 4, $"the worst texel is {worst} levels off");
    }

    [Theory]
    [InlineData("\"radii\": [0, 0.2]", "parameter 'radii': is [0, 0.2], but both radii must be above 0")]
    [InlineData("\"radii\": [0.2, 0]", "both radii must be above 0")]
    [InlineData("\"radii\": [0.2, 1.5]", "each from 0 to 1")]
    [InlineData("\"radii\": [0.2]", "must be a list of 2 numbers")]
    [InlineData("\"centre\": [0.5, 2]", "each from 0 to 1")]
    [InlineData("\"sweep\": 0, \"fill\": \"fill\"", "parameter 'sweep': is 0, which has no area to fill")]
    [InlineData("\"sweep\": 0, \"fill\": \"both\"", "no area to fill")]
    [InlineData("\"sweep\": 400", "a number from -360 to 360")]
    [InlineData("\"tilt\": 400", "a number from -360 to 360")]
    [InlineData("\"rect\": [0.5, 0, 0.5, 1]", "with u0 < u1 and v0 < v1")]
    [InlineData("\"width\": 0.3", "a number from 0 to 0.25")]
    [InlineData("\"fill\": \"solid\"", "one of stroke, fill, both")]
    public void EveryFaultNamesTheNodeAndWhatIsWrong(string p, string expected)
    {
        var fault = Assert.Single(Faults(p));
        Assert.Contains("node 'a'", fault);
        Assert.Contains(expected, fault);
    }

    [Fact]
    public void AZeroSweepStrokeIsNotAFault() => Assert.Empty(Faults("\"sweep\": 0"));

    // ---- ringed-planet ----

    private static string SampleFile { get; } = Path.Combine(Samples.Folder, "ringed-planet.texgraph");

    [Fact]
    public void TheRingedPlanetPngEqualsTheGraph()
    {
        var read = TexGraphFile.ReadFile(SampleFile);
        Assert.True(read.Loaded, read.Error?.ToString());
        Assert.Empty(read.Faults);
        Assert.Equal(512, read.Graph!.Size);
        var png = ImageResult.FromMemory(File.ReadAllBytes(Path.Combine(Samples.Folder, "ringed-planet", "base_colour.png")), ColorComponents.RedGreenBlueAlpha);
        Assert.True(OutputImage.Rgba8(new GraphEvaluator(read.Graph!), "base_colour", 512).AsSpan().SequenceEqual(png.Data),
            "ringed-planet/base_colour.png differs from the graph; run tools/Patina.SampleGraphs");
    }

    [Fact]
    public void TheRingsBackHalfIsAbsentOverThePlanetAndItsFrontHalfIsPresent()
    {
        var read = TexGraphFile.ReadFile(SampleFile);
        var rgba = OutputImage.Rgba8(new GraphEvaluator(read.Graph!), "base_colour", 512);
        int[] At(double u, double v) { var i = ((int)(v * 512) * 512 + (int)(u * 512)) * 4; return [rgba[i], rgba[i + 1], rgba[i + 2]]; }
        // The ring's points worked by hand: rx 0.42, ry 0.12, tilt -15 (counter-clockwise as seen), centre (0.5, 0.5).
        (double U, double V) Point(double deg)
        {
            double a = deg * Math.PI / 180, t = -15 * Math.PI / 180, x = 0.42 * Math.Cos(a), y = 0.12 * Math.Sin(a);
            return (0.5 + x * Math.Cos(t) - y * Math.Sin(t), 0.5 + x * Math.Sin(t) + y * Math.Cos(t));
        }
        var planet = At(0.5, 0.45);
        var space = At(0.02, 0.02);
        var back = Point(270);   // the back half's middle, inside the planet's disc
        var front = Point(90);   // the front half's middle, inside the disc too
        Assert.True(double.Hypot(back.U - 0.5, back.V - 0.5) < 0.22 && double.Hypot(front.U - 0.5, front.V - 0.5) < 0.22);
        Assert.Equal(planet, At(back.U, back.V));
        Assert.NotEqual(planet, At(front.U, front.V));
        Assert.True(At(front.U, front.V)[0] > planet[0] + 40);
        // Outside the disc both halves show.
        Assert.NotEqual(space, At(Point(180).U, Point(180).V));
        Assert.NotEqual(space, At(Point(0).U, Point(0).V));
    }
}
