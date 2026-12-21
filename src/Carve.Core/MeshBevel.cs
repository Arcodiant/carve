using System.Numerics;

namespace Carve.Core;

/// <summary>
/// A one-segment bevel (M-39, T-255; any vertex, T-311), written on <see cref="MeshEditor"/>'s atoms alone: each listed
/// edge becomes a quad chamfer between its two faces, its rims at <c>width</c> from the old edge in each face's plane, at
/// right angles to it. At a vertex of a bevelled edge whose faces close round it in one disc, each face corner is
/// replaced: by a point inside the face where both its sides there are bevelled, by a split point on the unbevelled side
/// where one is (shared with the face across that side, which must ask the same distance), and by its two neighbours'
/// split points where neither is. An unbevelled edge no chamfer ends on gets its point at <c>width</c> along it. The
/// corner closes with one polygon through the new points in fan order, where there are 3 or more. No vertex moves: each
/// new one is a blend of the old face corner it replaces and its neighbours, and the old vertex is removed.
/// </summary>
/// <remarks>
/// <see cref="EditResult.NewFaces"/> are the chamfers, one per edge in ascending (lower id, higher id) order, then the
/// corner polygons by ascending vertex. A chamfer takes the face values its two faces agree on, a polygon those all its
/// vertex's faces agree on, and both are unmapped; a rim takes the bevelled edge's hard mark and seam, a polygon's side
/// across a chamfer's end those of the two faces' other sides at the vertex where they agree.
/// <para>
/// With <c>segments</c> above 1 (T-312) each chamfer is a strip of that many quads, rim to rim, on the circle tangent to both
/// faces at the rims (at a concave edge the same arc, a fillet: the person's ruling). Where 3 bevelled edges and no other
/// meet, a patch of quads closes the corner (a centre triangle at odd counts), blended from the three arcs so that it stays
/// inside the faces' planes and tangent to the strips; at a box corner that is a sphere (B-35); every other corner polygon becomes
/// rings: between each chamfer end and the next, one polygon per segment level from the outline in, and a centre n-gon (one
/// polygon where its one bevelled edge is flat). A 1-edge end's arc runs through its end face; a mitre is one arc both strips
/// share. NewFaces: each edge's strip from its first face's rim, then each corner's faces by ascending vertex.
/// </para>
/// </remarks>
public static class MeshBevel
{
    private const double Tolerance = 1e-5;

    /// <summary>A new point: its blend, its offset from the vertex it replaces per unit of width, and for a split point the distance along its edge.</summary>
    private sealed record Point(Stencil Sources, Vector3 PerWidth, double Along)
    {
        public int Id { get; set; }
    }

    public static EditResult Bevel(PolygonMesh mesh, IEnumerable<(int A, int B)> edges, float width, int segments = 1)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        ArgumentNullException.ThrowIfNull(edges);
        var listed = edges.ToArray();
        var topology = mesh.Topology;
        var verts = mesh.Vertices;
        var errors = new List<MeshError>();
        if (!float.IsFinite(width) || width <= 0)
            errors.Add(new MeshError("width", MeshEdits.Invariant($"{width} is not a width: give a finite distance above 0")));
        if (segments is < 1 or > 8)
            errors.Add(new MeshError("segments", MeshEdits.Invariant($"{segments} is not a segment count: give a whole number from 1 to 8")));

