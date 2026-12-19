using System.Globalization;
using System.Numerics;
using Carve.Core.Baking;

namespace Carve.Core.Measuring;

/// <summary>
/// Measuring between parts as the model places them (M-11, T-335): a ray through the model, the shortest distance between two
/// parts, and a part's clearance to its nearest neighbour. An operand is a part's name, its live geometry (<see cref="Model.Shown"/>)
/// placed by <see cref="Model.WorldTransform"/> (an instance is its source placed where the instance is); a model without a part
/// tree names its meshes, each at the identity. Never a kept level. Distances are absolute metres, surface to surface. A bad
/// argument throws an <see cref="ArgumentException"/> whose message starts with the argument's name.
/// </summary>
public static partial class Measure
{
    /// <summary>
    /// Every face the ray from <paramref name="origin"/> along <paramref name="direction"/> (normalised here; a zero vector is
    /// refused) meets at a distance over 0 and under <paramref name="reach"/>, nearest first (ties in part order, then face id),
    /// skipping the parts named in <paramref name="ignore"/>. Both sides of a face are met; <see cref="CastHit.Front"/> says which.
    /// A face met twice at one point (on the diagonal between its own triangles) is listed once.
    /// </summary>
    public static IReadOnlyList<CastHit> Ray(Model model, Vector3 origin, Vector3 direction, float reach, IReadOnlyList<string>? ignore = null)
    {
        ArgumentNullException.ThrowIfNull(model);
        if (!Finite(origin)) throw new ArgumentException($"origin: {Show(origin)} is not a finite point", nameof(origin));
        if (!Finite(direction) || direction == Vector3.Zero)
            throw new ArgumentException($"direction: {Show(direction)} has no direction; give a vector that is not zero", nameof(direction));
        if (!(reach > 0)) throw new ArgumentException($"reach: {Number(reach)} is not above 0", nameof(reach));
        var skip = new HashSet<string>(StringComparer.Ordinal);
        foreach (var name in ignore ?? [])
        {
            if (model.FindPart(name) is null) throw Unknown(model, "ignore", name);
            skip.Add(name);
        }

        var unit = Vector3.Normalize(direction);
        var placed = model.Occurrences().Where(o => !skip.Contains(o.Part.Name)).Select(Place).ToArray();
        var caster = new RayCaster([.. placed.Select(p => p.Mesh)]);
        var raw = new List<RayHit>();
        caster.CastAll(origin, unit, reach, raw);

        var hits = new List<CastHit>();
        foreach (var hit in raw.OrderBy(h => h.Distance).ThenBy(h => h.Mesh).ThenBy(h => h.Face).ThenBy(h => h.Triangle))
        {
            var part = placed[hit.Mesh];
            // The ray through the shared edge of one face's two triangles meets the face once.
            if (hits.Exists(h => h.Part == part.Name && h.Face == hit.Face && MathF.Abs(h.Distance - hit.Distance) <= 1e-6f)) continue;
            var (a, b, c) = caster.Corners(hit.Triangle);
            var normal = Vector3.Normalize(Vector3.Cross(b - a, c - a));
            hits.Add(new CastHit(part.Name, part.Source, hit.Face, hit.Distance, origin + unit * hit.Distance, normal, Vector3.Dot(normal, unit) < 0));
        }
        return hits;
    }

    /// <summary>
    /// The exact shortest distance between the placed surfaces of parts <paramref name="a"/> and <paramref name="b"/>, worked over
    /// their triangle pairs (vertex to triangle, edge to edge, and an edge through a triangle) and pruned by each part's tree; 0
    /// when they touch or cross. Of equally near pairs, the first the walk meets is given.
    /// </summary>
    public static PartDistance Distance(Model model, string a, string b)
    {
        ArgumentNullException.ThrowIfNull(model);
        var (first, second) = Pair(model, a, b);
        return Between(first, second, float.PositiveInfinity)!;
    }

    /// <summary>
    /// The nearest other part with geometry to <paramref name="a"/>, as <see cref="Distance"/> measures it (B names it), ties
    /// broken by part order (pre-order); null when there is no other part with geometry.
    /// </summary>
    public static PartDistance? Clearance(Model model, string a)
    {
        ArgumentNullException.ThrowIfNull(model);
        var part = Operand(model, a, nameof(a));
        PartDistance? best = null;
        foreach (var other in model.Occurrences())
        {
            if (other.Part.Name == a) continue;
            var placed = Place(other);
            if (placed.Index.Triangles == 0) continue;
            if (Between(part, placed, best?.Distance ?? float.PositiveInfinity) is { } found) best = found;
        }
        return best;
    }

    // ---- Placing and naming --------------------------------------------------------------------------------------------

