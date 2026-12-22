using Patina.Graphs.Fonts;
using Xunit;

namespace Patina.Graphs.Tests;

/// <summary>
/// RV-194: the bounds checks a font passes before stb sees it (<see cref="FontTables"/>), each refusal on IBM Plex Sans
/// Bold patched in one place; the cap on GPOS work; reads at a negative offset; and the GPOS rules the sample font does not
/// exercise (format 1 pass-on, type 9 extension, value records of other formats) on hand-built tables, with a table of
/// broken copies of <see cref="GposKerning"/>.
/// </summary>
[Trait("Tier", "unit")]
public class FontBoundsTests
{
    // ---- big-endian patching of a font's bytes --------------------------------------------------------------------

    private static int U16(byte[] b, int at) => (b[at] << 8) | b[at + 1];

    private static long U32(byte[] b, int at) => ((long)U16(b, at) << 16) | (uint)U16(b, at + 2);

    private static void Set16(byte[] b, int at, int v) => (b[at], b[at + 1]) = ((byte)(v >> 8), (byte)v);

    private static void Set32(byte[] b, int at, long v)
    {
        Set16(b, at, (int)((v >> 16) & 0xFFFF));
        Set16(b, at + 2, (int)(v & 0xFFFF));
    }

    /// <summary>The byte at which the table record of <paramref name="tag"/> starts.</summary>
    private static int Record(byte[] b, string tag)
    {
        for (var i = 0; i < U16(b, 4); i++)
            if (System.Text.Encoding.ASCII.GetString(b, 12 + (16 * i), 4) == tag) return 12 + (16 * i);
        throw new InvalidOperationException($"no {tag} table");
    }

    private static int Offset(byte[] b, string tag) => (int)U32(b, Record(b, tag) + 8);

    private static int Length(byte[] b, string tag) => (int)U32(b, Record(b, tag) + 12);

    /// <summary>The font with <paramref name="table"/> appended (4-byte aligned) and the record of <paramref name="tag"/> pointed at it.</summary>
    private static byte[] Replace(byte[] font, string tag, byte[] table)
    {
        var at = (font.Length + 3) & ~3;
        var bytes = new byte[at + table.Length];
        font.CopyTo(bytes, 0);
        table.CopyTo(bytes, at);
        Set32(bytes, Record(bytes, tag) + 8, at);
        Set32(bytes, Record(bytes, tag) + 12, table.Length);
        return bytes;
    }

    private static string Refusal(byte[] bytes) => Assert.Throws<FontException>(() => FontFace.Load(bytes)).Message;

    // ---- the reviewer's case and each refusal ---------------------------------------------------------------------

    [Fact]
    public void The_sample_font_passes_every_check() => Assert.True(FontFace.Load(PlexFont.Bytes).UnitsPerEm > 0);

    [Fact]
    public void A_glyf_record_pointing_near_the_end_is_refused_before_stb_reads_it()
    {
        // RV-194's failing case: glyf at 207000 of a 207,396-byte file. It loaded, and Rasterise('A') died in stb.
        var b = PlexFont.Bytes;
        Set32(b, Record(b, "glyf") + 8, 207000);
        Assert.Contains("'glyf' table runs past the end of the file: it starts at byte 207,000 and is 117,140 bytes long, but the file is 207,396 bytes", Refusal(b));
    }

    /// <summary>The first glyph whose loca span is wider than one short unit, and the glyph after it non-empty too.</summary>
    private static int GlyphWithRoom(byte[] b)
    {
        var loca = Offset(b, "loca");
        for (var k = 1; ; k++)
            if (U16(b, loca + (2 * (k + 1))) - U16(b, loca + (2 * k)) >= 10) return k;
    }

