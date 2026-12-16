using System.Globalization;

namespace Carve.Core;

/// <summary>The four kinds of <see cref="Relationship"/> (M-11, T-337, after D-3).</summary>
public enum RelationshipKind
{
    /// <summary><c>rests_on {a, on?, axis?}</c>: <c>a</c> sits on <c>on</c> (or on the ground, y = 0, when <c>on</c> is left out) along <c>axis</c>.</summary>
    RestsOn,

    /// <summary><c>centred_on {a, on, axes}</c>: <c>a</c>'s centre is <c>on</c>'s on each of <c>axes</c>.</summary>
    CentredOn,

    /// <summary><c>clear_of {a, b, min?}</c>: <c>a</c> keeps at least <c>min</c> from <c>b</c>.</summary>
    ClearOf,

    /// <summary><c>symmetric {a, b?, axis, at?}</c>: <c>a</c> mirrors <c>b</c> (or itself) across the plane <c>axis = at</c>.</summary>
    Symmetric,
}

/// <summary>
/// A named relationship between parts of a model (M-11, T-337), declared by <c>relate</c> and kept by every edit, undo and the
/// Carve file. Whether it holds is measured elsewhere (T-339); this is what was declared, defaults filled in. <see cref="B"/> is
/// the second operand: <c>on</c> for <see cref="RelationshipKind.RestsOn"/> and <see cref="RelationshipKind.CentredOn"/>, <c>b</c>
/// otherwise; null for the ground (rests_on) or for <c>a</c> against itself (symmetric). <see cref="Axis"/> is a signed axis
/// (<c>-y</c>) for rests_on and a plain one (<c>z</c>) for symmetric; <see cref="Axes"/> is centred_on's; <see cref="At"/> is
/// symmetric's plane; <see cref="Min"/> is clear_of's distance. A field the kind does not take is null.
/// </summary>
public sealed record Relationship(string Name, RelationshipKind Kind, string A, string? B, string? Axis, string? Axes, double? At, double? Min, double Tolerance)
{
    /// <summary>The tolerance, in metres, when none is given.</summary>
    public const double DefaultTolerance = 0.001;

    /// <summary>The signed axes rests_on takes, as T-336's gap does.</summary>
    public static readonly IReadOnlyList<string> SignedAxes = ["+x", "-x", "+y", "-y", "+z", "-z"];

    /// <summary>A kind's name as tools and the file write it (<c>rests_on</c>).</summary>
    public static string KindName(RelationshipKind kind) => kind switch
    {
        RelationshipKind.RestsOn => "rests_on",
        RelationshipKind.CentredOn => "centred_on",
        RelationshipKind.ClearOf => "clear_of",
        _ => "symmetric",
    };

    /// <summary>The kind named <paramref name="name"/>, or null.</summary>
    public static RelationshipKind? KindOf(string? name) =>
        Enum.GetValues<RelationshipKind>().Cast<RelationshipKind?>().FirstOrDefault(k => KindName(k!.Value) == name);

    /// <summary>The names of the kinds, for an error.</summary>
    public static string KindNames => string.Join(", ", Enum.GetValues<RelationshipKind>().Select(KindName));

    /// <summary>The name the second operand goes by for <paramref name="kind"/>: <c>on</c> or <c>b</c>.</summary>
    public static string SecondName(RelationshipKind kind) => kind is RelationshipKind.RestsOn or RelationshipKind.CentredOn ? "on" : "b";

    /// <summary>
    /// A relationship as declared, its defaults filled in: rests_on's axis <c>-y</c>, clear_of's min 0, symmetric's at 0, and
    /// a tolerance of <see cref="DefaultTolerance"/>. A field the kind does not take is left as given, for <see cref="Problems"/> to name.
    /// </summary>
    public static Relationship Declared(string name, RelationshipKind kind, string a, string? b, string? axis, string? axes, double? at, double? min, double? tolerance) =>
        new(name, kind, a, b,
            axis ?? (kind == RelationshipKind.RestsOn ? "-y" : null), axes,
            at ?? (kind == RelationshipKind.Symmetric ? 0 : null),
            min ?? (kind == RelationshipKind.ClearOf ? 0 : null),
            tolerance ?? DefaultTolerance);

