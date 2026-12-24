using System.Globalization;
using Patina.Graphs.Evaluation;
using Patina.Graphs.Imaging;
using Patina.Graphs.Nodes.Drawing;
using StbImageSharp;
using Xunit;

namespace Patina.Graphs.Tests;

/// <summary>
/// T-377's curves in <c>path</c>: C S Q T A worked by hand (collinear controls equal to the line, a quarter circle against
/// its distance, the four arc flag pairs, S and T against C and Q written out, relative against absolute), tile-size
/// invariance, every new fault, broken copies shown failing the same checks, and the orbits sample: its PNG equal to the
/// graph and its masks at 2048 box-filtered 4 x 4 within 4 levels of 512 (RV-68; base_colour is held only to its PNG).
/// </summary>
[Trait("Tier", "unit")]
public class PathCurvesTests(ITestOutputHelper output)
{
    private static List<(double U, double V)> Points(string d, int size = 256)
    {
        var mark = PathData.Parse(d, size, out var fault);
        Assert.Null(fault);
        return Assert.Single(mark!).Points.ToList();
    }

    private static void AssertSame(List<(double U, double V)> a, List<(double U, double V)> b)
    {
        Assert.Equal(a.Count, b.Count);
        for (var i = 0; i < a.Count; i++)
        {
            Assert.InRange(Math.Abs(a[i].U - b[i].U), 0, 1e-9);
            Assert.InRange(Math.Abs(a[i].V - b[i].V), 0, 1e-9);
        }
    }

    private static string Graph(string pathParams, int size) =>
        $$"""{ "version": 1, "size": {{size}}, "seed": 0, "nodes": { "p": { "type": "path", "params": { {{pathParams}} } }, "o": { "type": "output", "inputs": { "in": "p" }, "params": { "role": "occlusion" } } } }""";

    private static byte[] Grey(string pathParams, int size, int? tileSize = null, long? cap = null)
    {
        var read = TexGraphFile.Read(Graph(pathParams, size));
        Assert.True(read.Loaded && read.Faults.Count == 0, read.Error?.ToString());
        var rgba = OutputImage.Rgba8(new GraphEvaluator(read.Graph!), OutputRole.Occlusion, size, tileSize, cap);
        return [.. rgba.Where((_, i) => i % 4 == 0)];
    }

    [Fact]
    public void ABezierWithCollinearControlsIsTheStraightLine()
    {
        const string rect = "\"width\": 0.02, \"rect\": [0.05, 0.05, 0.95, 0.95]";
        var line = Grey($"\"d\": \"M 0.1 0.2 L 0.7 0.8\", {rect}", 128);
        Assert.Equal(line, Grey($"\"d\": \"M 0.1 0.2 C 0.3 0.4 0.5 0.6 0.7 0.8\", {rect}", 128));
        Assert.Equal(line, Grey($"\"d\": \"M 0.1 0.2 Q 0.4 0.5 0.7 0.8\", {rect}", 128));
    }

    [Fact]
    public void AQuarterCircleByATextelsFollowTheCirclesDistance()
    {
        // Centre (0.5, 0.5), radius 0.2, from angle 0 (u = 0.7) a quarter turn clockwise as seen to v = 0.7, clipped to
        // the lower right quadrant. A texel's coverage is the mean of 8 x 8 samples of a ramp an eighth of a texel wide.
        const int N = 256;
        const double w = 0.02 * N, r = 0.2 * N;
        var grey = Grey("\"d\": \"M 0.7 0.5 A 0.2 0.2 0 0 1 0.5 0.7\", \"width\": 0.02, \"rect\": [0.5, 0.5, 1, 1]", N);
        var worst = 0.0;
        var tested = 0;
        for (var y = N / 2; y < N; y++)
            for (var x = N / 2; x < N; x++)
            {
                double px = x + 0.5 - N / 2.0, py = y + 0.5 - N / 2.0;
                var angle = Math.Atan2(py, px) * 180 / Math.PI;
                if (angle < 10 || angle > 80) continue;
                // The mean of 8 x 8 samples, each at an eighth of a texel: clamp(0.5 + (w/2 - d) * 8).
                double want = 0;
                for (var i = 0; i < 8; i++)
                    for (var j = 0; j < 8; j++)
                    {
                        double sx = px + (i - 3.5) / 8, sy = py + (j - 3.5) / 8;
                        want += Math.Clamp(0.5 + (w / 2 - Math.Abs(Math.Sqrt(sx * sx + sy * sy) - r)) * 8, 0, 1) / 64 * 255;
                    }
                worst = Math.Max(worst, Math.Abs(grey[y * N + x] - want));
                tested++;
            }
        output.WriteLine($"quarter circle: worst {worst:F1} levels over {tested} texels");
        Assert.True(worst <= WorstAllowed, $"worst {worst:F1} levels");
    }