    /// <summary>A part's live mesh placed in the model's space, and the tree over its triangles.</summary>
    internal sealed record Placed(string Name, string Source, PolygonMesh Mesh, RayCaster Index);

    // shortcut: every call places and indexes its parts afresh; a caller re-measuring after every edit (T-339) caches by mesh content.
    private static Placed Place(Model.Occurrence o)
    {
        var mesh = Model.Join([(o.Mesh, o.World)])!;
        return new Placed(o.Part.Name, o.Part.InstanceOf ?? o.Part.Name, mesh, new RayCaster([mesh]));
    }

    /// <summary>Part <paramref name="name"/> placed, or null when the model has no such part or it has no geometry (T-339).</summary>
    internal static Placed? Placement(Model model, string name)
    {
        if (model.FindPart(name) is null) return null;
        var occurrence = model.Occurrences().FirstOrDefault(o => o.Part.Name == name);
        var placed = occurrence.Part is null ? null : Place(occurrence);
        return placed is null || placed.Index.Triangles == 0 ? null : placed;
    }

    private static Placed Operand(Model model, string name, string argument)
    {
        if (model.FindPart(name) is null) throw Unknown(model, argument, name);
        return Placement(model, name) ?? throw new ArgumentException($"{argument}: part {name} has no geometry", argument);
    }

    private static ArgumentException Unknown(Model model, string argument, string? name) =>
        new($"{argument}: no part named '{name}'; the parts are {model.ListPartNames()}", argument);

