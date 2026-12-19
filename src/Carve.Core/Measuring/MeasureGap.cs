using System.Numerics;
using Carve.Core.Baking;

namespace Carve.Core.Measuring;

/// <summary>
/// Gap along an axis, gap to the ground and overlap between placed parts (M-11, T-336), on <see cref="Measure"/>'s placed parts
/// and their trees. Surfaces touch rather than cross within <see cref="Contact"/> (1e-6 m), so coplanar or edge-only contact is
/// never a crossing.
/// </summary>
public static partial class Measure
{
    /// <summary>Surfaces cross only where one pierces the other by more than this, in metres (M-11, after M-9's ruling).</summary>
    public const float Contact = 1e-6f;

    private const int ListedPairs = 20;

    /// <summary><see cref="Gap(Model, string, string, Vector3)"/> along one of <c>+x -x +y -y +z -z</c>.</summary>
    public static PartGap? Gap(Model model, string a, string b, string axis) => Gap(model, a, b, Direction(axis));

    /// <summary>The unit vector of a signed axis, one of <c>+x -x +y -y +z -z</c> (gap's, and rests_on's).</summary>
    internal static Vector3 Direction(string axis) => axis switch
    {
        "+x" => Vector3.UnitX, "-x" => -Vector3.UnitX,
        "+y" => Vector3.UnitY, "-y" => -Vector3.UnitY,
        "+z" => Vector3.UnitZ, "-z" => -Vector3.UnitZ,
        _ => throw new ArgumentException($"axis: '{axis}' is not one of +x -x +y -y +z -z; give one of those or a vector", nameof(axis)),
    };

    /// <summary>
    /// How far part <paramref name="a"/> moves along <paramref name="axis"/> (normalised here; a zero vector is refused) before it
    /// touches part <paramref name="b"/>: the least s &gt;= 0 at which they touch, worked exactly over A's corners cast at B, B's
    /// corners cast back at A and every edge pair swept, pruned by the two trees. 0 when they touch now (in whichever direction).
    /// When they already cross (a face pair crosses, or a point of one lies strictly inside the other where that one is closed),
    /// it is negative: A is moved back past B, swept forward to its first touch, and the distance back is subtracted, so it is how
    /// far A must move against the axis until it no longer meets B. Null when A moving along the axis never meets B.
    /// </summary>
    public static PartGap? Gap(Model model, string a, string b, Vector3 axis)
    {
        ArgumentNullException.ThrowIfNull(model);
        var (pa, pb) = Pair(model, a, b);
        if (!Finite(axis) || axis == Vector3.Zero)
            throw new ArgumentException($"axis: {Show(axis)} has no direction; give a vector that is not zero", nameof(axis));
        return Gap(pa, pb, Vector3.Normalize(axis));
    }

    /// <summary>
    /// <see cref="Gap(Model, string, string, Vector3)"/> between two placed parts, along the unit axis <paramref name="d"/>. With
    /// <paramref name="resting"/> (rests_on's, RV-162) only B's faces facing against the axis are met and touching now counts only
    /// as the sweep finds it, so A beside or under B is not resting on it.
    /// </summary>
    internal static PartGap? Gap(Placed pa, Placed pb, Vector3 d, bool resting = false)
    {
        var start = 0f;
        if (Crosses(pa, pb))
        {
            // Back by more than both extents along the axis, A lies wholly behind B, so nothing crosses there.
            var (_, aHi) = Extent(pa, d);
            var (bLo, _) = Extent(pb, d);
            start = -(aHi - bLo + 1);
        }
        var swept = Sweep(pa, pb, d, start, resting);
        // Touching now is 0 in any direction (RV-161, the filter's ruling): sliding along a shared plane meets no ray or edge pair.
        if (!resting && start == 0 && !(swept?.S <= Contact) && Between(pa, pb, Contact) is { } now) return new PartGap(0, now.A, now.B);
        if (swept is not { } hit) return null;
        var gap = start + hit.S;
        if (start == 0) gap = MathF.Max(gap, 0); // a touch within the contact tolerance behind is a touch
        return new PartGap(gap,
            new SurfacePoint(pa.Name, pa.Index.OwnerOf(hit.A).Face, hit.Point - d * gap),
            new SurfacePoint(pb.Name, pb.Index.OwnerOf(hit.B).Face, hit.Point));
    }

