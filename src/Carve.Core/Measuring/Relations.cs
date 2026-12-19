using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Carve.Core.Measuring;

/// <summary>
/// Whether one declared <see cref="Relationship"/> holds on the model as it is (M-11, T-339). <see cref="Measured"/> holds what
/// was measured (<c>gap</c>, <c>offset</c>, <c>distance</c> or <c>worst</c>, in metres, rounded to the micrometre); <see cref="Note"/>
/// says what was not tested (clear_of against an open part), never a break.
/// </summary>
public sealed record RelationState(string Name, bool Holds, IReadOnlyDictionary<string, object?> Measured, string Message, string? Note = null);

/// <summary>
/// Measures every declared relationship on each part's live geometry, never a kept level (M-11, T-339). A part that does not exist
/// or has no geometry breaks its relationship (the person's ruling). States are kept against the model instance, so asking again
/// for a model already measured (the model before an edit) costs nothing.
/// </summary>
public static class Relations
{
    private static readonly ConditionalWeakTable<Model, IReadOnlyList<RelationState>> Kept = [];

    /// <summary>One state per relationship of <paramref name="model"/>, in declaration order.</summary>
    public static IReadOnlyList<RelationState> Evaluate(Model model)
    {
        ArgumentNullException.ThrowIfNull(model);
        if (model.Relationships.Count == 0) return [];
        return Kept.GetValue(model, m =>
        {
            var placed = new Dictionary<string, Measure.Placed?>();
            Measure.Placed? Place(string name) => placed.TryGetValue(name, out var p) ? p : placed[name] = Measure.Placement(m, name);
            return [.. m.Relationships.Select(r => Evaluate(m, r, Place))];
        });
    }

    private static RelationState Evaluate(Model model, Relationship r, Func<string, Measure.Placed?> place)
    {
        var lost = Lost(model, r.A, place) ?? (r.B is null ? null : Lost(model, r.B, place));
        if (lost is not null) return new RelationState(r.Name, false, new Dictionary<string, object?>(), lost);
        var a = place(r.A)!;
        var b = r.B is null ? null : place(r.B);
        var tolerance = (float)r.Tolerance;
        return r.Kind switch
        {
            RelationshipKind.RestsOn => RestsOn(r, a, b, tolerance),
            RelationshipKind.CentredOn => CentredOn(r, a, b!, tolerance),
            RelationshipKind.ClearOf => ClearOf(r, a, b!, tolerance),
            _ => Symmetric(r, a, b ?? a, tolerance),
        };
    }

    private static string? Lost(Model model, string name, Func<string, Measure.Placed?> place) =>
        model.FindPart(name) is null ? $"part {name} does not exist"
        : place(name) is null ? $"part {name} has no geometry"
        : null;

    private static RelationState RestsOn(Relationship r, Measure.Placed a, Measure.Placed? on, float tolerance)
    {
        var where = on is null ? "the ground" : on.Name;
        var along = on is null ? "" : $" along {r.Axis}";
        float? gap = on is null
            ? Measure.Points(a).Min(p => p.Y)
            : Measure.Gap(a, on, Measure.Direction(r.Axis!), resting: true)?.Gap;
        var measured = new Dictionary<string, object?> { ["gap"] = gap is { } g ? Round(g) : null };
        if (gap is not { } x) return new RelationState(r.Name, false, measured, $"{a.Name} is not over {where}{along}");
        var message = x < 0
            ? $"{a.Name} is {Show(-x)} m into {where}{along}"
            : $"{a.Name} is {Show(x)} m {(r.Axis == "-y" ? "above" : "away from")} {where}{along}";
        return new RelationState(r.Name, MathF.Abs(x) <= tolerance, measured, message);
    }

    private static RelationState CentredOn(Relationship r, Measure.Placed a, Measure.Placed on, float tolerance)
    {
        var (ca, cb) = (Centre(a), Centre(on));
        var offset = new Dictionary<string, object?>();
        var off = new List<string>();
        foreach (var axis in r.Axes!)
        {
            var d = Component(ca, axis) - Component(cb, axis);
            offset[axis.ToString()] = Round(d);
            if (MathF.Abs(d) > tolerance) off.Add($"{Show(MathF.Abs(d))} m along {(d < 0 ? '-' : '+')}{axis}");
        }
        var message = off.Count == 0
            ? $"{a.Name} is centred on {on.Name} in {r.Axes}"
            : $"{a.Name}'s centre is {string.Join(" and ", off)} from {on.Name}'s";
        return new RelationState(r.Name, off.Count == 0, new Dictionary<string, object?> { ["offset"] = offset }, message);
    }

