using System.Globalization;

namespace Patina.Graphs.Nodes.Drawing;

/// <summary>
/// SVG path data read into a mark (T-376): the line commands <c>M m L l H h V v Z z</c>, absolute and relative, with
/// SVG's implicit repeats (numbers after <c>M</c> are further <c>L</c>s, after <c>m</c> further <c>l</c>s), numbers
/// parted by commas, spaces or their own signs and points (<c>0.1-0.2.5</c> is 0.1, -0.2, 0.5). A first <c>m</c> is
/// absolute, and after <c>Z</c> the pen is back at the run's start. Commands are counted from 1 as written, for faults.
/// At most <see cref="MostCharacters"/> characters. T-377 adds the curves <c>C c S s Q q T t A a</c> as SVG defines them
/// (<c>S</c>/<c>T</c> reflect the previous curve's last control point, else start at the pen), flattened at <c>size</c>:
/// a Bézier into <c>n = ceil(sqrt(K * size / (8 * Tolerance)))</c> equal steps of t, K the largest second derivative's bound
/// (<c>6 * max |P0 - 2 P1 + P2|, |P1 - 2 P2 + P3|</c> for a cubic, <c>2 |P0 - 2 P1 + P2|</c> for a quadratic), which
/// keeps every chord within <see cref="Flattening.Tolerance"/> (1/256) of a texel (<c>dt^2 * max|B''| / 8</c>); an arc is turned from endpoint to centre form
/// (SVG F.6.5, radii scaled up by F.6.6) and drawn by <see cref="Flattening.Arc"/>. Arc flags must be written apart
/// from the number after them (<c>1 0 1 x y</c>), not run together. Points depend on the parameters and size only.
/// Every point and arc radius, as written and after F.6.6 scales it up (RV-213), is within <see cref="MostReach"/> UV
/// either way, so at 8192 no curve comes near <see cref="Flattening.MostSteps"/> and the 1/256 bound holds; a mark is at
/// most <see cref="MostPoints"/> points at the size asked (RV-212, the person's ruling "Both limits").
/// </summary>
public static class PathData
{
    /// <summary>The longest <c>d</c> taken, in characters: room for about 800 line commands of four-decimal points.</summary>
    public const int MostCharacters = 16384;

    /// <summary>The farthest a point or an arc radius may be, in UV either way from 0.</summary>
    public const double MostReach = 16;

    /// <summary>The most points a mark may flatten to at the size asked (about 64 MB of points, 0.3 GB of segments drawn).</summary>
    public const int MostPoints = 1 << 22;

    public const string Known = "M L H V Z C S Q T A, either case";

