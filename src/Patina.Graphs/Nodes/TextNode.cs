using System.Globalization;
using System.Text;
using Patina.Graphs.Evaluation;
using Patina.Graphs.Fonts;
using Patina.Graphs.Imaging;

namespace Patina.Graphs.Nodes;

/// <summary>
/// <c>text</c> (T-388, format version 2): a string drawn in a font the graph names into an antialiased greyscale mask.
/// No inputs; one grey output <c>out</c>, 0 outside the glyphs and outside <c>box</c>.
/// <para>The <c>font</c> (a .ttf or .otf, relative to the graph's file as an <c>image</c>'s path is) is read and parsed by
/// <see cref="GraphValidator"/>, which also lays the string out once (<see cref="TextLayout"/>, in UV units, so the lines
/// are the same at every output size) into the node's <see cref="TextPlan"/>. Each glyph is rasterised by stb at the
/// output's pixel scale with the sub-pixel part of its pen position, so its bitmap depends only on the glyph, the scale and
/// the shift, never on the tile; coverage is the 8-bit value / 255, overlapping glyphs take the larger, and a texel whose
/// centre is outside <c>box</c> is 0: clipped, never wrapped. The node holds no state, so tiles may be made in parallel.</para>
/// </summary>
public sealed class TextNode : NodeType
{
    public const string TypeName = "text";

    /// <summary>The longest string <c>text</c> takes.</summary>
    public const int MaxLength = 512;

    public override string Name => TypeName;

    /// <summary>A broken copy for the tests' table of breaks (T-388); <see cref="TextBreak.None"/> in the registry.</summary>
    internal TextBreak Break { get; init; }

    public override IReadOnlyList<InputPort> Inputs { get; } = [];

    public override IReadOnlyList<ParamSpec> Parameters { get; } =
    [
        ParamSpec.String("text", MaxLength, "Text"),
        ParamSpec.FilePath("font", "a .ttf or .otf file"),
        ParamSpec.Float("size", 0.005, 1, 0.1),
        ParamSpec.Floats("box", 4, 4, 0, 1, 0, 0, 1, 1),
        ParamSpec.Enum("align", "centre", "left", "centre", "right"),
        ParamSpec.Enum("valign", "middle", "top", "middle", "bottom"),
        ParamSpec.Float("spacing", -0.5, 1, 0),
    ];

    public override PortKind OutputKind(string port, IReadOnlyDictionary<string, PortKind> inputs, NodeParameters parameters) => PortKind.Grey;

    public override IEnumerable<(string? Parameter, string Message)> CheckParameters(NodeParameters parameters)
    {
        var b = parameters.Value("box").Numbers.ToArray();
        if (b.Length != 4) yield break;
        string F(double v) => v.ToString("0.####", CultureInfo.InvariantCulture);
        if (b[2] <= 0) yield return ("box", $"its w is {F(b[2])}, but a box [x, y, w, h] must have w more than 0");
        if (b[3] <= 0) yield return ("box", $"its h is {F(b[3])}, but a box [x, y, w, h] must have h more than 0");
        if (b[0] + b[2] > 1) yield return ("box", $"its x + w is {F(b[0] + b[2])}, past the image's right edge; a box [x, y, w, h] lies inside 0..1");
        if (b[1] + b[3] > 1) yield return ("box", $"its y + h is {F(b[1] + b[3])}, past the image's bottom edge; a box [x, y, w, h] lies inside 0..1");
    }

