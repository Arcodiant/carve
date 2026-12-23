using Patina.Graphs.Evaluation;
using System.Runtime.CompilerServices;

namespace Patina.Graphs.Nodes.Drawing;

/// <summary>
/// The drawing core (T-376) under every drawing node (<c>path</c>; T-378's <c>arc</c>, T-379's <c>rounded_rect</c>): a
/// mark, a list of <see cref="Polyline"/>s in UV, drawn into an antialiased greyscale mask under the shared parameters
/// (<see cref="DrawingParameters"/>).
/// <list type="bullet">
/// <item><b>Frame.</b> The image's own UV: u right, v down as texel rows run, 0..1. The mark is turned <c>rotation</c>
/// degrees about the centre of <c>rect</c>.</item>
/// <item><b>Samples</b> (the person's ruling, 2026-12-22, so a mark agrees with itself exported larger and box-filtered,
/// RV-68). A texel's coverage is the mean of 8 x 8 samples at (x + (i + 0.5) / 8, y + (j + 0.5) / 8) texels, each worked
/// by the rules below in eighth-texels (4 x 4 left the sample's trace 4.5 levels off; 8 x 8 leaves 2). Where all 64
/// provably agree (the texel wholly inside <c>rect</c>, and the centre more than 0.77 texel from the ramps) the centre
/// alone is worked, so only texels at an outline or <c>rect</c>'s edge pay for 64.</item>
/// <item><b>Stroke</b> (per sample). d is the distance in eighth-texels from the sample to the nearest segment (round
/// joins and ends), w the width in eighth-texels. Coverage is <c>clamp(0.5 + (w/2 - d), 0, 1)</c> when w &gt;= 1; a
/// narrower stroke is not widened, its coverage is <c>w * clamp(1 - d, 0, 1)</c>, so a thin line fades rather than
/// vanishes. A closed polyline's stroke runs back to its first point; an open one's does not.</item>
/// <item><b>Fill</b> (per sample). Every polyline, open ones closed, by the nonzero winding rule (SVG's default): inside,
/// coverage is <c>clamp(0.5 + d, 0, 1)</c>, outside <c>clamp(0.5 - d, 0, 1)</c>, d the distance in eighth-texels to the
/// nearest edge. <c>both</c> is the max of stroke and fill. (shortcut: an edge inside the filled region, where two same-way
/// runs overlap, still ramps down beside it; trace the union's outline if a mark ever needs overlapping fills.)</item>
/// <item><b>Clip.</b> Each sample is weighted by the share of its eighth-texel square inside <c>rect</c>, so a texel with
/// no area inside <c>rect</c> is exactly 0 and the clip is an area clip at an eighth of a texel.
/// Nothing is read across the image's edge, so a mark crossing <c>rect</c>'s right edge leaves nothing at the image's
/// left.</item>
/// <item><b>Speed.</b> Once per node and size (<see cref="Evaluate"/> keeps the prepared drawing beside the node's
/// parameters), segments are binned into 32-texel cells by their reach, half the width plus one texel, and fill edges into
/// rows of cells; a texel tests only its cell's segments, and a row's winding comes from its band's crossings. Each texel is
/// worked from its own coordinates in double arithmetic, so the bytes are the same at every tile size.</item>
/// </list>
/// A drawing node's <see cref="NodeType.Evaluate"/> is one line: <c>DrawingCore.Evaluate(e, size =&gt; its mark in UV)</c>,
/// the mark made at that size (<see cref="Flattening.Arc"/> for curves).
/// </summary>
public sealed class DrawingCore
{
    private const int CellTexels = 32;

    private static readonly ConditionalWeakTable<NodeParameters, DrawingCore> Prepared = new();

    private readonly int _size, _cells;
    private readonly double _width, _u0, _v0, _u1, _v1;
    private readonly bool _stroke, _fill;
    private readonly Segment[] _strokes, _edges;
    private readonly int[][] _strokeCells, _edgeCells, _edgeBands;

    private readonly record struct Segment(double Ax, double Ay, double Bx, double By);

    /// <summary>Fills <paramref name="e"/>'s tile with the mark <paramref name="mark"/> makes at the image's size, under its shared parameters.</summary>
    /// <param name="turnsAboutRect">False when the node turns its own mark (T-379's rounded_rect, about its centre): <c>rotation</c> is then not applied here.</param>
    public static void Evaluate(NodeEvaluation e, Func<int, IReadOnlyList<Polyline>> mark, bool turnsAboutRect = true)
    {
        DrawingCore? core;
        lock (Prepared)
            if (!Prepared.TryGetValue(e.Parameters, out core) || core._size != e.Size)
            {
                var frame = DrawingParameters.Frame(e.Parameters);
                core = new DrawingCore(mark(e.Size), turnsAboutRect ? frame : frame with { Rotation = 0 }, e.Size);
                Prepared.AddOrUpdate(e.Parameters, core);
            }
        core.Fill(e);
    }

