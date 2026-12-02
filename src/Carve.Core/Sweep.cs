using System.Globalization;
using System.Numerics;

namespace Carve.Core;

/// <summary>
/// T-286: a flat outline carried along a path. Along each segment the outline's x axis is the side vector (tangent x up) and its y axis
/// is side x tangent; at a corner the outline is mitred (set on the bisecting plane, stretched across it) so the piece keeps its
/// thickness. An open path is capped at both ends with single faces, a closed one joins its last point to its first. Outward or inward
/// (for an interior mesh), closed either way. UVs are part-local metres, never mirrored: u round the outline, v along the path's centreline.
/// Faces: the sides segment by segment, each outline edge in turn (the quad from ring a to ring b), then, on an open path, the start cap and the end cap.
/// Vertices: ring r (the outline's points in order) at path point r, so id = r * outline.Count + j.
/// </summary>
public static class Sweep
{
    public const int MaxPathPoints = 1024;
    public const float MaxTurnDegrees = 135;

    private static string F(float x) => x.ToString(CultureInfo.InvariantCulture);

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
        if (k >= 3 && outline.All(Finite)) OutlineShape(outline, errors);

        var m = path.Count;
        var least = closed ? 3 : 2;
        if (m > MaxPathPoints) errors.Add($"path: {m} points; at most {MaxPathPoints}");
        else if (m < least) errors.Add($"path: {m} points; at least {least}{(closed ? " when closed" : "")}");
        var pathOk = m >= least && m <= MaxPathPoints;
        for (var i = 0; pathOk && i < m; i++)
            if (!Finite(path[i])) { errors.Add($"path[{i}]: x, y and z must be finite"); pathOk = false; }
        for (var i = 0; pathOk && i < (closed ? m : m - 1); i++)
            if (path[i] == path[(i + 1) % m]) { errors.Add($"path[{(i + 1) % m}]: repeats path[{i}]"); pathOk = false; }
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
        return errors;
    }

    private static Vector3[] Tangents(IReadOnlyList<Vector3> path, bool closed) =>
        [.. Enumerable.Range(0, closed ? path.Count : path.Count - 1).Select(i => Vector3.Normalize(path[(i + 1) % path.Count] - path[i]))];

    private static void OutlineShape(IReadOnlyList<Vector2> o, List<string> errors)
    {
        var k = o.Count;
        for (var i = 0; i < k; i++)
            if (o[i] == o[(i + 1) % k]) { errors.Add($"outline[{(i + 1) % k}]: repeats outline[{i}]"); return; }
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
        var s = t.Select(d => Vector3.Normalize(Vector3.Cross(d, u))).ToArray();
        var n = t.Select((d, i) => Vector3.Cross(s[i], d)).ToArray();
        Vector3 Offset(int seg, Vector2 p) => p.X * s[seg] + p.Y * n[seg];

        // Ring r's point: an end of an open path sits square on its one segment; any other corner is on the bisecting plane,
        // where each segment's offset line is slid to the plane (the two meet there on a planar bend) and the two are averaged.
        Vector3 Place(int r, Vector2 p)
        {
            if (!closed && r == 0) return path[0] + Offset(0, p);
            if (!closed && r == m - 1) return path[r] + Offset(m - 2, p);
            var (a, b) = ((r - 1 + t.Length) % t.Length, r);
            var plane = Vector3.Normalize(t[a] + t[b]);
            Vector3 Slid(int seg) { var d = Offset(seg, p); return path[r] + d - t[seg] * (Vector3.Dot(d, plane) / Vector3.Dot(t[seg], plane)); }
            return (Slid(a) + Slid(b)) / 2;
        }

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
                loops.Add([ra * k + j, ra * k + j2, rb * k + j2, rb * k + j]);
                uvs.Add([new(along[j], centre[i]), new(along[j + 1], centre[i]), new(along[j + 1], centre[i + 1]), new(along[j], centre[i + 1])]);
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
        // A cap is laid out in the outline's own metres: (x, -y) where its winding faces back along the path (the start of an outward sweep), (x, y) the other way.
        for (var f = sides; f < loops.Count; f++)
        {
            var flip = Vector3.Dot(VectorArea(loops[f]), f == sides ? t[0] : t[^1]) < 0 ? -1 : 1;
            uvs[f] = [.. loops[f].Select(v => new Vector2(outline[v % k].X, flip * outline[v % k].Y))];
        }

        var faces = loops.Select(loop => new Face(loop)).ToList();
        var made = PolygonMesh.Create(vertices, faces);
        if (made.Mesh is not { } mesh) throw new InvalidOperationException("the sweep could not be built: " + string.Join("; ", made.Errors));
        var layer = MeshUvs.None.WithFaces(uvs.Select((p, f) => KeyValuePair.Create(f, (IReadOnlyList<Vector2>?)p)));
        var seams = loops.SelectMany(loop => loop.Select((v, c) => (v, loop[(c + 1) % loop.Length])));
        return mesh.WithUvs(layer.WithSeams(seams.Select(e => e.v < e.Item2 ? e : (e.Item2, e.v)).Distinct(), true));
    }
}