        var bevelled = new SortedSet<(int Lo, int Hi)>();
        var firstAt = new Dictionary<(int, int), int>();
        for (var index = 0; index < listed.Length; index++)
        {
            var (a, b) = listed[index];
            var name = MeshEdits.Invariant($"edges[{index}]");
            var key = Key(a, b);
            MeshEdge? edge = null;
            if (a < 0 || b < 0 || a >= verts.Count || b >= verts.Count || !topology.TryGetEdge(a, b, out edge))
                errors.Add(new MeshError(name, MeshEdits.Invariant($"[{a}, {b}] is not an edge of the mesh; select with kind edges lists the real edges")));
            else if (!firstAt.TryAdd(key, index))
                errors.Add(new MeshError(name, MeshEdits.Invariant($"[{a}, {b}] is listed already, at edges[{firstAt[key]}]")));
            else if (edge.Faces.Count != 2)
                errors.Add(new MeshError(name, MeshEdits.Invariant($"[{a}, {b}] is on {edge.Faces.Count} face{(edge.Faces.Count == 1 ? "" : "s")}: bevel chamfers an edge between two faces")));
            else if (edge.Faces.Where(u => u.Hole >= 0).Select(u => (int?)u.Face).FirstOrDefault() is int holed)
                errors.Add(new MeshError(name, MeshEdits.Invariant($"[{a}, {b}] is on a hole's loop of faces[{holed}]: bevel does not chamfer a hole's edge")));
            else bevelled.Add(key);
        }

        var corners = new SortedSet<int>(bevelled.SelectMany(e => new[] { e.Lo, e.Hi }));
        var fans = new Dictionary<int, List<(int Face, (int, int) In, (int, int) Out)>>();
        foreach (var v in corners)
            if (Fan(mesh, v, out var fan) is { } why)
                errors.Add(new MeshError(MeshEdits.Invariant($"vertices[{v}]"), why + ": bevel makes a corner only where the faces round a vertex close in one disc"));
            else fans[v] = fan;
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

        // An unbevelled edge no chamfer ends on (its faces at v touch no bevelled edge there) gets its point at width along
        // it: Waystone's filter's ruling for T-311.
        foreach (var v in corners)
            foreach (var c in fans[v].Select(s => s.Out.Item1 == v ? s.Out.Item2 : s.Out.Item1).Order())
                if (!bevelled.Contains(Key(v, c)) && !points.ContainsKey((-1, v, c)))
                {
                    var length = (verts[c] - verts[v]).Length();
                    Add((-1, v, c), new Point(Stencil.Lerp(v, c, w / length), (verts[c] - verts[v]) / length, w));
                }