    /// <summary>The height of part <paramref name="a"/>'s lowest placed vertex above the ground, the plane y = 0 (negative below it).</summary>
    public static float GapToGround(Model model, string a)
    {
        ArgumentNullException.ThrowIfNull(model);
        return Points(Operand(model, a, nameof(a))).Min(p => p.Y);
    }

    /// <summary>
    /// Whether parts <paramref name="a"/> and <paramref name="b"/> cross or one lies inside the other. Crossing face pairs are found
    /// by triangle against triangle, pruned by the two trees, on any mesh; touching is not crossing. Inside is tested only where
    /// the would-be container is closed (every edge shared by two faces running opposite ways), by ray parity
    /// of the other's vertices and triangle centres, a point on the container's surface (within 1e-6 m) deciding nothing; with no
    /// crossing pair and no point strictly outside, the part is inside. An open container gives null (not tested), never false.
    /// The parts cross (<see cref="PartOverlap.Crosses"/>) when a face pair crosses or a vertex or triangle centre of one lies
    /// strictly inside the other where that one is closed (the person's ruling, 2026-12-17), as <see cref="Gap(Model, string, string, Vector3)"/>
    /// counts it: a cube sunk into one of the same footprint crosses it though no face pierces another.
    /// </summary>
    public static PartOverlap Overlap(Model model, string a, string b)
    {
        ArgumentNullException.ThrowIfNull(model);
        var (pa, pb) = Pair(model, a, b);
        return Overlap(pa, pb);
    }

    /// <summary><see cref="Overlap(Model, string, string)"/> between two placed parts.</summary>
    internal static PartOverlap Overlap(Placed pa, Placed pb)
    {
        var pairs = Crossings(pa, pb, false).OrderBy(c => c.A.Face).ThenBy(c => c.B.Face).ToList();
        var deepest = pairs.Count == 0 ? null : pairs.MaxBy(c => c.Depth);
        var aSides = Closed(pb) ? Sides(pa, pb).ToList() : null;
        var bSides = Closed(pa) ? Sides(pb, pa).ToList() : null;
        bool? aInB = aSides is null ? null : pairs.Count == 0 && aSides.All(s => s >= 0);
        bool? bInA = bSides is null ? null : pairs.Count == 0 && bSides.All(s => s >= 0);
        var crosses = pairs.Count > 0 || aSides?.Any(s => s > 0) == true || bSides?.Any(s => s > 0) == true;
        return new PartOverlap(pairs.Count, pairs.Take(ListedPairs).ToList(), deepest, aInB, bInA, crosses);
    }

    private static (Placed A, Placed B) Pair(Model model, string a, string b)
    {
        var first = Operand(model, a, nameof(a));
        if (model.FindPart(b) is null) throw Unknown(model, nameof(b), b);
        if (b == a) throw new ArgumentException($"b: '{b}' is a as well; a distance is between two different parts", nameof(b));
        return (first, Operand(model, b, nameof(b)));
    }

    internal static IEnumerable<Vector3> Points(Placed p)
    {
        for (var t = 0; t < p.Index.Triangles; t++)
        {
            var (a, b, c) = p.Index.Corners(t);
            yield return a;
            yield return b;
            yield return c;
        }
    }

    private static (float Lo, float Hi) Extent(Placed p, Vector3 d)
    {
        var lo = float.PositiveInfinity;
        var hi = float.NegativeInfinity;
        foreach (var v in Points(p))
        {
            var x = Vector3.Dot(v, d);
            (lo, hi) = (MathF.Min(lo, x), MathF.Max(hi, x));
        }
        return (lo, hi);
    }

    // ---- Gap -----------------------------------------------------------------------------------------------------------

