using System.Numerics;

namespace Carve.Core;

/// <summary>
/// The islands <see cref="UvPack"/> moves (T-349): faces of one mesh joined across edges whose two ends have the same UVs
/// in both faces, with no tolerance. A split in the UVs cuts, whether or not its edge is a seam.
/// </summary>
internal static class UvPackIslands
{
    /// <summary>One island: its mesh's index, its faces ascending, its share group (-1 for none), its UV box, and its triangles' area in UV and in space.</summary>
    internal sealed class Island
    {
        public required int Mesh { get; init; }
        public required List<int> Faces { get; init; }
        public int Group { get; set; } = -1;
        public (double MinU, double MinV, double MaxU, double MaxV) Box { get; init; }
        public double UvArea { get; init; }
        public double Area { get; init; }
        public required List<MeshUvHealth.Tri> Triangles { get; init; }
    }

    /// <summary>Every mesh's islands, by mesh then lowest face; one with no UV extent is an error. Every live face must be mapped.</summary>
    public static List<Island> Find(IReadOnlyList<NamedMesh> meshes, List<MeshError> errors)
    {
        var islands = new List<Island>();
        for (var m = 0; m < meshes.Count; m++)
        {
            var (name, mesh) = meshes[m];
            foreach (var faces in Connected(mesh))
            {
                var uvs = faces.SelectMany(f => mesh.Uvs!.Of(f)!).ToList();
                var box = (MinU: (double)uvs.Min(p => p.X), MinV: (double)uvs.Min(p => p.Y), MaxU: (double)uvs.Max(p => p.X), MaxV: (double)uvs.Max(p => p.Y));
                var triangles = faces.SelectMany(f => MeshUvHealth.TrianglesOf(mesh, f, mesh.Uvs!.Of(f)!)).ToList();
                var island = new Island
                {
                    Mesh = m,
                    Faces = faces,
                    Box = box,
                    UvArea = triangles.Sum(t => ((t.Bx - t.Ax) * (t.Cy - t.Ay) - (t.By - t.Ay) * (t.Cx - t.Ax)) / 2),
                    Area = faces.SelectMany(f => Triangulator.TriangulateFace(mesh, f)).Sum(t => Area(mesh.Vertices[t.A], mesh.Vertices[t.B], mesh.Vertices[t.C])),
                    Triangles = triangles,
                };
                islands.Add(island);
                var (du, dv) = (box.MaxU - box.MinU, box.MaxV - box.MinV);
                if (!(island.UvArea > PolygonMesh.ZeroAreaTolerance * (du * du + dv * dv)))
                    errors.Add(new MeshError(UvPack.FaceName(name, faces[0]),
                        $"the island of {UnwrapIslands.Plural(faces.Count, "face")} has no UV extent: its UVs all lie on one point or one line; unwrap or project_uvs it again"));
            }
        }
        return islands;
    }

    private static IEnumerable<List<int>> Connected(PolygonMesh mesh)
    {
        var root = Enumerable.Range(0, mesh.Faces.Count).ToArray();
        Vector2 At(int face, int vertex) => mesh.Uvs!.Of(face)![mesh.Faces[face].CornerOf(vertex)];
        foreach (var edge in mesh.Topology.Edges)
            for (var i = 0; i < edge.Faces.Count; i++)
                for (var j = i + 1; j < edge.Faces.Count; j++)
                {
                    var (f, g) = (edge.Faces[i].Face, edge.Faces[j].Face);
                    if (At(f, edge.Lo) != At(g, edge.Lo) || At(f, edge.Hi) != At(g, edge.Hi)) continue;
                    UnwrapIslands.Union(root, f, g);
                }
        return mesh.LiveFaces.GroupBy(f => UnwrapIslands.Find(root, f)).Select(g => g.ToList());
    }

    private static double Area(Vector3 a, Vector3 b, Vector3 c)
    {
        double x1 = (double)b.X - a.X, y1 = (double)b.Y - a.Y, z1 = (double)b.Z - a.Z;
        double x2 = (double)c.X - a.X, y2 = (double)c.Y - a.Y, z2 = (double)c.Z - a.Z;
        double x = y1 * z2 - z1 * y2, y = z1 * x2 - x1 * z2, z = x1 * y2 - y1 * x2;
        return Math.Sqrt(x * x + y * y + z * z) / 2;
    }

