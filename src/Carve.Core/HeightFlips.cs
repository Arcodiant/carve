using System.Numerics;

namespace Carve.Core;

/// <summary>
/// T-275: data-dependent triangulation (Dyn, Levin and Rippa, 1990) of a refined displace. For each pair of triangles that
/// share an interior edge and form a convex quad in one plane, the diagonal whose two triangles fit the displacement
/// better is kept, so a ridge or valley that crosses the lattice at an angle runs along edges. No vertex is added. A border
/// edge of the selection, a hard edge, a seam, and an edge between faces of different colour, material or group never flip.
/// The fit is read on the flat mesh, where the rise at a corner is what displacement will give it (0 at a pinned corner).
/// </summary>
internal static class HeightFlips
{
    private const int MaxPasses = 64;

    // Quad corners A B C D; sample points as weights over them: the two diagonals' midpoints, the four candidate triangles'
    // centres, and the quad's centre.
    private static readonly double[][] Samples =
    [
        [.5, 0, .5, 0], [0, .5, 0, .5],
        [1 / 3.0, 1 / 3.0, 1 / 3.0, 0], [1 / 3.0, 0, 1 / 3.0, 1 / 3.0], [1 / 3.0, 1 / 3.0, 0, 1 / 3.0], [0, 1 / 3.0, 1 / 3.0, 1 / 3.0],
        [.25, .25, .25, .25],
    ];

    /// <summary>
    /// Flips among <paramref name="pieces"/> (the selected faces and what refinement cut them into). <paramref name="rise"/>
    /// is the displacement at a position and UV along the shared direction; <paramref name="pinned"/> are the vertices that stay.
    /// </summary>
    public static EditResult Flip(PolygonMesh mesh, IEnumerable<int> pieces, IReadOnlySet<int> pinned, Func<Vector3, Vector2?, double> rise)
    {
        var tris = new Dictionary<int, int[]>();
        var uvs = new Dictionary<int, Vector2[]?>();
        var keys = new Dictionary<int, string>();
        foreach (var f in pieces.Distinct())
        {
            if (mesh.FaceProblem(f) is not null || mesh.Faces[f] is not { Corners.Count: 3, HasHoles: false } face) continue;
            tris[f] = [.. face.Corners];
            uvs[f] = mesh.Uvs?.Of(f) is { } c ? [.. c] : null;
            var groups = mesh.Style?.Groups.Where(g => g.Faces.Contains(f)).Select(g => g.Name) ?? [];
            keys[f] = $"{mesh.Style?.ColourOf(f)}|{mesh.Style?.MaterialOf(f)}|{string.Join(",", groups)}";
        }

        var uses = new Dictionary<(int, int), List<int>>();
        foreach (var f in mesh.LiveFaces)
        {
            var loop = mesh.Faces[f].Loop;
            for (var k = 0; k < loop.Count; k++) Edge(uses, loop[k], loop[(k + 1) % loop.Count]).Add(f);
        }

        var changed = new SortedSet<int>();
        for (var pass = 0; pass < MaxPasses; pass++)
        {
            var flipped = false;
            foreach (var edge in uses.Where(u => u.Value.Count == 2).Select(u => u.Key).Order().ToList())
            {
                if (!uses.TryGetValue(edge, out var pair) || pair.Count != 2) continue;
                int f1 = pair[0], f2 = pair[1];
                if (!tris.ContainsKey(f1) || !tris.ContainsKey(f2) || keys[f1] != keys[f2]) continue;
                if (mesh.Shade?.IsHard(edge.Item1, edge.Item2) == true || mesh.Uvs?.IsSeam(edge.Item1, edge.Item2) == true) continue;
                if (!TryFlip(mesh, tris, uvs, uses, pinned, rise, edge, f1, f2)) continue;
                changed.Add(f1); changed.Add(f2);
                flipped = true;
            }
            if (!flipped) break;
        }
        if (changed.Count == 0) return EditResult.Made(mesh, [], [], []);

        var provenance = new EditProvenance();
        foreach (var f in changed) provenance.Face(f, new FaceOrigin(f, CornerOriginKind.None)); // the UVs are set by vertex below
        var result = mesh.Edit(reshapedFaces: changed.Select(f => KeyValuePair.Create(f, new Face(tris[f]))));
        if (!result.Succeeded) return EditResult.Refused(result.Errors);
        var edited = EditResult.From(mesh, result, [], [], [], [], provenance: provenance);
        if (!edited.Succeeded || mesh.Uvs is not { } mapped) return edited;
        var withUvs = edited.Mesh!.Uvs!.WithFaces(changed.Where(f => uvs[f] is not null)
            .Select(f => KeyValuePair.Create(f, (IReadOnlyList<Vector2>?)uvs[f])));
        return EditResult.Made(edited.Mesh!.WithUvs(withUvs), [], [], []);
    }

