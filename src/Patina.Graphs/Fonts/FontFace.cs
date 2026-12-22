using static StbTrueTypeSharp.StbTrueType;

namespace Patina.Graphs.Fonts;

/// <summary>A font file that cannot be used, and why.</summary>
public sealed class FontException(string message) : Exception(message);

/// <summary>A glyph's coverage bitmap: 8-bit coverage, row-major, top row first. <see cref="OffsetX"/> and <see cref="OffsetY"/> place its top-left corner relative to the pen on the baseline, y down, in whole pixels.</summary>
public sealed record GlyphBitmap(byte[] Pixels, int Width, int Height, int OffsetX, int OffsetY);

/// <summary>
/// One TrueType or OpenType font read from a file's bytes (T-386), engine-free. Immutable after load and safe to share
/// between threads: the bytes are pinned and never written, and every call reads them. Metrics are in font units, so
/// nothing here depends on an output size; <see cref="Rasterise"/> is the only call that takes a scale.
/// </summary>
/// <remarks>The unsafe code of Patina.Graphs is this file's: stb's API takes pointers into the font's bytes.</remarks>
public sealed unsafe class FontFace
{
    private readonly byte[] _bytes;       // pinned: allocated on the pinned object heap, so its address is stable; stb and GposKerning read this one copy
    private readonly stbtt_fontinfo _info;
    private readonly int _glyphs;         // maxp's glyph count: a glyph index at or past it reads as glyph 0
    private readonly GposKerning? _gpos;

    /// <summary>Set only on <see cref="WithoutKerning"/>'s copy: T-388's broken copy that lays out with no kerning.</summary>
    private bool _kerningOff;

    /// <summary>A copy that kerns nothing, for a test's broken copy (T-388).</summary>
    internal FontFace WithoutKerning()
    {
        var copy = (FontFace)MemberwiseClone();
        copy._kerningOff = true;
        return copy;
    }

    private FontFace(byte[] bytes, stbtt_fontinfo info, GposKerning? gpos, int glyphs, int unitsPerEm, int ascent, int descent, int lineGap)
    {
        _bytes = bytes;
        _info = info;
        _glyphs = glyphs;
        _gpos = gpos;
        UnitsPerEm = unitsPerEm;
        Ascent = ascent;
        Descent = descent;
        LineGap = lineGap;
    }

    /// <summary>Font units per em, from the <c>head</c> table.</summary>
    public int UnitsPerEm { get; }

    /// <summary>The ascent above the baseline, in font units, from the <c>hhea</c> table as stb's <c>stbtt_GetFontVMetrics</c> gives it.</summary>
    public int Ascent { get; }

    /// <summary>The descent, in font units, from <c>hhea</c> (negative below the baseline).</summary>
    public int Descent { get; }

    /// <summary>The line gap, in font units, from <c>hhea</c>.</summary>
    public int LineGap { get; }

    /// <summary>The distance between successive baselines, in font units: ascent - descent + line gap.</summary>
    public int LineHeight => Ascent - Descent + LineGap;

    /// <summary>True when kerning comes from the font's GPOS table (otherwise from its legacy <c>kern</c> table, if any).</summary>
    public bool HasGpos => _gpos is not null;

    /// <summary>
    /// Reads a font from a file's bytes. Refuses, naming the reason: an empty file, a collection (<c>.ttc</c>), a file that
    /// is not a font, a font with no <c>cmap</c>, and (RV-194) a font whose tables fail <see cref="FontTables"/>' bounds
    /// checks, made on the face's own copy before stb sees it, or whose GPOS <c>kern</c> lookups list more subtables than
    /// <see cref="GposKerning.MaxSubtables"/>. A glyph's outline is not checked, nor is a composite glyph's recursion (T-397).
    /// </summary>
    /// <exception cref="FontException">The bytes are not a font this reader can use.</exception>
    public static FontFace Load(byte[] fileBytes)
    {
        ArgumentNullException.ThrowIfNull(fileBytes);
        if (fileBytes.Length == 0) throw new FontException("The font file is empty.");

        // The one copy, pinned: stb keeps the pointer for the life of the face. Checked after copying, so what is checked is
        // what stb reads.
        var bytes = GC.AllocateUninitializedArray<byte>(fileBytes.Length, pinned: true);
        fileBytes.CopyTo(bytes, 0);
        var r = new SfntReader(bytes);
        if (r.IsCollection) throw new FontException("The font file is a TrueType collection (.ttc); name a single .ttf or .otf instead.");
        var version = r.Tag(0);
        if (bytes.Length < 12 || (r.U32(0) != 0x00010000 && version != "OTTO" && version != "true"))
            throw new FontException("The file is not a TrueType or OpenType font: it does not start with an sfnt header.");
        FontTables.CheckDirectory(r);
        if (r.FindTable("cmap") < 0) throw new FontException("The font has no cmap table, so it cannot map a character to a glyph.");
        var glyphs = FontTables.CheckTables(r);
        CheckUnicodeCmap(r);

        var info = new stbtt_fontinfo();
        try
        {
            fixed (byte* p = bytes)
            {
                if (stbtt_InitFont(info, p, 0) == 0) throw new FontException("stb_truetype could not initialise the font: its tables are damaged or of a kind it does not read.");
            }
        }
        catch (Exception e) when (e is not FontException)
        {
            throw new FontException($"stb_truetype could not initialise the font: {e.Message}");
        }

        var head = r.FindTable("head");
        var unitsPerEm = head < 0 ? 0 : r.U16(head + 18);
        if (unitsPerEm <= 0) throw new FontException("The font has no usable head table: its units per em is 0.");

        int ascent, descent, lineGap;
        fixed (byte* p = bytes) stbtt_GetFontVMetrics(info, &ascent, &descent, &lineGap);
        return new FontFace(bytes, info, GposKerning.Read(bytes), glyphs, unitsPerEm, ascent, descent, lineGap);
    }