    /// <summary>The mark <paramref name="d"/> draws at <paramref name="size"/> texels, or null and what is wrong with it.</summary>
    public static IReadOnlyList<Polyline>? Parse(string d, int size, out string? fault)
    {
        fault = null;
        if (d.Length == 0) { fault = "is empty; give SVG path data, for example \"M 0.1 0.5 L 0.9 0.5\""; return null; }
        if (d.Length > MostCharacters) { fault = $"is {d.Length} characters long; the most is {MostCharacters}"; return null; }
        var marks = new List<Polyline>();
        List<(double U, double V)>? run = null;
        (double U, double V) pen = (0, 0), start = (0, 0);
        var i = 0;
        var index = 0;
        var numbers = new List<double>();
        var done = 0;
        string? Overflowing() => done + (run?.Count ?? 0) <= MostPoints ? null
            : $"flattens to more than {MostPoints} points at {size} texels, the most a mark may have; draw it with fewer or flatter curves";
        static bool Far((double U, double V) p) => !(Math.Abs(p.U) <= MostReach && Math.Abs(p.V) <= MostReach);
        string Beyond(int index, char c) =>
            $"command {index} '{c}' has a point or arc radius past {MostReach} UV either way, the most allowed (the image is 0..1)";
        var prev = ' ';
        (double U, double V) ctrl = (0, 0);
        while (true)
        {
            SkipSeparators(d, ref i);
            if (i >= d.Length) break;
            var c = d[i];
            if (!char.IsLetter(c))
            {
                fault = index == 0 ? $"must start with a command (M), not '{c}'" : $"'{c}' at character {i + 1} is not a number or a command";
                return null;
            }
            index++;
            i++;
            numbers.Clear();
            while (true)
            {
                SkipSeparators(d, ref i);
                if (!TryNumber(d, ref i, out var n, out var bad))
                {
                    if (bad) { fault = $"command {index} '{c}' has a number that is not finite"; return null; }
                    break;
                }
                numbers.Add(n);
            }
            if (i < d.Length && !char.IsLetter(d[i])) { fault = $"'{d[i]}' at character {i + 1} is not a number or a command"; return null; }
            var upper = char.ToUpperInvariant(c);
            var relative = c != upper;
            var take = upper switch { 'M' or 'L' or 'T' => 2, 'H' or 'V' => 1, 'Z' => 0, 'S' or 'Q' => 4, 'C' => 6, 'A' => 7, _ => -1 };
            if (take < 0) { fault = $"command {index} '{c}' is not a path command here ({Known})"; return null; }
            if (index == 1 && upper != 'M') { fault = $"command 1 '{c}' must be M or m: a path starts by moving the pen"; return null; }
            if (take == 0 ? numbers.Count != 0 : numbers.Count == 0 || numbers.Count % take != 0)
            {
                var wants = take switch { 0 => "no numbers", 1 => "one or more numbers", 2 => "one or more pairs of numbers", _ => $"one or more groups of {take} numbers" };
                fault = $"command {index} '{c}' has {numbers.Count} number{(numbers.Count == 1 ? "" : "s")}, but takes {wants}";
                return null;
            }
            if (upper == 'Z')
            {
                if (run is { Count: > 0 }) { marks.Add(new Polyline(run, true)); done += run.Count; }
                run = null;
                pen = start;
                prev = 'Z';
                continue;
            }
            for (var k = 0; k < numbers.Count; k += take)
            {
                if ((fault = Overflowing()) is not null) return null;
                if (take > 2 || upper == 'T')
                {
                    run ??= [pen];
                    var ox = relative ? pen.U : 0;
                    var oy = relative ? pen.V : 0;
                    (double U, double V) At(int j) => (numbers[k + j] + ox, numbers[k + j + 1] + oy);
                    (double U, double V) Reflected(char a, char b) => prev == a || prev == b ? (2 * pen.U - ctrl.U, 2 * pen.V - ctrl.V) : pen;
                    var far = upper switch
                    {
                        'C' => Far(At(0)) || Far(At(2)) || Far(At(4)),
                        'S' or 'Q' => Far(At(0)) || Far(At(2)),
                        'T' => Far(At(0)),
                        _ => Far((numbers[k], numbers[k + 1])) || Far(At(5)),
                    };
                    if (far) { fault = Beyond(index, c); return null; }
                    switch (upper)
                    {
                        case 'C': ctrl = At(2); Cubic(run, pen, At(0), ctrl, At(4), size); pen = At(4); break;
                        case 'S': { var c1 = Reflected('C', 'S'); ctrl = At(0); Cubic(run, pen, c1, ctrl, At(2), size); pen = At(2); break; }
                        case 'Q': ctrl = At(0); Quadratic(run, pen, ctrl, At(2), size); pen = At(2); break;
                        case 'T': ctrl = Reflected('Q', 'T'); Quadratic(run, pen, ctrl, At(0), size); pen = At(0); break;
                        default:
                            if (numbers[k + 3] is not (0 or 1) || numbers[k + 4] is not (0 or 1))
                            {
                                fault = $"command {index} '{c}' has an arc flag that is not 0 or 1 (large-arc and sweep)";
                                return null;
                            }
                            var end = (numbers[k + 5] + ox, numbers[k + 6] + oy);
                            if (!EllipticalArc(run, pen, numbers[k], numbers[k + 1], numbers[k + 2], numbers[k + 3] == 1, numbers[k + 4] == 1, end, size))
                            {
                                fault = $"command {index} '{c}' has an arc radius past {MostReach} UV either way once scaled up to reach its end point (SVG F.6.6), the most allowed (the image is 0..1)";
                                return null;
                            }
                            pen = end;
                            break;
                    }
                    prev = upper;
                    continue;
                }
                var rel = relative && !(upper == 'M' && k == 0 && index == 1);
                double u = upper == 'V' ? pen.U : numbers[k] + (rel ? pen.U : 0);
                double v = upper switch
                {
                    'H' => pen.V,
                    'V' => numbers[k] + (rel ? pen.V : 0),
                    _ => numbers[k + 1] + (rel ? pen.V : 0),
                };
                pen = (u, v);
                if (Far(pen)) { fault = Beyond(index, c); return null; }
                if (upper == 'M' && k == 0)
                {
                    if (run is { Count: > 0 }) { marks.Add(new Polyline(run, false)); done += run.Count; }
                    run = [pen];
                    start = pen;
                }
                else (run ??= [start]).Add(pen);
                prev = upper;
            }
        }
        if ((fault = Overflowing()) is not null) return null;
        if (run is { Count: > 0 }) marks.Add(new Polyline(run, false));
        return marks;
    }