    /// <summary>An error for each share entry that names no mesh of the pack or no live face of it.</summary>
    public static void CheckShare(IReadOnlyList<NamedMesh> meshes, IReadOnlyList<IReadOnlyList<UvPackFace>> share, List<MeshError> errors)
    {
        for (var g = 0; g < share.Count; g++)
            for (var e = 0; e < share[g].Count; e++)
            {
                var (name, face) = share[g][e];
                if (meshes.FirstOrDefault(m => m.Name == name) is not { } found)
                    errors.Add(new MeshError(MeshEdits.Invariant($"share[{g}][{e}].mesh"), $"no mesh named '{name}' in the pack; its meshes are {string.Join(", ", meshes.Select(m => m.Name))}"));
                else if (UvArguments.FaceProblem(found.Mesh, face) is { } why)
                    errors.Add(new MeshError(MeshEdits.Invariant($"share[{g}][{e}].face"), $"mesh '{name}': {why}"));
            }
    }

    /// <summary>Marks each island a (checked) share names with its group; an island in two groups, or a group of fewer than two islands, is an error.</summary>
    public static void Group(IReadOnlyList<NamedMesh> meshes, List<Island> islands, IReadOnlyList<IReadOnlyList<UvPackFace>> share, List<MeshError> errors)
    {
        for (var g = 0; g < share.Count; g++)
        {
            var named = new HashSet<Island>();
            for (var e = 0; e < share[g].Count; e++)
            {
                var (name, face) = share[g][e];
                var island = islands.First(i => meshes[i.Mesh].Name == name && i.Faces.BinarySearch(face) >= 0);
                named.Add(island);
                if (island.Group >= 0 && island.Group != g)
                    errors.Add(new MeshError(MeshEdits.Invariant($"share[{g}][{e}]"),
                        MeshEdits.Invariant($"the island of {UvPack.FaceName(name, face)} is already in share[{island.Group}]; an island goes in one group")));
                else island.Group = g;
            }
            if (named.Count < 2)
                errors.Add(new MeshError(MeshEdits.Invariant($"share[{g}]"), $"names {UnwrapIslands.Plural(named.Count, "island")}; a share group needs at least 2"));
        }
    }

    /// <summary>
    /// The UV area each two islands (the lower index first) have in common, by <see cref="MeshUvHealth"/>'s triangle test,
    /// where they have any. A tiling mesh's UVs are metres that repeat, so its islands are only measured within a group.
    /// </summary>
    public static Dictionary<(int A, int B), double> CommonAreas(IReadOnlyList<NamedMesh> meshes, List<Island> islands)
    {
        // Swept along u, so a triangle is only tested against those whose u range it meets.
        var all = islands.SelectMany((island, i) => island.Triangles.Select(t => (Island: i, Tri: t,
                MinU: Math.Min(t.Ax, Math.Min(t.Bx, t.Cx)), MaxU: Math.Max(t.Ax, Math.Max(t.Bx, t.Cx)),
                MinV: Math.Min(t.Ay, Math.Min(t.By, t.Cy)), MaxV: Math.Max(t.Ay, Math.Max(t.By, t.Cy)))))
            .OrderBy(t => t.MinU).ToList(); // a stable sort, so the sums are the same every run
        var common = new Dictionary<(int A, int B), double>();
        var open = new List<int>();
        for (var i = 0; i < all.Count; i++)
        {
            var t = all[i];
            open.RemoveAll(j => all[j].MaxU <= t.MinU);
            foreach (var j in open)
            {
                var o = all[j];
                if (o.Island == t.Island || o.MaxV <= t.MinV || t.MaxV <= o.MinV) continue;
                var (a, b) = (islands[o.Island], islands[t.Island]);
                if ((meshes[a.Mesh].Tiling || meshes[b.Mesh].Tiling) && !UvPack.SameGroup(a, b)) continue;
                var area = MeshUvHealth.Intersection(o.Tri, t.Tri);
                if (area == 0) continue;
                var key = o.Island < t.Island ? (o.Island, t.Island) : (t.Island, o.Island);
                common[key] = common.GetValueOrDefault(key) + area;
            }
            open.Add(i);
        }
        return common;
    }
}