    [Theory]
    [InlineData("directory", "table directory lists 20,000 tables")]
    [InlineData("table-length", "'GPOS' table runs past the end of the file")]
    [InlineData("loca-back", "loca table goes back at glyph")]
    [InlineData("loca-past-glyf", "loca table ends at byte 117,150 of glyf, past its 117,140 bytes")]
    [InlineData("glyph-short", "bytes in glyf, short of the 10 of a glyph's header")]
    [InlineData("loca-format", "loca format 2 (indexToLocFormat), but it is 0 (short) or 1 (long)")]
    [InlineData("loca-long-short", "loca table is 2,154 bytes, but 1,076 glyphs and one more long entry need 4,308")]
    [InlineData("hmtx-short", "hmtx table is 4,300 bytes, but 1,076 horizontal metrics x 4 and 0 more side bearings x 2 need 4,304")]
    [InlineData("metrics-past-maxp", "1,076 horizontal metrics (numberOfHMetrics), more than the 1,000 glyphs its maxp table counts")]
    [InlineData("metrics-zero", "0 horizontal metrics")]
    [InlineData("no-glyphs", "maxp table says it has no glyphs")]
    [InlineData("hhea-short", "hhea table is 30 bytes, short of the 36")]
    [InlineData("cmap-record", "cmap subtable 1 starts at byte 4,000 of cmap, past its 3,094 bytes")]
    [InlineData("cmap-subtable", "cmap subtable 1 (format 6) runs past the end of cmap")]
    [InlineData("cmap-search", "cmap subtable 0 (format 4) reaches past its own")]
    [InlineData("cmap-range", "cmap subtable 0 (format 4) reaches past its own")]
    [InlineData("kern-pairs", "kern table is 8 bytes, but its header and pairs need 12")]
    public void Each_bounds_check_refuses_naming_why(string what, string says)
    {
        var b = PlexFont.Bytes;
        int head = Offset(b, "head"), hhea = Offset(b, "hhea"), maxp = Offset(b, "maxp"), loca = Offset(b, "loca"), cmap = Offset(b, "cmap");
        var format4 = cmap + 28; // Plex's format 4 subtable, shared by its (0, 3) and (3, 1) records
        var segX2 = U16(b, format4 + 6);
        switch (what)
        {
            case "directory": Set16(b, 4, 20000); break;
            case "table-length": Set32(b, Record(b, "GPOS") + 12, b.Length); break;
            case "loca-back": var k = GlyphWithRoom(b); Set16(b, loca + (2 * (k + 1)), U16(b, loca + (2 * k)) - 1); break;
            case "loca-past-glyf": Set16(b, loca + (2 * 1076), (Length(b, "glyf") / 2) + 5); break;
            case "glyph-short": var g = GlyphWithRoom(b); Set16(b, loca + (2 * (g + 1)), U16(b, loca + (2 * g)) + 1); break;
            case "loca-format": Set16(b, head + 50, 2); break;
            case "loca-long-short": Set16(b, head + 50, 1); break;
            case "hmtx-short": Set32(b, Record(b, "hmtx") + 12, 4300); break;
            case "metrics-past-maxp": Set16(b, maxp + 4, 1000); break;
            case "metrics-zero": Set16(b, hhea + 34, 0); break;
            case "no-glyphs": Set16(b, maxp + 4, 0); break;
            case "hhea-short": Set32(b, Record(b, "hhea") + 12, 30); break;
            case "cmap-record": Set32(b, cmap + 4 + 8 + 4, 4000); break;
            case "cmap-subtable": Set16(b, cmap + 2590 + 2, 506); break;
            case "cmap-search": Set16(b, format4 + 12, 0xFFFE); break; // rangeShift: stb's search would leave the segments
            case "cmap-range":
                // The first segment with an ordinary range given an idRangeOffset that reaches far past the subtable.
                var s = Enumerable.Range(0, segX2 / 2).First(i => U16(b, format4 + 16 + segX2 + (2 * i)) <= U16(b, format4 + 14 + (2 * i)));
                Set16(b, format4 + 16 + (3 * segX2) + (2 * s), 0xFFF0);
                break;
            case "kern-pairs":
                // DSIG's 8 bytes renamed kern: version 0, one subtable, too short for the subtable header stb reads.
                var dsig = Record(b, "DSIG");
                new byte[] { 0, 0, 0, 1, 0, 0, 0, 0 }.CopyTo(b, Offset(b, "DSIG"));
                "kern"u8.CopyTo(b.AsSpan(dsig));
                break;
        }

        Assert.Contains(says, Refusal(b), StringComparison.Ordinal);
    }

    [Fact]
    public void A_font_with_no_unicode_cmap_is_refused_naming_why()
    {
        // RV-198: a symbol font. Plex's records rewritten to platform 3, encoding 0; stb threw a bare Exception for it.
        var b = PlexFont.Bytes;
        var cmap = Offset(b, "cmap");
        for (var i = 0; i < U16(b, cmap + 2); i++)
        {
            Set16(b, cmap + 4 + (8 * i), 3);
            Set16(b, cmap + 6 + (8 * i), 0);
        }
        Assert.Contains("no Unicode subtable", Refusal(b));
    }