    /// <summary>
    /// Refuses a font whose <c>cmap</c> has no Unicode subtable (platform 3 encoding 1 or 10, or platform 0), as stb needs one
    /// and otherwise throws a bare exception (RV-198): a symbol font maps its glyphs by a code page, not by codepoint.
    /// </summary>
    private static void CheckUnicodeCmap(SfntReader r)
    {
        var cmap = r.Table("cmap");
        var count = r.U16(cmap.Offset + 2);
        for (var i = 0; i < count; i++)
        {
            var platform = r.U16(cmap.Offset + 4 + (8 * i));
            var encoding = r.U16(cmap.Offset + 6 + (8 * i));
            if (platform == 0 || (platform == 3 && encoding is 1 or 10)) return;
        }
        throw new FontException("The font's cmap table has no Unicode subtable (platform 3 encoding 1 or 10, or platform 0), so it cannot map a codepoint to a glyph; a symbol font maps by a code page instead.");
    }

    /// <summary>The glyph index for a codepoint. 0 means the font has no glyph for it (<c>.notdef</c>), as the engine's <c>HasGlyph</c> does; so does a <c>cmap</c> entry naming a glyph past the font's count.</summary>
    public int GlyphIndex(int codepoint) => Glyph(stbtt_FindGlyphIndex(_info, codepoint));

    /// <summary>A glyph index, or 0 (<c>.notdef</c>) for one outside the font's glyphs: stb reads <c>hmtx</c> past its end for those.</summary>
    private int Glyph(int glyph) => (uint)glyph < (uint)_glyphs ? glyph : 0;

    /// <summary>True when the font has a real glyph for the codepoint.</summary>
    public bool HasGlyph(int codepoint) => GlyphIndex(codepoint) != 0;

    /// <summary>A glyph's advance width in font units.</summary>
    public int Advance(int glyph)
    {
        int advance, bearing;
        stbtt_GetGlyphHMetrics(_info, Glyph(glyph), &advance, &bearing);
        return advance;
    }

    /// <summary>A glyph's left side bearing in font units.</summary>
    public int LeftSideBearing(int glyph)
    {
        int advance, bearing;
        stbtt_GetGlyphHMetrics(_info, Glyph(glyph), &advance, &bearing);
        return bearing;
    }

    /// <summary>
    /// The pair kerning between two glyph indices, in font units, added to the pen between them: the sum over the
    /// <c>kern</c> lookups of GPOS (<see cref="GposKerning"/>), or, in a font with no GPOS, the legacy <c>kern</c> table through stb.
    /// </summary>
    public int Kerning(int leftGlyph, int rightGlyph) => _kerningOff ? 0 :
        _gpos is not null ? _gpos.Kerning(leftGlyph, rightGlyph)
        : _info.kern != 0 ? stbtt__GetGlyphKernInfoAdvance(_info, leftGlyph, rightGlyph)
        : 0;

    /// <summary>What stb's own <c>stbtt_GetGlyphKernAdvance</c> gives, which stops at the first GPOS lookup covering the left glyph (engine need 13): kept so a test can show the difference, on the sample font only, since stb's GPOS reader checks no offset.</summary>
    internal int StbKerning(int leftGlyph, int rightGlyph) => stbtt_GetGlyphKernAdvance(_info, leftGlyph, rightGlyph);

    /// <summary>Pixels per font unit for an em of <paramref name="emPixels"/> pixels.</summary>
    public float ScaleForEm(float emPixels) => emPixels / UnitsPerEm;

    /// <summary>
    /// A glyph's coverage bitmap at <paramref name="scale"/> pixels per font unit (use <see cref="ScaleForEm"/>), with its
    /// outline shifted by <paramref name="shiftX"/> and <paramref name="shiftY"/> pixels (the sub-pixel part of the pen's
    /// position, in 0..1; y is down). The returned <see cref="GlyphBitmap"/> covers its own box, offset from the pen by
    /// whole pixels; a glyph with no outline (a space) gives a 0x0 bitmap.
    /// </summary>
    public GlyphBitmap Rasterise(int glyph, float scale, float shiftX, float shiftY)
    {
        int w, h, xoff, yoff;
        var pixels = stbtt_GetGlyphBitmapSubpixel(_info, scale, scale, shiftX, shiftY, Glyph(glyph), &w, &h, &xoff, &yoff);
        if (pixels == null || w <= 0 || h <= 0)
        {
            if (pixels != null) stbtt_FreeBitmap(pixels, null);
            return new GlyphBitmap([], 0, 0, xoff, yoff);
        }

        var copy = new byte[w * h];
        new ReadOnlySpan<byte>(pixels, copy.Length).CopyTo(copy);
        stbtt_FreeBitmap(pixels, null);
        return new GlyphBitmap(copy, w, h, xoff, yoff);
    }

    /// <summary>
    /// The pixel box <see cref="Rasterise"/> gives for the same arguments, from the pen: <c>X0</c>, <c>Y0</c> inclusive and
    /// <c>X1</c>, <c>Y1</c> exclusive, worked without drawing (T-388 skips a glyph that misses a tile by it).
    /// </summary>
    public (int X0, int Y0, int X1, int Y1) GlyphBox(int glyph, float scale, float shiftX, float shiftY)
    {
        int x0, y0, x1, y1;
        stbtt_GetGlyphBitmapBoxSubpixel(_info, Glyph(glyph), scale, scale, shiftX, shiftY, &x0, &y0, &x1, &y1);
        return (x0, y0, x1, y1);
    }
}