        // The corner: one polygon through the new points round v in fan order, each face's points against its own loop.
        // A side between two faces' points is a chamfer's end, across a bevelled edge; it takes the marks the two faces'
        // other sides at v agree on (M-39's triangle rule). A side inside one face is that face's side and takes none.
        var polygons = new List<(int Vertex, (int, int, int)[] Keys, (int, int)[]?[] Sources)>();
        foreach (var v in corners)
        {
            var walk = fans[v];
            var keys = new List<(int, int, int)>();
            foreach (var s in walk)
                foreach (var key in Enumerable.Reverse(replaced[(s.Face, v)]))
                    if (keys.Count == 0 || keys[^1] != key) keys.Add(key);
            if (keys.Count > 1 && keys[^1] == keys[0]) keys.RemoveAt(keys.Count - 1);
            if (keys.Count < 3) continue;
            if (Crosses([.. keys.Select(k => points[k].PerWidth)]))
            {
                errors.Add(new MeshError(MeshEdits.Invariant($"vertices[{v}]"), MeshEdits.Invariant($"its corner polygon of {keys.Count} points crosses itself, at any width: bevel closes a corner only with a simple polygon")));
                continue;
            }
            var sources = new (int, int)[]?[keys.Count];
            for (var i = 0; i < keys.Count; i++)
            {
                var (a, b) = (keys[i], keys[(i + 1) % keys.Count]);
                if (walk.Any(s => replaced[(s.Face, v)].Contains(a) && replaced[(s.Face, v)].Contains(b))) continue;
                var at = Enumerable.Range(0, walk.Count).First(j => replaced[(walk[j].Face, v)].Contains(a) && replaced[(walk[(j + 1) % walk.Count].Face, v)].Contains(b));
                sources[i] = [walk[at].Out, walk[(at + 1) % walk.Count].In];
            }
            polygons.Add((v, [.. keys], sources));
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

        // The round (T-312), segments > 1: each strip end's arc, then each corner's patch or rings.
        var k = segments;
        var arcs = new Dictionary<(int V, (int, int, int) A, (int, int, int) B), ((int, int, int)[] Keys, Vector3 Centre, float Radius, Func<double, Stencil> At, Stencil OnEdge)>();
        var strips = new Dictionary<((int, int) Edge, int V), (int, int, int)[]>();
        var cornerFaces = new List<(int Vertex, (int, int, int)[] Loop)>();
        var arcEdges = new List<((int, int, int)[] Arc, (int, int)[] From)>();
        if (k > 1)
        {
            var closed = polygons.Select(p => p.Vertex).ToHashSet();
            foreach (var (lo, hi) in bevelled)
            {
                var uses = topology.TryGetEdge(lo, hi, out var e) ? e.Faces : [];
                int f1 = uses.First(u => u.LoToHi).Face, f2 = uses.First(u => !u.LoToHi).Face;
                foreach (var (v, far) in new[] { (lo, hi), (hi, lo) })
                {
                    var (a, b) = (replaced[(f1, v)][0], replaced[(f2, v)][0]);
                    var arc = Arc(v, far, a, b, !closed.Contains(v));
                    strips[((lo, hi), v)] = arc;
                    if (closed.Contains(v)) continue;
                    // A 1-edge end: the arc runs through the end face, between its two split points.
                    foreach (var s in fans[v])
                        if (replaced[(s.Face, v)] is [var x, var y] && (x, y) == (a, b)) replaced[(s.Face, v)] = arc;
                        else if (replaced[(s.Face, v)] is [var x2, var y2] && (x2, y2) == (b, a)) replaced[(s.Face, v)] = [.. arc.Reverse()];
                }
            }
            foreach (var (v, keys, sources) in polygons)
            {
                var n = keys.Length;
                var sides = Enumerable.Range(0, n).Where(i => sources[i] is not null).ToArray();
                var arc = new Dictionary<int, (int, int, int)[]>();
                foreach (var i in sides)
                {
                    arc[i] = Lookup(v, keys[i], keys[(i + 1) % n]).Keys;
                    arcEdges.Add((arc[i], sources[i]!));
                }
                var h = k / 2;
                if (fans[v].Count == 3 && n == 3 && sides.Length == 3)
                {
                    // The patch: rings of quads in from the three arcs, a centre point at even k, a centre triangle at odd.
                    var made = new Dictionary<(int L, int S, int M), (int, int, int)>();
                    var at = keys.Select(x => points[x].Sources.Apply(verts)).ToArray();
                    var ends = sides.Select(i => Lookup(v, keys[i], keys[(i + 1) % n])).ToArray();
                    var centre = ends.Aggregate(Vector3.Zero, (c, x) => c + x.Centre) / 3;
                    var radius = ends.Sum(x => x.Radius) / 3;
                    var dirs = at.Select(p => Vector3.Normalize(p - centre)).ToArray();
                    // A box corner: three quarter circles on one sphere. Patch gives it too, to rounding; its own formula keeps
                    // every box corner's bytes. Square within 1e-4, and the rounding of a corner far from the origin.
                    var slack = 1e-4f + 1e-6f * verts[v].Length() / radius;
                    var square = Enumerable.Range(0, 3).All(i => Vector3.Distance(ends[i].Centre, centre) < slack * radius && Math.Abs(Vector3.Dot(dirs[i], dirs[(i + 1) % 3])) < slack);
                    var blend = square ? null : Patch(v, keys, ends);
                    var around = fans[v].Select(s => s.Out.Item1 == v ? s.Out.Item2 : s.Out.Item1).ToArray();
                    for (var l = 1; l <= h; l++)
                        for (var s = 0; s < 3; s++)
                            for (var m = 0; m < Math.Max(k - 2 * l, s == 0 ? 1 : 0); m++)
                            {
                                double Weight(int d) => Math.Sin(Math.PI * d / (2 * k));
                                var j = l + m;
                                var key = (-3 - l, v, s * 16 + m);
                                Stencil from;
                                if (blend is null)
                                {
                                    var dir = Vector3.Normalize((float)Weight(k - j) * dirs[s] + (float)Weight(j) * dirs[(s + 1) % 3] + (float)Weight(l) * dirs[(s + 2) % 3]);
                                    from = Solve(v, around, centre + radius * dir);
                                }
                                else
                                {
                                    var x = new double[3];
                                    (x[s], x[(s + 1) % 3], x[(s + 2) % 3]) = (Weight(k - j), Weight(j), Weight(l));
                                    from = blend(x);
                                }
                                Add(key, new Point(from, Vector3.Zero, 0));
                                made[(l, s, m)] = key;
                            }
                    (int, int, int) R(int l, int s, int m)
                    {
                        if (l == 0) return arc[s][m];
                        if (k == 2 * l) return made[(l, 0, 0)];
                        return m == k - 2 * l ? made[(l, (s + 1) % 3, 0)] : made[(l, s, m)];
                    }
                    for (var l = 0; l < h; l++)
                        for (var s = 0; s < 3; s++)
                        {
                            var size = k - 2 * l;
                            for (var j = 0; j + 3 <= size; j++)
                                cornerFaces.Add((v, [R(l, s, j + 1), R(l, s, j + 2), R(l + 1, s, j + 1), R(l + 1, s, j)]));
                            cornerFaces.Add((v, [R(l, s, size - 1), R(l, s, size), R(l, (s + 1) % 3, 1), R(l + 1, s, size - 2)]));
                        }
                    if (k % 2 == 1) cornerFaces.Add((v, [R(h, 0, 0), R(h, 1, 0), R(h, 2, 0)]));
                    continue;
                }
                // The one end of a nearly flat edge: its arc is its chord, between whose points no ring has an area (B-35).
                if (sides is [var only] && Vector3.Distance(Lookup(v, keys[only], keys[(only + 1) % n]).At(k / 2.0).Apply(verts),
                    (points[keys[only]].Sources.Apply(verts) + points[keys[(only + 1) % n]].Sources.Apply(verts)) / 2) < 1e-3 * w)
                {
                    Polygon(v, [.. arc[only], .. Enumerable.Range(only + 2, n - 2).Select(i => keys[i % n])]);
                    continue;
                }
                // Rings: between each chamfer end and the next, one polygon per segment level from the outline in; a centre
                // n-gon of what is left (the person's ruling, round 1).
                for (var t = 0; t < sides.Length; t++)
                {
                    var (s, next) = (sides[t], sides[(t + 1) % sides.Length]);
                    var steps = (next - s - 1 + n) % n + 1;
                    Polygon(v, [arc[s][k - 1], .. Enumerable.Range(s + 1, steps).Select(i => keys[i % n]), arc[next][1]]);
                    for (var l = 2; l <= h; l++)
                        Polygon(v, [arc[s][k - l], arc[s][k - l + 1], arc[next][l - 1], arc[next][l]]);
                }
                Polygon(v, [.. sides.SelectMany(i => arc[i][h..(k - h + 1)])]);
            }
        }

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
            var origin = new FaceOrigin(Math.Min(f1, f2), CornerOriginKind.None) { ValuesFrom = [Math.Min(f1, f2), Math.Max(f1, f2)] };
            if (k == 1)
                editor.AddFace(new Face([Ids(f1, hi)[0], Ids(f1, lo)[0], Ids(f2, lo)[0], Ids(f2, hi)[0]]), origin);
            else
            {
                // The strip, rim to rim: f1's rim first.
                var (l, u) = (strips[((lo, hi), lo)], strips[((lo, hi), hi)]);
                for (var j = 0; j < k; j++)
                    editor.AddFace(new Face([points[u[j]].Id, points[l[j]].Id, points[l[j + 1]].Id, points[u[j + 1]].Id]), origin);
            }
        }
        foreach (var (v, loop) in cornerFaces) editor.AddFace(new Face([.. loop.Select(x => points[x].Id)]), CornerOrigin(v));
        // Each segment of a chamfer end takes the marks its two faces' other sides agree on, as the one-segment side does.
        // Lines inside one round surface: seamed as before, but never hard (B-38).
        foreach (var (arc, from) in arcEdges)
            for (var j = 0; j + 1 < arc.Length; j++) editor.EdgeFrom(points[arc[j]].Id, points[arc[j + 1]].Id, from, hard: false);
        foreach (var (v, keys, sources) in k == 1 ? polygons : [])
        {
            var ids = keys.Select(x => points[x].Id).ToArray();
            editor.AddFace(new Face(ids), CornerOrigin(v));
            for (var i = 0; i < ids.Length; i++)
                if (sources[i] is { } from) editor.EdgeFrom(ids[i], ids[(i + 1) % ids.Length], from);
        }
        return editor.Commit().WithCornerVertices([.. (k == 1 ? polygons.Select(p => p.Vertex) : cornerFaces.Select(c => c.Vertex))]);