    [Fact]
    public void A_long_loca_is_read_as_the_short_one_and_checked_the_same_way()
    {
        var b = PlexFont.Bytes;
        int loca = Offset(b, "loca"), glyphs = 1076;
        var longLoca = new byte[(glyphs + 1) * 4];
        for (var i = 0; i <= glyphs; i++) Set32(longLoca, 4 * i, 2L * U16(b, loca + (2 * i)));
        Set16(b, Offset(b, "head") + 50, 1);
        var font = Replace(b, "loca", longLoca);

        var face = FontFace.Load(font);
        var a = PlexFont.G('A');
        Assert.Equal(PlexFont.Face.Rasterise(a, 0.05f, 0.25f, 0.5f), face.Rasterise(a, 0.05f, 0.25f, 0.5f), new BitmapEquality());

        var at = Offset(font, "loca") + (4 * 100);
        Set32(font, at, U32(font, at + 4) + 100);
        Assert.Contains("loca table goes back at glyph 100", Refusal(font));
    }

    private sealed class BitmapEquality : IEqualityComparer<GlyphBitmap>
    {
        public bool Equals(GlyphBitmap? x, GlyphBitmap? y) => x!.Width == y!.Width && x.Height == y.Height
            && x.OffsetX == y.OffsetX && x.OffsetY == y.OffsetY && x.Pixels.AsSpan().SequenceEqual(y.Pixels);

        public int GetHashCode(GlyphBitmap obj) => obj.Width;
    }

    [Fact]
    public void A_glyph_past_maxps_count_reads_as_notdef()
    {
        var b = PlexFont.Bytes;
        Assert.True(PlexFont.G('Z') >= 40);
        Set16(b, Offset(b, "maxp") + 4, 40);
        Set16(b, Offset(b, "hhea") + 34, 40);
        var face = FontFace.Load(b);
        Assert.Equal(0, face.GlyphIndex('Z'));
        Assert.Equal(face.Advance(0), face.Advance(1000));
        Assert.Equal(face.LeftSideBearing(0), face.LeftSideBearing(-1));
    }

    // ---- reads at a negative offset ---------------------------------------------------------------------------------

    [Fact]
    public void A_read_before_the_start_or_past_the_end_gives_0()
    {
        var r = new SfntReader([1, 2, 3, 4]);
        Assert.Equal((0, 0, 0L, 0L), (r.U8(-1), r.U16(-1), r.U32(-1), r.U32(-2)));
        Assert.Equal((0, 0, 0L), (r.U8(4), r.U16(3), r.U32(1)));
        Assert.Equal((1, 0x0102, 0x01020304L), (r.U8(0), r.U16(0), r.U32(0)));
        Assert.Equal(0, r.U16(int.MinValue));
        Assert.Equal(0, r.U16(int.MaxValue));
    }

    [Fact]
    public void A_type_9_extension_reaching_offset_minus_1_kerns_0_and_does_not_throw()
    {
        var font = Sfnt(Gpos((9, [Ext(PairPos1(L, 4, 0, (R2, [-30], [])))])));
        // RV-194's case: the extension offset is 2^32 - (the extension subtable's absolute offset) - 1, so sub = -1.
        var at = font.AsSpan().IndexOf((ReadOnlySpan<byte>)[0, 1, 0, 2, 0, 0, 0, 8]);
        Set32(font, at + 4, 0x1_0000_0000L - at - 1);
        Assert.Equal(0, GposKerning.Read(font)!.Kerning(L, R2));
    }

    // ---- the cap on GPOS work ---------------------------------------------------------------------------------------

    /// <summary>One kern lookup of type 2 listing the same pair subtable <paramref name="subtables"/> times.</summary>
    private static byte[] ManySubtables(int subtables)
    {
        var shared = PairPos1(L, 4, 0, (R2, [-30], []));
        var lookup = new Builder();
        lookup.U16(2);
        lookup.U16(0);
        lookup.U16(subtables);
        for (var i = 0; i < subtables; i++) lookup.U16(6 + (2 * subtables));
        lookup.Add(shared);
        return Gpos(lookups: [], rawLookups: [lookup.ToArray()]);
    }

    [Fact]
    public void A_gpos_past_the_cap_is_refused_and_one_at_it_kerns()
    {
        // The kern feature's lookup index counts as one entry, so 1 + (MaxSubtables - 1) is at the cap.
        var atCap = GposKerning.Read(Sfnt(ManySubtables(GposKerning.MaxSubtables - 1)))!;
        Assert.Equal(-30, atCap.Kerning(L, R2));

        var past = Assert.Throws<FontException>(() => GposKerning.Read(Sfnt(ManySubtables(GposKerning.MaxSubtables))));
        Assert.Contains("GPOS kern feature lists more than 4,096 lookups and subtables", past.Message);

        // The same through FontFace.Load: Plex with its GPOS replaced.
        var gpos = ManySubtables(20000);
        Assert.Contains("more than 4,096 lookups and subtables", Refusal(Replace(PlexFont.Bytes, "GPOS", gpos)));
    }

