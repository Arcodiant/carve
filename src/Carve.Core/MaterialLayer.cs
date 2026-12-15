using System.Collections;
using System.Globalization;

namespace Carve.Core;

/// <summary>How a layer is laid over what is below it (M-30): patina's <c>blend</c> modes, by their lowercase names.</summary>
public enum BlendMode { Mix, Multiply, Add, Subtract, Difference, Min, Max }

/// <summary>The map a <see cref="LayerMask"/> may read (M-30): baked ambient occlusion or curvature.</summary>
public enum MaskMapKind { Occlusion, Curvature }

/// <summary>
/// One channel of a <see cref="MaterialLayer"/> (M-30, T-265): exactly one of a flat colour (<see cref="Colour"/>, sRGB
/// <c>#RRGGBB</c>, for <c>base_colour</c> and <c>emissive</c>), a flat factor (<see cref="Factor"/>, 0 to 1, for
/// <c>metallic</c>, <c>roughness</c> and <c>occlusion</c>) or a texture graph's output (<see cref="Graph"/>).
/// </summary>
public sealed record LayerChannel(string? Colour = null, float? Factor = null, MaterialGraph? Graph = null)
{
    public static LayerChannel Flat(string hex) => new(Colour: hex);

    public static LayerChannel Flat(float factor) => new(Factor: factor);

    public static LayerChannel Of(MaterialGraph graph) => new(Graph: graph);
}

/// <summary>
/// A mask term reading a baked map (M-30, T-265): occlusion (<see cref="Rays"/>, <see cref="Reach"/> in metres) or
/// curvature (<see cref="Width"/> in metres); the parameters of the other kind are 0. The map's <c>[Lo, Hi]</c> is mapped to
/// 0..1, clamped, then inverted when <see cref="Invert"/> (which belongs to this term alone).
/// </summary>
public sealed record MaskMap(MaskMapKind Kind, float Lo, float Hi, bool Invert = false, int Rays = 0, float Reach = 0f, float Width = 0f)
{
    public static MaskMap Occlusion(int rays, float reach, float lo, float hi, bool invert = false) =>
        new(MaskMapKind.Occlusion, lo, hi, invert, Rays: rays, Reach: reach);

    public static MaskMap Curvature(float width, float lo, float hi, bool invert = false) =>
        new(MaskMapKind.Curvature, lo, hi, invert, Width: width);
}

/// <summary>
/// Where a <see cref="MaterialLayer"/> shows (M-30, T-265): the product of its terms, at least one. At most one of
/// <see cref="Group"/> (a group's faces), <see cref="Material"/> (the faces wearing a material) or <see cref="Faces"/> (face
/// ids kept on each mesh they are on, <see cref="FaceStyle.FaceMasks"/>, so they follow edits as a group does); a
/// <see cref="Map"/>; and a <see cref="Breakup"/>, a texture graph's output.
/// </summary>
public sealed record LayerMask(string? Group = null, string? Material = null, bool Faces = false, MaskMap? Map = null, MaterialGraph? Breakup = null)
{
    /// <summary>Every problem of this mask, each named by its field below <c>mask</c> (<c>map.range</c>, <c>breakup</c>), or a blank field for the whole.</summary>
    public IReadOnlyList<(string Field, string Problem)> Problems()
    {
        var problems = new List<(string, string)>();
        var selections = (Group is null ? 0 : 1) + (Material is null ? 0 : 1) + (Faces ? 1 : 0);
        if (selections == 0 && Map is null && Breakup is null)
            problems.Add(("", "a mask has at least one term: one of group, material or faces; map; breakup"));
        if (selections > 1) problems.Add(("", "a mask has at most one of group, material and faces"));
        if (Group is { } g && FaceStyle.GroupNameProblem(g) is { } bad) problems.Add(("group", bad));
        if (Material is { } m && Core.Material.NameProblem(m, existing: true) is { } badMaterial) problems.Add(("material", badMaterial));
        if (Map is { } map)
        {
            if (!float.IsFinite(map.Lo) || !float.IsFinite(map.Hi) || map.Lo < 0f || map.Hi > 1f || map.Lo >= map.Hi)
                problems.Add(("map.range", string.Create(CultureInfo.InvariantCulture,
                    $"range is [{map.Lo:R}, {map.Hi:R}]; it is [lo, hi] with 0 <= lo < hi <= 1")));
            if (map.Kind == MaskMapKind.Occlusion)
            {
                if (map.Rays < 1 || map.Rays > Baking.Bake.MaxRays)
                    problems.Add(("map.occlusion.rays", string.Create(CultureInfo.InvariantCulture, $"rays is {map.Rays}; it is a whole number from 1 to {Baking.Bake.MaxRays}")));
                if (!float.IsFinite(map.Reach) || map.Reach <= 0f)
                    problems.Add(("map.occlusion.reach", string.Create(CultureInfo.InvariantCulture, $"reach is {map.Reach:R}; it is a number of metres above 0")));
                if (map.Width != 0f) problems.Add(("map.occlusion", "an occlusion map has no width"));
            }
            else
            {
                if (!float.IsFinite(map.Width) || map.Width <= 0f)
                    problems.Add(("map.curvature.width", string.Create(CultureInfo.InvariantCulture, $"width is {map.Width:R}; it is a number of metres above 0")));
                if (map.Rays != 0 || map.Reach != 0f) problems.Add(("map.curvature", "a curvature map has no rays or reach"));
            }
        }
        if (Breakup?.Problem() is { } breakup) problems.Add(("breakup", breakup));
        return problems;
    }
}