    private const double WorstAllowed = 4;

    // Chord (0.3, 0.5) to (0.7, 0.5), radius 0.25: the centres lie at v = 0.5 -/+ 0.15.
    [Theory]
    [InlineData(0, 0, 0.5, 0.6)]   // small, counter-clockwise as seen: bulges down
    [InlineData(0, 1, 0.4, 0.5)]   // small, clockwise: bulges up
    [InlineData(1, 0, 0.5, 0.9)]   // large, counter-clockwise: round the bottom
    [InlineData(1, 1, 0.1, 0.5)]   // large, clockwise: round the top
    public void EachLargeArcAndSweepPairDrawsTheArcOnItsSide(int large, int sweep, double top, double bottom)
    {
        var p = Points($"M 0.3 0.5 A 0.25 0.25 0 {large} {sweep} 0.7 0.5");
        Assert.Equal((0.3, 0.5), p[0]);
        Assert.Equal((0.7, 0.5), p[^1]);
        Assert.InRange(p.Min(q => q.V), top - 2e-3, top + 2e-3);
        Assert.InRange(p.Max(q => q.V), bottom - 2e-3, bottom + 2e-3);
        // Every point is on the circle about the centre the pair selects.
        var cv = (large == sweep) ? 0.35 : 0.65;
        Assert.All(p, q => Assert.InRange(Math.Sqrt(Math.Pow(q.U - 0.5, 2) + Math.Pow(q.V - cv, 2)), 0.25 - 1e-9, 0.25 + 1e-9));
    }

    /// <summary>An ellipse turned 30 degrees, made of two arcs between the ends of its major axis: its extent in u.</summary>
    private static (double Min, double Max) EllipseExtent(string rotation)
    {
        const double rx = 0.3, ry = 0.1, phi = 30 * Math.PI / 180;
        double a = 0.5 + rx * Math.Cos(phi), b = 0.5 + rx * Math.Sin(phi), c = 0.5 - rx * Math.Cos(phi), d = 0.5 - rx * Math.Sin(phi);
        var p = Points(string.Create(CultureInfo.InvariantCulture, $"M {a} {b} A {rx} {ry} {rotation} 0 1 {c} {d} A {rx} {ry} {rotation} 0 1 {a} {b}"));
        return (p.Min(q => q.U), p.Max(q => q.U));
    }

    [Fact]
    public void TheRotationIsInDegreesAndTheEllipseIsTheOneByHand()
    {
        var half = Math.Sqrt(Math.Pow(0.3 * Math.Cos(Math.PI / 6), 2) + Math.Pow(0.1 * Math.Sin(Math.PI / 6), 2));
        var (min, max) = EllipseExtent("30");
        Assert.InRange(min, 0.5 - half - 1e-3, 0.5 - half + 1e-3);
        Assert.InRange(max, 0.5 + half - 1e-3, 0.5 + half + 1e-3);
    }

    [Fact]
    public void RadiiTooSmallAreScaledUpToHalfTheChord()
    {
        var p = Points("M 0.3 0.5 A 0.01 0.01 0 0 1 0.7 0.5");
        Assert.InRange(p.Min(q => q.V), 0.3 - 1e-3, 0.3 + 1e-3);   // a half circle of radius 0.2, clockwise: over the top
        Assert.Equal((0.7, 0.5), p[^1]);
    }

    [Fact]
    public void AZeroRadiusArcIsAStraightLineAndEqualEndsDrawNothing()
    {
        Assert.Equal([(0.3, 0.5), (0.7, 0.6)], Points("M 0.3 0.5 A 0 0.2 0 0 1 0.7 0.6"));
        Assert.Equal([(0.3, 0.5)], Points("M 0.3 0.5 A 0.2 0.2 0 0 1 0.3 0.5"));
    }