    /// <summary>
    /// A, started at <paramref name="start"/> along <paramref name="d"/>, swept on: the least s &gt;= -<see cref="Contact"/> past
    /// the start at which a triangle of A touches one of B (with <paramref name="facing"/>, one whose normal faces against
    /// <paramref name="d"/>), the two triangles and the point on B; null when none does.
    /// </summary>
    private static (float S, int A, int B, Vector3 Point)? Sweep(Placed a, Placed b, Vector3 d, float start, bool facing = false)
    {
        var offset = d * start;
        var best = float.PositiveInfinity;
        (float S, int A, int B, Vector3 Point)? found = null;
        var stack = new Stack<(int A, int B)>();
        stack.Push((0, 0));
        while (stack.Count > 0)
        {
            var (na, nb) = stack.Pop();
            var (lo, hi) = SweptBoxes(a.Index.BoundsOf(na), offset, b.Index.BoundsOf(nb), d);
            if (lo > hi || hi < -Contact || lo >= best) continue;
            var leafA = a.Index.IsLeaf(na);
            var leafB = b.Index.IsLeaf(nb);
            if (leafA && leafB)
            {
                foreach (var ta in a.Index.TrianglesOf(na))
                {
                    var (a0, a1, a2) = a.Index.Corners(ta);
                    foreach (var tb in b.Index.TrianglesOf(nb))
                    {
                        var (b0, b1, b2) = b.Index.Corners(tb);
                        if (facing && !(Vector3.Dot(Vector3.Cross(b1 - b0, b2 - b0), d) < 0)) continue;
                        if (Touch(a0 + offset, a1 + offset, a2 + offset, b0, b1, b2, d) is not { } t || t.S >= best) continue;
                        best = t.S;
                        found = (t.S, ta, tb, t.Point);
                    }
                }
                continue;
            }
            // The child pair that meets sooner is walked first, so the first touch found prunes the rest.
            var (left, right) = Split(a, b, na, nb, leafA, leafB);
            var soonLeft = SweptBoxes(a.Index.BoundsOf(left.A), offset, b.Index.BoundsOf(left.B), d).Lo;
            var soonRight = SweptBoxes(a.Index.BoundsOf(right.A), offset, b.Index.BoundsOf(right.B), d).Lo;
            if (soonLeft <= soonRight) { stack.Push(right); stack.Push(left); }
            else { stack.Push(left); stack.Push(right); }
        }
        return found;
    }

    /// <summary>The s for which box <paramref name="a"/> moved by offset + s d overlaps box <paramref name="b"/> (empty when Lo &gt; Hi).</summary>
    private static (float Lo, float Hi) SweptBoxes((Vector3 Min, Vector3 Max) a, Vector3 offset, (Vector3 Min, Vector3 Max) b, Vector3 d)
    {
        const float pad = 1e-5f;
        float lo = float.NegativeInfinity, hi = float.PositiveInfinity;
        for (var i = 0; i < 3; i++)
        {
            float aMin = a.Min[i] + offset[i] - pad, aMax = a.Max[i] + offset[i] + pad;
            if (d[i] == 0)
            {
                if (aMin > b.Max[i] || aMax < b.Min[i]) return (1, 0);
                continue;
            }
            float t1 = (b.Min[i] - aMax) / d[i], t2 = (b.Max[i] - aMin) / d[i];
            lo = MathF.Max(lo, MathF.Min(t1, t2));
            hi = MathF.Min(hi, MathF.Max(t1, t2));
        }
        return (lo, hi);
    }

    /// <summary>
    /// The least s &gt;= -<see cref="Contact"/> at which triangle A moved by s d touches triangle B, and the point on B: each corner
    /// of A cast along d at B, each corner of B cast against d at A, and each edge pair swept (which alone finds edge on edge).
    /// </summary>
    private static (float S, Vector3 Point)? Touch(Vector3 a0, Vector3 a1, Vector3 a2, Vector3 b0, Vector3 b1, Vector3 b2, Vector3 d)
    {
        ReadOnlySpan<Vector3> a = [a0, a1, a2];
        ReadOnlySpan<Vector3> b = [b0, b1, b2];
        (float S, Vector3 Point)? best = null;
        void Keep(float s, Vector3 point)
        {
            if (s >= -Contact && (best is null || s < best.Value.S)) best = (s, point);
        }
        for (var i = 0; i < 3; i++)
        {
            if (Along(a[i], d, b0, b1, b2) is { } s) Keep(s, a[i] + d * s);
            if (Along(b[i], -d, a0, a1, a2) is { } r) Keep(r, b[i]);
        }
        for (var i = 0; i < 3; i++)
            for (var j = 0; j < 3; j++)
            {
                Vector3 p = a[i], ea = a[(i + 1) % 3] - p, q = b[j], eb = b[(j + 1) % 3] - q;
                // p + u ea + s d = q + w eb, solved by Cramer's rule; edges parallel to each other or to d are met by the corners.
                var det = Triple(ea, -eb, d);
                if (MathF.Abs(det) <= 1e-12f * ea.Length() * eb.Length()) continue;
                var r = q - p;
                float u = Triple(r, -eb, d) / det, w = Triple(ea, r, d) / det;
                if (u < -1e-6f || u > 1 + 1e-6f || w < -1e-6f || w > 1 + 1e-6f) continue;
                Keep(Triple(ea, -eb, r) / det, q + eb * w);
            }
        return best;
    }

