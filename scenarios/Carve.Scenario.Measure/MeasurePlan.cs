using System.Numerics;
using System.Text.Json;
using Carve.Debug;

namespace Carve.Scenario.Measure;

/// <summary>
/// The numbers of the scenario, worked apart from the product: the parts' vertices as get_mesh gives them, placed by get_parts'
/// transforms (scale, then rotation, then translation, up the tree), and brute-force triangle code of its own (no product library).
/// Every expected number is a fact of that placed geometry: the wheel's inner face at z = 0.62 against the chassis side at 0.6 is
/// 0.02, the cab's underside on the chassis top is a gap of 0, a ray down x = 0.5 meets the cab top (1.4), then its underside and
/// the chassis top (both 0.8) and the chassis underside (0.4). CARVE_MEASURE_BREAK plants a wrong rule on this side to show each
/// check fails.
/// </summary>
internal sealed class MeasurePlan
{
    /// <summary>The Cab's lift of the Break stage, in metres.</summary>
    public static double Lift => Break == "lift-ignored" ? 0 : 0.05;

    public static readonly string? Break = Environment.GetEnvironmentVariable("CARVE_MEASURE_BREAK") is { Length: > 0 } b ? b : null;

    private const float Eps = 1e-6f;

    public sealed record Part(string Name, Vector3[] V, int[][] Faces)
    {
        public IEnumerable<(Vector3 A, Vector3 B, Vector3 C, int Face)> Triangles() =>
            Faces.Select((f, i) => (f, i)).Where(x => x.f.Length >= 3)
                .SelectMany(x => Enumerable.Range(1, x.f.Length - 2).Select(k => (V[x.f[0]], V[x.f[k]], V[x.f[k + 1]], x.i)));

        public Vector3 Normal(int face)
        {
            var f = Faces[face];
            var n = Vector3.Zero;
            for (var i = 0; i < f.Length; i++) n += Vector3.Cross(V[f[i]], V[f[(i + 1) % f.Length]]);
            return Vector3.Normalize(n);
        }
    }

    public Dictionary<string, Part> Parts { get; }

    private MeasurePlan(Dictionary<string, Part> parts) => Parts = parts;

    public static async Task<MeasurePlan> ReadAsync(ScenarioDriver d)
    {
        var list = (await Run.Ok(d, "get_parts", new { })).GetProperty("parts").EnumerateArray().ToArray();
        var local = new Dictionary<string, Matrix4x4>();
        Matrix4x4 World(JsonElement p)
        {
            var name = p.GetProperty("name").GetString()!;
            if (local.TryGetValue(name, out var m)) return m;
            var s = Vec(p.GetProperty("scale"));
            var q = p.GetProperty("rotation");
            var own = Matrix4x4.CreateScale(s) * Matrix4x4.CreateFromQuaternion(new Quaternion(q[0].GetSingle(), q[1].GetSingle(), q[2].GetSingle(), q[3].GetSingle()))
                * Matrix4x4.CreateTranslation(Vec(p.GetProperty("translation")));
            if (p.GetProperty("parent").GetString() is { } parent) own *= World(list.Single(x => x.GetProperty("name").GetString() == parent));
            return local[name] = own;
        }

        var meshes = new Dictionary<string, (Vector3[], int[][])>();
        var parts = new Dictionary<string, Part>();
        foreach (var p in list)
        {
            var name = p.GetProperty("name").GetString()!;
            var source = p.GetProperty("instance_of").GetString() ?? (p.GetProperty("geometry").GetBoolean() ? name : null);
            if (source is null) continue;
            if (!meshes.TryGetValue(source, out var mesh))
            {
                var g = await Run.Ok(d, "get_mesh", new { mesh = source });
                mesh = (g.GetProperty("vertices").EnumerateArray().Select(v => v.ValueKind == JsonValueKind.Null ? Vector3.Zero : Vec(v.GetProperty("at"))).ToArray(),
                    g.GetProperty("faces").EnumerateArray().Select(f => f.ValueKind == JsonValueKind.Null ? [] : f.GetProperty("vertices").EnumerateArray().Select(i => i.GetInt32()).ToArray()).ToArray());
                meshes[source] = mesh;
            }

            var w = World(p);
            parts[name] = new Part(name, [.. mesh.Item1.Select(v => Vector3.Transform(v, w))], mesh.Item2);
        }

        return new MeasurePlan(parts);
    }