    [Fact]
    public void SAndTReflectTheLastControlPointAndEqualCAndQWrittenOut()
    {
        AssertSame(Points("M 0.1 0.5 C 0.2 0.1 0.4 0.1 0.5 0.5 S 0.8 0.9 0.9 0.5"),
            Points("M 0.1 0.5 C 0.2 0.1 0.4 0.1 0.5 0.5 C 0.6 0.9 0.8 0.9 0.9 0.5"));
        AssertSame(Points("M 0.1 0.5 Q 0.3 0.1 0.5 0.5 T 0.9 0.5 T 0.5 0.1"),
            Points("M 0.1 0.5 Q 0.3 0.1 0.5 0.5 Q 0.7 0.9 0.9 0.5 Q 1.1 0.1 0.5 0.1"));
        // With no curve before it, S and T start their curve at the pen.
        AssertSame(Points("M 0.1 0.5 L 0.2 0.5 S 0.5 0.1 0.9 0.5"), Points("M 0.1 0.5 L 0.2 0.5 C 0.2 0.5 0.5 0.1 0.9 0.5"));
        AssertSame(Points("M 0.1 0.5 L 0.2 0.5 T 0.9 0.5"), Points("M 0.1 0.5 L 0.2 0.5 Q 0.2 0.5 0.9 0.5"));
        // S after Q does not reflect (only a C or S before it counts), and a T after C likewise.
        AssertSame(Points("M 0.1 0.5 Q 0.3 0.1 0.5 0.5 S 0.8 0.9 0.9 0.5"), Points("M 0.1 0.5 Q 0.3 0.1 0.5 0.5 C 0.5 0.5 0.8 0.9 0.9 0.5"));
    }

    [Fact]
    public void RelativeFormsEqualAbsoluteAndRepeatsAreImplicit()
    {
        AssertSame(Points("M 0.1 0.5 C 0.2 0.1 0.4 0.1 0.5 0.5 S 0.8 0.9 0.9 0.5 Q 0.8 0.3 0.7 0.5 T 0.6 0.6 A 0.1 0.2 20 0 1 0.4 0.6"),
            Points("m 0.1 0.5 c 0.1 -0.4 0.3 -0.4 0.4 0 s 0.3 0.4 0.4 0 q -0.1 -0.2 -0.2 0 t -0.1 0.1 a 0.1 0.2 20 0 1 -0.2 0"));
        AssertSame(Points("M 0.1 0.5 C 0.2 0.1 0.4 0.1 0.5 0.5 C 0.6 0.9 0.8 0.9 0.9 0.5"),
            Points("M 0.1 0.5 C 0.2 0.1 0.4 0.1 0.5 0.5 0.6 0.9 0.8 0.9 0.9 0.5"));
        AssertSame(Points("M 0.1 0.5 A 0.1 0.1 0 0 1 0.3 0.5 A 0.1 0.1 0 0 1 0.5 0.5"), Points("M 0.1 0.5 A 0.1 0.1 0 0 1 0.3 0.5 0.1 0.1 0 0 1 0.5 0.5"));
    }

    [Fact]
    public void ACurveAfterZStartsAtTheRunsStart()
    {
        var mark = PathData.Parse("M 0.2 0.2 L 0.4 0.2 Z Q 0.5 0.5 0.2 0.6", 256, out _)!;
        Assert.Equal(2, mark.Count);
        var p = mark[1].Points;
        Assert.Equal((0.2, 0.2), p[0]);
        Assert.Equal((0.2, 0.6), p[^1]);
    }

    [Fact]
    public void TheSameBytesAtEveryTileSizeAndCapWithCurves()
    {
        const string p = "\"d\": \"M 0.1 0.5 C 0.2 0.1 0.4 0.1 0.5 0.5 S 0.8 0.9 0.9 0.5 Q 0.8 0.2 0.6 0.3 T 0.3 0.3 A 0.2 0.1 25 1 1 0.2 0.8\", \"fill\": \"both\", \"width\": 0.01, \"rotation\": 11, \"rect\": [0.05, 0.1, 0.95, 0.9]";
        var whole = Grey(p, 256, tileSize: 256);
        Assert.Contains(whole, b => b > 0 && b < 255);
        foreach (var side in new[] { 16, 64, 128 })
            foreach (var cap in new[] { 0L, GraphEvaluator.DefaultCacheBytes })
                Assert.Equal(whole, Grey(p, 256, side, cap));
    }