        // A corner face takes the values all the faces round its vertex agree on.
        FaceOrigin CornerOrigin(int v)
        {
            var around = topology.VertexFaces(v);
            return new FaceOrigin(around.Min(), CornerOriginKind.None) { ValuesFrom = [.. around.Order()] };
        }

        void Add((int, int, int) key, Point point)
        {
            points[key] = point;
            order.Add(point);
        }

        // The arc of a strip's end from a to b: the circle tangent to both faces at the rims, the short way round, cut into k
        // equal angles in the section square to the edge, carried along the edge into the plane through a, b and a point
        // on the edge line (v itself where no corner polygon closes v, so a 1-edge end stays in its end face and a mitre is
        // one curve; else the point level with a and b). Each point is a blend of a, b and that point. Shared by key.
        (int, int, int)[] Arc(int v, int far, (int, int, int) a, (int, int, int) b, bool atVertex)
        {
            if (arcs.ContainsKey((v, a, b)) || arcs.ContainsKey((v, b, a))) return Lookup(v, a, b).Keys;
            var length = (verts[far] - verts[v]).Length();
            var d = (verts[far] - verts[v]) / length;
            var (pa, pb) = (points[a].Sources.Apply(verts) - verts[v], points[b].Sources.Apply(verts) - verts[v]);
            var onEdge = atVertex ? Stencil.Of(v) : Stencil.Lerp(v, far, (Vector3.Dot(pa, d) + Vector3.Dot(pb, d)) / 2 / length);
            var onEdgeAt = onEdge.Apply(verts);
            var (u1, u2) = (pa - Vector3.Dot(pa, d) * d, pb - Vector3.Dot(pb, d) * d);
            var cos = Math.Clamp(Vector3.Dot(u1, u2) / (double)(u1.Length() * u2.Length()), -1, 1);
            var sweep = Math.PI - Math.Acos(cos);
            var c = 1 / (1 + cos);
            // The point at step j of k, which need not be whole.
            Stencil At(double j)
            {
                double alpha = 1 - j / k, beta = j / k;
                if (Math.Sin(sweep) > 1e-6)
                {
                    double s1 = Math.Sin(sweep - sweep * j / k) / Math.Sin(sweep), s2 = Math.Sin(sweep * j / k) / Math.Sin(sweep);
                    (alpha, beta) = (c + s1 * (1 - c) - s2 * c, c + s2 * (1 - c) - s1 * c);
                }
                return Stencil.Of([.. onEdge.Terms.Select(x => (x.Element, x.Weight * (1 - alpha - beta))),
                    .. points[a].Sources.Terms.Select(x => (x.Element, x.Weight * alpha)), .. points[b].Sources.Terms.Select(x => (x.Element, x.Weight * beta))]);
            }
            var list = new List<(int, int, int)> { a };
            for (var j = 1; j < k; j++)
            {
                var key = (-2, arcs.Count, j);
                Add(key, new Point(At(j), Vector3.Zero, 0));
                list.Add(key);
            }
            list.Add(b);
            var (e1, e2) = (pa + verts[v] - onEdgeAt, pb + verts[v] - onEdgeAt);
            var centre = onEdgeAt + (float)c * (e1 + e2);
            arcs[(v, a, b)] = ([.. list], centre, (pa + verts[v] - centre).Length(), At, onEdge);
            return [.. list];
        }

