using System.Globalization;

namespace Patina.Graphs.Fonts;

/// <summary>
/// The bounds checks a font's bytes pass before stb sees them (RV-194, the person's ruling "bounds-check tables").
/// stb_truetype reads a font through raw pointers and checks no offset against the file, so a crafted font could make it
/// read past the bytes: an access violation .NET cannot catch, or the memory beside the font drawn into a glyph. Each
/// check refuses with a <see cref="FontException"/> naming why: every table inside the file; <c>head</c>, <c>hhea</c> and
/// <c>maxp</c> long enough for what is read of them; every <c>loca</c> entry in order and inside <c>glyf</c>, a glyph
/// holding at least its header; <c>hmtx</c> holding <c>numberOfHMetrics</c> and the side bearings of the rest of
/// <c>maxp</c>'s glyphs; every <c>cmap</c> subtable inside <c>cmap</c>, a format 4's search fields and glyph ranges
/// inside it; and a legacy <c>kern</c> table holding its pairs. A glyph's outline (its points, flags and components) is
/// not checked.
/// </summary>
internal static class FontTables
{
    /// <summary>The bytes of a glyph's header in <c>glyf</c>: a non-empty glyph holds at least this.</summary>
    private const int GlyphHeader = 10;

    /// <summary>Checks the table directory: every table record's offset + length inside the file.</summary>
    public static void CheckDirectory(SfntReader r)
    {
        long fileLength = r.Data.Length;
        var count = r.U16(4);
        if (12L + (16L * count) > fileLength)
            throw new FontException($"The font's table directory lists {N(count)} tables, more than its {N(fileLength)} bytes hold.");
        for (var i = 0; i < count; i++)
        {
            var record = 12 + (16 * i);
            long offset = r.U32(record + 8), length = r.U32(record + 12);
            if (offset + length > fileLength)
                throw new FontException($"The font's {Name(r.Tag(record))} table runs past the end of the file: it starts at byte {N(offset)} and is {N(length)} bytes long, but the file is {N(fileLength)} bytes.");
        }
    }

    /// <summary>The checks of the tables stb reads, once <see cref="CheckDirectory"/> has passed. Returns <c>maxp</c>'s glyph count.</summary>
    public static int CheckTables(SfntReader r)
    {
        var head = Need(r, "head", 54, "it has no units per em or loca format");
        var hhea = Need(r, "hhea", 36, "so it has no vertical metrics");
        var maxp = Need(r, "maxp", 6, "so its number of glyphs is unknown");
        var glyphs = r.U16(maxp.Offset + 4);
        if (glyphs == 0) throw new FontException("The font's maxp table says it has no glyphs.");

        CheckHmtx(r, hhea.Offset, glyphs);
        CheckLoca(r, head.Offset, glyphs);
        CheckCmap(r);
        CheckKern(r);
        return glyphs;
    }

    private static (int Offset, long Length) Need(SfntReader r, string tag, int length, string why)
    {
        var table = r.Table(tag);
        if (table.Offset < 0) throw new FontException($"The font has no {tag} table, {why}.");
        if (table.Length < length) throw new FontException($"The font's {tag} table is {N(table.Length)} bytes, short of the {N(length)} it must be.");
        return table;
    }

    /// <summary><c>hmtx</c>: <c>numberOfHMetrics</c> (from <c>hhea</c>) from 1 to <c>maxp</c>'s glyph count, and room for its long metrics (4 bytes each) and the rest's side bearings (2 each).</summary>
    private static void CheckHmtx(SfntReader r, int hhea, int glyphs)
    {
        var metrics = r.U16(hhea + 34);
        if (metrics == 0) throw new FontException("The font's hhea table gives 0 horizontal metrics (numberOfHMetrics), so no glyph has an advance.");
        if (metrics > glyphs)
            throw new FontException($"The font's hhea table gives {N(metrics)} horizontal metrics (numberOfHMetrics), more than the {N(glyphs)} glyphs its maxp table counts.");
        var hmtx = r.Table("hmtx");
        if (hmtx.Offset < 0) throw new FontException("The font has no hmtx table, so it has no advance widths.");
        var needed = (4L * metrics) + (2L * (glyphs - metrics));
        if (hmtx.Length < needed)
            throw new FontException($"The font's hmtx table is {N(hmtx.Length)} bytes, but {N(metrics)} horizontal metrics x 4 and {N(glyphs - metrics)} more side bearings x 2 need {N(needed)}.");
    }

