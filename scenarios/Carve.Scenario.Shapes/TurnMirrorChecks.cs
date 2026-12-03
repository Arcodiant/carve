using System.Numerics;
using Carve.Debug;
using Carve.Scenario.Cuts;
using Carve.Scenario.Shed;
using static Carve.Scenario.Cuts.CutsChecks;
using static Carve.Scenario.Shapes.ShapesChecks;
using static Carve.Scenario.Shed.Checks;
using Rgb = (int R, int G, int B);

namespace Carve.Scenario.Shapes;

/// <summary>The frame checks the turn and mirror stages share, all of them T-213's rules over <see cref="TurnMirrorPlan.Probes"/>.</summary>
internal static class TurnMirrorChecks
{
    private const int Size = 512;

    /// <summary>A shaded frame: the shared probe look (<see cref="CutsChecks.Look"/>) and, when <paramref name="seesColour"/>, a coloured face the eye must meet.</summary>
    public static void Shaded(ScenarioFrame frame, Vector3 direction, Solid solid, Dictionary<int, string> coloured, bool seesColour, string what, Func<Solid, (string Name, Vector3 At)[]>? probesOf = null)
    {
        CaptionHas(frame, Counts(solid));
        var camera = ShapesPlan.CameraOf(solid, ShapesPlan.Expected(direction), Size);
        var probes = Agreed(frame, solid, camera, (probesOf ?? TurnMirrorPlan.Probes)(solid));
        Look(frame, camera, solid, probes, ColourOf(coloured, solid, camera, Shades(frame, camera, solid, probes)), [], what);
        if (Coloured(frame, camera, Size, solid, probes, coloured) == 0 && seesColour)
        {
            Note($"{frame.Name}: no coloured face faces the eye");
        }
    }

    /// <summary>A wireframe frame: faces in <paramref name="orange"/> are the highlighted fill, the rest <see cref="Fill"/>; the shared line rule on the long facing edges (a stretch near a label is left out when <paramref name="labelled"/>).</summary>
    public static Camera Wireframe(ScenarioFrame frame, Vector3 direction, Solid solid, HashSet<int> orange, bool labelled, string what, Func<Solid, (string Name, Vector3 At)[]>? probesOf = null)
    {
        CaptionHas(frame, Counts(solid));
        CaptionHas(frame, "wireframe");
        var camera = ShapesPlan.CameraOf(solid, ShapesPlan.Expected(direction), Size);
        // A label is a dot and an id on a dark backing: probes and stretches within 24 px of one are left out, as T-213 leaves out the cylinder's.
        var labels = labelled ? solid.Faces.SelectMany(f => f.Loop).Distinct().Select(v => camera.Project(solid.Vertices[v])).ToArray() : [];
        bool Clear(Vector2 p) => labels.All(l => Vector2.Distance(l, p) > 24);
        var lines = solid.Edges().Select(e => (camera.Project(solid.Vertices[e.Lo]), camera.Project(solid.Vertices[e.Hi]))).ToArray();
        Look(frame, camera, solid, Agreed(frame, solid, camera, (probesOf ?? TurnMirrorPlan.Probes)(solid)).Where(p => Clear(camera.Project(p.At))).ToArray(), f => orange.Contains(f) ? Orange : Fill, lines, what);
        var used = solid.Faces.SelectMany(f => f.Loop).Distinct().Select(v => solid.Vertices[v]).ToArray();
        var toEye = camera.Eye - used.Aggregate(Vector3.Zero, (s, v) => s + v) / used.Length;
        foreach (var (lo, hi) in solid.FacingEdges(toEye))
        {
            var (a, b) = (solid.Vertices[lo], solid.Vertices[hi]);
            var (pa, pb) = (camera.Project(a), camera.Project(b));
            if (Vector2.Distance(pa, pb) < 24)
            {
                continue;
            }

            foreach (var (from, to) in new[] { (0.1f, 0.3f), (0.3f, 0.5f), (0.5f, 0.7f), (0.7f, 0.9f) })
            {
                var (start, end) = (camera.Project(Vector3.Lerp(a, b, from)), camera.Project(Vector3.Lerp(a, b, to)));
                if (!Clear(start) || !Clear(end))
                {
                    continue;
                }

                Present(frame, start, end, Edge, $"edge {lo}-{hi}, {from:0.0} to {to:0.0} along it");
                Holds(frame, start, end, false, $"edge {lo}-{hi}, {from:0.0} to {to:0.0} along it");
            }
        }

        return camera;
    }

    /// <summary>
    /// A highlighted vertex is a star whose +x arm is 2% of the bounds' radius (CrateLooks' rule): Orange along it. A vertex
    /// on a face the eye meets first (and not in <paramref name="seen"/>-less cases) that is not highlighted has no orange there.
    /// </summary>
    public static int Stars(ScenarioFrame frame, Camera camera, Solid solid, IEnumerable<int> highlighted, bool others)
    {
        var live = solid.Faces.SelectMany(f => f.Loop).Distinct().ToArray();
        var radius = (live.Select(v => solid.Vertices[v]).Aggregate(Vector3.Max) - live.Select(v => solid.Vertices[v]).Aggregate(Vector3.Min)).Length() / 2;
        var arm = 0.02f * radius;
        var mark = highlighted.ToHashSet();
        var checkedStars = 0;
        foreach (var v in live)
        {
            var p = solid.Vertices[v];
            // Seen when a point a little inside some face that holds the vertex is the first thing its ray meets: the corner itself is on the edge of every face there.
            var seen = Enumerable.Range(0, solid.Faces.Length).Any(f =>
            {
                var loop = solid.Faces[f].Loop;
                if (solid.IsDeleted(f) || !loop.Contains(v)) return false;
                var inside = p + (loop.Aggregate(Vector3.Zero, (sum, w) => sum + solid.Vertices[w]) / loop.Length - p) * 0.05f;
                return solid.FirstHit(camera.Eye, inside - camera.Eye) == f;
            });
            if (!seen || (!others && !mark.Contains(v)))
            {
                continue;
            }

            var (from, to) = (camera.Project(p + Vector3.UnitX * arm * 0.3f), camera.Project(p + Vector3.UnitX * arm * 0.9f));
            if (mark.Contains(v))
            {
                checkedStars++;
                Holds(frame, from, to, true, $"vertex {v}'s star, +x arm");
            }
            else
            {
                Holds(frame, from, to, false, $"vertex {v} is not highlighted, its +x arm");
            }
        }

        return checkedStars;
    }