        // An arc made from b to a, looked up from a to b: its keys reversed.
        ((int, int, int)[] Keys, Vector3 Centre, float Radius, Func<double, Stencil> At, Stencil OnEdge) Lookup(int v, (int, int, int) a, (int, int, int) b)
        {
            if (arcs.TryGetValue((v, a, b), out var got)) return got;
            var back = arcs[(v, b, a)];
            return ([.. back.Keys.Reverse()], back.Centre, back.Radius, j => back.At(k - j), back.OnEdge);
        }

        // The patch at a 3-edge corner whose arcs share no sphere: a point for weights x on its three points p (0 on the side
        // away from p[i] where x[i] is 0), an affine blend of points in the faces' planes, so a flat corner stays flat.
        // The octant sum(x p) + (1 - sum(x)) o, o the mean of p[i] + p[i+1] - (the point level with them on their edge), has
        // elliptic quarter arcs for sides; each real arc's difference from its side is added, faded to the far corner; and
        // x0 x1 x2 (v - o) is added, scaled so that at the middle of each side the patch leaves tangent to the strip there
        // (the mean of the three sides' scales). On a box corner both additions are 0 and the octant is the sphere's.
        Func<double[], Stencil> Patch(int v, (int, int, int)[] keys, ((int, int, int)[] Keys, Vector3 Centre, float Radius, Func<double, Stencil> At, Stencil OnEdge)[] ends)
        {
            var o = new Stencil();
            foreach (var key in keys) o.Add(points[key].Sources, 2.0 / 3);
            foreach (var end in ends) o.Add(end.OnEdge, -1.0 / 3);
            var oAt = o.Apply(verts);
            var bulge = 0.0;
            for (var i = 0; i < 3; i++)
            {
                var normal = Vector3.Normalize(mesh.FaceNormal(keys[i].Item1) + mesh.FaceNormal(keys[(i + 1) % 3].Item1));
                var rise = Vector3.Dot(normal, verts[v] - oAt);
                // Nearly flat, the scale is rounding noise: the corners' plain blend by steps, whose sides are the chords.
                if (Math.Abs(rise) < 1e-3 * w)
                    return y => Stencil.Of(keys.SelectMany((key, j) => points[key].Sources.Terms.Select(t => (t.Element, t.Weight * Math.Asin(y[j]) / y.Sum(Math.Asin)))));
                bulge -= 2.0 / 3 * Vector3.Dot(normal, points[keys[(i + 2) % 3]].Sources.Apply(verts) - oAt) / rise;
            }
            return weights =>
            {
                var length = Math.Sqrt(weights.Sum(y => y * y));
                var x = weights.Select(y => y / length).ToArray();
                var lift = bulge * x[0] * x[1] * x[2];
                var (sum, onO) = (new Stencil(), 1 - x.Sum() - lift);
                sum.Add(v, lift);
                for (var i = 0; i < 3; i++)
                {
                    var (a, b, far) = (x[i], x[(i + 1) % 3], x[(i + 2) % 3]);
                    var (fade, along) = (1 - far * far, Math.Sqrt(a * a + b * b));
                    var (cos, sin) = (a / along, b / along);
                    sum.Add(ends[i].At(Math.Atan2(b, a) / (Math.PI / 2) * k), fade);
                    sum.Add(points[keys[i]].Sources, a - fade * cos);
                    sum.Add(points[keys[(i + 1) % 3]].Sources, -fade * sin);
                    onO -= fade * (1 - cos - sin);
                }
                sum.Add(o, onO);
                return sum;
            };
        }

