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
    public static void Shaded(ScenarioFrame frame, Vector3 direction, Solid solid, Dictionary<int, string> coloured, bool seesColour, string what)
    {
        CaptionHas(frame, Counts(solid));
        var camera = ShapesPlan.CameraOf(solid, ShapesPlan.Expected(direction), Size);
        var probes = TurnMirrorPlan.Probes(solid);
        Look(frame, camera, solid, probes, ColourOf(coloured, solid, camera, Shades(frame, camera, solid, probes)), [], what);
        if (Coloured(frame, camera, Size, solid, probes, coloured) == 0 && seesColour)
        {
            Note($"{frame.Name}: no coloured face faces the eye");
        }
    }

    /// <summary>A wireframe frame: faces in <paramref name="orange"/> are the highlighted fill, the rest <see cref="Fill"/>; the shared line rule on the long facing edges clear of <paramref name="skip"/> vertices.</summary>
    public static Camera Wireframe(ScenarioFrame frame, Vector3 direction, Solid solid, HashSet<int> orange, HashSet<int> skip, bool labelled, string what)
    {
        CaptionHas(frame, Counts(solid));
        CaptionHas(frame, "wireframe");
        var camera = ShapesPlan.CameraOf(solid, ShapesPlan.Expected(direction), Size);
        // A label is a dot and an id on a dark backing: probes and stretches within 24 px of one are left out, as T-213 leaves out the cylinder's.
        var labels = labelled ? solid.Faces.SelectMany(f => f.Loop).Distinct().Select(v => camera.Project(solid.Vertices[v])).ToArray() : [];
        bool Clear(Vector2 p) => labels.All(l => Vector2.Distance(l, p) > 24);
        var lines = solid.Edges().Select(e => (camera.Project(solid.Vertices[e.Lo]), camera.Project(solid.Vertices[e.Hi]))).ToArray();
        Look(frame, camera, solid, TurnMirrorPlan.Probes(solid).Where(p => Clear(camera.Project(p.At))).ToArray(), f => orange.Contains(f) ? Orange : Fill, lines, what);
        var used = solid.Faces.SelectMany(f => f.Loop).Distinct().Select(v => solid.Vertices[v]).ToArray();
        var toEye = camera.Eye - used.Aggregate(Vector3.Zero, (s, v) => s + v) / used.Length;
        foreach (var (lo, hi) in solid.FacingEdges(toEye))
        {
            var (a, b) = (solid.Vertices[lo], solid.Vertices[hi]);
            var (pa, pb) = (camera.Project(a), camera.Project(b));
            if (skip.Contains(lo) || skip.Contains(hi) || Vector2.Distance(pa, pb) < 24 || Math.Abs(pa.X - pb.X) < 5 || Math.Abs(pa.Y - pb.Y) < 5)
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

                Line(frame, start, end, Edge, $"edge {lo}-{hi}, {from:0.0} to {to:0.0} along it");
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
            var first = solid.FirstHit(camera.Eye, p - camera.Eye);
            if (first < 0 || !solid.Faces[first].Loop.Contains(v) || (!others && !mark.Contains(v)))
            {
                continue;
            }

            var (from, to) = (camera.Project(p + Vector3.UnitX * arm * 0.3f), camera.Project(p + Vector3.UnitX * arm * 0.9f));
            if (mark.Contains(v))
            {
                checkedStars++;
                Line(frame, from, to, Orange, $"vertex {v}'s star, +x arm");
            }
            else
            {
                NotLine(frame, from, to, Orange, $"vertex {v} is not highlighted, its +x arm");
            }
        }

        return checkedStars;
    }

    public static string Counts(Solid solid) =>
        $"{solid.Faces.SelectMany(f => f.Loop).Distinct().Count()} vertices, {solid.Faces.Count(f => f.Loop.Length > 0)} faces";

    public static Dictionary<int, string> Colour(int face, string hex) => new() { [face] = hex };
}
