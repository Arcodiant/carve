using System.Numerics;

namespace Carve.Core;

/// <summary>
/// What <see cref="Decimation.Decimate"/> did: the selection's faces before and after, and the largest quadric error of any
/// collapse made, in metres; <paramref name="Warning"/> says when max_faces was not reached because every collapse left was refused.
/// </summary>
public sealed record DecimateReport(int FacesBefore, int FacesAfter, double LargestError, string? Warning = null);

/// <summary>
/// <c>decimate</c> (T-277): the selected triangles thinned by Garland-Heckbert quadric error, each collapse a half-edge
/// collapse onto one of the edge's own endpoints, so every per-vertex layer (weights, morph targets) is kept as it is and a
/// corner UV is the one the surviving vertex already has in the collapsed triangles; no vertex ever moves.
/// </summary>
/// <remarks>
/// <para>A vertex may be removed only when every face on it is a selected triangle forming one closed fan: any vertex on a
/// face outside the selection, on an open or non-manifold edge, or where two fans meet, is the selection's border and stays.
/// A collapse u to v is refused unless it keeps the mesh manifold (the link condition: u and v share exactly the two
/// apexes, and no face on u lands on any face v already has, selected or not, as a tetrahedron's would), turns no
/// neighbouring triangle's normal over, and crosses nothing: u's faces share one colour, material and groups, no hard edge
/// or seam touches u, and u's UV is the same in every face it is on (and v's the same in both collapsed triangles).</para>
/// <para>The error of collapsing u onto v is the sum of the squared distances from v's position to the planes of the
/// original triangles gathered on u and on v, so its square root bounds the distance to each of those planes. Ties are
/// broken by the fewer neighbours u and v have between them (so on flat ground no vertex takes in a growing fan), then
/// the lower u, then the lower v.</para>
/// </remarks>
public static class Decimation
{
    private readonly record struct Candidate(double Cost, int U, int V, int StampU, int StampV);