    /// <summary>
    /// Lays the node's string out in <paramref name="face"/> (at validation): its lines, and which are drawn.
    /// <paramref name="aspect"/> is the image's width over its height; a graph is square, so it is 1.
    /// </summary>
    internal TextPlan Plan(NodeParameters p, FontFace face, string fontName, double aspect = 1)
    {
        if (Break.HasFlag(TextBreak.NoKerning)) face = face.WithoutKerning();
        var box = p.Value("box").Numbers.ToArray();
        var em = p.Value("size").Number;
        var align = p.Text("align") switch { "left" => HorizontalAlign.Left, "right" => HorizontalAlign.Right, _ => HorizontalAlign.Centre };
        var valign = p.Text("valign") switch { "top" => VerticalAlign.Top, "bottom" => VerticalAlign.Bottom, _ => VerticalAlign.Middle };
        var layout = TextLayout.Lay(face, p.Text("text"), box, em, align, valign, p.Value("spacing").Number, aspect);

        // Each line's baseline: its glyphs' Y, else one line height on from a line that has glyphs.
        var unit = em / face.UnitsPerEm;
        var drawn = new bool[layout.Lines.Count];
        int above = 0, below = 0;
        if (layout.Glyphs.Count > 0)
        {
            var g0 = layout.Glyphs[0];
            var baseline0 = g0.Y - g0.Line * face.LineHeight * unit;
            var middle = (face.Ascent + face.Descent) / 2.0 * unit;
            for (var line = 0; line < drawn.Length; line++)
            {
                var y = baseline0 + line * face.LineHeight * unit - middle;
                if (y < box[1]) above++;
                else if (y > box[1] + box[3]) below++;
                else drawn[line] = true;
            }
        }
        return new TextPlan { Face = face, FontName = fontName, Layout = layout, EmSize = em, Box = box, LineDrawn = drawn, Above = above, Below = below };
    }

    /// <summary>
    /// The notes (T-388) for a node's plan, each on its <c>text</c>: a glyph the font lacks (drawn as .notdef) and a glyph
    /// wider than the box (clipped). Lines outside the box's height are faults (<see cref="LineFaults"/>). Each codepoint is named once,
    /// at its first character (counted from 1 in codepoints).
    /// </summary>
    internal static IEnumerable<string> Notes(TextPlan plan, string text)
    {
        var characterOf = new Dictionary<int, int>();
        var n = 0;
        for (var i = 0; i < text.Length;)
        {
            Rune.DecodeFromUtf16(text.AsSpan(i), out _, out var consumed);
            characterOf[i] = ++n;
            i += consumed;
        }
        var seen = new HashSet<int>();
        foreach (var m in plan.Layout.Missing)
            if (seen.Add(m.Codepoint))
                yield return $"{plan.FontName} has no glyph for {Code(m.Codepoint)} (at codepoint {characterOf[m.Index]} of the text); it is drawn as .notdef";

        var unitU = plan.EmSize / plan.Face.UnitsPerEm;
        seen.Clear();
        foreach (var g in plan.Layout.Glyphs)
            if (plan.LineDrawn[g.Line] && plan.Face.Advance(g.Glyph) * unitU > plan.Box[2] && seen.Add(g.Codepoint))
                yield return $"the glyph for {Code(g.Codepoint)} (at codepoint {characterOf[g.Index]} of the text) is wider than the box; it is clipped";

    }

    /// <summary>
    /// The faults (T-388, the person's ruling of 2026-12-21) for lines that fall outside the box's height: a line whose
    /// ascent-to-descent band has its middle above or below the box is refused, with why, rather than dropped. Other
    /// behaviours (clipping such a line, say) may be added as options when a need is shown.
    /// </summary>
    internal static IEnumerable<string> LineFaults(TextPlan plan)
    {
        var lines = plan.Layout.Lines.Count;
        if (plan.Above > 0) yield return $"{plan.Above} of {lines} {Lines(lines)} {Falls(plan.Above)} above the box, which cannot hold {Them(plan.Above)}; make the box taller, the size smaller or the text shorter, or set valign";
        if (plan.Below > 0) yield return $"{plan.Below} of {lines} {Lines(lines)} {Falls(plan.Below)} below the box, which cannot hold {Them(plan.Below)}; make the box taller, the size smaller or the text shorter, or set valign";

        static string Lines(int k) => k == 1 ? "line" : "lines";
        static string Falls(int k) => k == 1 ? "falls" : "fall";
        static string Them(int k) => k == 1 ? "it" : "them";
    }

    /// <summary><c>U+4E2D</c>, or <c>U+0057 'W'</c> for a printable ASCII character.</summary>
    private static string Code(int codepoint) =>
        codepoint is > 0x20 and < 0x7f ? $"U+{codepoint:X4} '{(char)codepoint}'" : $"U+{codepoint:X4}";