    // ---- the GPOS rules, on hand-built tables -----------------------------------------------------------------------

    private const int L = 5, R1 = 6, R2 = 7;

    /// <summary>Lookup type 2: a format 1 subtable that covers L but lists only R1, then one that lists R2: R2's kerning is the second's.</summary>
    private static byte[] PassOn() => Sfnt(Gpos((2, [PairPos1(L, 4, 0, (R1, [11], [])), PairPos1(L, 4, 0, (R2, [-50], []))])));

    /// <summary>Lookup type 9 wrapping a type 2 subtable.</summary>
    private static byte[] Extension() => Sfnt(Gpos((9, [Ext(PairPos1(L, 4, 0, (R2, [-30], [])))])));

    /// <summary>ValueFormat1 0x0005 (XPlacement and XAdvance) and ValueFormat2 0x0001 (XPlacement), in format 1 and format 2.</summary>
    private static byte[] WideRecords() => Sfnt(Gpos(
        (2, [PairPos1(L, 0x0005, 0x0001, (R1, [7, -20], [3]), (R2, [1, -40], [2]))]),
        (2, [PairPos2(L + 10, R2 + 10, 0x0005, 0x0001, [[[9, 0], [9]], [[9, 0], [9]]], [[[9, 0], [9]], [[8, -60], [4]]])])));

    [Fact]
    public void A_format_1_subtable_that_does_not_list_the_pair_passes_it_on()
    {
        var k = GposKerning.Read(PassOn())!;
        Assert.Equal((11, -50, 0), (k.Kerning(L, R1), k.Kerning(L, R2), k.Kerning(R1, R2)));
    }

    [Fact]
    public void A_type_9_extension_is_read_as_its_type_2() => Assert.Equal(-30, GposKerning.Read(Extension())!.Kerning(L, R2));

    [Fact]
    public void Value_records_are_sized_by_both_formats_and_XAdvance_found_after_XPlacement()
    {
        var k = GposKerning.Read(WideRecords())!;
        Assert.Equal((-20, -40), (k.Kerning(L, R1), k.Kerning(L, R2)));
        Assert.Equal(-60, k.Kerning(L + 10, R2 + 10));
    }

    /// <summary>Each broken copy of the GPOS reader and the case that catches it.</summary>
    [Theory]
    [InlineData(nameof(GposBreak.NoPassOn), "pass-on")]
    [InlineData(nameof(GposBreak.NoExtension), "extension")]
    [InlineData(nameof(GposBreak.FixedRecordSize), "records")]
    public void Each_broken_copy_of_the_gpos_reader_is_caught(string name, string check)
    {
        var brk = Enum.Parse<GposBreak>(name);
        bool Holds(GposBreak b) => check switch
        {
            "pass-on" => GposKerning.Read(PassOn(), b)!.Kerning(L, R2) == -50,
            "extension" => GposKerning.Read(Extension(), b)!.Kerning(L, R2) == -30,
            _ => GposKerning.Read(WideRecords(), b) is { } k && k.Kerning(L, R2) == -40 && k.Kerning(L + 10, R2 + 10) == -60,
        };
        Assert.True(Holds(GposBreak.None));
        Assert.False(Holds(brk), $"{brk} passed the {check} check");
    }

    // ---- building tables --------------------------------------------------------------------------------------------

    private sealed class Builder
    {
        private readonly List<byte> _b = [];

        public int Pos => _b.Count;

        public void U16(int v)
        {
            _b.Add((byte)(v >> 8));
            _b.Add((byte)v);
        }

        public void U32(long v)
        {
            U16((int)((v >> 16) & 0xFFFF));
            U16((int)(v & 0xFFFF));
        }

        public void Tag(string t)
        {
            foreach (var c in t) _b.Add((byte)c);
        }

        public void Add(byte[] b) => _b.AddRange(b);

        public void At16(int at, int v) => (_b[at], _b[at + 1]) = ((byte)(v >> 8), (byte)v);

        public byte[] ToArray() => [.. _b];
    }

    /// <summary>An sfnt holding one table, GPOS.</summary>
    private static byte[] Sfnt(byte[] gpos)
    {
        var b = new Builder();
        b.U32(0x00010000);
        b.U16(1);
        b.U16(16);
        b.U16(0);
        b.U16(0);
        b.Tag("GPOS");
        b.U32(0);
        b.U32(28);
        b.U32(gpos.Length);
        b.Add(gpos);
        return b.ToArray();
    }