    private static List<int> Edge(Dictionary<(int, int), List<int>> uses, int a, int b)
    {
        var key = a < b ? (a, b) : (b, a);
        return uses.TryGetValue(key, out var l) ? l : uses[key] = [];
    }

    private static bool TryFlip(PolygonMesh mesh, Dictionary<int, int[]> tris, Dictionary<int, Vector2[]?> uvs, Dictionary<(int, int), List<int>> uses,
        IReadOnlySet<int> pinned, Func<Vector3, Vector2?, double> rise, (int, int) edge, int f1, int f2)
    {
        // f1 runs p, q, r and f2 runs q, p, s (so the quad runs p, s, q, r); the new diagonal is s - r.
        var (p, q) = edge;
        var t1 = tris[f1]; var t2 = tris[f2];
        var i = Array.IndexOf(t1, p);
        if (t1[(i + 1) % 3] != q) (p, q) = (q, p);
        i = Array.IndexOf(t1, p);
        var r = t1[(i + 2) % 3];
        var s = t2[(Array.IndexOf(t2, p) + 1) % 3];
        if (uses.ContainsKey(s < r ? (s, r) : (r, s))) return false;

        var uv1 = uvs[f1]; var uv2 = uvs[f2];
        if ((uv1 is null) != (uv2 is null)) return false;
        Vector2? Uv(int f, int v) => (f == f1 ? uv1 : uv2) is { } u ? u[Array.IndexOf(tris[f], v)] : null;
        if (uv1 is not null && (Uv(f1, p) != Uv(f2, p) || Uv(f1, q) != Uv(f2, q))) return false;

        int[] quad = [p, s, q, r];
        Vector2?[] qu = [Uv(f1, p), Uv(f2, s), Uv(f1, q), Uv(f1, r)];
        var pos = quad.Select(v => mesh.Vertices[v]).ToArray();
        var n = mesh.FaceNormal(f1);
        if (Vector3.Dot(n, mesh.FaceNormal(f2)) < 1 - 1e-4f) return false;

        var scale = Math.Max(Vector3.DistanceSquared(pos[0], pos[2]), Vector3.DistanceSquared(pos[1], pos[3]));
        for (var k = 0; k < 4; k++)
            if (Area(pos[k], pos[(k + 1) % 4], pos[(k + 2) % 4], n) <= 1e-6 * scale) return false; // not strictly convex

        var corner = quad.Select((v, k) => pinned.Contains(v) ? 0 : rise(pos[k], qu[k])).ToArray();
        double Fit(int[][] triangles)
        {
            var total = 0.0;
            foreach (var w in Samples)
            {
                var at = Vector3.Zero; var st = Vector2.Zero;
                for (var k = 0; k < 4; k++) { at += pos[k] * (float)w[k]; if (qu[k] is { } u) st += u * (float)w[k]; }
                var truth = rise(at, qu[0] is null ? null : st);
                var best = double.NegativeInfinity; var surface = 0.0;
                foreach (var t in triangles)
                {
                    var total2 = Area(pos[t[0]], pos[t[1]], pos[t[2]], n);
                    var b = new[] { Area(at, pos[t[1]], pos[t[2]], n), Area(pos[t[0]], at, pos[t[2]], n), Area(pos[t[0]], pos[t[1]], at, n) }
                        .Select(a => a / total2).ToArray();
                    if (b.Min() <= best) continue;
                    best = b.Min();
                    surface = b[0] * corner[t[0]] + b[1] * corner[t[1]] + b[2] * corner[t[2]];
                }
                total += (truth - surface) * (truth - surface);
            }
            return total;
        }
        // Corners 0 1 2 3 = p s q r: the current diagonal is 0 - 2, the other 1 - 3.
        var now = Fit([[0, 1, 2], [0, 2, 3]]);
        var other = Fit([[0, 1, 3], [1, 2, 3]]);
        if (!(other < now * (1 - 1e-9) - 1e-18)) return false;

        // f1 becomes r, p, s and f2 becomes s, q, r; the edges q - r and p - s change hands, p - q goes and s - r joins.
        var u1 = uv1 is null ? null : new[] { qu[3]!.Value, qu[0]!.Value, qu[1]!.Value };
        var u2 = uv1 is null ? null : new[] { qu[1]!.Value, qu[2]!.Value, qu[3]!.Value };
        tris[f1] = [r, p, s]; tris[f2] = [s, q, r];
        uvs[f1] = u1; uvs[f2] = u2;
        uses.Remove(p < q ? (p, q) : (q, p));
        Edge(uses, q, r).Remove(f1); Edge(uses, q, r).Add(f2);
        Edge(uses, p, s).Remove(f2); Edge(uses, p, s).Add(f1);
        Edge(uses, s, r).AddRange([f1, f2]);
        return true;
    }

    /// <summary>Twice nothing: the signed area of a, b, c seen from along <paramref name="n"/>.</summary>
    private static double Area(Vector3 a, Vector3 b, Vector3 c, Vector3 n) => Vector3.Dot(Vector3.Cross(b - a, c - a), n) / 2;
}