    [Fact]
    public void ABezierIsWithinTheFlatteningToleranceAtAnySize()
    {
        foreach (var size in new[] { 64, 512 })
        {
            var p = Points("M 0.1 0.9 C 0.1 0.1 0.9 0.1 0.9 0.9", size);
            // Every chord's middle lies within the tolerance of the curve (checked against a fine sampling of it).
            double Dist(double u, double v) => Enumerable.Range(0, 200001).Min(k =>
            {
                double t = k / 200000.0, m = 1 - t;
                var cu = m * m * m * 0.1 + 3 * m * m * t * 0.1 + 3 * m * t * t * 0.9 + t * t * t * 0.9;
                var cv = m * m * m * 0.9 + 3 * m * m * t * 0.1 + 3 * m * t * t * 0.1 + t * t * t * 0.9;
                return Math.Sqrt((cu - u) * (cu - u) + (cv - v) * (cv - v));
            });
            var worst = Enumerable.Range(0, p.Count - 1).Max(i => Dist((p[i].U + p[i + 1].U) / 2, (p[i].V + p[i + 1].V) / 2) * size);
            Assert.True(worst <= Flattening.Tolerance + 0.004, $"{size}: {worst:F3} texels");
        }
    }

    [Theory]
    [InlineData("M 0 0 C 0.1 0.1 0.2 0.2", "command 2 'C' has 4 numbers, but takes one or more groups of 6 numbers")]
    [InlineData("M 0 0 S 0.1 0.1", "command 2 'S' has 2 numbers, but takes one or more groups of 4 numbers")]
    [InlineData("M 0 0 Q 0.1 0.1 0.2 0.2 0.3", "command 2 'Q' has 5 numbers, but takes one or more groups of 4 numbers")]
    [InlineData("M 0 0 T 0.1", "command 2 'T' has 1 number, but takes one or more pairs of numbers")]
    [InlineData("M 0 0 A 0.1 0.1 0 0 1 0.2", "command 2 'A' has 6 numbers, but takes one or more groups of 7 numbers")]
    [InlineData("M 0 0 A 0.1 0.1 0 2 1 0.2 0.2", "command 2 'A' has an arc flag that is not 0 or 1")]
    [InlineData("M 0 0 a 0.1 0.1 0 0 0.5 0.2 0.2", "command 2 'a' has an arc flag that is not 0 or 1")]
    [InlineData("M 0 0 L 16.5 0", "command 2 'L' has a point or arc radius past 16 UV either way")]
    [InlineData("M 0 0 l 10 0 10 0", "command 2 'l' has a point or arc radius past 16 UV either way")]
    [InlineData("M 0 0 A 17 1 0 0 1 0.2 0.2", "command 2 'A' has a point or arc radius past 16 UV either way")]
    [InlineData("M 0 0 C 0 0 0 -16.01 1 1", "command 2 'C' has a point or arc radius past 16 UV either way")]
    [InlineData("M 0 0 A 16 0.000001 0 0 1 0 1", "command 2 'A' has an arc radius past 16 UV either way once scaled up")] // RV-213: 8e6 UV scaled
    [InlineData("M 0 0.4 A 16 0.000001 0 0 1 0 0.6", "command 2 'A' has an arc radius past 16 UV either way once scaled up")]
    [InlineData("M -16 0 A 0.5 0.5 0 1 0 16 0.1", "command 2 'A' has an arc radius past 16 UV either way once scaled up")] // scaled to 16.00008, just past
    [InlineData("M 0 0 C 1 1 1 1 1 1 e", "command 3 'e' is not a path command here (M L H V Z C S Q T A, either case)")]
    public void EveryNewFaultNamesTheCommand(string d, string expected)
    {
        var read = TexGraphFile.Read(Graph($"\"d\": \"{d}\"", 64));
        Assert.True(read.Loaded, read.Error?.ToString());
        var fault = Assert.Single(read.Faults).Message;
        Assert.Contains("node 'p'", fault);
        Assert.Contains(expected, fault);
    }

    [Theory]
    [InlineData("M -16 -16 C 16 16 -16 -16 16 16 S -16 -16 16 16")] // S's reflected control point at 48
    [InlineData("M -16 -16 Q 16 16 -16 -16 T 16 16")] // T's at -48
    [InlineData("M 16 0 A 16 16 0 1 1 16 0.0001")] // a whole turn of radius 16
    [InlineData("M -16 0 A 0.5 0.5 0 1 0 16 0")] // radii scaled up to half the chord, 16: the most a scaled arc may reach (RV-213)
    public void AtTheReachNoCurveComesNearMostStepsAt8192(string d)
    {
        // RV-212 (the person's ruling "Both limits"): within PathData.MostReach no curve is cut short by
        // Flattening.MostSteps at 8192, so every chord keeps the 1/256 bound; the whole run is under it, each curve too.
        var points = Points(d, 8192);
        Assert.True(points.Count - 1 < Flattening.MostSteps / 2, $"{points.Count} points");
        if (d.Contains("A 16 16 0") || d.Contains("A 0.5 0.5 0"))
        {
            // On a circle a chord of L texels lies L^2 / (8 R) off it at most; both circles here have radius 16.
            const double R = 16 * 8192;
            var longest = points.Zip(points.Skip(1), (p, q) => Math.Sqrt(Math.Pow(p.U - q.U, 2) + Math.Pow(p.V - q.V, 2)) * 8192).Max();
            Assert.True(longest * longest / (8 * R) <= Flattening.Tolerance, $"longest chord {longest} texels");
        }
    }