    private static double Length(double x, double y) => Math.Sqrt(x * x + y * y);

    /// <summary>atan2 in basic operations and sqrt only (the platform's is not promised bit-identical): the ratio is halved twice, then a Taylor series.</summary>
    private static double Angle(double y, double x)
    {
        if (x == 0 && y == 0) return 0;
        double ax = Math.Abs(x), ay = Math.Abs(y);
        var t = Math.Min(ax, ay) / Math.Max(ax, ay);
        for (var k = 0; k < 2; k++) t /= 1 + Math.Sqrt(1 + t * t);
        double t2 = t * t, term = t, sum = 0;
        for (var k = 0; k < 14; k++) { sum += term / (2 * k + 1) * (k % 2 == 0 ? 1 : -1); term *= t2; }
        var a = 4 * sum;
        if (ay > ax) a = Math.PI / 2 - a;
        if (x < 0) a = Math.PI - a;
        return y < 0 ? -a : a;
    }

    private static int Steps(double bound, int size) =>
        (int)Math.Min(Flattening.MostSteps, Math.Max(1, Math.Ceiling(Math.Sqrt(bound * size / (8 * Flattening.Tolerance)))));

    private static void Cubic(List<(double U, double V)> into, (double U, double V) a, (double U, double V) b,
        (double U, double V) c, (double U, double V) d, int size)
    {
        double Second((double U, double V) p, (double U, double V) q, (double U, double V) r) =>
            Length(p.U - 2 * q.U + r.U, p.V - 2 * q.V + r.V);
        var n = Steps(6 * Math.Max(Second(a, b, c), Second(b, c, d)), size);
        for (var k = 1; k <= n; k++)
        {
            double t = (double)k / n, m = 1 - t;
            double w0 = m * m * m, w1 = 3 * m * m * t, w2 = 3 * m * t * t, w3 = t * t * t;
            into.Add(k == n ? d : (w0 * a.U + w1 * b.U + w2 * c.U + w3 * d.U, w0 * a.V + w1 * b.V + w2 * c.V + w3 * d.V));
        }
    }

    private static void Quadratic(List<(double U, double V)> into, (double U, double V) a, (double U, double V) b,
        (double U, double V) c, int size)
    {
        var n = Steps(2 * Length(a.U - 2 * b.U + c.U, a.V - 2 * b.V + c.V), size);
        for (var k = 1; k <= n; k++)
        {
            double t = (double)k / n, m = 1 - t;
            double w0 = m * m, w1 = 2 * m * t, w2 = t * t;
            into.Add(k == n ? c : (w0 * a.U + w1 * b.U + w2 * c.U, w0 * a.V + w1 * b.V + w2 * c.V));
        }
    }

