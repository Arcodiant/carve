using System.Numerics;

namespace Carve.Core;

/// <summary>
/// T-286: a flat outline carried along a path. Along each segment the outline's x axis is the side vector (tangent x up) and its y axis
/// is side x tangent; at a corner the outline is mitred (set on the bisecting plane, stretched across it) so the piece keeps its
/// thickness. An open path is capped at both ends with single faces, a closed one joins its last point to its first. Outward or inward
/// (for an interior mesh), closed either way. UVs are part-local metres, never mirrored: u round the outline, v along the path's centreline.
/// Faces: the sides segment by segment, each outline edge in turn (the quad from ring a to ring b, or two triangles when a corner that turns and pitches makes it non-planar), then, on an open path, the start cap and the end cap.
/// Vertices: ring r (the outline's points in order) at path point r, so id = r * outline.Count + j.
/// </summary>
public static class Sweep
{
    public const int MaxPathPoints = 1024;
    public const int MaxOutlinePoints = 1024;
    public const int MaxVertices = 200_000;
    public const float MaxTurnDegrees = 135;

    /// <summary>Points, segment lengths and sizes within this fraction of the figure's own size count as equal or zero.</summary>
    private const float Relative = 1e-6f;

    private static string F(float x) => GeneratorSupport.F(x);

    private static bool Finite(Vector2 p) => float.IsFinite(p.X) && float.IsFinite(p.Y);
    private static bool Finite(Vector3 p) => float.IsFinite(p.X) && float.IsFinite(p.Y) && float.IsFinite(p.Z);

    /// <summary>Every reason the arguments are refused, each naming its argument; empty when the sweep can be built.</summary>
    public static List<string> Problems(IReadOnlyList<Vector2> outline, IReadOnlyList<Vector3> path, bool closed, Vector3 up)
    {
        var errors = new List<string>();
        var upOk = Finite(up) && up.LengthSquared() > 0;
        if (!upOk) errors.Add("up: must be a finite vector that is not zero");

        var k = outline.Count;
        if (k < 3) errors.Add($"outline: {k} points; at least 3");
        for (var i = 0; i < k; i++)
            if (!Finite(outline[i])) errors.Add($"outline[{i}]: x and y must be finite");
        if (k > MaxOutlinePoints) errors.Add($"outline: {k} points; at most {MaxOutlinePoints}");
        else if (k >= 3 && outline.All(Finite)) OutlineShape(outline, errors);

        var m = path.Count;
        var least = closed ? 3 : 2;
        if (m > MaxPathPoints) errors.Add($"path: {m} points; at most {MaxPathPoints}");
        else if (m < least) errors.Add($"path: {m} points; at least {least}{(closed ? " when closed" : "")}");
        var pathOk = m >= least && m <= MaxPathPoints;
        for (var i = 0; pathOk && i < m; i++)
            if (!Finite(path[i])) { errors.Add($"path[{i}]: x, y and z must be finite"); pathOk = false; }
        var extent = pathOk ? Extent(path) : 0;
        for (var i = 0; pathOk && i < (closed ? m : m - 1); i++)
            if (Vector3.Distance(path[i], path[(i + 1) % m]) <= Relative * extent) { errors.Add($"path[{(i + 1) % m}]: repeats path[{i}] (to within a millionth of the path's size)"); pathOk = false; }
        if (pathOk && k >= 3 && k <= MaxOutlinePoints && outline.All(Finite) && Extent(outline) <= Relative * extent) { errors.Add("outline: far smaller than the path (under a millionth of its size)"); pathOk = false; }
        if (pathOk && (long)k * m > MaxVertices) { errors.Add($"outline and path: {k} outline points x {m} path points is {(long)k * m} vertices; at most {MaxVertices}"); pathOk = false; }
        if (!pathOk || !upOk) return errors;

        var t = Tangents(path, closed);
        var u = Vector3.Normalize(up);
        for (var i = 0; i < t.Length; i++)
            if (Vector3.Cross(t[i], u).Length() < 1e-4f) { errors.Add($"path[{i}]: the segment to path[{(i + 1) % m}] is parallel to up"); pathOk = false; }
        if (!pathOk) return errors;
        for (var c = closed ? 0 : 1; c < (closed ? m : m - 1); c++)
        {
            var (a, b) = (t[(c - 1 + t.Length) % t.Length], t[c]);
            var turn = MathF.Acos(Math.Clamp(Vector3.Dot(a, b), -1, 1)) * 180 / MathF.PI;
            if (turn > MaxTurnDegrees + 1e-3f) errors.Add($"path[{c}]: the corner turns {F(MathF.Round(turn, 1))} degrees; at most {F(MaxTurnDegrees)}");
        }
        if (errors.Count > 0) return errors;
        // A segment too short for its two corners' mitres folds: some outline point's ring at its end lands at or behind that point's ring at
        // its start. The length needed is the largest, over outline points, of the start's offset along the segment minus the end's.
        // That is exact on a planar bend; the side-face test after it catches the rest.
        var place = Placer(path, t, u, closed);
        for (var i = 0; i < t.Length; i++)
        {
            var (ra, rb) = (i, (i + 1) % m);
            var need = outline.Max(p => Vector3.Dot(place(ra, p) - path[ra], t[i]) - Vector3.Dot(place(rb, p) - path[rb], t[i]));
            var length = Vector3.Distance(path[ra], path[rb]);
            if (length <= need) { errors.Add($"path[{i}]: the segment to path[{rb}] is {F(length)} long, too short for the mitres at its two ends; it needs more than {F(need)}"); continue; }
            // Where the corners also pitch, the two rings can twist across each other with every point still ahead: test the segment's
            // side faces exactly as Build places and splits them, so this refuses only what Build would.
            var rings = outline.Select(p => place(ra, p)).Concat(outline.Select(p => place(rb, p))).ToList();
            var faces = Enumerable.Range(0, k).SelectMany(j => SideLoops(rings, [j, (j + 1) % k, k + (j + 1) % k, k + j])).Select(l => new Face(l));
            if (PolygonMesh.Create(rings, faces).Mesh is null)
                errors.Add($"path[{i}]: the segment to path[{rb}] is {F(length)} long, and its corners pitch so its rings twist across each other, folding a side face; it needs a longer segment or gentler corners");
        }
        return errors;
    }