    [Theory]
    [InlineData("M -16 0 A 16 0.000001 0 1 1 16 0", 16, 0.000001)] // the flattest half-ellipse at full reach (RV-213)
    [InlineData("M -16 0 A 0.5 0.000001 0 1 1 16 0", 16, 0.000032)] // both radii scaled up by 32, rx to 16
    public void AtTheReachAFlatArcStaysUnderMostStepsAndWithinTheBound(string d, double rx, double ry)
    {
        // RV-213: the most extreme arcs that still check clean: under MostSteps, and every chord's midpoint within
        // Flattening.Tolerance texels of the ellipse at the middle of its step (both are centred on 0, 0, unturned).
        Assert.Empty(TexGraphFile.Read(Graph($"\"d\": \"{d}\"", 64)).Faults);
        var points = Points(d, 8192);
        Assert.True(points.Count - 1 < Flattening.MostSteps / 2, $"{points.Count} points");
        double Param((double U, double V) p) => Math.Atan2(p.V / ry, p.U / rx);
        var worst = 0.0;
        for (var k = 1; k < points.Count; k++)
        {
            double t0 = Param(points[k - 1]), t1 = Param(points[k]);
            if (Math.Abs(t1 - t0) > Math.PI) t1 += t1 < t0 ? 2 * Math.PI : -2 * Math.PI;
            var tm = (t0 + t1) / 2;
            double eu = rx * Math.Cos(tm), ev = ry * Math.Sin(tm);
            double mu = (points[k - 1].U + points[k].U) / 2, mv = (points[k - 1].V + points[k].V) / 2;
            worst = Math.Max(worst, Math.Sqrt((eu - mu) * (eu - mu) + (ev - mv) * (ev - mv)) * 8192);
        }
        Assert.True(worst <= Flattening.Tolerance, $"a chord {worst} texels off the ellipse");
    }

    [Fact]
    public void AMarkPastMostPointsAt8192IsAFaultWhenTheGraphIsChecked()
    {
        // Each cubic is 7,095 points at 8192: 600 of them pass PathData.MostPoints, 590 stay under it. The check flattens at 8192,
        // the largest size, whatever the graph's own size, so a graph that checks clean draws at every size.
        static string D(int cubics) => "M 0 0 C" + string.Concat(Enumerable.Repeat(" 16 0 0 0 0 0", cubics));
        var read = TexGraphFile.Read(Graph($"\"d\": \"{D(600)}\"", 64));
        Assert.Contains($"flattens to more than {PathData.MostPoints} points at 8192 texels", Assert.Single(read.Faults).Message);
        Assert.Empty(TexGraphFile.Read(Graph($"\"d\": \"{D(590)}\"", 64)).Faults);
        Assert.NotNull(PathData.Parse(D(600), 64, out _));
    }

    // The broken copies: the same checks as above, fed what a wrong reading would give. Each must fail.

    [Fact]
    public void AnIgnoredSweepFlagFailsTheFlagPairCheck()
    {
        var p = Points("M 0.3 0.5 A 0.25 0.25 0 0 1 0.7 0.5");   // clockwise: bulges up, min v 0.4
        Assert.InRange(p.Min(q => q.V), 0.4 - 2e-3, 0.4 + 2e-3);
        var ignored = Points("M 0.3 0.5 A 0.25 0.25 0 0 0 0.7 0.5");  // what the sweep flag ignored would draw for flag 1
        Assert.Throws<Xunit.Sdk.InRangeException>(() => Assert.InRange(ignored.Min(q => q.V), 0.4 - 2e-3, 0.4 + 2e-3));
    }