    /// <summary>
    /// SVG's arc from the pen to <paramref name="to"/> (F.6.5 endpoint to centre, F.6.6 radii scaled up), as points; false,
    /// drawing nothing, when a radius scaled up passes <see cref="MostReach"/> (RV-213: a tiny radius scales without bound).
    /// </summary>
    private static bool EllipticalArc(List<(double U, double V)> into, (double U, double V) from, double rx, double ry,
        double rotation, bool large, bool sweep, (double U, double V) to, int size)
    {
        if (from == to) return true;
        rx = Math.Abs(rx);
        ry = Math.Abs(ry);
        if (rx == 0 || ry == 0) { into.Add(to); return true; }
        var (sin, cos) = ShapeNode.SinCos(rotation * Math.PI / 180);
        double hu = (from.U - to.U) / 2, hv = (from.V - to.V) / 2;
        double x1 = cos * hu + sin * hv, y1 = -sin * hu + cos * hv;
        var lambda = x1 * x1 / (rx * rx) + y1 * y1 / (ry * ry);
        if (lambda > 1) { var s = Math.Sqrt(lambda); rx *= s; ry *= s; }
        if (rx > MostReach || ry > MostReach) return false;
        var num = rx * rx * ry * ry - rx * rx * y1 * y1 - ry * ry * x1 * x1;
        var den = rx * rx * y1 * y1 + ry * ry * x1 * x1;
        var coef = (large == sweep ? -1 : 1) * Math.Sqrt(Math.Max(0, num / den));
        double cx1 = coef * rx * y1 / ry, cy1 = -coef * ry * x1 / rx;
        double cu = cos * cx1 - sin * cy1 + (from.U + to.U) / 2, cv = sin * cx1 + cos * cy1 + (from.V + to.V) / 2;
        double ux = (x1 - cx1) / rx, uy = (y1 - cy1) / ry, vx = (-x1 - cx1) / rx, vy = (-y1 - cy1) / ry;
        var start = Angle(uy, ux);
        var delta = Angle(vy, vx) - start;
        if (!sweep && delta > 0) delta -= 2 * Math.PI;
        else if (sweep && delta < 0) delta += 2 * Math.PI;
        const double Degrees = 180 / Math.PI;
        Flattening.Arc(into, cu, cv, rx, ry, rotation, start * Degrees, delta * Degrees, size, withStart: false);
        into[^1] = to;
        return true;
    }

    private static void SkipSeparators(string d, ref int i)
    {
        while (i < d.Length && (d[i] == ',' || char.IsWhiteSpace(d[i]))) i++;
    }

    /// <summary>An SVG number at <paramref name="i"/>: sign, digits, a point and digits, an exponent.</summary>
    private static bool TryNumber(string d, ref int i, out double value, out bool bad)
    {
        value = 0;
        bad = false;
        var j = i;
        if (j < d.Length && (d[j] == '+' || d[j] == '-')) j++;
        var digits = 0;
        while (j < d.Length && char.IsAsciiDigit(d[j])) { j++; digits++; }
        if (j < d.Length && d[j] == '.') { j++; while (j < d.Length && char.IsAsciiDigit(d[j])) { j++; digits++; } }
        if (digits == 0) return false;
        if (j < d.Length && (d[j] == 'e' || d[j] == 'E'))
        {
            var k = j + 1;
            if (k < d.Length && (d[k] == '+' || d[k] == '-')) k++;
            if (k < d.Length && char.IsAsciiDigit(d[k])) { while (k < d.Length && char.IsAsciiDigit(d[k])) k++; j = k; }
        }
        value = double.Parse(d.AsSpan(i, j - i), NumberStyles.Float, CultureInfo.InvariantCulture);
        i = j;
        bad = !double.IsFinite(value);
        return !bad;
    }
}
