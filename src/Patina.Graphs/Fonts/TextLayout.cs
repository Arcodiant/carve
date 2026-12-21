using System.Text;

namespace Patina.Graphs.Fonts;

/// <summary>Horizontal alignment of each line within the box, by the line's inked advance width.</summary>
public enum HorizontalAlign { Left, Centre, Right }

/// <summary>Vertical alignment of the block of lines within the box, by the line count times the line height.</summary>
public enum VerticalAlign { Top, Middle, Bottom }

/// <summary>One placed glyph. <see cref="Index"/> is the UTF-16 index in the string of the codepoint's first char; <see cref="X"/> and <see cref="Y"/> are the pen position on the baseline, in UV units of the image.</summary>
public readonly record struct PlacedGlyph(int Index, int Codepoint, int Glyph, int Line, double X, double Y);

/// <summary>One line: the range <see cref="Start"/>..<see cref="Start"/>+<see cref="Length"/> of the string, and its inked advance width in UV units (U).</summary>
public readonly record struct LaidLine(int Start, int Length, double Width);

/// <summary>A codepoint the font lacks, and its index in the string.</summary>
public readonly record struct MissingGlyph(int Index, int Codepoint);

/// <summary>The result of <see cref="TextLayout.Lay"/>.</summary>
public sealed record TextLayoutResult(
    IReadOnlyList<LaidLine> Lines,
    IReadOnlyList<PlacedGlyph> Glyphs,
    IReadOnlyList<MissingGlyph> Missing);

