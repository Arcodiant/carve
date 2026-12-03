using System.Numerics;

namespace Carve.Core;

/// <summary>
/// T-285: a flat outline with holes in the z = 0 plane, pushed out to z = <c>depth</c>. The outline is normalised to run
/// counter-clockwise seen from +z and the holes clockwise (so the z = depth cap is wound outward); with <c>inward</c> every loop is
/// reversed (the caller marks the mesh interior). UVs are part-local metres, laid out as the glTF axes (u right, v down) see each face
/// from the side its winding faces, so none is mirrored. The vertex and face order is a public format (see the prism tool's help).
/// </summary>
public static class Prism
{
    public const int MaxPoints = 1024;

    /// <summary>Points and sizes within this fraction of the figure's own size count as equal or zero.</summary>
    private const float Relative = 1e-6f;

    private static string F(float x) => GeneratorSupport.F(x);

    /// <summary>Every reason the arguments are refused, each naming its argument; empty when the prism can be built.</summary>
    public static List<string> Problems(IReadOnlyList<Vector2> outline, IReadOnlyList<IReadOnlyList<Vector2>> holes, float depth)
    {
        var errors = new List<string>();
        if (!(depth > 0) || !float.IsFinite(depth)) errors.Add($"depth: {F(depth)} is not above 0");
        var total = outline.Count + holes.Sum(h => h.Count);
        if (total > MaxPoints) { errors.Add($"outline: {total} points in the outline and holes; at most {MaxPoints}"); return errors; }
        var loops = new List<(string Name, IReadOnlyList<Vector2> Points)> { ("outline", outline) };
        loops.AddRange(holes.Select((h, i) => ($"holes[{i}]", h)));
        foreach (var (name, p) in loops)
        {
            if (p.Count < 3) { errors.Add($"{name}: {p.Count} points; need at least 3"); continue; }
            if (p.Any(v => !float.IsFinite(v.X) || !float.IsFinite(v.Y))) { errors.Add($"{name}: every coordinate must be finite"); continue; }
            var near = Relative * Vector2.Distance(new(p.Min(v => v.X), p.Min(v => v.Y)), new(p.Max(v => v.X), p.Max(v => v.Y)));
            var repeat = Enumerable.Range(0, p.Count).Where(i => p.Take(i).Any(q => Vector2.Distance(q, p[i]) <= near)).Select(i => (int?)i).FirstOrDefault();
            if (repeat is { } r) errors.Add($"{name}: point {r} {Show(p[r])} repeats an earlier point (to within a millionth of the loop's size)");
            else if (p.All(v => Orient(p[0], p[1], v) == 0)) errors.Add($"{name}: the points are all on one line");
            else if (Crossing(p) is var (a, b)) errors.Add($"{name}: crosses itself at edges {a} and {b}");
        }
        if (errors.Count > 0) return errors;
        var size = Vector2.Distance(new(outline.Min(v => v.X), outline.Min(v => v.Y)), new(outline.Max(v => v.X), outline.Max(v => v.Y)));
        if (depth <= Relative * size) { errors.Add($"depth: {F(depth)} is under a millionth of the outline's size {F(size)}"); return errors; }
        for (var i = 0; i < holes.Count; i++)
        {
            var h = holes[i];
            if (Meet(outline, h)) errors.Add($"holes[{i}]: touches or crosses the outline; a hole must be strictly inside it");
            else if (!Inside(outline, h[0])) errors.Add($"holes[{i}]: is not inside the outline");
            for (var j = 0; j < i; j++)
                if (Meet(holes[j], h) || Inside(holes[j], h[0]) || Inside(h, holes[j][0])) errors.Add($"holes[{i}]: overlaps or touches holes[{j}]");
        }
        return errors;
    }

    private static string Show(Vector2 v) => $"[{F(v.X)}, {F(v.Y)}]";

    private static double Orient(Vector2 a, Vector2 b, Vector2 c) => ((double)b.X - a.X) * ((double)c.Y - a.Y) - ((double)b.Y - a.Y) * ((double)c.X - a.X);

    private static bool OnSegment(Vector2 a, Vector2 b, Vector2 p) => Math.Min(a.X, b.X) <= p.X && p.X <= Math.Max(a.X, b.X) && Math.Min(a.Y, b.Y) <= p.Y && p.Y <= Math.Max(a.Y, b.Y);

