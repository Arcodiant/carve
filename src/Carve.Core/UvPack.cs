using System.Numerics;

namespace Carve.Core;

/// <summary>How <see cref="UvPack"/> scales the islands: <see cref="Even"/> (the default), <see cref="Keep"/>, or a number of texels per metre.</summary>
public readonly record struct UvPackDensity
{
    /// <summary>Every island at its real 3D size, at the largest common scale that fits.</summary>
    public static UvPackDensity Even => default;

    /// <summary>Every island at its current scale relative to the others, at the largest common factor that fits.</summary>
    public static UvPackDensity Keep => new() { KeepsRatios = true };

    /// <summary>Every island at its real 3D size, at exactly this many texels per metre; islands that do not fit are listed.</summary>
    public static UvPackDensity Fixed(double texelsPerMetre) => new() { TexelsPerMetre = texelsPerMetre };

    public bool KeepsRatios { get; private init; }

    /// <summary>The density asked for, or null when the largest that fits is wanted.</summary>
    public double? TexelsPerMetre { get; private init; }
}

/// <summary>One face of one mesh by name: in a share group it names the island the face is in.</summary>
public sealed record UvPackFace(string Mesh, int Face);

/// <summary>What <see cref="UvPack.Run"/> is asked for; the defaults are <c>pack_uvs</c>'s.</summary>
public sealed record UvPackOptions
{
    /// <summary>The texture's side in texels, <see cref="UvPack.MinSize"/> to <see cref="UvPack.MaxSize"/>.</summary>
    public int Size { get; init; } = 1024;

    /// <summary>Texels left between islands and to <see cref="Into"/>'s edge: at least 0 and under a quarter of <see cref="Size"/>.</summary>
    public int Gutter { get; init; } = 4;

    /// <summary>The UV rectangle packed into.</summary>
    public (double U0, double V0, double U1, double V1) Into { get; init; } = Unwrap.UnitSquare;

    public UvPackDensity Density { get; init; } = UvPackDensity.Even;

    /// <summary>Whether an island, or a share group as one, may be turned a quarter turn to lie wider than tall.</summary>
    public bool Rotate { get; init; } = true;

    /// <summary>The groups of islands kept in place relative to each other (stacked, say), each moved, scaled and turned as one.</summary>
    public IReadOnlyList<IReadOnlyList<UvPackFace>> Share { get; init; } = [];
}

/// <summary>An island by its mesh and its lowest face id.</summary>
public sealed record UvPackIslandId(string Mesh, int LowestFace);

/// <summary>
/// One packed island: its mesh, lowest face and face count, its new UV rectangle, its turn (0 or 90 degrees), whether it
/// is in a share group, and its own density in texels per metre (the result's, except under
/// <see cref="UvPackDensity.Keep"/> and for the smaller islands of a share group), and the index of its share group (-1 when in none).
/// </summary>
public sealed record UvPackIsland(string Mesh, int LowestFace, int FaceCount, (float U0, float V0, float U1, float V1) Rect, int Turn, bool Shared, double Density, int Group = -1);

/// <summary>
/// What <see cref="UvPack.Run"/> made. When a fixed density does not fit, only <see cref="Density"/> (the one asked for),
/// <see cref="InputOverlaps"/> and <see cref="NotFitted"/> say anything: no mesh and no island is given.
/// </summary>
/// <param name="Meshes">The meshes with their new UVs, in the order given, each once, no longer marked <see cref="NamedMesh.Tiling"/>.</param>
/// <param name="Islands">Every island, by mesh in the order given, then by lowest face.</param>
/// <param name="Occupancy">The islands' UV area over <c>into</c>'s, the texels a share group's islands have in common counted once.</param>
/// <param name="Density">The common density in texels per metre; under <see cref="UvPackDensity.Keep"/>, the mean over all the islands' surface.</param>
/// <param name="InputOverlaps">Pairs of islands, not in one share group, that overlapped before the pack; a tiling mesh's are not counted.</param>
/// <param name="NotFitted">The islands that did not fit at a fixed density; empty when the pack was made.</param>
/// <param name="TilingCleared">The names of the meshes that were marked tiling, and are not to be any more.</param>
public sealed record UvPackResult(IReadOnlyList<NamedMesh> Meshes, IReadOnlyList<UvPackIsland> Islands, double Occupancy, double Density,
    IReadOnlyList<(UvPackIslandId A, UvPackIslandId B)> InputOverlaps, IReadOnlyList<UvPackIslandId> NotFitted, IReadOnlyList<string> TilingCleared);

