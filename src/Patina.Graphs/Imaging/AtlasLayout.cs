using System.Globalization;

namespace Patina.Graphs.Imaging;

/// <summary>One entry's place in an <see cref="AtlasLayout"/>: its name, its cell and padded block in texels, and its UV rectangle.</summary>
/// <param name="Cell">The cell, <c>(x, y, cell, cell)</c> in texels, y down.</param>
/// <param name="Block">The cell grown by the padding on every side (the texels dilation fills).</param>
/// <param name="Uv"><c>[u0, v0, u1, v1]</c> = the cell exactly / size, v down (the image's texel rows). No inset: the padding is dilated.</param>
public sealed record AtlasEntry(string Name, TexelRect Cell, TexelRect Block, double[] Uv);

/// <summary>The outcome of laying out an atlas: the layout, or the faults that refused it.</summary>
public sealed record AtlasLayoutResult(AtlasLayout? Layout, IReadOnlyList<GraphFault> Faults);

/// <summary>
/// T-399: where each named entry of a texture atlas goes. Pure and engine-free. Entries are equal square cells in a row-major
/// grid of stride <c>cell + 2 * padding</c>, <c>n = floor(size / stride)</c> across; entry <c>i</c> is in column <c>i % n</c>, row
/// <c>i / n</c>, its cell at <c>col * stride + padding</c>. Entry order alone places them, so appending never moves an earlier one.
/// <c>size</c>, <c>cell</c> and <c>padding</c> are pixels of <c>size</c>; <see cref="ScaledTo"/> gives the same UVs at another size.
/// </summary>
public sealed class AtlasLayout
{
    public const int MaxEntries = 1024, MaxNameLength = 32;

    private readonly Dictionary<string, int> _index = new(StringComparer.Ordinal);

    private AtlasLayout(int size, int cell, int padding, IReadOnlyList<string> names)
    {
        Size = size; Cell = cell; Padding = padding;
        var stride = cell + 2 * padding;
        Across = size / stride;
        var entries = new AtlasEntry[names.Count];
        for (var i = 0; i < entries.Length; i++)
        {
            int x = i % Across * stride + padding, y = i / Across * stride + padding;
            double u0 = (double)x / size, v0 = (double)y / size, u1 = (double)(x + cell) / size, v1 = (double)(y + cell) / size;
            entries[i] = new AtlasEntry(names[i], new TexelRect(x, y, cell, cell), new TexelRect(x - padding, y - padding, stride, stride), [u0, v0, u1, v1]);
            _index[names[i]] = i;
        }
        Entries = entries;
    }

    public int Size { get; }
    public int Cell { get; }
    public int Padding { get; }
    /// <summary>Cells across (and down): <c>floor(size / (cell + 2 * padding))</c>.</summary>
    public int Across { get; }
    public int Capacity => Across * Across;
    public IReadOnlyList<AtlasEntry> Entries { get; }

    /// <summary>The entry called <paramref name="name"/> (ordinal), or null.</summary>
    public AtlasEntry? Find(string name) => _index.TryGetValue(name, out var i) ? Entries[i] : null;

    /// <summary>Lays out <paramref name="names"/>; every fault names <paramref name="node"/> and the parameter it concerns.</summary>
    public static AtlasLayoutResult Create(int size, int cell, int padding, IReadOnlyList<string> names, string node = "atlas")
    {
        var faults = new List<GraphFault>();
        void Fault(string parameter, string message) => faults.Add(new GraphFault(node, null, parameter, $"node '{node}': {message}"));
        static bool Pow2(int v, int lo, int hi) => v >= lo && v <= hi && (v & (v - 1)) == 0;

        var sizeOk = Pow2(size, 64, 8192);
        if (!sizeOk) Fault("size", $"parameter 'size' is {size}; it must be a power of two from 64 to 8192");
        var cellOk = Pow2(cell, 8, 2048);
        if (!cellOk) Fault("cell", $"parameter 'cell' is {cell}; it must be a power of two from 8 to 2048");
        var padOk = padding >= 0 && padding <= 64;
        if (!padOk) Fault("padding", $"parameter 'padding' is {padding}; it must be from 0 to 64");

        if (names.Count == 0) Fault("entries", "parameter 'entries' has no entries; give at least one");
        else if (names.Count > MaxEntries) Fault("entries", $"parameter 'entries' has {names.Count} entries; the most is {MaxEntries}");

        foreach (var n in names.Where(n => n.Length == 0 || n.Length > MaxNameLength).Distinct())
            Fault("entries", n.Length == 0 ? "an entry has an empty name" : $"entry '{n}' has a name of {n.Length} characters; the most is {MaxNameLength}");
        foreach (var d in names.GroupBy(n => n, StringComparer.Ordinal).Where(g => g.Count() > 1 && g.Key.Length > 0))
            Fault("entries", $"entry '{d.Key}' is named {d.Count()} times; names must be unique");

        if (sizeOk && cellOk && padOk)
        {
            var stride = cell + 2 * padding;
            var across = size / stride;
            if (across == 0) Fault("cell", $"a cell of {cell} + 2×{padding} is wider than size {size}; no cell fits");
            else if (names.Count <= MaxEntries && names.Count > across * across)
            {
                var cap = across * across;
                var over = string.Join(", ", names.Skip(cap).Select(n => $"'{n}'"));
                var need = size;
                while (need < 8192 && (need / stride) * (need / stride) < names.Count) need *= 2;
                var holds = (need / stride) * (need / stride) >= names.Count ? $"{need} holds all" : "no size up to 8192 holds all";
                Fault("size", $"entries {over} do not fit: {size} holds {cap} cells of {cell} + 2×{padding}; {holds}");
            }
        }

        return faults.Count > 0 ? new(null, faults) : new(new AtlasLayout(size, cell, padding, names.ToArray()), faults);
    }

    /// <summary>
    /// The same UV rectangles at <paramref name="outputSize"/>: cell and padding times <c>outputSize / size</c>. A fault when either
    /// is not a whole number of texels there; it names the smallest output size (a power of two) that is allowed.
    /// </summary>
    public AtlasLayoutResult ScaledTo(int outputSize, string node = "atlas")
    {
        if (outputSize < 1 || (outputSize & (outputSize - 1)) != 0)
            return new(null, [new GraphFault(node, null, "size", $"node '{node}': output size {outputSize} must be a power of two")]);
        long cs = (long)Cell * outputSize, ps = (long)Padding * outputSize;
        if (cs % Size == 0 && ps % Size == 0)
        {
            var scaled = new AtlasLayout(outputSize, (int)(cs / Size), (int)(ps / Size), Entries.Select(e => e.Name).ToArray());
            return new(scaled, []);
        }
        var smallest = 1;
        while ((long)Cell * smallest % Size != 0 || (long)Padding * smallest % Size != 0) smallest *= 2;
        return new(null, [new GraphFault(node, null, "size", string.Create(CultureInfo.InvariantCulture,
            $"node '{node}': at output size {outputSize} the cell ({Cell}) or padding ({Padding}) of size {Size} is not a whole number of texels ({(double)Cell * outputSize / Size} and {(double)Padding * outputSize / Size}); the smallest output size allowed is {smallest}"))]);
    }
}