    public override void Evaluate(NodeEvaluation e)
    {
        var plan = e.Parameters.TextPlan ?? throw new InvalidOperationException($"text '{e.NodeId}' has no font: it is read at validation");
        var rect = e.Rect;
        var size = e.Size;
        var buffer = e.Scratch(rect.Width * rect.Height);
        Array.Clear(buffer, 0, rect.Width * rect.Height);

        // The texels whose centres lie inside the box: x + 0.5 in [bx size, (bx + bw) size).
        var box = plan.Box;
        var clip = !Break.HasFlag(TextBreak.NoBox) && !Break.HasFlag(TextBreak.Wrap);
        int bx0 = Math.Max(rect.X, clip ? Inside(box[0], size) : 0), bx1 = Math.Min(rect.Right, clip ? Inside(box[0] + box[2], size) : size);
        int by0 = Math.Max(rect.Y, clip ? Inside(box[1], size) : 0), by1 = Math.Min(rect.Bottom, clip ? Inside(box[1] + box[3], size) : size);
        if (bx0 < bx1 && by0 < by1)
        {
            var scale = plan.Face.ScaleForEm((float)(plan.EmSize * size));
            var wraps = Break.HasFlag(TextBreak.Wrap) ? new[] { -size, 0, size } : [0];
            var add = Break.HasFlag(TextBreak.Add);
            foreach (var g in plan.Layout.Glyphs)
            foreach (var wrap in wraps)
            {
                if (!plan.LineDrawn[g.Line] && clip) continue;
                double px = g.X * size + wrap, py = g.Y * size;
                if (Break.HasFlag(TextBreak.PixelLayout)) (px, py) = (Math.Round(px), Math.Round(py));
                double fx = Math.Floor(px), fy = Math.Floor(py);
                int ix = (int)fx, iy = (int)fy;
                float sx = (float)(px - fx), sy = (float)(py - fy);
                if (Break.HasFlag(TextBreak.NoShift)) (sx, sy) = (0, 0);
                var (gx0, gy0, gx1, gy1) = plan.Face.GlyphBox(g.Glyph, scale, sx, sy);
                if (ix + gx1 <= bx0 || ix + gx0 >= bx1 || iy + gy1 <= by0 || iy + gy0 >= by1) continue;
                var bitmap = plan.Face.Rasterise(g.Glyph, scale, sx, sy);
                if (bitmap.Width == 0) continue;
                int ox = ix + bitmap.OffsetX, oy = iy + bitmap.OffsetY;
                int x0 = Math.Max(bx0, ox), x1 = Math.Min(bx1, ox + bitmap.Width);
                int y0 = Math.Max(by0, oy), y1 = Math.Min(by1, oy + bitmap.Height);
                for (var y = y0; y < y1; y++)
                {
                    var row = (y - rect.Y) * rect.Width - rect.X;
                    var source = (y - oy) * bitmap.Width - ox;
                    for (var x = x0; x < x1; x++)
                    {
                        var v = bitmap.Pixels[source + x] / 255f;
                        if (add) buffer[row + x] += v;
                        else if (v > buffer[row + x]) buffer[row + x] = v;
                    }
                }
            }
        }

        var output = e.Output();
        for (var y = rect.Y; y < rect.Bottom; y++)
            for (var x = rect.X; x < rect.Right; x++)
                output.SetGrey(x, y, buffer[(y - rect.Y) * rect.Width + x - rect.X]);
    }

    /// <summary>The first texel whose centre is at or past <paramref name="u"/>: x + 0.5 ≥ u·size.</summary>
    private static int Inside(double u, int size) => (int)Math.Ceiling(u * size - 0.5);
}

/// <summary>The broken copies of <see cref="TextNode"/> the tests must catch (T-388).</summary>
[Flags]
internal enum TextBreak
{
    None = 0,
    /// <summary>The mask wrapped at the image edge, as the pattern nodes are, and not clipped to the box.</summary>
    Wrap = 1,
    /// <summary>Overlapping glyphs added, not maxed.</summary>
    Add = 2,
    /// <summary>The box ignored when drawing.</summary>
    NoBox = 4,
    /// <summary>Pen positions snapped to whole pixels of the output.</summary>
    PixelLayout = 8,
    /// <summary>The sub-pixel shift dropped.</summary>
    NoShift = 16,
    /// <summary>Laid out with no kerning.</summary>
    NoKerning = 32,
}