    private static byte[] Gpos(params (int Type, byte[][] Subtables)[] lookups) => Gpos(lookups, []);

    /// <summary>
    /// A GPOS table: script DFLT, its default language system listing one feature, <c>kern</c>, which lists every lookup.
    /// Each of <paramref name="lookups"/> is laid out with its subtables after it; each of <paramref name="rawLookups"/> is a whole lookup as given.
    /// </summary>
    private static byte[] Gpos((int Type, byte[][] Subtables)[] lookups, byte[][] rawLookups)
    {
        var all = lookups.Select(l => Lookup(l.Type, l.Subtables)).Concat(rawLookups).ToArray();
        var b = new Builder();
        b.U32(0x00010000);
        b.U16(10);                       // ScriptList
        b.U16(10 + 20);                  // FeatureList
        b.U16(10 + 20 + 8 + 4 + (2 * all.Length)); // LookupList
        // ScriptList (20 bytes): one record, DFLT; its Script; its default LangSys listing feature 0.
        b.U16(1);
        b.Tag("DFLT");
        b.U16(8);
        b.U16(4);
        b.U16(0);
        b.U16(0);
        b.U16(0xFFFF);
        b.U16(1);
        b.U16(0);
        // FeatureList: one record, kern, and its Feature listing every lookup.
        b.U16(1);
        b.Tag("kern");
        b.U16(8);
        b.U16(0);
        b.U16(all.Length);
        for (var i = 0; i < all.Length; i++) b.U16(i);
        // LookupList.
        var list = b.Pos;
        b.U16(all.Length);
        var offsets = b.Pos;
        foreach (var _ in all) b.U16(0);
        for (var i = 0; i < all.Length; i++)
        {
            b.At16(offsets + (2 * i), b.Pos - list);
            b.Add(all[i]);
        }

        return b.ToArray();
    }

    private static byte[] Lookup(int type, byte[][] subtables)
    {
        var b = new Builder();
        b.U16(type);
        b.U16(0);
        b.U16(subtables.Length);
        var at = 6 + (2 * subtables.Length);
        foreach (var s in subtables)
        {
            b.U16(at);
            at += s.Length;
        }

        foreach (var s in subtables) b.Add(s);
        return b.ToArray();
    }

    /// <summary>An extension subtable (format 1) wrapping a type 2 subtable, which follows it at offset 8.</summary>
    private static byte[] Ext(byte[] inner) => [0, 1, 0, 2, 0, 0, 0, 8, .. inner];

    /// <summary>A format 1 pair subtable: <paramref name="left"/>'s pair set, its records in the order given.</summary>
    private static byte[] PairPos1(int left, int format1, int format2, params (int Right, int[] Value1, int[] Value2)[] records)
    {
        var b = new Builder();
        b.U16(1);
        b.U16(0);                        // coverage, set below
        b.U16(format1);
        b.U16(format2);
        b.U16(1);
        b.U16(12);                       // the one pair set
        b.U16(records.Length);
        foreach (var (right, v1, v2) in records)
        {
            b.U16(right);
            foreach (var v in v1) b.U16((ushort)(short)v);
            foreach (var v in v2) b.U16((ushort)(short)v);
        }

        b.At16(2, b.Pos);
        b.U16(1);
        b.U16(1);
        b.U16(left);
        return b.ToArray();
    }

    /// <summary>
    /// A format 2 pair subtable of two classes each side: <paramref name="left"/> is class 1 of the first class definition,
    /// <paramref name="right"/> class 1 of the second; <paramref name="records"/>[class1][class2] is (Value1, Value2).
    /// </summary>
    private static byte[] PairPos2(int left, int right, int format1, int format2, int[][][] class0, int[][][] class1)
    {
        int[][][][] records = [class0, class1];
        var b = new Builder();
        b.U16(2);
        b.U16(0);                        // coverage
        b.U16(format1);
        b.U16(format2);
        b.U16(0);                        // class definition 1
        b.U16(0);                        // class definition 2
        b.U16(2);
        b.U16(2);
        foreach (var row in records)
            foreach (var cell in row)
                foreach (var v in cell.SelectMany(x => x)) b.U16((ushort)(short)v);

        b.At16(2, b.Pos);
        b.U16(1);
        b.U16(1);
        b.U16(left);
        foreach (var (field, glyph) in new[] { (8, left), (10, right) })
        {
            b.At16(field, b.Pos);
            b.U16(1);                    // class definition format 1: one glyph, class 1
            b.U16(glyph);
            b.U16(1);
            b.U16(1);
        }

        return b.ToArray();
    }
}
