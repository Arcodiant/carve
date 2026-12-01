using System.Numerics;
using static Carve.Core.PlaneGeometry;

namespace Carve.Core;

/// <summary>T-276: the height threshold <c>refine.feature_level</c> names, and the field it is read in.</summary>
internal sealed record FeatureSpec(HeightField Field, double Level);

/// <summary>
/// T-276: a field's contour at a level, traced in UV space (marching squares over the field's texel lattice, wrapping as
/// <see cref="HeightField.Sample"/> does) over a face's UV area, mapped into the face through its own triangles (UV to position,
/// affine per triangle), then simplified. <see cref="Tessellation.Refine"/> inserts the pieces as constraint edges before it
/// refines, so a hard step's outline lies on mesh edges.
/// </summary>
internal static class FeatureLines
{
    /// <summary>
    /// The contour's pieces inside face <paramref name="f"/>, each a polyline of positions on the face (a closed one repeats its
    /// first point), simplified within <paramref name="tolerance"/> and with no segment shorter than <paramref name="minEdge"/>.
    /// Empty for a face without UVs.
    /// </summary>
    public static List<List<Vector3D>> Trace(PolygonMesh mesh, int f, FeatureSpec spec, double tolerance, double minEdge)
    {
        var result = new List<List<Vector3D>>();
        if (mesh.Uvs?.Of(f) is not { } uvs) return result;
        var corners = mesh.Faces[f].Corners;
        Vector2D UvOf(int v)
        {
            var k = 0;
            while (corners[k] != v) k++;
            return new Vector2D(uvs[k].X, uvs[k].Y);
        }
        var triangles = Triangulator.TriangulateFace(mesh, f)
            .Select(t => (Uv: new[] { UvOf(t.A), UvOf(t.B), UvOf(t.C) }, P: new[] { D(mesh.Vertices[t.A]), D(mesh.Vertices[t.B]), D(mesh.Vertices[t.C]) }))
            .Where(t => Math.Abs(Orient(t.Uv[0], t.Uv[1], t.Uv[2])) > 1e-12).ToArray();
        if (triangles.Length == 0) return result;
        var all = triangles.SelectMany(t => t.Uv).ToArray();
        foreach (var line in Contours(spec, all.Min(p => p.X), all.Max(p => p.X), all.Min(p => p.Y), all.Max(p => p.Y)))
            foreach (var run in Inside(line, triangles))
                if (Simplify(run, tolerance, minEdge) is { Count: >= 2 } simple && !AlongEdge(mesh, f, simple)) result.Add(simple);
        return result;
    }

