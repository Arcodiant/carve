using System.Numerics;

namespace Carve.Core;

/// <summary>
/// A one-segment bevel (M-39, T-255), written on <see cref="MeshEditor"/>'s atoms alone: each listed edge becomes a quad
/// chamfer between its two faces, its rims at <c>width</c> from the old edge in each face's plane, at right angles to it.
/// Corners are made only at a vertex with 3 edges: with 1 bevelled, the chamfer ends at split points on the other two
/// edges and the third face runs through them; with 2, the chamfers meet in a mitre from a point inside their shared face
/// to a split point on the unbevelled edge; with 3, a triangle joins them. No vertex moves: each new one is a blend of the
/// old face corner it replaces and its neighbours, and the old vertex is removed.
/// </summary>
/// <remarks>
/// <see cref="EditResult.NewFaces"/> are the chamfers, one per edge in ascending (lower id, higher id) order, then the
/// corner triangles by ascending vertex. A chamfer takes the face values its two faces agree on, a triangle those its three
/// agree on, and both are unmapped; a rim takes the bevelled edge's hard mark and seam, a triangle's edge those of the two
/// rims it continues where they agree.
/// </remarks>
public static class MeshBevel
{
    private const double Tolerance = 1e-5;

    /// <summary>A new point: its blend, its offset from the vertex it replaces per unit of width, and for a split point the distance along its edge.</summary>
    private sealed record Point(Stencil Sources, Vector3 PerWidth, double Along)
    {
        public int Id { get; set; }
    }

    public static EditResult Bevel(PolygonMesh mesh, IEnumerable<(int A, int B)> edges, float width)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        ArgumentNullException.ThrowIfNull(edges);
        var listed = edges.ToArray();
        var topology = mesh.Topology;
        var verts = mesh.Vertices;
        var errors = new List<MeshError>();
        if (!float.IsFinite(width) || width <= 0)
            errors.Add(new MeshError("width", MeshEdits.Invariant($"{width} is not a width: give a finite distance above 0")));

        var bevelled = new SortedSet<(int Lo, int Hi)>();
        var firstAt = new Dictionary<(int, int), int>();
        for (var k = 0; k < listed.Length; k++)
        {
            var (a, b) = listed[k];
            var name = MeshEdits.Invariant($"edges[{k}]");
            var key = Key(a, b);
            MeshEdge? edge = null;
            if (a < 0 || b < 0 || a >= verts.Count || b >= verts.Count || !topology.TryGetEdge(a, b, out edge))
                errors.Add(new MeshError(name, MeshEdits.Invariant($"[{a}, {b}] is not an edge of the mesh; select with kind edges lists the real edges")));
            else if (!firstAt.TryAdd(key, k))
                errors.Add(new MeshError(name, MeshEdits.Invariant($"[{a}, {b}] is listed already, at edges[{firstAt[key]}]")));
            else if (edge.Faces.Count != 2)
                errors.Add(new MeshError(name, MeshEdits.Invariant($"[{a}, {b}] is on {edge.Faces.Count} face{(edge.Faces.Count == 1 ? "" : "s")}: bevel chamfers an edge between two faces")));
            else if (edge.Faces.Where(u => u.Hole >= 0).Select(u => (int?)u.Face).FirstOrDefault() is int holed)
                errors.Add(new MeshError(name, MeshEdits.Invariant($"[{a}, {b}] is on a hole's loop of faces[{holed}]: bevel does not chamfer a hole's edge")));
            else bevelled.Add(key);
        }

        var edgesAt = new Dictionary<int, int>();
        foreach (var e in topology.Edges)
        {
            edgesAt[e.Lo] = edgesAt.GetValueOrDefault(e.Lo) + 1;
            edgesAt[e.Hi] = edgesAt.GetValueOrDefault(e.Hi) + 1;
        }
        var corners = new SortedSet<int>(bevelled.SelectMany(e => new[] { e.Lo, e.Hi }));
        foreach (var v in corners)
            if (edgesAt[v] != 3)
                errors.Add(new MeshError(MeshEdits.Invariant($"vertices[{v}]"), MeshEdits.Invariant($"has {edgesAt[v]} edges: bevel makes a corner only at a vertex with 3 edges")));
        if (errors.Count > 0) return EditResult.Refused(errors);