        // A patch point as an affine blend of v and its three neighbours (Cramer's rule): a point off the arcs' plane.
        Stencil Solve(int v, int[] around, Vector3 at)
        {
            var (x, y, z, r) = (verts[around[0]] - verts[v], verts[around[1]] - verts[v], verts[around[2]] - verts[v], at - verts[v]);
            double Det(Vector3 p, Vector3 q, Vector3 t) => Vector3.Dot(p, Vector3.Cross(q, t));
            var det = Det(x, y, z);
            double l1 = Det(r, y, z) / det, l2 = Det(x, r, z) / det, l3 = Det(x, y, r) / det;
            return Stencil.Of([(v, 1 - l1 - l2 - l3), (around[0], l1), (around[1], l2), (around[2], l3)]);
        }

        void Polygon(int v, (int, int, int)[] loop)
        {
            var kept = loop.Where((x, i) => x != loop[(i + loop.Length - 1) % loop.Length]).ToArray();
            if (kept.Length >= 3) cornerFaces.Add((v, kept));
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

    /// <summary>
    /// The faces round <paramref name="v"/> in order, walked across each face's incoming edge at it from the lowest face (so
    /// a corner polygon's side runs opposite its chamfer's end), with each face's incoming and outgoing edge; or why they
    /// do not close round it in one disc.
    /// </summary>
    private static string? Fan(PolygonMesh mesh, int v, out List<(int Face, (int, int) In, (int, int) Out)> walk)
    {
        walk = [];
        var around = mesh.Topology.VertexFaces(v);
        foreach (var f in around)
            if (mesh.Faces[f].Holes.Prepend(mesh.Faces[f].Loop).Sum(l => l.Count(c => c == v)) is var n and > 1)
                return MeshEdits.Invariant($"faces[{f}] passes through it {n} times");
        for (var f = around.Min(); walk.Count == 0 || f != walk[0].Face;)
        {
            if (walk.Count >= around.Count) return MeshEdits.Invariant($"its {around.Count} faces do not close round it in one fan");
            var (u, x) = Neighbours(mesh.Faces[f], v);
            walk.Add((f, Key(u, v), Key(v, x)));
            mesh.Topology.TryGetEdge(u, v, out var e);
            if (e!.Faces.Count != 2) return MeshEdits.Invariant($"its edge [{v}, {u}] is on {e.Faces.Count} face{(e.Faces.Count == 1 ? "" : "s")}, so its faces do not close round it");
            f = e.Faces.First(use => use.Face != f).Face;
        }
        return walk.Count < around.Count ? MeshEdits.Invariant($"its {around.Count} faces form more than one fan round it") : null;
    }

    /// <summary>Whether a closed polygon crosses itself, seen along its Newell normal (or has none).</summary>
    private static bool Crosses(Vector3[] p)
    {
        var n = Vector3.Zero;
        for (var i = 0; i < p.Length; i++) n += Vector3.Cross(p[i], p[(i + 1) % p.Length]);
        if (n.Length() < 1e-9f) return true;
        n = Vector3.Normalize(n);
        var a = Vector3.Normalize(Vector3.Cross(n, MathF.Abs(n.X) < 0.9f ? Vector3.UnitX : Vector3.UnitY));
        var b = Vector3.Cross(n, a);
        var q = p.Select(x => (X: (double)Vector3.Dot(x, a), Y: (double)Vector3.Dot(x, b))).ToArray();
        double Side((double X, double Y) o, (double X, double Y) s, (double X, double Y) t) => (s.X - o.X) * (t.Y - o.Y) - (s.Y - o.Y) * (t.X - o.X);
        for (var i = 0; i < q.Length; i++)
            for (var j = i + 2; j < q.Length; j++)
            {
                if (i == 0 && j == q.Length - 1) continue;
                var (p1, p2, p3, p4) = (q[i], q[i + 1], q[j], q[(j + 1) % q.Length]);
                if (Side(p1, p2, p3) * Side(p1, p2, p4) < 0 && Side(p3, p4, p1) * Side(p3, p4, p2) < 0) return true;
            }
        return false;
    }

    /// <summary>The corners before and after <paramref name="v"/> in <paramref name="face"/>'s loop that holds it.</summary>
    private static (int Before, int After) Neighbours(Face face, int v)
    {
        var loop = face.Holes.Prepend(face.Loop).First(l => l.Contains(v));
        var i = 0;
        while (loop[i] != v) i++;
        return (loop[(i + loop.Count - 1) % loop.Count], loop[(i + 1) % loop.Count]);
    }
}