/// <summary>
/// Packs the UV islands several meshes already have into one tile (T-349, M-44): never re-flattened and never mirrored,
/// only moved, scaled and turned by a quarter. Each island's cell is whole texels of the texture, so the gutter is exact.
/// Deterministic: two runs are bit-identical.
/// </summary>
public static class UvPack
{
    public const int MinSize = 16;
    public const int MaxSize = 8192;

    /// <summary>How far, in texels, an island may pass its cell: room for float UVs' rounding, so an island of exactly n texels takes n.</summary>
    public const double Slack = 1e-3;

    /// <summary>
    /// Packs <paramref name="meshes"/> (a name given twice counts once). The errors are empty exactly when the pack was
    /// made. The result is null when the call was refused; it is there, with no meshes, when a fixed density does not fit.
    /// </summary>
    public static (UvPackResult? Result, IReadOnlyList<MeshError> Errors) Run(IReadOnlyList<NamedMesh> meshes, UvPackOptions options)
    {
        var errors = new List<MeshError>();
        CheckOptions(options, errors);
        meshes = [.. meshes.DistinctBy(m => m.Name)];
        if (meshes.Count == 0) errors.Add(new MeshError("meshes", "the list is empty; name the meshes to pack"));
        foreach (var (name, mesh) in meshes)
            foreach (var f in mesh.LiveFaces)
                if (mesh.Uvs?.IsMapped(f) != true)
                    errors.Add(new MeshError(FaceName(name, f), "no UVs; unwrap or project_uvs first"));
        UvPackIslands.CheckShare(meshes, options.Share, errors);
        if (errors.Count > 0) return (null, errors);

        var islands = UvPackIslands.Find(meshes, errors);
        UvPackIslands.Group(meshes, islands, options.Share, errors);
        if (errors.Count > 0) return (null, errors);

        var common = UvPackIslands.CommonAreas(meshes, islands);
        var overlaps = common.Where(p => p.Value > MeshUvHealth.OverlapTolerance && !SameGroup(islands[p.Key.A], islands[p.Key.B]))
            .Select(p => p.Key).Order().Select(p => (Id(islands[p.A]), Id(islands[p.B]))).ToList();
        UvPackIslandId Id(UvPackIslands.Island i) => new(meshes[i.Mesh].Name, i.Faces[0]);

        var blocks = Blocks(islands, options);
        var tile = new Tile(options);
        double scale; // texels per metre, or per UV unit under keep
        if (options.Density.TexelsPerMetre is { } density)
        {
            var left = tile.Place(blocks, density, all: true);
            if (left.Count > 0)
            {
                var notFitted = left.SelectMany(b => b.Members).Order().Select(i => Id(islands[i])).ToList();
                var most = "";
                if (tile.Fit(blocks) is { } fits)
                {
                    // A whole number reads better, where it fits too.
                    if (Math.Floor(fits) is > 0 and var whole && tile.Place(blocks, whole, all: false).Count == 0) fits = whole;
                    most = $"; the largest density that fits is {UvArguments.Number(fits)}";
                }
                return (new UvPackResult([], [], 0, density, overlaps, notFitted, []),
                    [new MeshError("density", MeshEdits.Invariant($"{notFitted.Count} of {UnwrapIslands.Plural(islands.Count, "island")} cannot be placed at {UvArguments.Number(density)} texels per metre, size {options.Size} and a gutter of {options.Gutter}{most}"))]);
            }
            scale = density;
        }
        else if (tile.Fit(blocks) is { } fitted) scale = fitted;
        else
            return (null, [new MeshError("size", MeshEdits.Invariant($"{UnwrapIslands.Plural(islands.Count, "island")} cannot be placed at size {options.Size} with a gutter of {options.Gutter}, at any density; give a larger size, a smaller gutter or a larger into"))]);

        tile.Place(blocks, scale, all: false);
        var newUvs = meshes.Select(_ => new List<KeyValuePair<int, IReadOnlyList<Vector2>?>>()).ToArray();
        var packed = new UvPackIsland[islands.Count];
        double filled = 0, uvArea = 0, area = 0;
        foreach (var block in blocks)
        {
            var toTexels = block.Rescale * scale;
            for (var m = 0; m < block.Members.Count; m++)
            {
                var island = islands[block.Members[m]];
                float minU = float.MaxValue, minV = float.MaxValue, maxU = float.MinValue, maxV = float.MinValue;
                foreach (var f in island.Faces)
                {
                    var corners = meshes[island.Mesh].Mesh.Uvs!.Of(f)!.Select(p =>
                    {
                        // A quarter turn is (u, v) -> (-v, u), determinant 1, so nothing is mirrored.
                        var (u, v) = block.Turned ? (block.Box.MaxV - p.Y, p.X - block.Box.MinU) : (p.X - block.Box.MinU, p.Y - block.Box.MinV);
                        return new Vector2((float)((block.X + u * toTexels) / options.Size), (float)((block.Y + v * toTexels) / options.Size));
                    }).ToArray();
                    foreach (var p in corners)
                    {
                        minU = Math.Min(minU, p.X); maxU = Math.Max(maxU, p.X);
                        minV = Math.Min(minV, p.Y); maxV = Math.Max(maxV, p.Y);
                    }
                    newUvs[island.Mesh].Add(KeyValuePair.Create(f, (IReadOnlyList<Vector2>?)corners));
                }
                packed[block.Members[m]] = new(meshes[island.Mesh].Name, island.Faces[0], island.Faces.Count, (minU, minV, maxU, maxV),
                    block.Turned ? 90 : 0, island.Group >= 0, toTexels * Math.Sqrt(island.UvArea / island.Area), island.Group);

                // Texels already covered by an earlier island of the group are not counted again (exact for a stack of copies).
                var covered = block.Members.Take(m).Select(e => common.GetValueOrDefault((e, block.Members[m]))).DefaultIfEmpty().Max();
                filled += Math.Max(0, island.UvArea - covered) * toTexels * toTexels;
                uvArea += island.UvArea;
                area += island.Area;
            }
        }

        var into = options.Into;
        var made = meshes.Select((m, i) => m with { Mesh = m.Mesh.WithUvs((m.Mesh.Uvs ?? MeshUvs.None).WithFaces(newUvs[i])), Tiling = false }).ToList();
        return (new UvPackResult(made, packed, filled / options.Size / options.Size / ((into.U1 - into.U0) * (into.V1 - into.V0)),
            options.Density.KeepsRatios ? scale * Math.Sqrt(uvArea / area) : scale,
            overlaps, [], [.. meshes.Where(m => m.Tiling).Select(m => m.Name)]), []);
    }