    public DrawingCore(IReadOnlyList<Polyline> mark, DrawingFrame frame, int size)
    {
        _size = size;
        _width = frame.Width * size;
        (_u0, _v0, _u1, _v1) = (frame.U0 * size, frame.V0 * size, frame.U1 * size, frame.V1 * size);
        (_stroke, _fill) = (frame.Stroke, frame.Fill);
        _cells = (size + CellTexels - 1) / CellTexels;
        var (sin, cos) = ShapeNode.SinCos(frame.Rotation * Math.PI / 180);
        double cu = (frame.U0 + frame.U1) / 2, cv = (frame.V0 + frame.V1) / 2;
        (double X, double Y) Texels((double U, double V) p)
        {
            double du = p.U - cu, dv = p.V - cv;
            return ((cu + du * cos - dv * sin) * size, (cv + du * sin + dv * cos) * size);
        }
        List<Segment> strokes = [], edges = [];
        foreach (var line in mark)
        {
            var points = line.Points.Select(Texels).ToArray();
            for (var i = 0; i + 1 < points.Length; i++)
            {
                var s = new Segment(points[i].X, points[i].Y, points[i + 1].X, points[i + 1].Y);
                strokes.Add(s);
                edges.Add(s);
            }
            if (points.Length > 1)
            {
                var back = new Segment(points[^1].X, points[^1].Y, points[0].X, points[0].Y);
                if (line.Closed) strokes.Add(back);
                edges.Add(back);
            }
        }
        _strokes = _stroke ? [.. strokes] : [];
        _edges = _fill ? [.. edges] : [];
        _strokeCells = Bin(_strokes, _width / 2 + 1);
        _edgeCells = Bin(_edges, 1);
        // Each edge into the bands it meets, walking only its own bands (RV-212: not every band over every edge).
        var bands = new List<int>[_cells];
        for (var b = 0; b < _cells; b++) bands[b] = [];
        for (var i = 0; i < _edges.Length; i++)
        {
            double lo = Math.Min(_edges[i].Ay, _edges[i].By), hi = Math.Max(_edges[i].Ay, _edges[i].By);
            for (var b = Clamp(lo); b <= Clamp(hi); b++)
                if (hi >= b * CellTexels && lo <= (b + 1) * CellTexels) bands[b].Add(i);
        }
        _edgeBands = [.. bands.Select(l => l.ToArray())];
    }

    /// <summary>Each cell's segments: those within <paramref name="reach"/> texels of some point of the cell.</summary>
    private int[][] Bin(Segment[] segments, double reach)
    {
        var lists = new List<int>[_cells * _cells];
        const double HalfDiagonal = CellTexels * 0.7071067811865476;
        for (var i = 0; i < segments.Length; i++)
        {
            var s = segments[i];
            int x0 = Clamp(Math.Min(s.Ax, s.Bx) - reach), x1 = Clamp(Math.Max(s.Ax, s.Bx) + reach);
            int y0 = Clamp(Math.Min(s.Ay, s.By) - reach), y1 = Clamp(Math.Max(s.Ay, s.By) + reach);
            for (var cy = y0; cy <= y1; cy++)
                for (var cx = x0; cx <= x1; cx++)
                    if (Distance2((cx + 0.5) * CellTexels, (cy + 0.5) * CellTexels, s) <= Square(reach + HalfDiagonal))
                        (lists[cy * _cells + cx] ??= []).Add(i);
        }
        return [.. lists.Select(l => l?.ToArray() ?? [])];
    }

    private int Clamp(double texels) => (int)Math.Clamp(Math.Floor(texels / CellTexels), 0, _cells - 1);

    private static double Square(double v) => v * v;

    private static double Distance2(double px, double py, Segment s)
    {
        double dx = s.Bx - s.Ax, dy = s.By - s.Ay, len2 = dx * dx + dy * dy;
        var t = len2 > 0 ? Math.Clamp(((px - s.Ax) * dx + (py - s.Ay) * dy) / len2, 0, 1) : 0;
        return Square(px - s.Ax - t * dx) + Square(py - s.Ay - t * dy);
    }

    private static double Nearest(double px, double py, Segment[] segments, int[] cell)
    {
        var best = double.PositiveInfinity;
        foreach (var i in cell) best = Math.Min(best, Distance2(px, py, segments[i]));
        return Math.Sqrt(best);
    }

    /// <summary>The N x N sample offsets across a texel, from its left (or top) edge.</summary>
    private const int N = 8;
    private static readonly double[] Offsets = [.. Enumerable.Range(0, N).Select(i => (i + 0.5) / N)];