    private static Vector3 Vec(JsonElement a) => new(a[0].GetSingle(), a[1].GetSingle(), a[2].GetSingle());

    /// <summary>This plan with <paramref name="part"/>'s vertices changed by <paramref name="by"/> (the scenario's own copy of an edit).</summary>
    public MeasurePlan With(string part, Func<Vector3, Vector3> by) =>
        new(Parts.ToDictionary(p => p.Key, p => p.Key == part ? p.Value with { V = [.. p.Value.V.Select(by)] } : p.Value));

    public MeasurePlan Raised(string part, double dy) => With(part, v => v + new Vector3(0, (float)dy, 0));

    /// <summary>The chassis widened along z by <paramref name="by"/> on each side: its faces at the extreme z move out.</summary>
    public MeasurePlan Widened(string part, double by)
    {
        var (lo, hi) = (Parts[part].V.Min(v => v.Z), Parts[part].V.Max(v => v.Z));
        return With(part, v => v.Z >= hi ? v + new Vector3(0, 0, (float)by) : v.Z <= lo ? v - new Vector3(0, 0, (float)by) : v);
    }

    // ----- distance -----

    public double? Distance(string a, string b) => Crossing(a, b) ? 0 : Distance(Parts[a], Parts[b]);

    private static double Distance(Part a, Part b)
    {
        var best = double.MaxValue;
        foreach (var t in a.Triangles())
            foreach (var u in b.Triangles())
            {
                var (ta, tb) = ((t.A, t.B, t.C), (u.A, u.B, u.C));
                foreach (var p in new[] { t.A, t.B, t.C }) best = Math.Min(best, Vector3.Distance(p, Closest(p, tb)));
                foreach (var p in new[] { u.A, u.B, u.C }) best = Math.Min(best, Vector3.Distance(p, Closest(p, ta)));
                foreach (var (p, q) in Edges(ta))
                    foreach (var (r, s) in Edges(tb)) best = Math.Min(best, SegmentDistance(p, q, r, s));
            }

        return best;
    }

    private static IEnumerable<(Vector3, Vector3)> Edges((Vector3 A, Vector3 B, Vector3 C) t) => [(t.A, t.B), (t.B, t.C), (t.C, t.A)];

    /// <summary>The closest point of a triangle to p (Ericson, Real-Time Collision Detection, 5.1.5).</summary>
    private static Vector3 Closest(Vector3 p, (Vector3 A, Vector3 B, Vector3 C) t)
    {
        var (a, b, c) = t;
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
        var denom = 1 / (va + vb + vc);
        return a + ab * (vb * denom) + ac * (vc * denom);
    }

    /// <summary>The distance between two segments, by sampling the closest approach in closed form (clamped).</summary>
    private static double SegmentDistance(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2)
    {
        Vector3 d1 = q1 - p1, d2 = q2 - p2, r = p1 - p2;
        float a = Vector3.Dot(d1, d1), e = Vector3.Dot(d2, d2), f = Vector3.Dot(d2, r);
        float s, t;
        if (a <= 1e-12f && e <= 1e-12f) return Vector3.Distance(p1, p2);
        if (a <= 1e-12f) { s = 0; t = Math.Clamp(f / e, 0, 1); }
        else
        {
            var c = Vector3.Dot(d1, r);
            if (e <= 1e-12f) { t = 0; s = Math.Clamp(-c / a, 0, 1); }
            else
            {
                var b = Vector3.Dot(d1, d2);
                var denom = a * e - b * b;
                s = denom > 1e-12f ? Math.Clamp((b * f - c * e) / denom, 0, 1) : 0;
                t = (b * s + f) / e;
                if (t < 0) { t = 0; s = Math.Clamp(-c / a, 0, 1); }
                else if (t > 1) { t = 1; s = Math.Clamp((b - c) / a, 0, 1); }
            }
        }

        return Vector3.Distance(p1 + d1 * s, p2 + d2 * t);
    }