    internal static string FaceName(string mesh, int face) => MeshEdits.Invariant($"meshes['{mesh}'].faces[{face}]");

    internal static bool SameGroup(UvPackIslands.Island a, UvPackIslands.Island b) => a.Group >= 0 && a.Group == b.Group;

    private static void CheckOptions(UvPackOptions options, List<MeshError> errors)
    {
        if (options.Size is < MinSize or > MaxSize)
            errors.Add(new MeshError("size", MeshEdits.Invariant($"{options.Size} is out of range; it must be {MinSize} to {MaxSize} texels")));
        else if (options.Gutter < 0 || options.Gutter * 4L >= options.Size)
            errors.Add(new MeshError("gutter", MeshEdits.Invariant($"{options.Gutter} is out of range; it must be at least 0 and less than a quarter of size ({UvArguments.Number(options.Size / 4.0)})")));
        var (u0, v0, u1, v1) = options.Into;
        if (!double.IsFinite(u0) || !double.IsFinite(v0) || !double.IsFinite(u1) || !double.IsFinite(v1))
            errors.Add(new MeshError("into", "every value must be a finite number"));
        else if (UvArguments.IntoArea(u0, v0, u1, v1) is { } why)
            errors.Add(new MeshError("into", why));
        if (options.Density.TexelsPerMetre is { } d && !(double.IsFinite(d) && d > 0))
            errors.Add(new MeshError("density", $"{UvArguments.Number(d)} is not a density; it must be 'even', 'keep' or a finite number of texels per metre greater than 0"));
    }