    /// <summary>How far a sample lies from its texel's centre at most ((0.5 - 0.5 / N) * sqrt 2, under 0.71).</summary>
    private const double SampleReach = 0.71;

    /// <summary>Fills <paramref name="e"/>'s tile.</summary>
    public void Fill(NodeEvaluation e)
    {
        var output = e.Output();
        // Crossings of each sample row, and how far along each a texel's samples have counted the winding.
        var crossings = new List<(double X, int Dir)>[N];
        var (k, winding) = (new int[N], new int[N]);
        for (var j = 0; j < N; j++) crossings[j] = [];
        for (var y = e.Rect.Y; y < e.Rect.Bottom; y++)
        {
            var row = output.Row(y);
            for (var j = 0; j < N; j++)
            {
                double sy = y + Offsets[j];
                crossings[j].Clear();
                (k[j], winding[j]) = (0, 0);
                // Every row whose sample span meets rect: an area clip weighs samples whose centre lies just outside it.
                if (!_fill || sy + 0.5 / N <= _v0 || sy - 0.5 / N >= _v1) continue;
                foreach (var i in _edgeBands[y / CellTexels])
                {
                    var s = _edges[i];
                    if ((s.Ay <= sy) != (s.By <= sy))
                        crossings[j].Add((s.Ax + (sy - s.Ay) * (s.Bx - s.Ax) / (s.By - s.Ay), s.By > s.Ay ? 1 : -1));
                }
                crossings[j].Sort();
            }
            var rowWhole = y >= _v0 && y + 1 <= _v1;
            for (var x = e.Rect.X; x < e.Rect.Right; x++)
            {
                // No area inside rect: exactly 0.
                if (y + 1 <= _v0 || y >= _v1 || x + 1 <= _u0 || x >= _u1) { row[x - e.Rect.X] = 0; continue; }
                var cell = (y / CellTexels) * _cells + x / CellTexels;
                double px = x + 0.5, py = y + 0.5;
                var near = !(rowWhole && x >= _u0 && x + 1 <= _u1);
                double ds = 0, df = 0;
                if (_stroke)
                {
                    ds = Nearest(px, py, _strokes, _strokeCells[cell]);
                    near |= _width >= 1.0 / N ? Math.Abs(ds - _width / 2) < 0.5 / N + SampleReach : ds < 1.0 / N + SampleReach;
                }
                if (_fill)
                {
                    df = Nearest(px, py, _edges, _edgeCells[cell]);
                    near |= df < 0.5 / N + SampleReach;
                }
                double coverage;
                if (!near)
                {
                    // Every sample is inside rect and wholly in or out of the mark: the centre's answer is theirs.
                    coverage = _stroke && ds < _width / 2 ? 1 : 0;
                    if (_fill && coverage == 0) coverage = Winding(N / 2 - 1, px) != 0 ? 1 : 0;
                }
                else
                {
                    coverage = 0;
                    for (var j = 0; j < N; j++)
                        for (var i = 0; i < N; i++)
                        {
                            double sx = x + Offsets[i], sy = y + Offsets[j];
                            var inside = Inside(sx, _u0, _u1) * Inside(sy, _v0, _v1);
                            if (inside > 0) coverage += inside * Sample(sx, sy, cell, j);
                        }
                    coverage /= N * N;
                }
                row[x - e.Rect.X] = (float)coverage;
            }
        }

        // The share of a sample's 1/N-texel span about s that lies between lo and hi.
        static double Inside(double s, double lo, double hi) => Math.Clamp(N * (Math.Min(s + 0.5 / N, hi) - Math.Max(s - 0.5 / N, lo)), 0, 1);

        // The winding at sample row j left of px; px only grows along a row, so each row's count runs on.
        int Winding(int j, double px)
        {
            while (k[j] < crossings[j].Count && crossings[j][k[j]].X < px) winding[j] += crossings[j][k[j]++].Dir;
            return winding[j];
        }

        double Sample(double sx, double sy, int cell, int j)
        {
            // The texel rule at 1/N texel: distances and the width in 1/N texels.
            double c = 0;
            if (_stroke)
            {
                var d = N * Nearest(sx, sy, _strokes, _strokeCells[cell]);
                var w = N * _width;
                c = w >= 1 ? Math.Clamp(0.5 + w / 2 - d, 0, 1) : w * Math.Clamp(1 - d, 0, 1);
            }
            if (_fill)
            {
                var d = N * Nearest(sx, sy, _edges, _edgeCells[cell]);
                c = Math.Max(c, Math.Clamp(Winding(j, sx) != 0 ? 0.5 + d : 0.5 - d, 0, 1));
            }
            return c;
        }
    }
}
