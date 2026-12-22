namespace Patina.Graphs.Fonts;

/// <summary>
/// A <c>text</c> node's string laid out for drawing (T-388), made once per graph at validation and never shared between
/// graphs: the font, the layout in UV units, the box and em, and which lines are drawn. A line is drawn when the middle of
/// its ascent-to-descent band lies inside the box's height; the others are faults (<see cref="Nodes.TextNode.LineFaults"/>, the ruling of 2026-12-21), so a graph that evaluates has every line drawn.
/// </summary>
internal sealed class TextPlan
{
    public required FontFace Face { get; init; }

    /// <summary>The font file's name, for notes.</summary>
    public required string FontName { get; init; }

    public required TextLayoutResult Layout { get; init; }

    /// <summary>The em height as a fraction of the image height.</summary>
    public required double EmSize { get; init; }

    /// <summary><c>[x, y, w, h]</c> in 0..1, y down.</summary>
    public required double[] Box { get; init; }

    /// <summary>For each line of <see cref="Layout"/>, whether it is drawn.</summary>
    public required bool[] LineDrawn { get; init; }

    /// <summary>Lines not drawn above the box, and below it.</summary>
    public int Above { get; init; }

    public int Below { get; init; }
}