    /// <summary><c>loca</c>, when the font has <c>glyf</c> outlines: short or long by <c>head.indexToLocFormat</c>, an entry per glyph and one more, each at or after the one before, the last inside <c>glyf</c>, and a non-empty glyph at least its header long.</summary>
    private static void CheckLoca(SfntReader r, int head, int glyphs)
    {
        var glyf = r.Table("glyf");
        if (glyf.Offset < 0) return; // CFF outlines are not checked: stb reads the CFF table through an unbounded 512 MiB buffer. The person accepted that risk for M-47; T-397 tracks it (with composite glyph recursion, which is unchecked too).
        var format = r.I16(head + 50);
        if (format is not (0 or 1))
            throw new FontException($"The font's head table gives loca format {N(format)} (indexToLocFormat), but it is 0 (short) or 1 (long).");
        var loca = r.Table("loca");
        if (loca.Offset < 0) throw new FontException("The font has glyf outlines but no loca table to find them by.");
        var size = format == 0 ? 2 : 4;
        if (loca.Length < (glyphs + 1L) * size)
            throw new FontException($"The font's loca table is {N(loca.Length)} bytes, but {N(glyphs)} glyphs and one more {(format == 0 ? "short" : "long")} entry need {N((glyphs + 1L) * size)}.");

        long Entry(int i) => format == 0 ? 2L * r.U16(loca.Offset + (2 * i)) : r.U32(loca.Offset + (4 * i));
        var previous = Entry(0);
        for (var i = 1; i <= glyphs; i++)
        {
            var entry = Entry(i);
            if (entry < previous)
                throw new FontException($"The font's loca table goes back at glyph {N(i - 1)}: it starts at byte {N(previous)} of glyf and ends at {N(entry)}.");
            if (entry > previous && entry - previous < GlyphHeader)
                throw new FontException($"The font's glyph {N(i - 1)} is {N(entry - previous)} bytes in glyf, short of the {N(GlyphHeader)} of a glyph's header.");
            previous = entry;
        }
        if (previous > glyf.Length)
            throw new FontException($"The font's loca table ends at byte {N(previous)} of glyf, past its {N(glyf.Length)} bytes.");
    }

    /// <summary><c>cmap</c>: its encoding records inside it, each subtable inside it by its own length, and the parts of a subtable stb reads inside the subtable.</summary>
    private static void CheckCmap(SfntReader r)
    {
        var cmap = r.Table("cmap");
        var count = r.U16(cmap.Offset + 2);
        if (cmap.Length < 4L + (8L * count))
            throw new FontException($"The font's cmap table is {N(cmap.Length)} bytes, too short for its {N(count)} encoding records.");
        for (var i = 0; i < count; i++)
        {
            var record = cmap.Offset + 4 + (8 * i);
            var offset = r.U32(record + 4);
            var at = (int)(cmap.Offset + offset);
            var format = offset + 2 <= cmap.Length ? r.U16(at) : -1;
            // Formats 0 to 6 give a 16-bit length at +2, 14 a 32-bit one at +2, and 8 to 13 a 32-bit one at +4.
            var lengthAt = format is >= 0 and <= 6 ? 2 : format == 14 ? 2 : format is >= 8 and <= 13 ? 4 : 0;
            var lengthSize = format is >= 0 and <= 6 ? 2 : 4;
            var header = lengthAt + lengthSize;
            if (format < 0 || offset + header > cmap.Length)
                throw new FontException($"The font's cmap subtable {N(i)} starts at byte {N(offset)} of cmap, past its {N(cmap.Length)} bytes.");
            long length = lengthSize == 2 ? r.U16(at + lengthAt) : r.U32(at + lengthAt);
            if (offset + length > cmap.Length)
                throw new FontException($"The font's cmap subtable {N(i)} (format {N(format)}) runs past the end of cmap: it starts at byte {N(offset)} and is {N(length)} bytes long, but cmap is {N(cmap.Length)} bytes.");
            var inside = format switch
            {
                0 => length >= 6 + 256,
                4 => Format4Inside(r, at, length),
                6 => length >= 10 + (2L * r.U16(at + 8)),
                12 or 13 => length >= 16 + (12L * r.U32(at + 12)),
                _ => true,
            };
            if (!inside)
                throw new FontException($"The font's cmap subtable {N(i)} (format {N(format)}) reaches past its own {N(length)} bytes.");
        }
    }

    /// <summary>
    /// A format 4 subtable holds its four arrays of <c>segCountX2</c> bytes, its search fields keep stb's binary search
    /// on a segment (<c>rangeShift/2 + max(1, searchRange/2) &lt;= segCount</c>), and each segment's glyph range read
    /// through <c>idRangeOffset</c> lies inside it.
    /// </summary>
    private static bool Format4Inside(SfntReader r, int at, long length)
    {
        var segments = r.U16(at + 6) >> 1;
        if (segments == 0 || length < 16 + (8L * segments)) return false;
        var searchRange = r.U16(at + 8) >> 1;
        var rangeShift = r.U16(at + 12) >> 1;
        if (rangeShift + Math.Max(1, searchRange) > segments) return false;
        var ends = at + 14;
        var starts = at + 16 + (2 * segments);
        var rangeOffsets = at + 16 + (6 * segments);
        for (var k = 0; k < segments; k++)
        {
            var offset = r.U16(rangeOffsets + (2 * k));
            int start = r.U16(starts + (2 * k)), end = r.U16(ends + (2 * k));
            if (offset == 0 || start > end) continue;
            long last = rangeOffsets + (2L * k) + offset + (2L * (end - start)) + 2;
            if (last > at + length) return false;
        }

        return true;
    }

    /// <summary>A legacy <c>kern</c> table: what stb reads of its header, and the pairs of a horizontal format 0 subtable.</summary>
    private static void CheckKern(SfntReader r)
    {
        var kern = r.Table("kern");
        if (kern.Offset < 0) return;
        long needed = 4;
        if (r.U16(kern.Offset + 2) >= 1)
        {
            needed = 12;
            if (kern.Length >= needed && r.U16(kern.Offset + 8) == 1) needed = 18 + (6L * r.U16(kern.Offset + 10));
        }
        if (kern.Length < needed)
            throw new FontException($"The font's kern table is {N(kern.Length)} bytes, but its header and pairs need {N(needed)}.");
    }

    private static string Name(string tag) =>
        "'" + string.Concat(tag.Select(c => c is >= ' ' and <= '~' ? c : '?')) + "'";

    private static string N(long n) => n.ToString("N0", CultureInfo.InvariantCulture);
}