        // Plan: every face corner at a bevelled vertex is replaced by one point (an edge at it bevelled) or two (none).
        var w = (double)width;
        var points = new Dictionary<(int Face, int Vertex, int Toward), Point>();
        var order = new List<Point>();
        var replaced = new Dictionary<(int Face, int Vertex), (int Face, int Vertex, int Toward)[]>();
        var faces = new SortedSet<int>(corners.SelectMany(topology.VertexFaces));
        foreach (var f in faces)
        {
            var face = mesh.Faces[f];
            var (nx, ny, nz) = PolygonMesh.NewellVector(verts, face.Loop);
            var normal = Vector3.Normalize(new Vector3((float)nx, (float)ny, (float)nz));
            foreach (var loop in face.Holes.Prepend(face.Loop))
                for (var i = 0; i < loop.Count; i++)
                {
                    var (u, v, x) = (loop[(i + loop.Count - 1) % loop.Count], loop[i], loop[(i + 1) % loop.Count]);
                    if (!corners.Contains(v)) continue;
                    bool bin = bevelled.Contains(Key(u, v)), bout = bevelled.Contains(Key(v, x));
                    var (l1, l2) = ((verts[u] - verts[v]).Length(), (verts[x] - verts[v]).Length());
                    var (d1, d2) = ((verts[u] - verts[v]) / l1, (verts[x] - verts[v]) / l2);
                    var sin = (double)Vector3.Dot(Vector3.Cross(d2, d1), normal);
                    if (sin <= 1e-6)
                    {
                        errors.Add(new MeshError(MeshEdits.Invariant($"faces[{f}]"), MeshEdits.Invariant($"its corner at vertices[{v}] is 180 degrees or more: bevel's offsets meet only in a convex corner")));
                        continue;
                    }
                    if (!bin && !bout)
                    {
                        replaced[(f, v)] = [(-1, v, u), (-1, v, x)];
                        continue;
                    }
                    var t = w / sin;
                    if (bin && bout)
                    {
                        var key = (f, v, -1);
                        Add(key, new Point(Stencil.Of([(v, 1 - t / l1 - t / l2), (u, t / l1), (x, t / l2)]), (d1 + d2) / (float)sin, 0));
                        replaced[(f, v)] = [key];
                    }
                    else
                    {
                        var (c, d, l) = bin ? (x, d2, l2) : (u, d1, l1);
                        var key = (-1, v, c);
                        if (points.TryGetValue(key, out var had) && Math.Abs(had.Along - t) > Tolerance * Math.Max(had.Along, t))
                            errors.Add(new MeshError(MeshEdits.Invariant($"vertices[{v}]"), MeshEdits.Invariant($"the chamfers reach edge [{v}, {c}] at {had.Along:G6} and {t:G6} from it: a mitre needs one point there")));
                        else if (had is null) Add(key, new Point(Stencil.Lerp(v, c, t / l), d / (float)sin, t));
                        replaced[(f, v)] = [key];
                    }
                }
        }
        if (errors.Count > 0) return EditResult.Refused(errors);

        // Width: along every old side of a reshaped face, the points at its two ends must not cross or pass its end.
        var widest = double.PositiveInfinity;
        var over = new SortedDictionary<(int Lo, int Hi), double>();
        foreach (var (f, p, q) in Sides(mesh, faces).Where(s => corners.Contains(s.P) || corners.Contains(s.Q)))
        {
            var dir = verts[q] - verts[p];
            var length = dir.Length();
            var closing = Vector3.Dot(PerWidth(f, p, last: true) - PerWidth(f, q, last: false), dir / length);
            if (closing <= 1e-9) continue;
            widest = Math.Min(widest, length / closing);
            if (w * closing >= length) over[Key(p, q)] = Math.Max(over.GetValueOrDefault(Key(p, q)), w * closing - length);
        }
        foreach (var ((lo, hi), by) in over)
            errors.Add(new MeshError("width", MeshEdits.Invariant($"{width} is too large for edge [{lo}, {hi}]: its offsets cross or pass its end by {by:G6}; widths below {widest:G6} fit")));
        if (errors.Count > 0) return EditResult.Refused(errors);