    public static EditResult Decimate(PolygonMesh mesh, double? tolerance, int? maxFaces, IReadOnlyList<int>? faces, out DecimateReport? report)
    {
        report = null;
        var errors = new List<MeshError>();
        if (tolerance is null && maxFaces is null) errors.Add(new MeshError("tolerance, max_faces", "give at least one: nothing says when to stop"));
        if (tolerance is { } t && !(t > 0 && double.IsFinite(t))) errors.Add(new MeshError("tolerance", MeshEdits.Invariant($"{t} is not above 0")));
        if (maxFaces is < 1) errors.Add(new MeshError("max_faces", MeshEdits.Invariant($"{maxFaces} is not at least 1")));
        if (faces is not null) errors.AddRange(MeshEdits.UnknownElements(mesh, [], [], faces));
        if (errors.Count > 0) return EditResult.Refused(errors);
        var selected = (faces ?? mesh.LiveFaces.ToList()).Distinct().Order().ToList();
        if (selected.Count == 0) return EditResult.Refused([new MeshError("faces", "list at least one face")]);
        foreach (var f in selected)
            if (mesh.Faces[f].Corners.Count != 3)
                errors.Add(new MeshError($"faces[{f}]", MeshEdits.Invariant($"has {mesh.Faces[f].Corners.Count} corners: decimate takes triangles, so tessellate it first")));
        if (errors.Count > 0) return EditResult.Refused(errors);

        var verts = mesh.Vertices;
        var tri = new int[mesh.Faces.Count][];
        var alive = new bool[mesh.Faces.Count];
        var uv = new Vector2[mesh.Faces.Count][];
        var vf = new Dictionary<int, SortedSet<int>>();
        var edgeCount = new Dictionary<(int, int), int>();
        foreach (var f in selected)
        {
            tri[f] = [.. mesh.Faces[f].Corners];
            alive[f] = true;
            uv[f] = mesh.Uvs?.Of(f) is { } u ? [.. u] : null!;
            for (var i = 0; i < 3; i++)
            {
                var (a, b) = (tri[f][i], tri[f][(i + 1) % 3]);
                if (!vf.TryGetValue(a, out var set)) vf[a] = set = [];
                set.Add(f);
                var key = a < b ? (a, b) : (b, a);
                edgeCount[key] = edgeCount.GetValueOrDefault(key) + 1;
            }
        }

        // The border: a vertex on a live face outside the selection, or on an edge that is not shared by exactly two selected triangles.
        var pinned = new bool[verts.Count];
        var inside = selected.ToHashSet();
        var nbr = new HashSet<int>[verts.Count];
        var outside = new Dictionary<int, List<int>>();
        foreach (var f in mesh.LiveFaces)
        {
            if (!inside.Contains(f))
                foreach (var c in mesh.Faces[f].Corners.Distinct())
                    (outside.TryGetValue(c, out var on) ? on : outside[c] = []).Add(f);
            foreach (var loop in mesh.Faces[f].Holes.Prepend(mesh.Faces[f].Loop))
                for (var i = 0; i < loop.Count; i++)
                {
                    var (a, b) = (loop[i], loop[(i + 1) % loop.Count]);
                    (nbr[a] ??= []).Add(b);
                    (nbr[b] ??= []).Add(a);
                    if (!inside.Contains(f)) pinned[a] = pinned[b] = true;
                }
        }
        foreach (var ((a, b), n) in edgeCount)
            if (n != 2) pinned[a] = pinned[b] = true;
        // A hard edge or a seam locks both its ends against removal.
        foreach (var (lo, hi) in mesh.HardEdges.Concat(mesh.Seams)) { pinned[lo] = true; pinned[hi] = true; }
        // So does one whose faces are not one closed fan (a bow-tie): following each face's next corner round it must visit them all.
        foreach (var (a, fs) in vf)
        {
            if (pinned[a]) continue;
            var next = new Dictionary<int, int>();
            foreach (var f in fs)
            {
                var at = Array.IndexOf(tri[f], a);
                if (!next.TryAdd(tri[f][(at + 1) % 3], tri[f][(at + 2) % 3])) pinned[a] = true;
            }
            var first = next.Keys.First();
            var (p, steps) = (first, 0);
            while (steps < fs.Count && next.TryGetValue(p, out var r)) { p = r; steps++; if (p == first) break; }
            if (p != first || steps != fs.Count) pinned[a] = true;
        }

        var signature = new string[mesh.Faces.Count];
        foreach (var f in selected) signature[f] = FaceStyle.KeyOf(mesh.Style, f);

        // The quadric of each vertex: the squared distance to the planes of its selected triangles, unit normals.
        var q = new Dictionary<int, double[]>();
        foreach (var f in selected)
        {
            var n = Normal(verts, tri[f]);
            var len = n.Length();
            if (len < 1e-30) continue;
            var (a, b, c) = (n.X / len, n.Y / len, n.Z / len);
            var d = -(a * verts[tri[f][0]].X + b * verts[tri[f][0]].Y + c * verts[tri[f][0]].Z);
            double[] k = [a * a, a * b, a * c, a * d, b * b, b * c, b * d, c * c, c * d, d * d];
            foreach (var v in tri[f])
            {
                if (!q.TryGetValue(v, out var qv)) q[v] = qv = new double[10];
                for (var i = 0; i < 10; i++) qv[i] += k[i];
            }
        }

        double Cost(int u, int v)
        {
            var (qu, qv) = (q.GetValueOrDefault(u), q.GetValueOrDefault(v));
            var s = new double[10];
            for (var i = 0; i < 10; i++) s[i] = (qu?[i] ?? 0) + (qv?[i] ?? 0);
            double x = verts[v].X, y = verts[v].Y, z = verts[v].Z;
            return Math.Max(0, s[0] * x * x + 2 * s[1] * x * y + 2 * s[2] * x * z + 2 * s[3] * x
                + s[4] * y * y + 2 * s[5] * y * z + 2 * s[6] * y + s[7] * z * z + 2 * s[8] * z + s[9]);
        }

        var stamp = new int[verts.Count];
        var heap = new PriorityQueue<Candidate, (double, int, int, int)>();
        void Push(int u, int v)
        {
            if (pinned[u] || !vf.ContainsKey(u) || !vf.ContainsKey(v)) return;
            var c = Cost(u, v);
            heap.Enqueue(new Candidate(c, u, v, stamp[u], stamp[v]), (c, nbr[u].Count + nbr[v].Count, u, v));
        }
        foreach (var u in vf.Keys.Order())
            foreach (var v in vf[u].SelectMany(f => tri[f]).Where(v => v != u).Distinct().Order()) Push(u, v);

        var before = selected.Count;
        var live = before;
        var largest = 0.0;
        var removed = new SortedSet<int>();
        var changed = new SortedSet<int>();
        var limit = tolerance is { } tol ? tol * tol : double.PositiveInfinity;
        var budget = maxFaces ?? 0;
        var overTolerance = false;
        while (live > budget && heap.Count > 0)
        {
            var c = heap.Dequeue();
            var (u, v) = (c.U, c.V);
            if (c.StampU != stamp[u] || c.StampV != stamp[v] || removed.Contains(u) || removed.Contains(v)) continue;
            if (c.Cost > limit) { overTolerance = true; break; }
            if (!Legal(u, v, out var shared, out var vUv)) continue;

            largest = Math.Max(largest, c.Cost);
            foreach (var f in vf[u].ToArray())
            {
                if (shared.Contains(f))
                {
                    alive[f] = false;
                    changed.Remove(f);
                    foreach (var x in tri[f]) vf[x].Remove(f);
                    live--;
                    continue;
                }
                var at = Array.IndexOf(tri[f], u);
                tri[f][at] = v;
                if (uv[f] is not null) uv[f][at] = vUv!.Value;
                vf[v].Add(f);
                changed.Add(f);
            }
            vf.Remove(u);
            foreach (var w in nbr[u])
            {
                nbr[w].Remove(u);
                if (w != v) { nbr[w].Add(v); nbr[v].Add(w); }
            }
            nbr[v].Remove(u);
            nbr[u].Clear();
            if (q.TryGetValue(u, out var qu))
            {
                if (!q.TryGetValue(v, out var qv)) q[v] = qv = new double[10];
                for (var i = 0; i < 10; i++) qv[i] += qu[i];
            }
            removed.Add(u);

            // Every pair with an end on v or its neighbours is priced again, both ways: v's quadric, the faces round v and their neighbour counts changed.
            var ring = nbr[v].Append(v).Order().ToList();
            var inRing = ring.ToHashSet();
            foreach (var x in ring) stamp[x]++;
            foreach (var x in ring)
                foreach (var y in nbr[x].Order())
                {
                    Push(x, y);
                    if (!inRing.Contains(y)) Push(y, x);
                }
        }

        bool Legal(int u, int v, out List<int> shared, out Vector2? vUv)
        {
            shared = [];
            vUv = null;
            if (!nbr[u].Contains(v) || vf[u].Count == 0) return false;
            shared = [.. vf[u].Where(f => tri[f].Contains(v))];
            if (shared.Count != 2) return false;
            if (nbr[u].Count(nbr[v].Contains) != 2) return false;
            var sign = signature[vf[u].First()];
            if (vf[u].Any(f => signature[f] != sign)) return false;

            // UVs: the same at u in every face, and the same at v in both collapsed triangles.
            var mapped = uv[shared[0]] is not null;
            if (vf[u].Any(f => (uv[f] is not null) != mapped)) return false;
            if (mapped)
            {
                var own = uv[shared[0]][Array.IndexOf(tri[shared[0]], u)];
                if (vf[u].Any(f => uv[f][Array.IndexOf(tri[f], u)] != own)) return false;
                var (a, b) = (uv[shared[0]][Array.IndexOf(tri[shared[0]], v)], uv[shared[1]][Array.IndexOf(tri[shared[1]], v)]);
                if (a != b) return false;
                vUv = a;
            }

            // No surviving triangle on u may turn over, collapse to a line, or land on any live face v already has, selected or not
            // (faces outside the selection never change, so their corners are read from the mesh).
            var twins = shared;
            foreach (var f in vf[u])
            {
                if (shared.Contains(f)) continue;
                var moved = tri[f].Select(x => x == u ? v : x).ToArray();
                if (vf[v].Any(g => !twins.Contains(g) && moved.All(tri[g].Contains))) return false;
                if (outside.TryGetValue(v, out var fixedOnV) && fixedOnV.Any(g => moved.All(mesh.Faces[g].Corners.Contains))) return false;
                var (n0, n1) = (Normal(verts, tri[f]), Normal(verts, moved));
                var (l0, l1) = (n0.Length(), n1.Length());
                if (l1 <= 1e-12f * Math.Max(l0, 1e-12f) || Vector3.Dot(n0, n1) <= 0) return false;
            }
            return true;
        }

        var warning = maxFaces is { } m && live > m && !overTolerance
            ? MeshEdits.Invariant($"max_faces {m} not reached: {live} faces are left and every further collapse is refused (the border, a hard edge, seam, UV split or change of style, or a triangle that would turn over)")
            : null;
        report = new DecimateReport(before, live, Math.Sqrt(largest), warning);
        var reshaped = changed.Select(f => KeyValuePair.Create(f, new Face(tri[f])));
        var gone = new DeletedElements([.. removed], [.. selected.Where(f => !alive[f])]);
        var result = mesh.Edit(reshapedFaces: reshaped, deletedVertices: gone.Vertices, deletedFaces: gone.Faces);
        if (!result.Succeeded) { report = null; return EditResult.Refused(result.Errors); }
        var edit = EditResult.From(mesh, result, [], [], [], [], gone);
        // The carried corner values keep a reshaped face's place, so the corner now on v is given v's own UV.
        var fixes = changed.Where(f => uv[f] is not null).Select(f => KeyValuePair.Create(f, (IReadOnlyList<Vector2>?)uv[f]));
        return changed.Any(f => uv[f] is not null)
            ? edit.WithMesh(edit.Mesh!.WithUvs(edit.Mesh.Uvs!.WithFaces(fixes)))
            : edit;
    }

    private static Vector3 Normal(IReadOnlyList<Vector3> verts, int[] t) =>
        Vector3.Cross(verts[t[1]] - verts[t[0]], verts[t[2]] - verts[t[0]]);
}