    private static float Triple(Vector3 x, Vector3 y, Vector3 z) => Vector3.Dot(x, Vector3.Cross(y, z));

    /// <summary>Where the line from <paramref name="origin"/> along <paramref name="d"/> meets the triangle, at any signed distance, edges included; null when it does not or runs parallel.</summary>
    private static float? Along(Vector3 origin, Vector3 d, Vector3 t0, Vector3 t1, Vector3 t2)
    {
        Vector3 e1 = t1 - t0, e2 = t2 - t0;
        var p = Vector3.Cross(d, e2);
        var det = Vector3.Dot(e1, p);
        if (MathF.Abs(det) <= 1e-12f * e1.Length() * e2.Length()) return null;
        var s = origin - t0;
        var u = Vector3.Dot(s, p) / det;
        var q = Vector3.Cross(s, e1);
        var v = Vector3.Dot(d, q) / det;
        if (u < -1e-6f || v < -1e-6f || u + v > 1 + 1e-6f) return null;
        return Vector3.Dot(e2, q) / det;
    }

    // ---- Overlap -------------------------------------------------------------------------------------------------------

    /// <summary>True when A and B already cross: a face pair crosses, or a point of one lies strictly inside the other, closed.</summary>
    private static bool Crosses(Placed a, Placed b) =>
        Crossings(a, b, true).Count > 0
        || (Closed(b) && Sides(a, b).Any(s => s > 0))
        || (Closed(a) && Sides(b, a).Any(s => s > 0));

    /// <summary>The crossing face pairs of A and B, the deepest triangle pair kept for each; the first only when <paramref name="first"/>.</summary>
    private static List<Crossing> Crossings(Placed a, Placed b, bool first)
    {
        var faces = new Dictionary<(int, int), Crossing>();
        var stack = new Stack<(int A, int B)>();
        stack.Push((0, 0));
        while (stack.Count > 0 && !(first && faces.Count > 0))
        {
            var (na, nb) = stack.Pop();
            if (BoxGap(a.Index.BoundsOf(na), b.Index.BoundsOf(nb)) > Contact * Contact) continue;
            var leafA = a.Index.IsLeaf(na);
            var leafB = b.Index.IsLeaf(nb);
            if (leafA && leafB)
            {
                foreach (var ta in a.Index.TrianglesOf(na))
                {
                    var (a0, a1, a2) = a.Index.Corners(ta);
                    foreach (var tb in b.Index.TrianglesOf(nb))
                    {
                        var (b0, b1, b2) = b.Index.Corners(tb);
                        if (Cross(a0, a1, a2, b0, b1, b2) is not { } c) continue;
                        var key = (a.Index.OwnerOf(ta).Face, b.Index.OwnerOf(tb).Face);
                        if (faces.TryGetValue(key, out var kept) && kept.Depth >= c.Depth) continue;
                        faces[key] = new Crossing(new SurfacePoint(a.Name, key.Item1, c.Point), new SurfacePoint(b.Name, key.Item2, c.Point), c.Depth);
                    }
                }
                continue;
            }
            var (left, right) = Split(a, b, na, nb, leafA, leafB);
            stack.Push(right);
            stack.Push(left);
        }
        return [.. faces.Values];
    }

