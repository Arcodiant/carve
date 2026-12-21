namespace Patina.Graphs.Fonts;

/// <summary>
/// A font's pair kerning, read in full from its GPOS table (T-386). stb's own reader stops at the first lookup whose
/// class-pair table covers the left glyph, even when that gives 0, and reads no later lookup of the <c>kern</c> feature
/// (engine need 13, D-1); this one takes the lookups the <c>kern</c> feature lists under script <c>DFLT</c>, else
/// <c>latn</c>, default language system, and sums them. In each lookup the first subtable whose coverage holds the left
/// glyph decides, except that a format 1 subtable which does not list the pair passes on to the next, as the OpenType
/// spec says. Lookup type 2 (pair adjustment) formats 1 and 2 are read, and type 9 (extension) wrapping a type 2.
/// Only Value1's XAdvance is used, whatever other value-format bits are set. Values are in font units.
/// </summary>
public sealed class GposKerning
{
    private readonly SfntReader _r;
    // Per kern lookup, its pair-adjustment subtables as absolute offsets, in order.
    private readonly int[][] _lookups;

    private GposKerning(SfntReader r, int[][] lookups)
    {
        _r = r;
        _lookups = lookups;
    }

    /// <summary>How many lookups the font's <c>kern</c> feature lists.</summary>
    public int LookupCount => _lookups.Length;

    /// <summary>The kerning of a font's GPOS table, or null when the font has none.</summary>
    public static GposKerning? Read(byte[] font)
    {
        var r = new SfntReader(font);
        var gpos = r.FindTable("GPOS");
        if (gpos < 0) return null;

        var scriptList = gpos + r.U16(gpos + 4);
        var featureList = gpos + r.U16(gpos + 6);
        var lookupList = gpos + r.U16(gpos + 8);

        var langSys = FindDefaultLangSys(r, scriptList, "DFLT") ?? FindDefaultLangSys(r, scriptList, "latn");
        var lookupIndices = new SortedSet<int>();
        if (langSys is { } ls)
        {
            var featureIndices = new List<int>();
            var required = r.U16(ls + 2);
            if (required != 0xFFFF) featureIndices.Add(required);
            var n = r.U16(ls + 4);
            for (var i = 0; i < n; i++) featureIndices.Add(r.U16(ls + 6 + (2 * i)));

            var featureCount = r.U16(featureList);
            foreach (var fi in featureIndices)
            {
                if (fi >= featureCount) continue;
                var record = featureList + 2 + (6 * fi);
                if (r.Tag(record) != "kern") continue;
                var feature = featureList + r.U16(record + 4);
                var lookupCount = r.U16(feature + 2);
                for (var i = 0; i < lookupCount; i++) lookupIndices.Add(r.U16(feature + 4 + (2 * i)));
            }
        }

        var totalLookups = r.U16(lookupList);
        var lookups = new List<int[]>();
        foreach (var index in lookupIndices)
        {
            if (index >= totalLookups) continue;
            var lookup = lookupList + r.U16(lookupList + 2 + (2 * index));
            var type = r.U16(lookup);
            var subCount = r.U16(lookup + 4);
            var subtables = new List<int>();
            for (var i = 0; i < subCount; i++)
            {
                var sub = lookup + r.U16(lookup + 6 + (2 * i));
                var subType = type;
                if (type == 9)
                {
                    if (r.U16(sub) != 1) continue;
                    subType = r.U16(sub + 2);
                    sub += (int)r.U32(sub + 4);
                }

                if (subType == 2) subtables.Add(sub);
            }

            if (subtables.Count > 0) lookups.Add([.. subtables]);
        }

        return new GposKerning(r, [.. lookups]);
    }

    private static int? FindDefaultLangSys(SfntReader r, int scriptList, string script)
    {
        var count = r.U16(scriptList);
        for (var i = 0; i < count; i++)
        {
            var record = scriptList + 2 + (6 * i);
            if (r.Tag(record) != script) continue;
            var table = scriptList + r.U16(record + 4);
            var def = r.U16(table);
            return def == 0 ? null : table + def;
        }

        return null;
    }