    /// <summary>
    /// A turned arm's side quads are not flat, and the renderer draws each as one of its two triangle pairs. As the Cuts scenario's
    /// displace stage does, a probe is kept only where the nine pixels round it (Seen's stencil) show the same first face with
    /// both splits of every quad, and that face is the one the flat ray test names; the strip near a diagonal is left out.
    /// Reports how many probes that removed, and how many sure probes are on twisted quads.
    /// </summary>
    public static (string Name, Vector3 At)[] Agreed(ScenarioFrame frame, Solid solid, Camera camera, (string Name, Vector3 At)[] probes)
    {
        var twisted = Enumerable.Range(0, solid.Faces.Length).Where(f => !solid.IsDeleted(f) && solid.Faces[f].Loop.Length == 4 && Twisted(solid, f)).ToHashSet();
        if (twisted.Count == 0)
        {
            return probes;
        }

        var kept = probes.Where(p => Agree(solid, camera, p.At)).ToArray();
        var onTwisted = kept.Count(p => p.Name.StartsWith("face ") && twisted.Contains(int.Parse(p.Name[5..])) && SeenAt(solid, camera, p.At) == int.Parse(p.Name[5..]));
        Console.Error.WriteLine($"AGREED {frame.Name}: {probes.Length - kept.Length} of {probes.Length} probes removed, {onTwisted} sure on twisted quads {string.Join(",", twisted)}");
        if (onTwisted == 0)
        {
            Note($"{frame.Name}: no probe is surely on a twisted quad ({string.Join(", ", twisted)})");
        }

        return kept;
    }

    private static int SeenAt(Solid solid, Camera camera, Vector3 at)
    {
        var (x, y) = camera.Pixel(at);
        return solid.Seen(camera, Size, x, y);
    }

    private static bool Twisted(Solid solid, int f)
    {
        var (n, loop) = (solid.Normal(f), solid.Faces[f].Loop);
        return loop.Any(v => MathF.Abs(Vector3.Dot(solid.Vertices[v] - solid.Vertices[loop[0]], n)) > 1e-4f);
    }

    private static bool Agree(Solid solid, Camera camera, Vector3 at)
    {
        var (x, y) = camera.Pixel(at);
        if (x < 4 || y < 4 || x >= Size - 4 || y >= Size - 4)
        {
            return true; // Seen calls it unsure
        }

        var first = int.MinValue;
        foreach (var (dx, dy) in new[] { (0, 0), (3, 0), (-3, 0), (0, 3), (0, -3), (2, 2), (-2, -2), (2, -2), (-2, 2) })
        {
            var (o, d) = camera.Ray(x + dx, y + dy);
            foreach (var diagonal in new[] { 0, 1 })
            {
                var hit = Nearest(solid, o, d, diagonal);
                if (first == int.MinValue) first = hit;
                else if (hit != first) return false;
            }
        }

        return first == solid.FirstHit(camera.Ray(x, y).Item1, camera.Ray(x, y).Item2);
    }

    /// <summary>The nearest front-facing face (by its Newell normal, as FirstHit) a ray meets, its loop fanned from corner <paramref name="start"/>.</summary>
    private static int Nearest(Solid solid, Vector3 o, Vector3 d, int start)
    {
        var (best, nearest) = (-1, float.MaxValue);
        for (var f = 0; f < solid.Faces.Length; f++)
        {
            var loop = solid.Faces[f].Loop;
            if (solid.IsDeleted(f) || (Vector3.Dot(solid.Normal(f), d) >= 0 && !(loop.Length == 4 && Twisted(solid, f)))) // a twisted quad's triangles face either way near its edge-on
            {
                continue;
            }

            for (var k = 1; k < loop.Length - 1; k++)
            {
                var (a, b, c) = (solid.Vertices[loop[start % loop.Length]], solid.Vertices[loop[(start + k) % loop.Length]], solid.Vertices[loop[(start + k + 1) % loop.Length]]);
                Vector3 e1 = b - a, e2 = c - a, p = Vector3.Cross(d, e2);
                var det = Vector3.Dot(e1, p);
                if (MathF.Abs(det) < 1e-12f) continue;
                var t = o - a;
                var u = Vector3.Dot(t, p) / det;
                var q = Vector3.Cross(t, e1);
                var v = Vector3.Dot(d, q) / det;
                var dist = Vector3.Dot(e2, q) / det;
                if (u >= 0 && v >= 0 && u + v <= 1 && dist > 0 && dist < nearest - 1e-4f)
                {
                    (best, nearest) = (f, dist);
                }
            }
        }

        return best;
    }

    public static string Counts(Solid solid) =>
        $"{solid.Faces.SelectMany(f => f.Loop).Distinct().Count()} vertices, {solid.Faces.Count(f => f.Loop.Length > 0)} faces";

    public static Dictionary<int, string> Colour(int face, string hex) => new() { [face] = hex };
}
