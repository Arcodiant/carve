namespace Patina.Graphs.Nodes.Drawing;

/// <summary>
/// The parameters every drawing node shares, defined once (T-376), each node's <see cref="NodeType.Parameters"/> starting
/// with <see cref="Shared"/> and its <see cref="NodeType.CheckParameters"/> yielding <see cref="Check"/>'s faults.
/// <list type="bullet">
/// <item><c>rect</c>: <c>[u0, v0, u1, v1]</c>, each 0..1, default the whole image; <c>u0 &lt; u1</c> and <c>v0 &lt; v1</c>.
/// It only clips, by area at an eighth of a texel (T-376's ruling S): a texel counts the share of its samples' spans inside
/// it, a texel with no area inside it is exactly 0, and it does not move or scale the mark.</item>
/// <item><c>width</c>: the stroke's full width in UV units of the image's side, 0..0.25, default 0.004.</item>
/// <item><c>fill</c>: <c>stroke</c>, <c>fill</c> or <c>both</c>, default <c>stroke</c>.</item>
/// <item><c>rotation</c>: degrees, -360..360, default 0; the mark turns about the centre of <c>rect</c>, clockwise as seen
/// (v runs down).</item>
/// </list>
/// </summary>
public static class DrawingParameters
{
    public static IReadOnlyList<ParamSpec> Shared { get; } =
    [
        ParamSpec.Floats("rect", 4, 4, 0, 1, 0, 0, 1, 1),
        ParamSpec.Float("width", 0, 0.25, 0.004),
        ParamSpec.Enum("fill", "stroke", "stroke", "fill", "both"),
        ParamSpec.Float("rotation", -360, 360, 0),
    ];

    public static IEnumerable<(string? Parameter, string Message)> Check(NodeParameters p)
    {
        var r = p.Value("rect").Numbers;
        if (!(r[0] < r[2]) || !(r[1] < r[3]))
            yield return ("rect", $"is [{string.Join(", ", r)}], but must be [u0, v0, u1, v1] with u0 < u1 and v0 < v1");
    }

    /// <summary>The shared parameters as a <see cref="DrawingFrame"/>.</summary>
    public static DrawingFrame Frame(NodeParameters p)
    {
        var r = p.Value("rect").Numbers;
        var fill = p.Text("fill");
        return new DrawingFrame(r[0], r[1], r[2], r[3], p.Value("width").Number,
            fill != "fill", fill != "stroke", p.Value("rotation").Number);
    }
}