    /// <summary>
    /// Every problem of <paramref name="r"/>, each by the argument it is in (<c>on</c>, <c>axes</c>, <c>tolerance</c>): a field
    /// its kind does not take or one it needs left out, a value out of range, two operands that are one part, and, when
    /// <paramref name="model"/> is given, an operand that names no part (or mesh) of it. With no model (a file being read) the
    /// operands are not looked up, since a relationship whose part is gone is kept (the person's ruling).
    /// </summary>
    public static IReadOnlyList<(string Field, string Problem)> Problems(Relationship r, Model? model = null)
    {
        ArgumentNullException.ThrowIfNull(r);
        var problems = new List<(string, string)>();
        var kind = KindName(r.Kind);
        var second = SecondName(r.Kind);
        if (string.IsNullOrEmpty(r.Name)) problems.Add(("name", "a relationship needs a non-empty name"));
        if (string.IsNullOrEmpty(r.A)) problems.Add(("a", "a relationship needs a part a"));
        void NotTaken(string field, bool given)
        {
            if (given) problems.Add((field, $"{kind} takes no {field}"));
        }
        switch (r.Kind)
        {
            case RelationshipKind.RestsOn:
                if (r.Axis is null || !SignedAxes.Contains(r.Axis))
                    problems.Add(("axis", $"rests_on's axis is one of {string.Join(" ", SignedAxes)}, not '{r.Axis}'"));
                else if (r.B is null && r.Axis != "-y")
                    problems.Add(("axis", $"with no on (the ground, y = 0), the axis must be -y, not {r.Axis}"));
                NotTaken("axes", r.Axes is not null);
                NotTaken("at", r.At is not null);
                NotTaken("min", r.Min is not null);
                break;
            case RelationshipKind.CentredOn:
                if (r.B is null) problems.Add(("on", "centred_on needs on, the part a is centred on"));
                if (string.IsNullOrEmpty(r.Axes) || r.Axes.Any(c => c is not ('x' or 'y' or 'z')) || r.Axes.Distinct().Count() != r.Axes.Length)
                    problems.Add(("axes", $"axes is a non-empty string of distinct letters from xyz (\"z\", \"xz\"), not '{r.Axes}'"));
                NotTaken("axis", r.Axis is not null);
                NotTaken("at", r.At is not null);
                NotTaken("min", r.Min is not null);
                break;
            case RelationshipKind.ClearOf:
                if (r.B is null) problems.Add(("b", "clear_of needs b, the part a stays clear of"));
                if (r.Min is not { } min || !double.IsFinite(min) || min < 0)
                    problems.Add(("min", $"min is a distance in metres, 0 or more, not {Describe(r.Min)}"));
                NotTaken("axis", r.Axis is not null);
                NotTaken("axes", r.Axes is not null);
                NotTaken("at", r.At is not null);
                break;
            default:
                if (r.Axis is not ("x" or "y" or "z")) problems.Add(("axis", $"symmetric's axis is x, y or z, not '{r.Axis}'"));
                if (r.At is not { } at || !double.IsFinite(at)) problems.Add(("at", $"at is a finite number, not {Describe(r.At)}"));
                NotTaken("axes", r.Axes is not null);
                NotTaken("min", r.Min is not null);
                break;
        }
        if (!double.IsFinite(r.Tolerance) || r.Tolerance <= 0)
            problems.Add(("tolerance", $"tolerance is a distance in metres, more than 0, not {Describe(r.Tolerance)}"));
        if (r.B is not null && r.B == r.A) problems.Add((second, $"a and {second} are both '{r.A}'; a relationship is between two parts"));
        if (model is not null)
        {
            if (!string.IsNullOrEmpty(r.A) && !Names(model, r.A)) problems.Add(("a", NoPart(model, r.A)));
            if (r.B is not null && !Names(model, r.B)) problems.Add((second, NoPart(model, r.B)));
        }
        return problems;
    }

    private static bool Names(Model model, string name) => model.FindPart(name) is not null || model.Find(name) is not null;

    private static string NoPart(Model model, string name) =>
        model.Parts.Count == 0 ? $"no part named '{name}'; the model has no parts" : $"no part named '{name}'; the parts are {NameList.Quoted(model.Parts.Select(p => p.Name))}";

    private static string Describe(double? x) => x is { } v ? v.ToString("R", CultureInfo.InvariantCulture) : "missing";
}