    /// <summary>
    /// Ring r's point for outline point p: an end of an open path sits square on its one segment; any other corner is on the bisecting plane,
    /// where each segment's offset line is slid to the plane (the two meet there on a planar bend) and the two are averaged.
    /// </summary>
    private static Func<int, Vector2, Vector3> Placer(IReadOnlyList<Vector3> path, Vector3[] t, Vector3 u, bool closed)
    {
        var m = path.Count;
        var s = t.Select(d => Vector3.Normalize(Vector3.Cross(d, u))).ToArray();
        var n = t.Select((d, i) => Vector3.Cross(s[i], d)).ToArray();
        Vector3 Offset(int seg, Vector2 p) => p.X * s[seg] + p.Y * n[seg];
        return (r, p) =>
        {
            if (!closed && r == 0) return path[0] + Offset(0, p);
            if (!closed && r == m - 1) return path[r] + Offset(m - 2, p);
            var (a, b) = ((r - 1 + t.Length) % t.Length, r);
            var plane = Vector3.Normalize(t[a] + t[b]);
            Vector3 Slid(int seg) { var d = Offset(seg, p); return path[r] + d - t[seg] * (Vector3.Dot(d, plane) / Vector3.Dot(t[seg], plane)); }
            return (Slid(a) + Slid(b)) / 2;
        };
    }

    /// <summary>
    /// A side quad's faces as corner positions: the quad itself, or, when check would call it non-planar (a corner that turns and pitches),
    /// two triangles split from its first corner to its third.
    /// </summary>
    private static int[][] SideCorners(IReadOnlyList<Vector3> vertices, int[] quad)
    {
        var (worst, limit) = PolygonMesh.PlanarDeviation(vertices, quad, quad);
        return worst <= limit ? [[0, 1, 2, 3]] : [[0, 1, 2], [0, 2, 3]];
    }