        // The atoms.
        var editor = new MeshEditor(mesh);
        foreach (var point in order) point.Id = editor.Blend(point.Sources, point.Sources.Apply(verts));
        foreach (var v in corners) editor.RemoveVertex(v);
        foreach (var f in faces)
        {
            var face = mesh.Faces[f];
            var loops = face.Holes.Prepend(face.Loop).Select(l => l.SelectMany(v => Ids(f, v)).ToArray()).ToArray();
            editor.Rewrite(f, new Face(loops[0], loops.Skip(1)), new FaceOrigin(f, CornerOriginKind.Vertex));
        }
        foreach (var (f, p, q) in Sides(mesh, faces).Where(s => corners.Contains(s.P) || corners.Contains(s.Q)))
            editor.EdgeFrom(Ids(f, p)[^1], Ids(f, q)[0], [(p, q)]);
        foreach (var (lo, hi) in bevelled)
        {
            var uses = topology.TryGetEdge(lo, hi, out var e) ? e.Faces : [];
            int f1 = uses.First(u => u.LoToHi).Face, f2 = uses.First(u => !u.LoToHi).Face;
            editor.AddFace(new Face([Ids(f1, hi)[0], Ids(f1, lo)[0], Ids(f2, lo)[0], Ids(f2, hi)[0]]),
                new FaceOrigin(Math.Min(f1, f2), CornerOriginKind.None) { ValuesFrom = [Math.Min(f1, f2), Math.Max(f1, f2)] });
        }
        foreach (var v in corners)
        {
            var around = topology.VertexFaces(v);
            if (around.Any(f => replaced[(f, v)][0].Face < 0)) continue;
            // Walk across each face's incoming edge at v, so each triangle side runs opposite its chamfer's end.
            var walk = new List<(int Face, (int, int) In, (int, int) Out)>();
            for (var f = around.Min(); walk.Count < 3;)
            {
                var (u, x) = Neighbours(mesh.Faces[f], v);
                walk.Add((f, Key(u, v), Key(v, x)));
                f = topology.TryGetEdge(u, v, out var e) ? e.Faces.First(use => use.Face != f).Face : f;
            }
            var tri = walk.Select(s => Ids(s.Face, v)[0]).ToArray();
            editor.AddFace(new Face(tri), new FaceOrigin(around.Min(), CornerOriginKind.None) { ValuesFrom = [.. around.Order()] });
            for (var i = 0; i < 3; i++) editor.EdgeFrom(tri[i], tri[(i + 1) % 3], [walk[i].Out, walk[(i + 1) % 3].In]);
        }
        return editor.Commit();

        void Add((int, int, int) key, Point point)
        {
            points[key] = point;
            order.Add(point);
        }

        Vector3 PerWidth(int f, int v, bool last) =>
            replaced.TryGetValue((f, v), out var keys) ? points[last ? keys[^1] : keys[0]].PerWidth : Vector3.Zero;

        int[] Ids(int f, int v) => replaced.TryGetValue((f, v), out var keys) ? [.. keys.Select(k => points[k].Id)] : [v];
    }

    private static (int Lo, int Hi) Key(int a, int b) => (Math.Min(a, b), Math.Max(a, b));

    /// <summary>Every old side of each face in <paramref name="faces"/>: its face, and its corners in loop order.</summary>
    private static IEnumerable<(int Face, int P, int Q)> Sides(PolygonMesh mesh, IEnumerable<int> faces) =>
        from f in faces
        from loop in mesh.Faces[f].Holes.Prepend(mesh.Faces[f].Loop)
        from i in Enumerable.Range(0, loop.Count)
        select (f, loop[i], loop[(i + 1) % loop.Count]);

    /// <summary>The corners before and after <paramref name="v"/> in <paramref name="face"/>'s loop that holds it.</summary>
    private static (int Before, int After) Neighbours(Face face, int v)
    {
        var loop = face.Holes.Prepend(face.Loop).First(l => l.Contains(v));
        var i = 0;
        while (loop[i] != v) i++;
        return (loop[(i + loop.Count - 1) % loop.Count], loop[(i + 1) % loop.Count]);
    }
}