    // ----- gap, ground gap, rays -----

    /// <summary>The distance a can travel along <paramref name="axis"/> before it touches b; null when it never does. Sign flipped under gap-sign.</summary>
    public double? Gap(string a, string b, Vector3 axis)
    {
        var best = double.MaxValue;
        foreach (var (from, to, dir) in new[] { (Parts[a], Parts[b], axis), (Parts[b], Parts[a], -axis) })
            foreach (var v in from.V)
                foreach (var t in to.Triangles())
                    if (Hit(v, dir, t.A, t.B, t.C) is { } h && h >= -Eps) best = Math.Min(best, Math.Max(h, 0));
        if (best == double.MaxValue) return null;
        return Break == "gap-sign" ? -best : best;
    }

    /// <summary>How far a lies above the ground y = 0: its lowest vertex.</summary>
    public double GroundGap(string a) => Parts[a].V.Min(v => v.Y);

    /// <summary>Möller-Trumbore, both sides of the triangle; the distance along <paramref name="d"/> (unit) or null.</summary>
    private static float? Hit(Vector3 o, Vector3 d, Vector3 a, Vector3 b, Vector3 c)
    {
        Vector3 e1 = b - a, e2 = c - a, p = Vector3.Cross(d, e2);
        var det = Vector3.Dot(e1, p);
        if (Math.Abs(det) < 1e-9f) return null;
        var s = o - a;
        var u = Vector3.Dot(s, p) / det;
        var q = Vector3.Cross(s, e1);
        var v = Vector3.Dot(d, q) / det;
        if (u < -Eps || v < -Eps || u + v > 1 + Eps) return null;
        return Vector3.Dot(e2, q) / det;
    }

    /// <summary>Every face a ray meets, nearest first (equal distances by part in tree order, then face), one per face.</summary>
    public List<(string Part, int Face, double Distance, bool Front)> Ray(Vector3 origin, Vector3 dir, params string[] ignore)
    {
        dir = Vector3.Normalize(dir);
        var hits = new Dictionary<(string, int), double>();
        foreach (var p in Parts.Values.Where(p => !ignore.Contains(p.Name)))
            foreach (var t in p.Triangles())
                if (Hit(origin, dir, t.A, t.B, t.C) is { } h && h >= 0)
                    hits[(p.Name, t.Face)] = Math.Min(hits.GetValueOrDefault((p.Name, t.Face), double.MaxValue), h);
        return [.. hits.Select(h => (h.Key.Item1, h.Key.Item2, h.Value, Vector3.Dot(Parts[h.Key.Item1].Normal(h.Key.Item2), dir) < 0))
            .OrderBy(h => Math.Round(h.Value, 4)).ThenBy(h => Parts.Keys.ToList().IndexOf(h.Item1)).ThenBy(h => h.Item2)];
    }

    // ----- crossing -----

    /// <summary>
    /// Whether a and b cross: an edge of one passes through a face of the other with its ends strictly (1e-6) on either side of the
    /// face's plane, or a vertex of one lies strictly inside the other (an odd count of a skew ray's hits). Contact is not crossing.
    /// Under contact-crosses the plan counts a touch (distance 0) as crossing too.
    /// </summary>
    public bool Crossing(string a, string b)
    {
        var (pa, pb) = (Parts[a], Parts[b]);
        if (Pierces(pa, pb) || Pierces(pb, pa) || Inside(pa, pb) || Inside(pb, pa)) return true;
        return Break == "contact-crosses" && Distance(pa, pb) < Eps;
    }