    private static bool Finite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);

    private static string Number(float x) => x.ToString(CultureInfo.InvariantCulture);

    private static string Show(Vector3 v) => $"[{Number(v.X)}, {Number(v.Y)}, {Number(v.Z)}]";

    // ---- The closest pair ----------------------------------------------------------------------------------------------

    /// <summary>The closest pair between two placed parts if it is nearer than <paramref name="bound"/>, else null.</summary>
    internal static PartDistance? Between(Placed a, Placed b, float bound)
    {
        var best = bound * bound;
        int bestA = -1, bestB = -1;
        Vector3 pointA = default, pointB = default;
        var stack = new Stack<(int A, int B)>();
        stack.Push((0, 0));
        while (stack.Count > 0 && !(bestA >= 0 && best == 0))
        {
            var (na, nb) = stack.Pop();
            if (BoxGap(a.Index.BoundsOf(na), b.Index.BoundsOf(nb)) >= best) continue;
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
                        var (gap, pa, pb) = Triangles(a0, a1, a2, b0, b1, b2);
                        if (gap >= best) continue;
                        (best, bestA, bestB, pointA, pointB) = (gap, ta, tb, pa, pb);
                    }
                }
                continue;
            }

            // The nearer child pair is walked first.
            var (l, r) = Split(a, b, na, nb, leafA, leafB);
            var nearLeft = BoxGap(a.Index.BoundsOf(l.Item1), b.Index.BoundsOf(l.Item2));
            var nearRight = BoxGap(a.Index.BoundsOf(r.Item1), b.Index.BoundsOf(r.Item2));
            if (nearLeft <= nearRight) { stack.Push(r); stack.Push(l); }
            else { stack.Push(l); stack.Push(r); }
        }

        if (bestA < 0) return null;
        return new PartDistance(MathF.Sqrt(best),
            new SurfacePoint(a.Name, a.Index.OwnerOf(bestA).Face, pointA),
            new SurfacePoint(b.Name, b.Index.OwnerOf(bestB).Face, pointB));
    }

    /// <summary>The two child node pairs of (na, nb), splitting the side that is not a leaf, or the bigger box: left, then right.</summary>
    private static ((int A, int B) Left, (int A, int B) Right) Split(Placed a, Placed b, int na, int nb, bool leafA, bool leafB)
    {
        var splitB = leafA || (!leafB && Volume(b.Index.BoundsOf(nb)) > Volume(a.Index.BoundsOf(na)));
        var (left, right) = splitB ? b.Index.Children(nb) : a.Index.Children(na);
        return splitB ? ((na, left), (na, right)) : ((left, nb), (right, nb));
    }

    private static float BoxGap((Vector3 Min, Vector3 Max) a, (Vector3 Min, Vector3 Max) b)
    {
        var gap = Vector3.Max(Vector3.Zero, Vector3.Max(b.Min - a.Max, a.Min - b.Max));
        return gap.LengthSquared();
    }

    private static float Volume((Vector3 Min, Vector3 Max) box)
    {
        var size = box.Max - box.Min;
        return size.X * size.Y * size.Z + size.X + size.Y + size.Z;
    }

    /// <summary>
    /// The squared distance between triangles (a0, a1, a2) and (b0, b1, b2) and the nearest point on each: 0 at a crossing point
    /// when an edge of one passes through the other, else the least of each corner to the other triangle and each edge pair.
    /// </summary>
    internal static (float Squared, Vector3 A, Vector3 B) Triangles(Vector3 a0, Vector3 a1, Vector3 a2, Vector3 b0, Vector3 b1, Vector3 b2)
    {
        ReadOnlySpan<Vector3> a = [a0, a1, a2];
        ReadOnlySpan<Vector3> b = [b0, b1, b2];
        for (var i = 0; i < 3; i++)
        {
            if (Through(a[i], a[(i + 1) % 3], b0, b1, b2, out var p)) return (0, p, p);
            if (Through(b[i], b[(i + 1) % 3], a0, a1, a2, out p)) return (0, p, p);
        }

        var best = (Squared: float.PositiveInfinity, A: Vector3.Zero, B: Vector3.Zero);
        void Keep(Vector3 p, Vector3 q)
        {
            var d = Vector3.DistanceSquared(p, q);
            if (d < best.Squared) best = (d, p, q);
        }
        for (var i = 0; i < 3; i++)
        {
            Keep(a[i], OnTriangle(a[i], b0, b1, b2));
            Keep(OnTriangle(b[i], a0, a1, a2), b[i]);
        }
        for (var i = 0; i < 3; i++)
            for (var j = 0; j < 3; j++)
            {
                var (p, q) = OnSegments(a[i], a[(i + 1) % 3], b[j], b[(j + 1) % 3]);
                Keep(p, q);
            }
        return best;
    }

    /// <summary>True, with the point, when the segment from <paramref name="p"/> to <paramref name="q"/> passes through the triangle.</summary>
    private static bool Through(Vector3 p, Vector3 q, Vector3 t0, Vector3 t1, Vector3 t2, out Vector3 point)
    {
        point = default;
        var along = q - p;
        if (!RayCaster.Intersect(p, along, t0, t1 - t0, t2 - t0, out var t) || t > 1) return false;
        point = p + along * t;
        return true;
    }

    /// <summary>The point of triangle (a, b, c) nearest <paramref name="p"/> (Ericson, Real-Time Collision Detection, 5.1.5).</summary>
    private static Vector3 OnTriangle(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
    {
        Vector3 ab = b - a, ac = c - a, ap = p - a;
        float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap);
        if (d1 <= 0 && d2 <= 0) return a;
        var bp = p - b;
        float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp);
        if (d3 >= 0 && d4 <= d3) return b;
        var vc = d1 * d4 - d3 * d2;
        if (vc <= 0 && d1 >= 0 && d3 <= 0) return a + ab * (d1 / (d1 - d3));
        var cp = p - c;
        float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp);
        if (d6 >= 0 && d5 <= d6) return c;
        var vb = d5 * d2 - d1 * d6;
        if (vb <= 0 && d2 >= 0 && d6 <= 0) return a + ac * (d2 / (d2 - d6));
        var va = d3 * d6 - d5 * d4;
        if (va <= 0 && d4 - d3 >= 0 && d5 - d6 >= 0) return b + (c - b) * ((d4 - d3) / (d4 - d3 + (d5 - d6)));
        var sum = va + vb + vc;
        if (sum == 0) return a; // a triangle with no area: its corners and edges above have answered already
        return a + ab * (vb / sum) + ac * (vc / sum);
    }

    /// <summary>The nearest points of segments p1-q1 and p2-q2 (Ericson, Real-Time Collision Detection, 5.1.9).</summary>
    private static (Vector3, Vector3) OnSegments(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2)
    {
        Vector3 d1 = q1 - p1, d2 = q2 - p2, r = p1 - p2;
        float a = Vector3.Dot(d1, d1), e = Vector3.Dot(d2, d2), f = Vector3.Dot(d2, r);
        float s, t;
        if (a <= 1e-20f && e <= 1e-20f) return (p1, p2);
        if (a <= 1e-20f)
        {
            s = 0;
            t = Math.Clamp(f / e, 0, 1);
        }
        else
        {
            var c = Vector3.Dot(d1, r);
            if (e <= 1e-20f)
            {
                t = 0;
                s = Math.Clamp(-c / a, 0, 1);
            }
            else
            {
                var b = Vector3.Dot(d1, d2);
                var denom = a * e - b * b;
                s = denom > 0 ? Math.Clamp((b * f - c * e) / denom, 0, 1) : 0;
                t = (b * s + f) / e;
                if (t < 0) { t = 0; s = Math.Clamp(-c / a, 0, 1); }
                else if (t > 1) { t = 1; s = Math.Clamp((b - c) / a, 0, 1); }
            }
        }
        return (p1 + d1 * s, p2 + d2 * t);
    }
}