    /// <summary>Marching squares over the texels the UV box touches: polylines of UV points, a closed one repeating its first.</summary>
    private static List<List<Vector2D>> Contours(FeatureSpec spec, double minU, double maxU, double minV, double maxV)
    {
        var (field, level) = (spec.Field, spec.Level);
        var (w, h) = (field.Width, field.Height);
        static int Wrap(int v, int n) => ((v % n) + n) % n;
        double At(int x, int y) => field[Wrap(x, w), Wrap(y, h)];
        // A node is a lattice edge the contour crosses: (x, y, 0) from texel (x, y) to (x + 1, y); (x, y, 1) to (x, y + 1).
        Vector2D Where((int X, int Y, int D) n)
        {
            var (x1, y1) = n.D == 0 ? (n.X + 1, n.Y) : (n.X, n.Y + 1);
            var (v0, v1) = (At(n.X, n.Y), At(x1, y1));
            var t = (level - v0) / (v1 - v0);
            return new Vector2D((n.X + 0.5 + t * (x1 - n.X)) / w, (n.Y + 0.5 + t * (y1 - n.Y)) / h);
        }
        var links = new Dictionary<(int, int, int), List<(int, int, int)>>();
        void Link((int, int, int) a, (int, int, int) b)
        {
            foreach (var (p, q) in new[] { (a, b), (b, a) })
            {
                if (!links.TryGetValue(p, out var list)) links[p] = list = [];
                list.Add(q);
            }
        }
        for (var y = (int)Math.Floor(minV * h - 0.5); y <= (int)Math.Floor(maxV * h - 0.5); y++)
            for (var x = (int)Math.Floor(minU * w - 0.5); x <= (int)Math.Floor(maxU * w - 0.5); x++)
            {
                double a = At(x, y), b = At(x + 1, y), c = At(x + 1, y + 1), d = At(x, y + 1);
                bool ia = a >= level, ib = b >= level, ic = c >= level, id = d >= level;
                var (top, right, bottom, left) = ((x, y, 0), (x + 1, y, 1), (x, y + 1, 0), (x, y, 1));
                // The corners to cut off: those on the minority side; a saddle (two and two) by its centre.
                var centre = (a + b + c + d) / 4 >= level;
                var inside = (ia ? 1 : 0) + (ib ? 1 : 0) + (ic ? 1 : 0) + (id ? 1 : 0);
                if (inside is 0 or 4) continue;
                var cutInside = inside == 1 || (inside == 2 && ia == ic && !centre);
                if (inside == 2 && ia != ic)
                {
                    // two neighbours in: one segment across, between the two edges that differ
                    var crossed = new List<(int, int, int)>();
                    if (ia != ib) crossed.Add(top);
                    if (ib != ic) crossed.Add(right);
                    if (ic != id) crossed.Add(bottom);
                    if (id != ia) crossed.Add(left);
                    Link(crossed[0], crossed[1]);
                    continue;
                }
                foreach (var (inCorner, e1, e2) in new[] { (ia, top, left), (ib, top, right), (ic, right, bottom), (id, bottom, left) })
                    if (inCorner == cutInside) Link(e1, e2);
            }
        // Walk the links: open lines from their ends first, then what is left as closed loops.
        var seen = new HashSet<(int, int, int)>();
        var lines = new List<List<Vector2D>>();
        List<Vector2D> Walk((int, int, int) start, bool closed)
        {
            var line = new List<Vector2D>();
            var (prev, at) = (((int, int, int)?)null, start);
            while (true)
            {
                seen.Add(at);
                line.Add(Where(at));
                var next = links[at].Where(n => n != prev).Select(n => ((int, int, int)?)n).FirstOrDefault(n => !seen.Contains(n!.Value) || (closed && n!.Value == start && line.Count > 2));
                if (next is not { } nx) break;
                if (nx == start) { line.Add(line[0]); break; }
                (prev, at) = (at, nx);
            }
            return line;
        }
        foreach (var n in links.Keys.Where(k => links[k].Count == 1).ToList())
            if (!seen.Contains(n)) lines.Add(Walk(n, false));
        foreach (var n in links.Keys.ToList())
            if (!seen.Contains(n)) lines.Add(Walk(n, true));
        return lines;
    }

    /// <summary>The parts of a UV polyline inside the face's triangles, as runs of positions on them.</summary>
    private static IEnumerable<List<Vector3D>> Inside(List<Vector2D> line, (Vector2D[] Uv, Vector3D[] P)[] triangles)
    {
        List<Vector3D>? run = null;
        var end = double.NegativeInfinity;
        for (var i = 0; i + 1 < line.Count; i++)
        {
            var (p, q) = (line[i], line[i + 1]);
            var pieces = new List<(double S0, double S1, Vector3D A, Vector3D B)>();
            foreach (var (uv, pos) in triangles)
            {
                var area = Orient(uv[0], uv[1], uv[2]);
                double s0 = 0, s1 = 1;
                var weights = new (double W0, double W1)[3];
                for (var k = 0; k < 3; k++)
                {
                    var (r, s) = (uv[(k + 1) % 3], uv[(k + 2) % 3]);
                    weights[k] = (Orient(r, s, p) / area, Orient(r, s, q) / area);
                    var (w0, w1) = weights[k];
                    // w0 + t (w1 - w0) >= 0
                    if (w1 - w0 > 1e-15) s0 = Math.Max(s0, -w0 / (w1 - w0));
                    else if (w1 - w0 < -1e-15) s1 = Math.Min(s1, -w0 / (w1 - w0));
                    else if (w0 < -1e-9) s1 = -1;
                }
                if (s1 - s0 <= 1e-12) continue;
                Vector3D Pos(double s) => pos[0] * Mix(weights[0], s) + pos[1] * Mix(weights[1], s) + pos[2] * Mix(weights[2], s);
                pieces.Add((i + s0, i + s1, Pos(s0), Pos(s1)));
            }
            foreach (var piece in pieces.OrderBy(x => x.S0))
            {
                if (piece.S1 <= end) continue;
                if (run is null || piece.S0 > end + 1e-9)
                {
                    if (run is { Count: >= 2 }) yield return run;
                    run = [piece.A];
                }
                else if (Length(piece.A - run[^1]) > 1e-7) run.Add(piece.A);
                run.Add(piece.B);
                end = piece.S1;
            }
        }
        if (run is { Count: >= 2 }) yield return run;
    }