/// <summary>
/// One layer of a <see cref="Material"/>'s stack (M-30, T-265): its channels, each null (passing through what is below) or
/// a <see cref="LayerChannel"/>, a normal that is null or a graph output, laid by <see cref="Mode"/> at <see cref="Opacity"/>
/// where its <see cref="Mask"/> is.
/// </summary>
public sealed record MaterialLayer(
    string Name,
    LayerMask Mask,
    LayerChannel? BaseColour = null,
    LayerChannel? Metallic = null,
    LayerChannel? Roughness = null,
    LayerChannel? Emissive = null,
    LayerChannel? Occlusion = null,
    MaterialGraph? Normal = null,
    BlendMode Mode = BlendMode.Mix,
    float Opacity = 1f)
{
    /// <summary>The six channels with their field names, in record order (null when left out).</summary>
    public IReadOnlyList<(string Field, LayerChannel? Channel)> Channels =>
    [
        ("base_colour", BaseColour),
        ("metallic", Metallic),
        ("roughness", Roughness),
        ("emissive", Emissive),
        ("occlusion", Occlusion),
        ("normal", Normal is null ? null : LayerChannel.Of(Normal)),
    ];

    /// <summary>Every graph the layer names: its channels' and its mask's breakup.</summary>
    public IEnumerable<MaterialGraph> Graphs =>
        Channels.Select(c => c.Channel?.Graph).Append(Mask?.Breakup).OfType<MaterialGraph>();

    /// <summary>The mode's name in the file and the tools: <c>mix</c>, <c>multiply</c> and so on.</summary>
    public static string ModeName(BlendMode mode) => mode.ToString().ToLowerInvariant();

    /// <summary>The mode named <paramref name="name"/>, or null.</summary>
    public static BlendMode? ModeOf(string? name) =>
        Enum.GetValues<BlendMode>().Cast<BlendMode?>().FirstOrDefault(m => ModeName(m!.Value) == name);

    /// <summary>The mode names, quoted and comma-separated.</summary>
    public static string ModeNames => NameList.Quoted(Enum.GetValues<BlendMode>().Select(ModeName));

    /// <summary>Why <paramref name="name"/> cannot name a layer, or null: it is not empty.</summary>
    public static string? NameProblem(string? name) => string.IsNullOrEmpty(name) ? "a layer name must not be empty" : null;

    /// <summary>Every problem of this layer, each named by its field (<c>name</c>, <c>roughness</c>, <c>mask.map.range</c>).</summary>
    public IReadOnlyList<(string Field, string Problem)> Problems()
    {
        var problems = new List<(string, string)>();
        if (NameProblem(Name) is { } name) problems.Add(("name", name));
        foreach (var (field, channel) in Channels)
        {
            if (channel is null) continue;
            var colour = field is "base_colour" or "emissive";
            var set = (channel.Colour is null ? 0 : 1) + (channel.Factor is null ? 0 : 1) + (channel.Graph is null ? 0 : 1);
            if (set != 1 || (colour ? channel.Factor : (object?)channel.Colour) is not null)
                problems.Add((field, colour ? $"{field} is a colour #RRGGBB or a graph output" : $"{field} is a number from 0 to 1 or a graph output"));
            else if (channel.Colour is { } hex && FaceStyle.ColourProblem(hex) is { } bad) problems.Add((field, bad));
            else if (channel.Factor is { } f && Material.FactorProblem(field, f) is { } badFactor) problems.Add((field, badFactor));
            else if (channel.Graph?.Problem() is { } badGraph) problems.Add((field, badGraph));
        }
        if (!Enum.IsDefined(Mode)) problems.Add(("mode", $"mode is not one of {ModeNames}"));
        if (Material.FactorProblem("opacity", Opacity) is { } opacity) problems.Add(("opacity", opacity));
        if (Mask is null) problems.Add(("mask", "a layer has a mask"));
        else problems.AddRange(Mask.Problems().Select(p => (p.Field.Length == 0 ? "mask" : "mask." + p.Field, p.Problem)));
        return problems;
    }
}

/// <summary>
/// A material's layers, bottom to top over its own fields (M-30, T-265). Immutable and equal by value, so a
/// <see cref="Material"/> with none is equal to one made before layers existed.
/// </summary>
public sealed class LayerStack : IReadOnlyList<MaterialLayer>, IEquatable<LayerStack>
{
    private readonly MaterialLayer[] _layers;

    private LayerStack(MaterialLayer[] layers) => _layers = layers;

    public static LayerStack Empty { get; } = new([]);

    public static LayerStack Of(IEnumerable<MaterialLayer> layers) => new([.. layers]);

    public MaterialLayer this[int index] => _layers[index];

    public int Count => _layers.Length;

    /// <summary>The index of the layer named <paramref name="name"/>, or -1.</summary>
    public int IndexOf(string name) => Array.FindIndex(_layers, l => l.Name == name);

    public IEnumerator<MaterialLayer> GetEnumerator() => ((IEnumerable<MaterialLayer>)_layers).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public bool Equals(LayerStack? other) => other is not null && _layers.AsSpan().SequenceEqual(other._layers);

    public override bool Equals(object? obj) => Equals(obj as LayerStack);

    public override int GetHashCode() => _layers.Length;
}