/// <summary>
/// Lays a string out in a box, engine-free and deterministic (T-386), following the engine's <c>IFont</c> line rules.
/// Everything is in UV units of the image: the layout is decided in font units and scaled by <c>emSize</c> once, at the end,
/// never in pixels, so the same string breaks into the same lines at every output size.
/// </summary>
public static class TextLayout
{
    /// <summary>
    /// Lays <paramref name="text"/> out in <paramref name="box"/>.
    /// </summary>
    /// <param name="face">The font.</param>
    /// <param name="text">The string; <c>\n</c> always breaks a line.</param>
    /// <param name="box"><c>[x, y, w, h]</c> in 0..1 of the image.</param>
    /// <param name="emSize">The em height as a fraction of the image height.</param>
    /// <param name="align">Horizontal alignment of each line.</param>
    /// <param name="valign">Vertical alignment of the block.</param>
    /// <param name="spacing">Added after every glyph but the last on a line, as a fraction of the em; may be negative.</param>
    /// <param name="aspect">The image's width over its height (1 for a square image): an em is <c>emSize</c> tall, and <c>emSize / aspect</c> wide in U.</param>
    public static TextLayoutResult Lay(
        FontFace face,
        string text,
        ReadOnlySpan<double> box,
        double emSize,
        HorizontalAlign align = HorizontalAlign.Left,
        VerticalAlign valign = VerticalAlign.Top,
        double spacing = 0,
        double aspect = 1)
    {
        ArgumentNullException.ThrowIfNull(face);
        ArgumentNullException.ThrowIfNull(text);
        if (box.Length != 4) throw new ArgumentException("box is [x, y, w, h].", nameof(box));
        if (!(emSize > 0)) throw new ArgumentOutOfRangeException(nameof(emSize), "emSize must be positive.");
        if (!(aspect > 0)) throw new ArgumentOutOfRangeException(nameof(aspect), "aspect must be positive.");

        var upem = (double)face.UnitsPerEm;
        var unitsV = emSize / upem;          // V (and em) per font unit
        var unitsU = unitsV / aspect;        // U per font unit
        var maxWidth = box[2] / unitsU;      // the box's width, in font units
        var spacingUnits = spacing * upem;

        // The codepoints, with their glyphs, and the missing ones.
        var cps = new List<(int Index, int Codepoint, int Glyph, int Advance)>(text.Length);
        var missing = new List<MissingGlyph>();
        var notdef = face.Advance(0);
        for (var i = 0; i < text.Length;)
        {
            Rune.DecodeFromUtf16(text.AsSpan(i), out var rune, out var consumed);
            var glyph = face.GlyphIndex(rune.Value);
            if (glyph == 0 && rune.Value != '\n') missing.Add(new MissingGlyph(i, rune.Value));
            cps.Add((i, rune.Value, glyph, face.Advance(glyph)));
            i += consumed;
        }

        // Break into lines, as ranges of cps: [start, end) (end excludes a dropped break space run and a '\n').
        var lines = new List<(int Start, int End)>();
        var n = cps.Count;
        var pos = 0;
        while (pos < n)
        {
            var start = pos;
            var width = 0.0;
            var count = 0;                   // glyphs on the line so far
            var lastSpace = -1;              // the last space with an ink char before it on this line
            var inked = false;
            var end = -1;
            var next = -1;
            var j = start;
            for (; j < n; j++)
            {
                var c = cps[j];
                if (c.Codepoint == '\n') { end = j; next = j + 1; break; }
                var add = c.Advance + (count > 0 ? spacingUnits + face.Kerning(cps[j - 1].Glyph, c.Glyph) : 0);
                // A space never makes the line overflow: it hangs, and a soft break drops it.
                if (c.Codepoint != ' ' && count > 0 && width + add > maxWidth && maxWidth > 0)
                {
                    if (lastSpace >= 0)
                    {
                        end = lastSpace;
                        next = lastSpace;
                        while (next < n && cps[next].Codepoint == ' ') next++;
                    }
                    else
                    {
                        end = j;
                        next = j;
                    }

                    break;
                }

                if (c.Codepoint == ' ') { if (inked && cps[j - 1].Codepoint != ' ') lastSpace = j; } // the start of a run of spaces
                else inked = true;
                width += add;
                count++;
            }

            if (end < 0) { end = n; next = n; }
            lines.Add((start, end));
            pos = next;
            // A text ending in '\n' ends with an empty line, as the engine's BreakLines gives (the engine cross-check holds it).
            if (end < n && cps[end].Codepoint == '\n' && next == n) lines.Add((n, n));
        }

        // Width, in font units, of each line: advances, kerning, and spacing between glyphs.
        var laid = new List<LaidLine>(lines.Count);
        var widths = new double[lines.Count];
        for (var l = 0; l < lines.Count; l++)
        {
            var (s, e) = lines[l];
            var w = 0.0;
            for (var j = s; j < e; j++)
                w += cps[j].Advance + (j > s ? spacingUnits + face.Kerning(cps[j - 1].Glyph, cps[j].Glyph) : 0);
            widths[l] = w;
            var startIndex = s < n ? cps[s].Index : text.Length;
            var endIndex = e < n ? cps[e].Index : text.Length;
            laid.Add(new LaidLine(startIndex, endIndex - startIndex, w * unitsU));
        }

        // Place: the block's top by valign, each line's left by align.
        var lineHeight = face.LineHeight * unitsV;
        var blockHeight = lines.Count * lineHeight;
        var top = valign switch
        {
            VerticalAlign.Top => box[1],
            VerticalAlign.Middle => box[1] + ((box[3] - blockHeight) / 2),
            _ => box[1] + box[3] - blockHeight,
        };

        var glyphs = new List<PlacedGlyph>(n);
        for (var l = 0; l < lines.Count; l++)
        {
            var (s, e) = lines[l];
            var lineWidth = laid[l].Width;
            var left = align switch
            {
                HorizontalAlign.Left => box[0],
                HorizontalAlign.Centre => box[0] + ((box[2] - lineWidth) / 2),
                _ => box[0] + box[2] - lineWidth,
            };
            var baseline = top + (face.Ascent * unitsV) + (l * lineHeight);
            var pen = 0.0;
            for (var j = s; j < e; j++)
            {
                if (j > s) pen += spacingUnits + face.Kerning(cps[j - 1].Glyph, cps[j].Glyph);
                glyphs.Add(new PlacedGlyph(cps[j].Index, cps[j].Codepoint, cps[j].Glyph, l, left + (pen * unitsU), baseline));
                pen += cps[j].Advance;
            }
        }

        return new TextLayoutResult(laid, glyphs, missing);
    }
}