    private static RelationState ClearOf(Relationship r, Measure.Placed a, Measure.Placed b, float tolerance)
    {
        var overlap = Measure.Overlap(a, b);
        var min = (float)r.Min!.Value;
        // RV-162: inside already breaks it, so the closest pair is searched only to min + tolerance (null past it); a part that is
        // not inside keeps its exact distance, which the message reports.
        var inside = overlap.AInsideB == true || overlap.BInsideA == true;
        var distance = Measure.Between(a, b, inside ? min + tolerance : float.PositiveInfinity)?.Distance;
        var measured = new Dictionary<string, object?> { ["distance"] = distance is { } x ? Round(x) : null };
        var open = new[] { (overlap.AInsideB, b.Name), (overlap.BInsideA, a.Name) }.Where(x => x.Item1 is null).Select(x => x.Name).ToList();
        var note = open.Count == 0 ? null : $"containment not tested: {string.Join(" and ", open)} {(open.Count == 1 ? "is" : "are")} open";
        var (holds, message) =
            overlap.AInsideB == true ? (false, $"{a.Name} is inside {b.Name}")
            : overlap.BInsideA == true ? (false, $"{b.Name} is inside {a.Name}")
            : overlap.Crosses ? (false, $"{a.Name} crosses {b.Name}")
            : distance < min - tolerance ? (false, $"{a.Name} is {Show(distance!.Value)} m from {b.Name}, under min {Show(min)}")
            : (true, $"{a.Name} is {Show(distance!.Value)} m from {b.Name}");
        return new RelationState(r.Name, holds, measured, message, note);
    }

    private static RelationState Symmetric(Relationship r, Measure.Placed a, Measure.Placed b, float tolerance)
    {
        var axis = r.Axis![0];
        var at = (float)r.At!.Value;
        var pa = Measure.Points(a).Distinct().ToArray();
        var pb = ReferenceEquals(a, b) ? pa : Measure.Points(b).Distinct().ToArray();
        var worst = MathF.Max(Worst(pb, pa, axis, at, tolerance), ReferenceEquals(a, b) ? 0 : Worst(pa, pb, axis, at, tolerance));
        var plane = $"{axis} = {Show(at)}";
        var message = ReferenceEquals(a, b)
            ? $"{a.Name} mirrors itself across {plane} within {Show(worst)} m"
            : $"{b.Name} mirrors {a.Name} across {plane} within {Show(worst)} m";
        return new RelationState(r.Name, worst <= tolerance, new Dictionary<string, object?> { ["worst"] = Round(worst) }, message);
    }

    /// <summary>
    /// The largest distance from a point of <paramref name="from"/> to the mirror (across <paramref name="axis"/> = <paramref name="at"/>)
    /// of its nearest point of <paramref name="to"/>. A spatial hash of the mirrored points, cells the tolerance wide, finds every match
    /// within the tolerance in the 27 cells about a point; only a point with none there is searched against them all.
    /// </summary>
    private static float Worst(Vector3[] from, Vector3[] to, char axis, float at, float tolerance)
    {
        var cell = MathF.Max(tolerance, 1e-5f);
        (int, int, int) Key(Vector3 p) => ((int)MathF.Floor(p.X / cell), (int)MathF.Floor(p.Y / cell), (int)MathF.Floor(p.Z / cell));
        var mirrored = to.Select(p => Mirror(p, axis, at)).ToArray();
        var grid = new Dictionary<(int, int, int), List<Vector3>>();
        foreach (var m in mirrored)
        {
            var key = Key(m);
            if (!grid.TryGetValue(key, out var list)) grid[key] = list = [];
            list.Add(m);
        }
        var worst = 0f;
        foreach (var p in from)
        {
            var (x, y, z) = Key(p);
            var best = float.PositiveInfinity;
            for (var i = -1; i <= 1; i++)
                for (var j = -1; j <= 1; j++)
                    for (var k = -1; k <= 1; k++)
                        if (grid.TryGetValue((x + i, y + j, z + k), out var near))
                            foreach (var m in near) best = MathF.Min(best, Vector3.Distance(p, m));
            if (best > cell) best = mirrored.Min(m => Vector3.Distance(p, m)); // nothing within a cell: its true nearest, for the report
            worst = MathF.Max(worst, best);
        }
        return worst;
    }

    private static Vector3 Mirror(Vector3 p, char axis, float at) => axis switch
    {
        'x' => p with { X = 2 * at - p.X },
        'y' => p with { Y = 2 * at - p.Y },
        _ => p with { Z = 2 * at - p.Z },
    };

    private static Vector3 Centre(Measure.Placed p)
    {
        var (min, max) = (new Vector3(float.PositiveInfinity), new Vector3(float.NegativeInfinity));
        foreach (var v in Measure.Points(p)) (min, max) = (Vector3.Min(min, v), Vector3.Max(max, v));
        return (min + max) / 2;
    }

    private static float Component(Vector3 v, char axis) => axis switch { 'x' => v.X, 'y' => v.Y, _ => v.Z };

    private static double Round(float x) => Math.Round((double)x, 6) + 0.0; // + 0.0 turns -0 into 0

    private static string Show(float x) => Round(x).ToString(CultureInfo.InvariantCulture);
}