    /// <summary>Closed segments ab and cd share a point (touching counts).</summary>
    private static bool Hit(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
    {
        var (o1, o2, o3, o4) = (Orient(a, b, c), Orient(a, b, d), Orient(c, d, a), Orient(c, d, b));
        if (Math.Sign(o1) * Math.Sign(o2) < 0 && Math.Sign(o3) * Math.Sign(o4) < 0) return true;
        return (o1 == 0 && OnSegment(a, b, c)) || (o2 == 0 && OnSegment(a, b, d)) || (o3 == 0 && OnSegment(c, d, a)) || (o4 == 0 && OnSegment(c, d, b));
    }

    /// <summary>The first two edges of a loop that cross, touch (other than adjacent edges at their shared end) or fold back on each other.</summary>
    private static (int A, int B)? Crossing(IReadOnlyList<Vector2> p)
    {
        var n = p.Count;
        for (var i = 0; i < n; i++)
            for (var j = i + 1; j < n; j++)
            {
                var (a, b, c, d) = (p[i], p[(i + 1) % n], p[j], p[(j + 1) % n]);
                if (j == i + 1 || (i == 0 && j == n - 1))
                {
                    // Adjacent: they meet at one end; refuse only when they also overlap along a line (a spike).
                    var (shared, far1, far2) = j == i + 1 ? (b, a, d) : (a, b, c);
                    if (Orient(shared, far1, far2) == 0 && Vector2.Dot(far1 - shared, far2 - shared) > 0) return (i, j);
                }
                else if (Hit(a, b, c, d)) return (i, j);
            }
        return null;
    }

    private static bool Meet(IReadOnlyList<Vector2> p, IReadOnlyList<Vector2> q)
    {
        for (var i = 0; i < p.Count; i++)
            for (var j = 0; j < q.Count; j++)
                if (Hit(p[i], p[(i + 1) % p.Count], q[j], q[(j + 1) % q.Count])) return true;
        return false;
    }

    /// <summary>Even-odd test; the caller has ruled out the point lying on the loop.</summary>
    private static bool Inside(IReadOnlyList<Vector2> p, Vector2 at)
    {
        var inside = false;
        for (int i = 0, j = p.Count - 1; i < p.Count; j = i++)
            if ((p[i].Y > at.Y) != (p[j].Y > at.Y) && at.X < (double)p[i].X + ((double)at.Y - p[i].Y) * ((double)p[j].X - p[i].X) / ((double)p[j].Y - p[i].Y)) inside = !inside;
        return inside;
    }

    private static double Area(IReadOnlyList<Vector2> p) => Enumerable.Range(0, p.Count).Sum(i => (double)p[i].X * p[(i + 1) % p.Count].Y - (double)p[(i + 1) % p.Count].X * p[i].Y) / 2;

    /// <summary>
    /// The prism as a mesh with UVs and every edge a seam. Vertices: the outline's points at z = 0 then at z = depth (id + n), then each hole's the same way
    /// (the outline counter-clockwise, the holes clockwise seen from +z, so a loop given the other way is reversed). Faces: the z = depth cap, the z = 0 cap, then
    /// one side per edge of the outline and then of each hole, edge k running from point k to point k + 1. <paramref name="inward"/> reverses every face loop.
    /// Throws <see cref="ArgumentOutOfRangeException"/> with <see cref="Problems"/> when the arguments are refused.
    /// </summary>
    public static PolygonMesh Build(IReadOnlyList<Vector2> outline, IReadOnlyList<IReadOnlyList<Vector2>> holes, float depth, bool inward)
    {
        if (Problems(outline, holes, depth) is { Count: > 0 } bad) throw new ArgumentOutOfRangeException(null, string.Join("; ", bad));
        var loops = new List<Vector2[]> { Area(outline) > 0 ? [.. outline] : [.. outline.Reverse()] };
        loops.AddRange(holes.Select(h => Area(h) < 0 ? h.ToArray() : [.. h.Reverse()]));

        var vertices = new List<Vector3>();
        var start = new List<int>();
        foreach (var l in loops)
        {
            start.Add(vertices.Count);
            vertices.AddRange(l.Select(p => new Vector3(p.X, p.Y, 0)));
            vertices.AddRange(l.Select(p => new Vector3(p.X, p.Y, depth)));
        }

        // A face is its rings (the loop, then its holes), each corner a vertex and its UV seen from outside; Flip is the u the face's
        // mirror image seen from inside is measured from (u' = Flip - u).
        var faces = new List<(List<(int V, Vector2 Uv)[]> Rings, float Flip)>();
        (int, Vector2)[] Cap(int k, int z, bool reverse, float sign)
        {
            var ids = Enumerable.Range(0, loops[k].Length).Select(i => start[k] + z * loops[k].Length + i);
            return [.. (reverse ? ids.Reverse() : ids).Select(v => (v, new Vector2(sign * vertices[v].X, -vertices[v].Y)))];
        }
        faces.Add(([Cap(0, 1, false, 1), .. Enumerable.Range(1, holes.Count).Select(k => Cap(k, 1, false, 1))], 0));
        faces.Add(([Cap(0, 0, true, -1), .. Enumerable.Range(1, holes.Count).Select(k => Cap(k, 0, true, -1))], 0));
        for (var k = 0; k < loops.Count; k++)
        {
            var l = loops[k];
            var whole = Enumerable.Range(0, l.Length).Sum(i => Vector2.Distance(l[i], l[(i + 1) % l.Length]));
            float along = 0;
            for (var i = 0; i < l.Length; i++)
            {
                var j = (i + 1) % l.Length;
                var len = Vector2.Distance(l[i], l[j]);
                // a0, b0, b1, a1: outward for a counter-clockwise outline and for a clockwise hole alike.
                faces.Add(([[(start[k] + i, new(along, 0)), (start[k] + j, new(along + len, 0)), (start[k] + l.Length + j, new(along + len, -depth)), (start[k] + l.Length + i, new(along, -depth))]], whole));
                along += len;
            }
        }

        if (inward)
            for (var k = 0; k < faces.Count; k++)
            {
                var (rings, flip) = faces[k];
                faces[k] = ([.. rings.Select(r => r.Reverse().Select(c => (c.V, new Vector2(flip - c.Uv.X, c.Uv.Y))).ToArray())], flip);
            }

        var shaped = faces.Select(f => new Face(f.Rings[0].Select(c => c.V), f.Rings.Skip(1).Select(r => r.Select(c => c.V)))).ToList();
        var made = PolygonMesh.Create(vertices, shaped);
        if (made.Mesh is not { } mesh) throw new InvalidOperationException("the prism could not be built: " + string.Join("; ", made.Errors));
        var uv = MeshUvs.None.WithFaces(faces.Select((f, k) => KeyValuePair.Create(k, (IReadOnlyList<Vector2>?)f.Rings.SelectMany(r => r.Select(c => c.Uv)).ToArray())));
        return GeneratorSupport.WithSeamedUvs(mesh, uv, shaped.SelectMany(face => new[] { face.Loop }.Concat(face.Holes)));
    }
}
