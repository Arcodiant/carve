using Patina.Graphs.Evaluation;
using Patina.Graphs.Imaging;
using Patina.Graphs.Nodes;
using Patina.Graphs.Nodes.Drawing;
using Xunit;

namespace Patina.Graphs.Tests;

/// <summary>
/// T-376's drawing core worked by hand at 16 texels, as areas under its 8 x 8 samples: a horizontal and a diagonal stroke, a filled square, a square with a
/// square hole by the nonzero rule, a sub-texel line, the clip at each edge of <c>rect</c> with nothing wrapped, the arc
/// flattening's bound, and a table of broken copies each check must catch.
/// </summary>
[Trait("Tier", "unit")]
public class DrawingCoreTests
{
    /// <summary>Draws a mark under a frame at a size, every texel, row-major.</summary>
    public delegate float[] Drawer(IReadOnlyList<Polyline> mark, DrawingFrame frame, int size);

    private static readonly Drawer Real = (mark, frame, size) =>
    {
        var tile = new Tile(PortKind.Grey, new TexelRect(0, 0, size, size));
        var parameters = new NodeParameters(new PathNode(), new Dictionary<string, ParamValue>());
        new DrawingCore(mark, frame, size).Fill(new NodeEvaluation("t", size, 0, parameters, tile.Rect,
            new Dictionary<string, TileRead>(), new Dictionary<string, Tile> { ["out"] = tile }));
        return tile.Data;
    };

    private static DrawingFrame Frame(double width = 0.004, string fill = "stroke", double[]? rect = null, double rotation = 0)
    {
        var r = rect ?? [0, 0, 1, 1];
        return new DrawingFrame(r[0], r[1], r[2], r[3], width, fill != "fill", fill != "stroke", rotation);
    }

    private static Polyline Line(bool closed, params (double, double)[] points) => new(points, closed);

    private const int N = 16;
    private const double T = 1.0 / N; // one texel in UV

    // A stroke 3 texels wide along v = 8 texels, from u = 2 to 14.
    private static void HorizontalLine(Drawer draw)
    {
        var a = draw([Line(false, (2 * T, 8 * T), (14 * T, 8 * T))], Frame(width: 3 * T), N);
        float At(int x, int y) => a[y * N + x];
        // The stroke covers v 6.5..9.5: rows 7 and 8 whole, rows 6 and 9 half (four of the eight sample rows), row 5 none.
        Assert.Equal(1f, At(8, 7), 1e-6f);
        Assert.Equal(1f, At(8, 8), 1e-6f);
        Assert.Equal(0.5f, At(8, 6), 1e-6f);
        Assert.Equal(0.5f, At(8, 9), 1e-6f);
        Assert.Equal(0f, At(8, 5));
        // Round end, radius 1.5 about (2, 8): its area in texel (0, 7) is 0.118 + the integral of sqrt(2.25 - t^2) over
        // t 1.118..1.5, 0.380; 64 samples come within 0.02 of an area.
        Assert.Equal(0.380f, At(0, 7), 0.02f);
    }

    // A stroke 2 texels wide from the top left corner to the bottom right.
    private static void Diagonal(Drawer draw)
    {
        var a = draw([Line(false, (0, 0), (1, 1))], Frame(width: 2 * T), N);
        for (var x = 1; x < N - 3; x++)
        {
            // The band |u - v| <= sqrt 2. Across a texel one right, u - v runs 0..2 with a triangular spread, so the band
            // holds 1 - (2 - sqrt 2)^2 / 2 of it; two right, u - v runs 1..3 and the band holds (sqrt 2 - 1)^2 / 2.
            Assert.Equal(1f, a[x * N + x], 1e-6f);
            Assert.Equal(1 - (float)Math.Pow(2 - Math.Sqrt(2), 2) / 2, a[x * N + x + 1], 0.02f);
            Assert.Equal((float)Math.Pow(Math.Sqrt(2) - 1, 2) / 2, a[x * N + x + 2], 0.02f);
            Assert.Equal(0f, a[x * N + x + 3]);
        }
    }

