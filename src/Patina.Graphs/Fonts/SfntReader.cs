namespace Patina.Graphs.Fonts;

/// <summary>Big-endian reads over a font's bytes, and its table directory. A read before the start or past the end gives 0 (RV-194: a negative offset too), so a damaged table reads as "nothing here" rather than throwing.</summary>
internal readonly struct SfntReader(byte[] data)
{
    public byte[] Data { get; } = data;

    public int U8(int at) => at >= 0 && at < Data.Length ? Data[at] : 0;

    public int U16(int at) => at >= 0 && at < Data.Length - 1 ? (Data[at] << 8) | Data[at + 1] : 0;

    public int I16(int at) => (short)U16(at);

    /// <summary>The 32-bit value at <paramref name="at"/>, read whole or not at all: 0 unless all four bytes are in the file.</summary>
    public long U32(int at) => at >= 0 && at < Data.Length - 3 ? ((long)U16(at) << 16) | (uint)U16(at + 2) : 0;

    public string Tag(int at) => string.Create(4, (this, at), static (span, s) => { for (var i = 0; i < 4; i++) span[i] = (char)s.Item1.U8(s.at + i); });

    /// <summary>True when the file is a TrueType collection (<c>ttcf</c>).</summary>
    public bool IsCollection => Data.Length >= 4 && Tag(0) == "ttcf";

    /// <summary>The offset of the table named <paramref name="tag"/>, or -1 when the font has none.</summary>
    public int FindTable(string tag) => Table(tag).Offset;

    /// <summary>The offset and length of the table named <paramref name="tag"/> as its record gives them, or (-1, 0) when the font has none or the offset is past the end (<see cref="FontTables.CheckTables"/> refuses a table that runs past it).</summary>
    public (int Offset, long Length) Table(string tag)
    {
        var count = U16(4);
        for (var i = 0; i < count; i++)
        {
            var record = 12 + (16 * i);
            if (Tag(record) == tag)
            {
                var offset = U32(record + 8);
                return offset < Data.Length ? ((int)offset, U32(record + 12)) : (-1, 0);
            }
        }

        return (-1, 0);
    }
}
