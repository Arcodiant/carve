using Patina.Graphs.Evaluation;
using System.Runtime.CompilerServices;

namespace Patina.Graphs.Nodes.Drawing;

/// <summary>
/// The drawing core (T-376) under every drawing node (<c>path</c>; T-378's <c>arc</c>, T-379's <c>rounded_rect</c>): a
/// mark, a list of <see cref="Polyline"/>s in UV, drawn into an antialiased greyscale mask under the shared parameters
/// (<see cref="DrawingParameters"/>).
/// <list type="bullet">
/// <item><b>Frame.</b> The image's own UV: u right, v down as texel rows run, 0..1. Texel (x, y) is sampled at its centre,
/// ((x + 0.5) / size, (y + 0.5) / size). The mark is turned <c>rotation</c> degrees about the centre of <c>rect</c>.</item>
/// <item><b>Stroke.</b> d is the distance in texels from the centre to the nearest segment (round joins and ends), w the
/// width in texels. Coverage is <c>clamp(0.5 + (w/2 - d), 0, 1)</c> when w &gt;= 1; a narrower stroke is not widened, its
/// coverage is <c>w * clamp(1 - d, 0, 1)</c> (the one-texel ramp scaled by its width), so its ink across is w and it
/// fades rather than vanishes. A closed polyline's stroke runs back to its first point; an open one's does not.</item>
/// <item><b>Fill.</b> Every polyline, open ones closed, by the nonzero winding rule (SVG's default): inside, coverage is
/// <c>clamp(0.5 + d, 0, 1)</c>, outside <c>clamp(0.5 - d, 0, 1)</c>, d the distance to the nearest edge. <c>both</c> is the
/// max of stroke and fill. (shortcut: an edge inside the filled region, where two same-way runs overlap, still ramps down
/// beside it; trace the union's outline if a mark ever needs overlapping fills.)</item>
/// <item><b>Clip.</b> A texel whose centre lies outside <c>rect</c> (edges inclusive) is exactly 0. Nothing is read across
/// the image's edge, so a mark crossing <c>rect</c>'s right edge leaves nothing at the image's left.</item>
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
    public static void Evaluate(NodeEvaluation e, Func<int, IReadOnlyList<Polyline>> mark)
    {
        DrawingCore? core;
        lock (Prepared)
            if (!Prepared.TryGetValue(e.Parameters, out core) || core._size != e.Size)
            {
                core = new DrawingCore(mark(e.Size), DrawingParameters.Frame(e.Parameters), e.Size);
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
        _edgeBands = new int[_cells][];
        for (var b = 0; b < _cells; b++)
        {
            double top = b * CellTexels, bottom = top + CellTexels;
            _edgeBands[b] = [.. Enumerable.Range(0, _edges.Length).Where(i =>
                Math.Max(_edges[i].Ay, _edges[i].By) >= top && Math.Min(_edges[i].Ay, _edges[i].By) <= bottom)];
        }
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

    /// <summary>Fills <paramref name="e"/>'s tile.</summary>
    public void Fill(NodeEvaluation e)
    {
        var output = e.Output();
        var crossings = new List<(double X, int Dir)>();
        for (var y = e.Rect.Y; y < e.Rect.Bottom; y++)
        {
            var row = output.Row(y);
            double py = y + 0.5;
            var rowInside = py >= _v0 && py <= _v1;
            crossings.Clear();
            if (_fill && rowInside)
            {
                foreach (var i in _edgeBands[y / CellTexels])
                {
                    var s = _edges[i];
                    if ((s.Ay <= py) != (s.By <= py))
                        crossings.Add((s.Ax + (py - s.Ay) * (s.Bx - s.Ax) / (s.By - s.Ay), s.By > s.Ay ? 1 : -1));
                }
                crossings.Sort();
            }
            int k = 0, winding = 0;
            for (var x = e.Rect.X; x < e.Rect.Right; x++)
            {
                double px = x + 0.5;
                if (!rowInside || px < _u0 || px > _u1) { row[x - e.Rect.X] = 0; continue; }
                var cell = (y / CellTexels) * _cells + x / CellTexels;
                double coverage = 0;
                if (_stroke)
                {
                    var d = Nearest(px, py, _strokes, _strokeCells[cell]);
                    coverage = _width >= 1 ? Math.Clamp(0.5 + _width / 2 - d, 0, 1) : _width * Math.Clamp(1 - d, 0, 1);
                }
                if (_fill)
                {
                    while (k < crossings.Count && crossings[k].X < px) winding += crossings[k++].Dir;
                    var d = Nearest(px, py, _edges, _edgeCells[cell]);
                    coverage = Math.Max(coverage, Math.Clamp(winding != 0 ? 0.5 + d : 0.5 - d, 0, 1));
                }
                row[x - e.Rect.X] = (float)coverage;
            }
        }
    }
}