    private static IEnumerable<int[]> SideLoops(IReadOnlyList<Vector3> vertices, int[] quad) => SideCorners(vertices, quad).Select(c => c.Select(x => quad[x]).ToArray());

    /// <summary>The bounding-box diagonal.</summary>
    private static float Extent(IReadOnlyList<Vector3> p) => Vector3.Distance(new(p.Min(v => v.X), p.Min(v => v.Y), p.Min(v => v.Z)), new(p.Max(v => v.X), p.Max(v => v.Y), p.Max(v => v.Z)));

    private static float Extent(IReadOnlyList<Vector2> p) => Vector2.Distance(new(p.Min(v => v.X), p.Min(v => v.Y)), new(p.Max(v => v.X), p.Max(v => v.Y)));

    private static Vector3[] Tangents(IReadOnlyList<Vector3> path, bool closed) =>
        [.. Enumerable.Range(0, closed ? path.Count : path.Count - 1).Select(i => Vector3.Normalize(path[(i + 1) % path.Count] - path[i]))];

    private static void OutlineShape(IReadOnlyList<Vector2> o, List<string> errors)
    {
        var k = o.Count;
        var near = Relative * Extent(o);
        for (var i = 0; i < k; i++)
            if (Vector2.Distance(o[i], o[(i + 1) % k]) <= near) { errors.Add($"outline[{(i + 1) % k}]: repeats outline[{i}]"); return; }
        double Cross(Vector2 a, Vector2 b, Vector2 c) => (double)(b.X - a.X) * (c.Y - a.Y) - (double)(b.Y - a.Y) * (c.X - a.X);
        double area = 0, perimeter = 0;
        for (var i = 0; i < k; i++)
        {
            var (a, b) = (o[i], o[(i + 1) % k]);
            area += (double)a.X * b.Y - (double)b.X * a.Y;
            perimeter += Vector2.Distance(a, b);
        }
        if (Math.Abs(area / 2) <= 1e-6 * perimeter * perimeter) { errors.Add("outline: degenerate, it encloses no area"); return; }
        for (var i = 0; i < k; i++)
        {
            var (p, c, n) = (o[(i + k - 1) % k], o[i], o[(i + 1) % k]);
            if (Math.Abs(Cross(p, c, n)) <= 1e-9 * perimeter * perimeter && Vector2.Dot(c - p, n - c) < 0) { errors.Add($"outline[{i}]: doubles back along the edge before it"); return; }
        }
        bool On(Vector2 a, Vector2 b, Vector2 p) => Math.Min(a.X, b.X) <= p.X && p.X <= Math.Max(a.X, b.X) && Math.Min(a.Y, b.Y) <= p.Y && p.Y <= Math.Max(a.Y, b.Y);
        bool Meets(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            var (d1, d2, d3, d4) = (Math.Sign(Cross(a, b, c)), Math.Sign(Cross(a, b, d)), Math.Sign(Cross(c, d, a)), Math.Sign(Cross(c, d, b)));
            return d1 * d2 < 0 && d3 * d4 < 0
                || d1 == 0 && On(a, b, c) || d2 == 0 && On(a, b, d) || d3 == 0 && On(c, d, a) || d4 == 0 && On(c, d, b);
        }
        for (var i = 0; i < k; i++)
            for (var j = i + 2; j < k; j++)
                if (!(i == 0 && j == k - 1) && Meets(o[i], o[(i + 1) % k], o[j], o[(j + 1) % k])) { errors.Add($"outline: edges {i} and {j} cross or touch"); return; }
    }