    [Fact]
    public void ARotationReadAsRadiansFailsTheEllipseCheck()
    {
        var half = Math.Sqrt(Math.Pow(0.3 * Math.Cos(Math.PI / 6), 2) + Math.Pow(0.1 * Math.Sin(Math.PI / 6), 2));
        var (_, max) = EllipseExtent((30 * 180 / Math.PI).ToString(CultureInfo.InvariantCulture));   // 30 degrees' worth of radians, as degrees
        // Reading 30 as radians turns the ellipse by 1718.9 degrees = 98.9 degrees, which is not the one drawn at 30.
        Assert.Throws<Xunit.Sdk.InRangeException>(() => Assert.InRange(max, 0.5 + half - 1e-3, 0.5 + half + 1e-3));
    }

    [Fact]
    public void AnSThatDoesNotReflectFailsTheCComparison()
    {
        var reflected = Points("M 0.1 0.5 C 0.2 0.1 0.4 0.1 0.5 0.5 S 0.8 0.9 0.9 0.5");
        var notReflected = Points("M 0.1 0.5 C 0.2 0.1 0.4 0.1 0.5 0.5 C 0.5 0.5 0.8 0.9 0.9 0.5");
        Assert.ThrowsAny<Exception>(() => AssertSame(reflected, notReflected));
    }

    // The orbits sample.

    private static string SampleFile { get; } = Path.Combine(Samples.Folder, "orbits.texgraph");
    private static readonly string[] Masks = ["inner", "outer", "planet", "transfer"];

    [Fact]
    public void TheOrbitsPngEqualsTheGraph()
    {
        var read = TexGraphFile.ReadFile(SampleFile);
        Assert.True(read.Loaded, read.Error?.ToString());
        Assert.Empty(read.Faults);
        Assert.Equal(512, read.Graph!.Size);
        var png = ImageResult.FromMemory(File.ReadAllBytes(Path.Combine(Samples.Folder, "orbits", "base_colour.png")), ColorComponents.RedGreenBlueAlpha);
        Assert.Equal((512, 512), (png.Width, png.Height));
        Assert.True(OutputImage.Rgba8(new GraphEvaluator(read.Graph), "base_colour", 512).AsSpan().SequenceEqual(png.Data),
            "orbits/base_colour.png differs from the graph; run tools/Patina.SampleGraphs");
    }

    private static TextureGraph SampleWithMaskOutputs()
    {
        var text = File.ReadAllText(SampleFile).Replace("\"nodes\": {",
            "\"nodes\": { " + string.Concat(Masks.Select(m => $"\"{m}_out\": {{ \"type\": \"output\", \"inputs\": {{ \"in\": \"{m}\" }}, \"params\": {{ \"name\": \"{m}\" }} }}, ")));
        var read = TexGraphFile.Read(text);
        Assert.True(read.Loaded, read.Error?.ToString());
        Assert.Empty(read.Faults);
        return read.Graph!;
    }

    [Fact]
    public void TheTransferIsClippedAtTheRectsRightEdgeAndNothingWraps()
    {
        var rgba = OutputImage.Rgba8(new GraphEvaluator(SampleWithMaskOutputs()), "transfer", 512);
        var lit = Enumerable.Range(0, 512 * 512).Where(i => rgba[i * 4] > 0).Select(i => i % 512).ToList();
        Assert.Contains(lit, x => x >= (int)(0.94 * 512) - 2);
        Assert.InRange(lit.Max(), 0, (int)(0.94 * 512));
        Assert.InRange(lit.Min(), (int)(0.45 * 512), 512);
    }

    /// <summary>The export rule's figure (RV-68), held on each drawn mask: 2048 box-filtered 4 x 4 within 4 levels of 512.</summary>
    [Theory]
    [InlineData("inner")]
    [InlineData("outer")]
    [InlineData("planet")]
    [InlineData("transfer")]
    public void At2048BoxFilteredTheMasksAgreeWith512WithinFourLevels(string name)
    {
        var evaluator = new GraphEvaluator(SampleWithMaskOutputs());
        var small = OutputImage.Rgba8(evaluator, name, 512);
        var large = OutputImage.Rgba8(evaluator, name, 2048);
        var diffs = BoxFilter.Diffs(small, large, 4, 1).ToList();
        var worst = diffs.MaxBy(d => d.Diff);
        var over = diffs.Count(d => d.Diff > 4 + 1e-9);
        output.WriteLine($"{name}: worst {worst.Diff:F2} levels at ({worst.X}, {worst.Y}), {over} texels over 4");
        Assert.True(over == 0, $"{name}: {over} texels over 4 levels, the worst {worst.Diff:F2} at ({worst.X}, {worst.Y})");
    }
}