    /// <summary>What the packer moves as one: a lone island, or a share group.</summary>
    private sealed class Block
    {
        /// <summary>The islands' indices, ascending.</summary>
        public required List<int> Members { get; init; }
        public required (double MinU, double MinV, double MaxU, double MaxV) Box { get; init; }
        /// <summary>The factor on the block's current UVs before the common scale: metres per UV unit, or 1 under keep.</summary>
        public required double Rescale { get; init; }
        public required bool Turned { get; init; }
        /// <summary>The block's size as it will lie, rescaled.</summary>
        public required double W { get; init; }
        public required double H { get; init; }
        /// <summary>Where the last <see cref="Tile.Place"/> put its min corner, in texels of the texture.</summary>
        public double X { get; set; }
        public double Y { get; set; }
    }

    /// <summary>The blocks in packing order: tallest first, then by their first island.</summary>
    private static List<Block> Blocks(List<UvPackIslands.Island> islands, UvPackOptions options)
    {
        var blocks = new List<Block>();
        foreach (var members in Enumerable.Range(0, islands.Count).GroupBy(i => islands[i].Group >= 0 ? islands[i].Group : -1 - i).Select(g => g.ToList()))
        {
            var box = (MinU: members.Min(i => islands[i].Box.MinU), MinV: members.Min(i => islands[i].Box.MinV),
                MaxU: members.Max(i => islands[i].Box.MaxU), MaxV: members.Max(i => islands[i].Box.MaxV));
            var largest = islands[members.MaxBy(i => islands[i].Area)]; // the first of equals
            var rescale = options.Density.KeepsRatios ? 1 : Math.Sqrt(largest.Area / largest.UvArea);
            double w = (box.MaxU - box.MinU) * rescale, h = (box.MaxV - box.MinV) * rescale;
            var turned = options.Rotate && h > w * (1 + UnwrapPack.TieFraction); // as UnwrapPack.Orient turns
            blocks.Add(new Block { Members = members, Box = box, Rescale = rescale, Turned = turned, W = turned ? h : w, H = turned ? w : h });
        }
        return [.. blocks.OrderByDescending(b => b.H).ThenBy(b => b.Members[0])];
    }

    /// <summary>The whole texels of <c>into</c>, less the gutter at its edge.</summary>
    private sealed class Tile
    {
        private readonly double _x, _y, _w, _h, _gutter;

        public Tile(UvPackOptions options)
        {
            _gutter = options.Gutter;
            _x = Math.Ceiling(options.Into.U0 * options.Size) + _gutter;
            _y = Math.Ceiling(options.Into.V0 * options.Size) + _gutter;
            _w = Math.Floor(options.Into.U1 * options.Size) - _gutter - _x;
            _h = Math.Floor(options.Into.V1 * options.Size) - _gutter - _y;
        }

        /// <summary>Places the blocks at <paramref name="scale"/> and returns those that do not fit: every one when <paramref name="all"/>, else the first.</summary>
        public List<Block> Place(List<Block> blocks, double scale, bool all)
        {
            // Each cell carries a gutter on its far sides, and so does the tile.
            var skyline = new UvPackSkyline(_w + _gutter, _h + _gutter);
            var left = new List<Block>();
            foreach (var block in blocks)
            {
                if (skyline.Place(Cell(block.W * scale) + _gutter, Cell(block.H * scale) + _gutter) is { } at)
                    (block.X, block.Y) = (_x + at.X, _y + at.Y);
                else
                {
                    left.Add(block);
                    if (!all) break;
                }
            }
            return left;
        }

        private static double Cell(double texels) => Math.Max(1, Math.Ceiling(texels - Slack));

        /// <summary>The largest scale at which every block fits, by bisection as <see cref="UnwrapPack.Fit"/>; null when none does.</summary>
        public double? Fit(List<Block> blocks)
        {
            bool Fits(double s) => Place(blocks, s, all: false).Count == 0;
            if (_w < 1 || _h < 1) return null;
            double lo = 0, hi = blocks.Min(b => Math.Min(_w / b.W, _h / b.H));
            if (Fits(hi)) return hi;
            for (var step = 0; step < UnwrapPack.FitSteps && hi - lo > hi * 1e-9; step++)
            {
                var mid = (lo + hi) / 2;
                if (Fits(mid)) lo = mid;
                else hi = mid;
            }
            return lo > 0 ? lo : null;
        }
    }
}