    /// <summary>
    /// When the two triangles cross, by how much and where. They cross only when both measures are over <see cref="Contact"/>: how far
    /// each pierces the other's plane (<see cref="Reach"/>, the lesser of the two, reported as the depth), and the most any point of
    /// their intersection segment lies inside both, its least in-plane distance to their six edges (RV-161: the planes alone let
    /// faces meeting at a corner cross; RV-162: the segment alone lets a sub-micrometre tilt cross). The point is the segment's deepest.
    /// </summary>
    private static (float Depth, Vector3 Point)? Cross(Vector3 a0, Vector3 a1, Vector3 a2, Vector3 b0, Vector3 b1, Vector3 b2)
    {
        var reach = MathF.Min(Reach(a0, a1, a2, b0, b1, b2), Reach(b0, b1, b2, a0, a1, a2));
        if (!(reach > Contact)) return null;
        Vector3 na = Vector3.Cross(a1 - a0, a2 - a0), nb = Vector3.Cross(b1 - b0, b2 - b0), line = Vector3.Cross(na, nb);
        if (!(line.LengthSquared() > 1e-12f * na.LengthSquared() * nb.LengthSquared())) return null; // parallel, coplanar or no area
        if (Span(a0, a1, a2, b0, nb, line) is not { } sa || Span(b0, b1, b2, a0, na, line) is not { } sb) return null;
        var (lo, hi) = (sa.Lo.T >= sb.Lo.T ? sa.Lo.P : sb.Lo.P, sa.Hi.T <= sb.Hi.T ? sa.Hi.P : sb.Hi.P);
        if (MathF.Max(sa.Lo.T, sb.Lo.T) > MathF.Min(sa.Hi.T, sb.Hi.T)) return null;

        // Each edge's inward distance is linear along lo-hi, so their least is greatest at an end or where two of them meet.
        Span<float> from = stackalloc float[6], to = stackalloc float[6];
        Inward(a0, a1, a2, na, lo, hi, from[..3], to[..3]);
        Inward(b0, b1, b2, nb, lo, hi, from[3..], to[3..]);
        float Least(float t, ReadOnlySpan<float> f, ReadOnlySpan<float> g)
        {
            var least = float.PositiveInfinity;
            for (var k = 0; k < 6; k++) least = MathF.Min(least, f[k] + t * (g[k] - f[k]));
            return least;
        }
        var (depth, at) = (Least(0, from, to), 0f);
        if (Least(1, from, to) > depth) (depth, at) = (Least(1, from, to), 1);
        for (var i = 0; i < 6; i++)
            for (var j = i + 1; j < 6; j++)
            {
                var slope = (to[i] - from[i]) - (to[j] - from[j]);
                if (slope == 0) continue;
                var t = (from[j] - from[i]) / slope;
                if (t > 0 && t < 1 && Least(t, from, to) > depth) (depth, at) = (Least(t, from, to), t);
            }
        return depth > Contact ? (reach, lo + (hi - lo) * at) : null;
    }

    /// <summary>How far triangle (a0, a1, a2) reaches past the plane of (b0, b1, b2) on its shorter side; 0 when it stays on one side.</summary>
    private static float Reach(Vector3 a0, Vector3 a1, Vector3 a2, Vector3 b0, Vector3 b1, Vector3 b2)
    {
        var n = Vector3.Cross(b1 - b0, b2 - b0);
        if (n.LengthSquared() == 0) return 0;
        n = Vector3.Normalize(n);
        float d0 = Vector3.Dot(n, a0 - b0), d1 = Vector3.Dot(n, a1 - b0), d2 = Vector3.Dot(n, a2 - b0);
        return MathF.Max(0, MathF.Min(MathF.Max(d0, MathF.Max(d1, d2)), -MathF.Min(d0, MathF.Min(d1, d2))));
    }

    /// <summary>Where triangle (t0, t1, t2) meets the plane through <paramref name="p"/> with normal <paramref name="n"/>: its two ends along <paramref name="line"/>.</summary>
    private static ((float T, Vector3 P) Lo, (float T, Vector3 P) Hi)? Span(Vector3 t0, Vector3 t1, Vector3 t2, Vector3 p, Vector3 n, Vector3 line)
    {
        ReadOnlySpan<Vector3> v = [t0, t1, t2];
        Span<float> d = [Vector3.Dot(n, t0 - p), Vector3.Dot(n, t1 - p), Vector3.Dot(n, t2 - p)];
        (float T, Vector3 P)? lo = null, hi = null;
        void Add(Vector3 q)
        {
            var t = Vector3.Dot(q, line);
            if (lo is null || t < lo.Value.T) lo = (t, q);
            if (hi is null || t > hi.Value.T) hi = (t, q);
        }
        for (var i = 0; i < 3; i++)
        {
            var j = (i + 1) % 3;
            if (d[i] == 0) Add(v[i]);
            if ((d[i] < 0 && d[j] > 0) || (d[i] > 0 && d[j] < 0)) Add(v[i] + (v[j] - v[i]) * (d[i] / (d[i] - d[j])));
        }
        return lo is null ? null : (lo.Value, hi!.Value);
    }