    /// <summary>
    /// The swept mesh with UVs and every edge a seam. Throws <see cref="ArgumentOutOfRangeException"/> with <see cref="Problems"/>
    /// when the arguments are refused.
    /// </summary>
    public static PolygonMesh Build(IReadOnlyList<Vector2> outline, IReadOnlyList<Vector3> path, bool closed, Vector3 up, bool inward)
    {
        if (Problems(outline, path, closed, up) is { Count: > 0 } bad) throw new ArgumentOutOfRangeException(null, string.Join("; ", bad));
        var (k, m) = (outline.Count, path.Count);
        var t = Tangents(path, closed);
        var u = Vector3.Normalize(up);
        var Place = Placer(path, t, u, closed);
        var vertices = Enumerable.Range(0, m).SelectMany(r => outline.Select(p => Place(r, p))).ToList();
        var along = new float[k + 1];
        for (var j = 0; j < k; j++) along[j + 1] = along[j] + Vector2.Distance(outline[j], outline[(j + 1) % k]);
        var centre = new float[t.Length + 1];
        for (var i = 0; i < t.Length; i++) centre[i + 1] = centre[i] + Vector3.Distance(path[i], path[(i + 1) % m]);

        var loops = new List<int[]>();
        var uvs = new List<Vector2[]>();
        for (var i = 0; i < t.Length; i++)
        {
            var (ra, rb) = (i, (i + 1) % m);
            for (var j = 0; j < k; j++)
            {
                var j2 = (j + 1) % k;
                int[] quad = [ra * k + j, ra * k + j2, rb * k + j2, rb * k + j];
                Vector2[] quadUv = [new(along[j], centre[i]), new(along[j + 1], centre[i]), new(along[j + 1], centre[i + 1]), new(along[j], centre[i + 1])];
                foreach (var c in SideCorners(vertices, quad)) { loops.Add([.. c.Select(x => quad[x])]); uvs.Add([.. c.Select(x => quadUv[x])]); }
            }
        }
        var sides = loops.Count;
        if (!closed)
        {
            loops.Add([.. Enumerable.Range(0, k).Reverse()]);
            loops.Add([.. Enumerable.Range(0, k).Select(j => (m - 1) * k + j)]);
            uvs.Add([]);
            uvs.Add([]);
        }

        Vector3 VectorArea(int[] loop)
        {
            var area = Vector3.Zero;
            for (var c = 0; c < loop.Length; c++) area += Vector3.Cross(vertices[loop[c]], vertices[loop[(c + 1) % loop.Length]]);
            return area;
        }

        // Outward is a positive signed volume (a sixth of each face's vector area dotted with a point on it, summed); reverse everything when it has the wrong sign.
        var volume = loops.Sum(loop => (double)Vector3.Dot(VectorArea(loop), vertices[loop[0]]) / 6);
        if (inward ? volume > 0 : volume < 0)
            for (var f = 0; f < loops.Count; f++) { Array.Reverse(loops[f]); Array.Reverse(uvs[f]); }

        // Never mirrored: a face's UVs run the opposite way round to its winding (v down, as glTF reads it). The sides share one sense,
        // so run u the other way round the outline when it is wrong.
        double Shoelace(IReadOnlyList<Vector2> p) => Enumerable.Range(0, p.Count).Sum(c => (double)p[c].X * p[(c + 1) % p.Count].Y - (double)p[(c + 1) % p.Count].X * p[c].Y);
        if (Shoelace(uvs[0]) > 0)
            for (var f = 0; f < sides; f++) uvs[f] = [.. uvs[f].Select(p => new Vector2(along[k] - p.X, p.Y))];
        // A cap is laid out in the outline's own metres, upright seen from outside: (x, -y) where its winding faces back along the path
        // (the start of an outward sweep), (-x, -y) the other way (the end), as prism's z = 0 cap; either way the UV area keeps the sign the sides have.
        for (var f = sides; f < loops.Count; f++)
        {
            var back = Vector3.Dot(VectorArea(loops[f]), f == sides ? t[0] : t[^1]) < 0;
            uvs[f] = [.. loops[f].Select(v => new Vector2(back ? outline[v % k].X : -outline[v % k].X, -outline[v % k].Y))];
        }

        var faces = loops.Select(loop => new Face(loop)).ToList();
        var made = PolygonMesh.Create(vertices, faces);
        if (made.Mesh is not { } mesh) throw new InvalidOperationException("the sweep could not be built: " + string.Join("; ", made.Errors));
        var layer = MeshUvs.None.WithFaces(uvs.Select((p, f) => KeyValuePair.Create(f, (IReadOnlyList<Vector2>?)p)));
        return GeneratorSupport.WithSeamedUvs(mesh, layer, loops);
    }
}
