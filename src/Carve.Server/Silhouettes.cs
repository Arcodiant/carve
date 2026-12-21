namespace Carve.Server;

/// <summary>
/// How an LOD's silhouette differs from LOD 0's (T-329): both read from frames of the <see cref="Look.Mask"/> look, never from
/// shaded pixels, whose dark faces and sky-lit ones cannot be told from the background. Pure CPU, on RGBA rows from the top.
/// </summary>
/// <param name="Map">The difference panel: black where neither covers, grey where both do, red where only LOD 0 does, cyan where only the LOD does.</param>
/// <param name="Reference">The pixels LOD 0 covers.</param>
/// <param name="Lost">The pixels only LOD 0 covers.</param>
/// <param name="Gained">The pixels only the LOD covers.</param>
internal sealed record Silhouettes(byte[] Map, int Reference, int Lost, int Gained)
{
    /// <summary>A pixel is covered when any of its four samples is: one of white over the background shows as 142 or more, and the background as 48.</summary>
    private const byte Covered = 96;

    public static Silhouettes Of(byte[] reference, byte[] lod)
    {
        if (reference.Length != lod.Length) throw new ArgumentException($"The masks are of two sizes: {reference.Length} and {lod.Length} bytes.", nameof(lod));
        var map = new byte[reference.Length];
        int covered = 0, lost = 0, gained = 0;
        for (var at = 0; at < map.Length; at += 4)
        {
            var (before, after) = (reference[at] >= Covered, lod[at] >= Covered);
            if (before) covered++;
            if (before && !after) lost++;
            if (after && !before) gained++;
            var (r, g, b) = (before, after) switch
            {
                (true, true) => (128, 128, 128),
                (true, false) => (230, 40, 40),
                (false, true) => (40, 200, 230),
                _ => (0, 0, 0),
            };
            (map[at], map[at + 1], map[at + 2], map[at + 3]) = ((byte)r, (byte)g, (byte)b, 255);
        }

        return new Silhouettes(map, covered, lost, gained);
    }

    /// <summary><c>silhouette 312 of 18,420 px differ (1.69%): 280 lost, 32 gained</c>; with no pixel of LOD 0 to take a share of, that is said instead.</summary>
    public string Caption => Reference == 0
        ? FormattableString.Invariant($"silhouette: lod 0 covers no px, so there is no share: 0 lost, {Gained:N0} gained")
        : FormattableString.Invariant($"silhouette {Lost + Gained:N0} of {Reference:N0} px differ ({100.0 * (Lost + Gained) / Reference:F2}%): {Lost:N0} lost, {Gained:N0} gained");
}