    /// <summary>The in-plane distance inside each edge of triangle (t0, t1, t2), normal <paramref name="n"/>, at <paramref name="lo"/> and at <paramref name="hi"/>.</summary>
    private static void Inward(Vector3 t0, Vector3 t1, Vector3 t2, Vector3 n, Vector3 lo, Vector3 hi, Span<float> from, Span<float> to)
    {
        ReadOnlySpan<Vector3> v = [t0, t1, t2];
        for (var i = 0; i < 3; i++)
        {
            Vector3 corner = v[i], m = Vector3.Normalize(Vector3.Cross(n, v[(i + 1) % 3] - corner));
            if (Vector3.Dot(m, v[(i + 2) % 3] - corner) < 0) m = -m;
            from[i] = Vector3.Dot(lo - corner, m);
            to[i] = Vector3.Dot(hi - corner, m);
        }
    }

    /// <summary>Closed: it has edges, and every edge is shared by exactly two faces running opposite ways.</summary>
    private static bool Closed(Placed p) => p.Mesh.Topology.Edges is { Count: > 0 } edges && edges.All(e => e.IsManifold);

    /// <summary>
    /// Each vertex and triangle centre of <paramref name="part"/> against closed <paramref name="container"/>: 1 strictly inside,
    /// -1 strictly outside, 0 on its surface (within <see cref="Contact"/>), inside by ray parity. Pruned by the boxes and the
    /// container's tree (RV-161); boxes apart answer a single -1.
    /// </summary>
    private static IEnumerable<int> Sides(Placed part, Placed container)
    {
        if (part.Index.Triangles == 0) yield break;
        var (min, max) = container.Index.BoundsOf(0);
        (min, max) = (min - new Vector3(Contact), max + new Vector3(Contact));
        if (BoxGap(part.Index.BoundsOf(0), (min, max)) > 0)
        {
            yield return -1;
            yield break;
        }
        var samples = new HashSet<Vector3>(Points(part));
        for (var t = 0; t < part.Index.Triangles; t++)
        {
            var (a, b, c) = part.Index.Corners(t);
            samples.Add((a + b + c) / 3);
        }
        var nodes = new Stack<int>();
        var hits = new List<RayHit>();
        foreach (var p in samples)
        {
            if (Vector3.Clamp(p, min, max) != p) yield return -1;
            else if (OnSurface(container, p, nodes)) yield return 0;
            else yield return Inside(container, p, hits) ? 1 : -1;
        }
    }

    /// <summary>Whether <paramref name="p"/> lies within <see cref="Contact"/> of the container's surface, down its tree.</summary>
    private static bool OnSurface(Placed container, Vector3 p, Stack<int> nodes)
    {
        nodes.Clear();
        nodes.Push(0);
        while (nodes.Count > 0)
        {
            var node = nodes.Pop();
            var (min, max) = container.Index.BoundsOf(node);
            if (Vector3.DistanceSquared(p, Vector3.Clamp(p, min, max)) > Contact * Contact) continue;
            if (!container.Index.IsLeaf(node))
            {
                var (left, right) = container.Index.Children(node);
                nodes.Push(right);
                nodes.Push(left);
                continue;
            }
            foreach (var t in container.Index.TrianglesOf(node))
            {
                var (a, b, c) = container.Index.Corners(t);
                if (Vector3.DistanceSquared(p, OnTriangle(p, a, b, c)) <= Contact * Contact) return true;
            }
        }
        return false;
    }

    // Three skewed directions; a ray grazing an edge or corner miscounts, and the other two outvote it.
    private static readonly Vector3[] Rays =
    [
        Vector3.Normalize(new(0.5377f, 0.8326f, 0.1324f)),
        Vector3.Normalize(new(-0.3124f, 0.2271f, 0.9224f)),
        Vector3.Normalize(new(0.7071f, -0.5213f, -0.4778f)),
    ];

    /// <summary>
    /// Whether <paramref name="p"/>, off the surface, is inside the closed container: an odd count of crossings along a ray, by
    /// the majority of <see cref="Rays"/>. shortcut: parity, not the winding number, so a mesh of overlapping closed shells reads
    /// their shared space as outside; upgrade to a tree-based fast winding number if such parts turn up.
    /// </summary>
    private static bool Inside(Placed container, Vector3 p, List<RayHit> hits)
    {
        var odd = 0;
        for (var i = 0; i < Rays.Length; i++)
        {
            hits.Clear();
            container.Index.CastAll(p, Rays[i], float.PositiveInfinity, hits);
            if (hits.Count % 2 == 1) odd++;
            if (odd == 2 || i + 1 - odd == 2) break;
        }
        return odd >= 2;
    }
}