    /// <summary>The horizontal kerning between two glyph indices, in font units: the sum over the <c>kern</c> lookups.</summary>
    public int Kerning(int left, int right)
    {
        var total = 0;
        foreach (var subtables in _lookups)
        {
            foreach (var sub in subtables)
            {
                if (TryPair(sub, left, right, out var value))
                {
                    total += value;
                    break;
                }
            }
        }

        return total;
    }

    /// <summary>One lookup's contribution to a pair (0 when it does not decide it): for a test that shows a reader of the first lookup alone is wrong.</summary>
    internal int KerningOfLookup(int lookup, int left, int right)
    {
        foreach (var sub in _lookups[lookup])
            if (TryPair(sub, left, right, out var value)) return value;
        return 0;
    }

    /// <summary>True when this subtable decides the pair (its coverage holds <paramref name="left"/>, and for format 1 it lists the pair).</summary>
    private bool TryPair(int sub, int left, int right, out int value)
    {
        value = 0;
        var format = _r.U16(sub);
        var coverage = Coverage(sub + _r.U16(sub + 2), left);
        if (coverage < 0) return false;
        var format1 = _r.U16(sub + 4);
        var format2 = _r.U16(sub + 6);
        var size1 = ValueSize(format1);
        var recordSize = 2 + size1 + ValueSize(format2); // format 1's pair record; format 2's has no glyph id

        if (format == 1)
        {
            var pairSet = sub + _r.U16(sub + 10 + (2 * coverage));
            var n = _r.U16(pairSet);
            for (var i = 0; i < n; i++)
            {
                var at = pairSet + 2 + (i * recordSize);
                if (_r.U16(at) != right) continue;
                value = XAdvance(at + 2, format1);
                return true;
            }

            return false;
        }

        if (format == 2)
        {
            var class1 = ClassOf(sub + _r.U16(sub + 8), left);
            var class2 = ClassOf(sub + _r.U16(sub + 10), right);
            var class2Count = _r.U16(sub + 14);
            if (class1 >= _r.U16(sub + 12) || class2 >= class2Count) return false;
            var at = sub + 16 + (((class1 * class2Count) + class2) * (recordSize - 2));
            value = XAdvance(at, format1);
            return true;
        }

        return false;
    }

    // Each set bit of a value format is one 16-bit field; XAdvance is bit 2, after XPlacement and YPlacement.
    private static int ValueSize(int format) => 2 * System.Numerics.BitOperations.PopCount((uint)(format & 0xFF));

    private int XAdvance(int at, int format) => (format & 0x4) == 0
        ? 0
        : _r.I16(at + (2 * System.Numerics.BitOperations.PopCount((uint)(format & 0x3))));

    /// <summary>The coverage index of <paramref name="glyph"/>, or -1.</summary>
    private int Coverage(int table, int glyph)
    {
        var format = _r.U16(table);
        var count = _r.U16(table + 2);
        if (format == 1)
        {
            int lo = 0, hi = count - 1;
            while (lo <= hi)
            {
                var mid = (lo + hi) / 2;
                var g = _r.U16(table + 4 + (2 * mid));
                if (g == glyph) return mid;
                if (g < glyph) lo = mid + 1; else hi = mid - 1;
            }
        }
        else if (format == 2)
        {
            for (var i = 0; i < count; i++)
            {
                var at = table + 4 + (6 * i);
                var start = _r.U16(at);
                var end = _r.U16(at + 2);
                if (glyph >= start && glyph <= end) return _r.U16(at + 4) + (glyph - start);
            }
        }

        return -1;
    }

    private int ClassOf(int table, int glyph)
    {
        var format = _r.U16(table);
        if (format == 1)
        {
            var start = _r.U16(table + 2);
            var count = _r.U16(table + 4);
            return glyph >= start && glyph < start + count ? _r.U16(table + 6 + (2 * (glyph - start))) : 0;
        }

        if (format == 2)
        {
            var count = _r.U16(table + 2);
            for (var i = 0; i < count; i++)
            {
                var at = table + 4 + (6 * i);
                if (glyph >= _r.U16(at) && glyph <= _r.U16(at + 2)) return _r.U16(at + 4);
            }
        }

        return 0;
    }
}