    private static bool Pierces(Part edges, Part faces)
    {
        foreach (var f in edges.Faces.Where(f => f.Length >= 3))
            for (var i = 0; i < f.Length; i++)
            {
                Vector3 p = edges.V[f[i]], q = edges.V[f[(i + 1) % f.Length]], d = q - p;
                var len = d.Length();
                if (len < Eps) continue;
                foreach (var t in faces.Triangles())
                {
                    var n = Vector3.Normalize(Vector3.Cross(t.B - t.A, t.C - t.A));
                    float da = Vector3.Dot(p - t.A, n), db = Vector3.Dot(q - t.A, n);
                    if (!((da > Eps && db < -Eps) || (da < -Eps && db > Eps))) continue;
                    if (Hit(p, d / len, t.A, t.B, t.C) is { } h && h > 0 && h < len) return true;
                }
            }

        return false;
    }

    private static bool Inside(Part a, Part b)
    {
        var closed = b.Faces.Where(f => f.Length >= 3).SelectMany(f => f.Select((v, i) => (Math.Min(v, f[(i + 1) % f.Length]), Math.Max(v, f[(i + 1) % f.Length]))))
            .GroupBy(e => e).All(g => g.Count() == 2);
        if (!closed) return false;
        var skew = Vector3.Normalize(new Vector3(1, 0.000731f, 0.000217f));
        foreach (var v in a.V.Distinct())
        {
            if (b.Triangles().Any(t => Vector3.Distance(v, Closest(v, (t.A, t.B, t.C))) <= Eps)) continue;
            if (b.Triangles().Count(t => Hit(v, skew, t.A, t.B, t.C) is { } h && h > 0) % 2 == 1) return true;
        }

        return false;
    }

    // ----- symmetry, centres, and whether each declared relationship holds -----

    /// <summary>The farthest a vertex lies from the mirror (across the plane axis = at) of its nearest partner, each way; mirror-plane mirrors across x instead.</summary>
    public double SymmetricWorst(string a, string b, int axis, float at)
    {
        if (Break == "mirror-plane") axis = 0;
        Vector3 Mirror(Vector3 v) => axis switch { 0 => new(2 * at - v.X, v.Y, v.Z), 1 => new(v.X, 2 * at - v.Y, v.Z), _ => new(v.X, v.Y, 2 * at - v.Z) };
        double OneWay(Part p, Part q) => p.V.Max(v => q.V.Min(w => Vector3.Distance(Mirror(v), w)));
        return Math.Max(OneWay(Parts[a], Parts[b]), OneWay(Parts[b], Parts[a]));
    }

    public double CentreZ(string a) => (Parts[a].V.Min(v => v.Z) + Parts[a].V.Max(v => v.Z)) / 2;

    /// <summary>The names of the six declared relationships (<see cref="Run.Declared"/>) that do not hold here, in declaration order; tolerance 0.001.</summary>
    public string[] BrokenNames()
    {
        const double tol = 0.001;
        var broken = new List<string>();
        bool Seat(string a, string on) => Gap(a, on, -Vector3.UnitY) is { } g && Math.Abs(g) <= tol;
        if (!Seat("Cab", "Chassis")) broken.Add("cab-seat");
        if (!Seat("Mast", "Chassis")) broken.Add("mast-seat");
        if (Math.Abs(GroundGap("Wheel_FL")) > tol) broken.Add("wheel-down");
        if (Math.Abs(CentreZ("Cab") - CentreZ("Chassis")) > tol) broken.Add("cab-centre");
        if (Crossing("Wheel_FL", "Chassis") || Distance("Wheel_FL", "Chassis") < 0.01 - tol) broken.Add("wheel-clear");
        if (SymmetricWorst("Wheel_FL", "Wheel_FR", 2, 0) > tol) broken.Add("front-pair");
        return [.. broken];
    }
}
