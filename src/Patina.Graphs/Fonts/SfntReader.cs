namespace Patina.Graphs.Fonts;

/// <summary>Big-endian reads over a font's bytes, and its table directory. A read past the end gives 0, so a damaged table reads as "nothing here" rather than throwing.</summary>
internal readonly struct SfntReader(byte[] data)
{
    public byte[] Data { get; } = data;

    public int U8(int at) => (uint)at < (uint)Data.Length ? Data[at] : 0;

    public int U16(int at) => (uint)at + 1 < (uint)Data.Length ? (Data[at] << 8) | Data[at + 1] : 0;

    public int I16(int at) => (short)U16(at);

    public long U32(int at) => ((long)U16(at) << 16) | (uint)U16(at + 2);

    public string Tag(int at) => string.Create(4, (this, at), static (span, s) => { for (var i = 0; i < 4; i++) span[i] = (char)s.Item1.U8(s.at + i); });

    /// <summary>True when the file is a TrueType collection (<c>ttcf</c>).</summary>
    public bool IsCollection => Data.Length >= 4 && Tag(0) == "ttcf";

    /// <summary>The offset of the table named <paramref name="tag"/>, or -1 when the font has none.</summary>
    public int FindTable(string tag)
    {
        var count = U16(4);
        for (var i = 0; i < count; i++)
        {
            var record = 12 + (16 * i);
            if (Tag(record) == tag)
            {
                var offset = U32(record + 8);
                return offset < Data.Length ? (int)offset : -1;
            }
        }

        return -1;
    }
}
