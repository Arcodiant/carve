using System.Numerics;
using Empyrean;

namespace Carve.Server;

/// <summary>
/// Several meshes' layouts in one <c>uvs</c> frame (T-351): the meshes in the order listed, each its name and its run of faces in
/// the drawn whole, and the frame's <paramref name="Size"/>, since the hatch and the legend are laid in whole pixels. Compared by
/// value, so an equal tile is not a change of view.
/// </summary>
public sealed record UvTile(IReadOnlyList<(string Name, ElementWindow Faces)> Meshes, int Size)
{
    /// <summary>The most meshes one tile takes.</summary>
    public const int MaxMeshes = 16;

    /// <summary>A hatched pixel is one where (x + y) mod <see cref="HatchPeriod"/> is under <see cref="HatchWidth"/>.</summary>
    public const int HatchPeriod = 8, HatchWidth = 3;

    /// <summary>
    /// The meshes' tints in the order listed, the ninth mesh again the first: vertex colours, linear bytes. They show as blue
    /// #2E70E0, red #C2352A, green #2E9E4F, purple #8A40C0, teal #32C0C8, pink #C8408A, brown #6E4522 and slate #56607A: none near the white edges, the yellow
    /// seams or the orange hatch.
    /// </summary>
    public static readonly IReadOnlyList<Rgba8> Tints = new[] { 0x2F6FE0, 0xC2362B, 0x2F9E4F, 0x8A3FC0, 0x30C0C8, 0xC8408A, 0x6E4420, 0x56607A }
        .Select(c => Rgba8.FromVector(new Vector3(Linear(c >> 16), Linear(c >> 8), Linear(c)))).ToArray();

    public static Rgba8 Tint(int mesh) => Tints[mesh % Tints.Count];

    private static float Linear(int c) => UvLayout.SrgbToLinear((c & 0xFF) / 255f);

    public bool Equals(UvTile? other) => other is not null && Size == other.Size && Meshes.SequenceEqual(other.Meshes);

    public override int GetHashCode() => HashCode.Combine(Size, Meshes.Count, Meshes.Count > 0 ? Meshes[0] : default);

    /// <summary>
    /// The pixels hatched, as runs along each row: those whose centre lies in faces of two or more meshes, on the diagonal lines.
    /// <paramref name="triangles"/> holds each mesh's triangles in pixels. An edge's own pixels go to one side of it only, so two
    /// meshes that meet along an edge do not overlap there.
    /// </summary>
    public static IEnumerable<(int Y, int From, int To)> Hatched(IReadOnlyList<List<(Vector2 A, Vector2 B, Vector2 C)>> triangles, int size)
    {
        var owner = new byte[size * size];
        var shared = new bool[size * size];
        for (var mesh = 0; mesh < triangles.Count; mesh++)
        {
            foreach (var (a, b, c) in triangles[mesh])
            {
                var top = Math.Max(0, First(Math.Min(a.Y, Math.Min(b.Y, c.Y))));
                var end = Math.Min(size, First(Math.Max(a.Y, Math.Max(b.Y, c.Y))));
                for (var y = top; y < end; y++)
                {
                    double left = double.MaxValue, right = double.MinValue;
                    foreach (var (p, q) in new[] { (a, b), (b, c), (c, a) })
                    {
                        // Always from the upper end, so an edge two triangles share crosses the row at the same place in both.
                        var (from, to) = p.Y <= q.Y ? (p, q) : (q, p);
                        if (y + 0.5 < from.Y || y + 0.5 >= to.Y) continue;
                        var x = from.X + (y + 0.5 - from.Y) * ((double)to.X - from.X) / ((double)to.Y - from.Y);
                        (left, right) = (Math.Min(left, x), Math.Max(right, x));
                    }

                    if (left > right) continue;
                    for (var x = Math.Max(0, First(left)); x < Math.Min(size, First(right)); x++)
                    {
                        var at = y * size + x;
                        if (owner[at] == 0) owner[at] = (byte)(mesh + 1);
                        else if (owner[at] != mesh + 1) shared[at] = true;
                    }
                }
            }
        }

        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var from = x;
                while (x < size && shared[y * size + x] && (x + y) % HatchPeriod < HatchWidth) x++;
                if (x > from) yield return (y, from, x);
            }
        }

        // The first pixel whose centre is at or past a place.
        static int First(double at) => (int)Math.Ceiling(at - 0.5);
    }
}

/// <summary>
/// The legend under a tile of several meshes (T-351): a strip along the frame's bottom, each mesh's swatch and name, left to right
/// and wrapped into rows. Pure, in pixels: the overlay's font is 8 x 16.
/// </summary>
public static class UvLegend
{
    public const int Row = 18, Pad = 4, Swatch = 12, NameAt = 16, Gap = 12;

    private const int Glyph = 8;

    /// <summary>The strip's height: 4 px, 18 px a row, 4 px.</summary>
    public static int Height(UvTile tile) => 2 * Pad + Row * (Entries(tile)[^1].Row + 1);

    /// <summary>
    /// Each mesh's entry: its text and its place from the strip's top-left, the 12 px swatch's own top-left 3 px into its row. A name
    /// that would take more than half the frame's width has <c>..</c> for its middle, so that a row holds two at least and names that
    /// start alike are still told apart.
    /// </summary>
    public static IReadOnlyList<(string Text, int X, int Row)> Entries(UvTile tile)
    {
        var longest = (tile.Size / 2 - Pad - NameAt - Gap) / Glyph;
        var entries = new List<(string, int, int)>();
        var (x, row) = (Pad, 0);
        foreach (var (name, _) in tile.Meshes)
        {
            var text = name.Length <= longest ? name : $"{name[..(longest / 2 - 1)]}..{name[^(longest / 2 - 1)..]}";
            var width = NameAt + text.Length * Glyph;
            if (x > Pad && x + width > tile.Size - Pad) (x, row) = (Pad, row + 1);
            entries.Add((text, x, row));
            x += width + Gap;
        }

        return entries;
    }
}