    private static double Mix((double W0, double W1) w, double s) => Math.Max(0, w.W0 + s * (w.W1 - w.W0));

    /// <summary>Douglas-Peucker within <paramref name="tolerance"/>, then no segment shorter than <paramref name="minEdge"/>.</summary>
    private static List<Vector3D> Simplify(List<Vector3D> points, double tolerance, double minEdge)
    {
        var keep = new bool[points.Count];
        keep[0] = keep[^1] = true;
        void Reduce(int lo, int hi)
        {
            var (far, best) = (-1, tolerance);
            for (var i = lo + 1; i < hi; i++)
            {
                var d = SegmentDistance(points[i], points[lo], points[hi]);
                if (d > best) (far, best) = (i, d);
            }
            if (far < 0) return;
            keep[far] = true;
            Reduce(lo, far);
            Reduce(far, hi);
        }
        Reduce(0, points.Count - 1);
        var kept = new List<Vector3D>();
        for (var i = 0; i < points.Count; i++)
        {
            if (!keep[i]) continue;
            if (kept.Count > 0 && Length(points[i] - kept[^1]) < minEdge)
            {
                if (i < points.Count - 1) continue;
                if (kept.Count > 1) kept.RemoveAt(kept.Count - 1); // the end wins over a point too close to it
            }
            kept.Add(points[i]);
        }
        return kept;
    }

    /// <summary>Whether the whole line lies on one loop edge of the face (a field's wrap at the border): it adds nothing to constrain.</summary>
    private static bool AlongEdge(PolygonMesh mesh, int f, List<Vector3D> line)
    {
        var face = mesh.Faces[f];
        return face.Holes.Prepend(face.Loop).Any(loop => Enumerable.Range(0, loop.Count).Any(i =>
        {
            var (a, b) = (D(mesh.Vertices[loop[i]]), D(mesh.Vertices[loop[(i + 1) % loop.Count]]));
            return line.All(p => SegmentDistance(p, a, b) < 1e-4);
        }));
    }

    /// <summary>The original loop edges of face <paramref name="f"/> that <paramref name="p"/> lies on, with its fraction from the lower id.</summary>
    public static IEnumerable<((int Lo, int Hi) Key, double T)> EdgeHits(PolygonMesh mesh, int f, Vector3D p)
    {
        var face = mesh.Faces[f];
        foreach (var loop in face.Holes.Prepend(face.Loop))
            for (var i = 0; i < loop.Count; i++)
            {
                var (a, b) = (loop[i], loop[(i + 1) % loop.Count]);
                var (lo, hi) = a < b ? (a, b) : (b, a);
                var (pa, pb) = (D(mesh.Vertices[lo]), D(mesh.Vertices[hi]));
                if (SegmentDistance(p, pa, pb) > 1e-4) continue;
                var d = pb - pa;
                var t = Dot(p - pa, d) / Dot(d, d);
                if (t is > 1e-6 and < 1 - 1e-6) yield return ((lo, hi), t);
            }
    }
}