    // A filled square from 4.25 to 11.75 texels: each edge texel three quarters inside (six of its eight sample columns).
    private static void FilledSquare(Drawer draw)
    {
        double lo = 4.25 * T, hi = 11.75 * T;
        var a = draw([Line(true, (lo, lo), (hi, lo), (hi, hi), (lo, hi))], Frame(fill: "fill"), N);
        Assert.Equal(1f, a[8 * N + 8]);
        Assert.Equal(0.75f, a[8 * N + 4], 1e-6f);
        Assert.Equal(0.75f, a[8 * N + 11], 1e-6f);
        Assert.Equal(0.5625f, a[4 * N + 4], 1e-6f);              // a corner: 0.75 each way
        Assert.Equal(0f, a[8 * N + 3]);
        Assert.Equal(0f, a[12 * N + 8]);
        Assert.Equal(7.5 * 7.5, a.Sum(), 1e-4);                  // its area: 36 whole, 24 edges at 0.75, 4 corners
    }

    // An outer square 2..14 and an inner 6..10: the inner run against the outer's winding is a hole, with it is filled.
    private static void SquareWithHole(Drawer draw)
    {
        (double, double)[] outer = [(2 * T, 2 * T), (14 * T, 2 * T), (14 * T, 14 * T), (2 * T, 14 * T)];
        (double, double)[] inner = [(6 * T, 6 * T), (10 * T, 6 * T), (10 * T, 10 * T), (6 * T, 10 * T)];
        var against = draw([Line(true, outer), Line(true, [.. inner.Reverse()])], Frame(fill: "fill"), N);
        var with = draw([Line(true, outer), Line(true, inner)], Frame(fill: "fill"), N);
        Assert.Equal(0f, against[8 * N + 8]);
        Assert.Equal(0f, against[8 * N + 7]);
        Assert.Equal(1f, against[4 * N + 4]);
        Assert.Equal(1f, with[8 * N + 8]);
        Assert.Equal(1f, with[8 * N + 6]);                       // inside both edges' ramps
    }

    // A horizontal line across the image, the whole image, ended past its right edge: no texel at the left.
    private static void NothingWraps(Drawer draw)
    {
        var a = draw([Line(false, (0.5, 0.5), (1.5, 0.5))], Frame(width: 3 * T), N);
        Assert.Equal(1f, a[8 * N + N - 1]);
        for (var y = 0; y < N; y++) Assert.Equal(0f, a[y * N]);
    }

    private static readonly (string Name, Action<Drawer> Check)[] Checks =
    [
        ("horizontal line", HorizontalLine), ("diagonal", Diagonal), ("filled square", FilledSquare),
        ("square with a hole", SquareWithHole), ("nothing wraps", NothingWraps),
    ];

    [Fact]
    public void EveryCheckPassesOnTheRealCore()
    {
        foreach (var (_, check) in Checks) check(Real);
    }

    private static IReadOnlyList<Polyline> Moved(IReadOnlyList<Polyline> mark, Func<(double U, double V), (double, double)> f) =>
        [.. mark.Select(l => new Polyline([.. l.Points.Select(p => f(p))], l.Closed))];

    private static float[] Max(float[] a, float[] b) => [.. a.Zip(b, Math.Max)];

    public static TheoryData<string> Broken => new(BrokenCopies.Keys);

    private static readonly Dictionary<string, Drawer> BrokenCopies = new()
    {
        ["points mirrored"] = (mark, frame, size) => Real(Moved(mark, p => (1 - p.U, p.V)), frame, size),
        ["the clip wrapping"] = (mark, frame, size) => Max(Real(mark, frame, size), Real(Moved(mark, p => (p.U - 1, p.V)), frame, size)),
        ["width taken as a radius"] = (mark, frame, size) => Real(mark, frame with { Width = frame.Width * 2 }, size),
        ["the winding rule flipped"] = (mark, frame, size) => frame.Fill && mark.Count > 1
            ? mark.Select(l => Real([l], frame, size)).Aggregate((a, b) => [.. a.Zip(b, (p, q) => Math.Abs(p - q))]) // even-odd
            : Real(mark, frame, size),
    };

    [Theory]
    [MemberData(nameof(Broken))]
    public void EachBrokenCopyFailsACheck(string broken)
    {
        var caught = Checks.Where(c => { try { c.Check(BrokenCopies[broken]); return false; } catch (Xunit.Sdk.XunitException) { return true; } });
        Assert.NotEmpty(caught);
    }

