using System.Globalization;

namespace Patina.Graphs.Nodes.Drawing;

/// <summary>
/// SVG path data read into a mark (T-376): the line commands <c>M m L l H h V v Z z</c>, absolute and relative, with
/// SVG's implicit repeats (numbers after <c>M</c> are further <c>L</c>s, after <c>m</c> further <c>l</c>s), numbers
/// parted by commas, spaces or their own signs and points (<c>0.1-0.2.5</c> is 0.1, -0.2, 0.5). A first <c>m</c> is
/// absolute, and after <c>Z</c> the pen is back at the run's start. Commands are counted from 1 as written, for faults.
/// At most <see cref="MostCharacters"/> characters. T-377 adds the curve commands here, flattened at <c>size</c>.
/// </summary>
public static class PathData
{
    /// <summary>The longest <c>d</c> taken, in characters: room for about 800 line commands of four-decimal points.</summary>
    public const int MostCharacters = 16384;

    public const string Known = "M L H V Z, either case";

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
            var take = upper switch { 'M' or 'L' => 2, 'H' or 'V' => 1, 'Z' => 0, _ => -1 };
            if (take < 0) { fault = $"command {index} '{c}' is not a path command here ({Known})"; return null; }
            if (index == 1 && upper != 'M') { fault = $"command 1 '{c}' must be M or m: a path starts by moving the pen"; return null; }
            if (take == 0 ? numbers.Count != 0 : numbers.Count == 0 || numbers.Count % take != 0)
            {
                var wants = take switch { 0 => "no numbers", 1 => "one or more numbers", _ => "one or more pairs of numbers" };
                fault = $"command {index} '{c}' has {numbers.Count} number{(numbers.Count == 1 ? "" : "s")}, but takes {wants}";
                return null;
            }
            if (upper == 'Z')
            {
                if (run is { Count: > 0 }) marks.Add(new Polyline(run, true));
                run = null;
                pen = start;
                continue;
            }
            for (var k = 0; k < numbers.Count; k += take)
            {
                var rel = relative && !(upper == 'M' && k == 0 && index == 1);
                double u = upper == 'V' ? pen.U : numbers[k] + (rel ? pen.U : 0);
                double v = upper switch
                {
                    'H' => pen.V,
                    'V' => numbers[k] + (rel ? pen.V : 0),
                    _ => numbers[k + 1] + (rel ? pen.V : 0),
                };
                pen = (u, v);
                if (upper == 'M' && k == 0)
                {
                    if (run is { Count: > 0 }) marks.Add(new Polyline(run, false));
                    run = [pen];
                    start = pen;
                }
                else (run ??= [start]).Add(pen);
            }
        }
        if (run is { Count: > 0 }) marks.Add(new Polyline(run, false));
        return marks;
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