    [Fact]
    public void ASubTexelLineFadesAndKeepsItsInk()
    {
        // A quarter-texel stroke is not widened: it covers two of a texel's eight sample rows, so a column holds 0.25.
        var centred = Real([Line(false, (0, 8.5 * T), (1, 8.5 * T))], Frame(width: 0.25 * T), N);
        Assert.Equal(0.25f, centred[8 * N + 5], 1e-6f);
        Assert.Equal(0f, centred[7 * N + 5]);
        var off = Real([Line(false, (0, 8.25 * T), (1, 8.25 * T))], Frame(width: 0.25 * T), N);
        Assert.Equal(0.25f, off[8 * N + 5], 1e-6f);             // v 8.125..8.375, inside row 8
        Assert.Equal(0f, off[7 * N + 5]);
        // A sixteenth-texel stroke is narrower than a sample's step: each of the two nearest sample rows takes
        // 0.5 * (1 - 0.5) of it, so it fades rather than vanishes and a column still holds its width.
        var thin = Real([Line(false, (0, 8.5 * T), (1, 8.5 * T))], Frame(width: T / 16), N);
        Assert.Equal(1f / 16, thin[8 * N + 5], 1e-6f);
        Assert.Equal(0f, thin[7 * N + 5]);
    }

    [Fact]
    public void AFillKeepsTheAreaOfRowsRectCutsAtItsTopAndBottom()
    {
        // RV-212: v0 cuts row 10 where the first sample's centre lies above rect but its span reaches in (0.2 of it), and
        // v1 cuts row 32 inside the first sample's span (0.4 of it). The fill's area clip keeps those shares: 0.9 and 0.05
        // of a texel (the broken copy, crossings built only for rows whose centre is inside rect, read 0.875 and 0).
        const int size = 64;
        var square = Line(true, (-0.5, -0.5), (1.5, -0.5), (1.5, 1.5), (-0.5, 1.5));
        var a = Real([square], Frame(fill: "fill", rect: [0, 10.1 / size, 1, 32.05 / size]), size);
        Assert.Equal(0.9, a[10 * size + 20], 4);
        Assert.Equal(0.05, a[32 * size + 20], 4);
        Assert.Equal(1f, a[20 * size + 20]);
    }

    [Theory]
    [InlineData(0)] // left
    [InlineData(1)] // top
    [InlineData(2)] // right
    [InlineData(3)] // bottom
    public void TheClipHoldsAtEachEdgeOfRectAndNothingShowsOpposite(int edge)
    {
        // rect 0.25..0.75 each way; a stroke through its centre running a whole image past the one edge.
        double[] rect = [0.25, 0.25, 0.75, 0.75];
        (double, double) far = edge switch { 0 => (-0.5, 0.5), 1 => (0.5, -0.5), 2 => (1.5, 0.5), _ => (0.5, 1.5) };
        var a = Real([Line(false, (0.5, 0.5), far)], Frame(width: 3 * T, rect: rect), N);
        for (var y = 0; y < N; y++)
            for (var x = 0; x < N; x++)
            {
                double u = (x + 0.5) / N, v = (y + 0.5) / N;
                if (u < 0.25 || u > 0.75 || v < 0.25 || v > 0.75) Assert.Equal(0f, a[y * N + x]);
            }
        // The last texels inside the clip, beside the edge, are drawn.
        var (ix, iy) = edge switch { 0 => (4, 8), 1 => (8, 4), 2 => (11, 8), _ => (8, 11) };
        Assert.Equal(1f, a[iy * N + ix]);
    }

    [Theory]
    [InlineData(0.1, 0.1, 64)]
    [InlineData(0.42, 0.12, 512)]
    [InlineData(0.3, 0.05, 8192)]
    public void AnArcIsFlattenedWithinTheTolerance(double ru, double rv, int size)
    {
        var points = new List<(double U, double V)>();
        Flattening.Arc(points, 0.5, 0.5, ru, rv, -15, 30, 300, size);
        Assert.True(points.Count > 2);
        // The midpoint of each chord against the true curve at its mid-angle, both in texels.
        var n = points.Count - 1;
        for (var k = 0; k < n; k++)
        {
            var mid = ((points[k].U + points[k + 1].U) / 2, (points[k].V + points[k + 1].V) / 2);
            var one = new List<(double U, double V)>();
            Flattening.Arc(one, 0.5, 0.5, ru, rv, -15, 30 + 300.0 * (k + 0.5) / n, 0, size);
            var off = Math.Sqrt(Math.Pow(one[0].U - mid.Item1, 2) + Math.Pow(one[0].V - mid.Item2, 2)) * size;
            Assert.True(off <= Flattening.Tolerance, $"chord {k} lies {off} texels off");
        }
        var again = new List<(double U, double V)>();
        Flattening.Arc(again, 0.5, 0.5, ru, rv, -15, 30, 300, size);
        Assert.Equal(points, again);                             // the same points every time
    }
}
