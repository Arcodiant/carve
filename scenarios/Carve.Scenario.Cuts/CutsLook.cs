using System.Numerics;
using System.Text.Json;
using Carve.Debug;
using Carve.Scenario.Crate;
using Carve.Scenario.Finish;
using Carve.Scenario.Shed;
using static Carve.Scenario.Shed.Checks;
using static Carve.Scenario.Cuts.CutsChecks;

namespace Carve.Scenario.Cuts;

using Rgb = (int R, int G, int B);

/// <summary>T-316's shared look: the camera of a solid, probes on and near every face's corners, a ray test that knows narrow faces, the contrast and the light step across an edge. Each pixel is worked from get_mesh's geometry.</summary>
internal static class CutsLook
{
    /// <summary>M-42's floor on the luma spread of a shaded frame (RoomLook.ContrastFloor).</summary>
    public const int ContrastFloor = 25;

    /// <summary>The geometry as predicted: mirrored in x under the break <paramref name="name"/> (a scenario-side break the checks must catch).</summary>
    public static Solid Mirrored(Solid solid, string name) => Break != name ? solid
        : new Solid(solid.Vertices.Select(v => new Vector3(-v.X, v.Y, v.Z)).ToArray(), solid.Faces.Select(f => (f.Loop.Reverse().ToArray(), f.Holes)).ToArray());

    public static Camera CameraOf(Solid solid, double[] direction, Vector3? up = null, bool orthographic = false, float zoom = 1, Vector3? target = null)
    {
        var live = solid.Faces.SelectMany(f => f.Loop).Distinct().Select(v => solid.Vertices[v]).ToArray();
        return new Camera(live.Aggregate(Vector3.Min), live.Aggregate(Vector3.Max), ToVector(direction), 512, orthographic, up, zoom, target);
    }

    /// <summary>A caption's counts: the vertices the live faces use and the live faces.</summary>
    public static string Counts(Solid solid) =>
        $"{solid.Faces.SelectMany(f => f.Loop).Distinct().Count()} vertices, {solid.Faces.Count(f => f.Loop.Length > 0)} faces";

    /// <summary>A grid of <paramref name="half"/> either way about <paramref name="centre"/> across the view, and in every live face a sample at each corner (0.2 in), at 0.6 and at the middle.</summary>
    public static (string, Vector3)[] Probes(Solid solid, double[] direction, Vector3? up, Vector3 centre, float half)
    {
        var n = Vector3.Normalize(ToVector(direction));
        var right = Vector3.Normalize(Vector3.Cross(up ?? (MathF.Abs(n.Y) > 0.99f ? -Vector3.UnitZ : Vector3.UnitY), n));
        var upward = Vector3.Cross(n, right);
        var steps = Enumerable.Range(0, 32).Select(i => (i / 31f * 2 - 1) * half).ToArray();
        var grid = Grid("the view", steps, (u, v) => centre + right * u + upward * v);
        var onFaces = Enumerable.Range(0, solid.Faces.Length).Where(f => !solid.IsDeleted(f)).SelectMany(f =>
        {
            var loop = solid.Faces[f].Loop;
            var middle = loop.Aggregate(Vector3.Zero, (s, v) => s + solid.Vertices[v]) / loop.Length;
            return loop.SelectMany(v => new[] { Vector3.Lerp(solid.Vertices[v], middle, 0.2f), Vector3.Lerp(solid.Vertices[v], middle, 0.6f) }).Append(middle).Select(p => ($"face {f}", p));
        });
        return [.. grid, .. onFaces];
    }

    /// <summary>As <see cref="CutsChecks.Look"/>, with the ray test of <see cref="Solid.SeenNarrow"/>: the faces here are a few pixels across.</summary>
    public static int Looked(ScenarioFrame frame, Camera camera, Solid solid, (string Name, Vector3 At)[] probes, Func<int, Rgb?> colourOf, (Vector2 From, Vector2 To)[] lines, string what, bool corners = true, float exclusion = 4, Func<int, int>? within = null)
    {
        Size(frame, 512, 512);
        if (corners) { Corners(frame); }
        var tested = 0;
        foreach (var (name, at) in probes)
        {
            var (x, y) = camera.Pixel(at);
            var seen = solid.SeenNarrow(camera, 512, x, y);
            if (seen == -2 || lines.Any(l => DistanceToSegment(new Vector2(x + 0.5f, y + 0.5f), l.From, l.To) < exclusion))
            {
                continue;
            }

            tested++;
            if (seen == -1)
            {
                Background(frame, (x, y), $"{what}: {name} {at}, which a ray meets nowhere");
            }
            else
            {
                NotBackground(frame, (x, y), $"{what}: {name} {at}, face {seen}");
                if (colourOf(seen) is { } colour)
                {
                    Colour(frame, (x, y), colour, within?.Invoke(seen) ?? Exact, $"{what}: {name} {at}, face {seen}");
                }
            }
        }

        if (tested < 40)
        {
            Note($"{frame.Name}: only {tested} probes were surely a face or the background");
        }

        return tested;
    }

    /// <summary>The luma of the lightest sure face pixel less the darkest is at least <see cref="ContrastFloor"/> (M-42).</summary>
    public static double Contrast(ScenarioFrame frame, Camera camera, Solid solid)
    {
        var luma = new List<double>();
        for (var x = 4; x < 508; x += 3)
        for (var y = 4; y < 508; y += 3)
        {
            if (solid.SeenNarrow(camera, 512, x, y) >= 0)
            {
                var p = frame.Pixel(x, y);
                luma.Add(0.2126 * p.R + 0.7152 * p.G + 0.0722 * p.B);
            }
        }

        var spread = luma.Count == 0 ? 0 : luma.Max() - luma.Min();
        Console.Error.WriteLine($"CONTRAST {frame.Name}: {spread:F0} of {ContrastFloor} over {luma.Count} pixels");
        if (spread < ContrastFloor)
        {
            Note($"{frame.Name}: contrast {spread:F0} on the luma, under {ContrastFloor}: the frame is too flat to show its point");
        }

        return spread;
    }

    /// <summary>The pixel of a face of albedo <paramref name="hex"/> (null: the grey of uncoloured faces) lit for <paramref name="normal"/>.</summary>
    public static Rgb Shade(string? hex, Vector3 normal, Vector3 direction)
    {
        if (hex is not null)
        {
            return Lit(hex, normal, direction);
        }

        var g = ColourRule.Grey;
        var l = ColourRule.Lit(g.X, g.Y, g.Z, normal, direction);
        return Srgb(l[0], l[1], l[2]);
    }

    /// <summary>
    /// B-37: a smooth frame, every fourth pixel of it, against the colours the corner normals give (scenario-finish's <see cref="FinishJudge.Shaded"/>
    /// and its smooth levels), the hard edges those <paramref name="shading"/>, set_shading's answer, lists: a rim drawn soft that should be hard, or hard that
    /// should be soft, is told here where the light step across it alone does not tell it. Solidify's frame only: rounds-smooth's saturated faces are up to
    /// 8 levels off this prediction (measured), over any ruled level.
    /// </summary>
    public static async Task SmoothAsync(ScenarioDriver driver, ScenarioFrame frame, JsonElement shading, double[] direction)
    {
        var world = await FinishWorld.CrateAsync(driver, MeshShading.Of(shading));
        FinishJudge.Shaded(frame, world, new Camera(world.Min, world.Max, ToVector(direction), 512), frame.Name, 1000, smooth: true);
    }

    private static double Light(ScenarioFrame f, Vector2 at, Vector3 normal, Vector3 toEye, double albedo) =>
        (ColourRule.Linear(f.Pixel((int)at.X, (int)at.Y).G) - ColourRule.Reflected(normal, toEye)[1]) / albedo;

    /// <summary>
    /// How far the light ratio is off 1 across each edge the faces <paramref name="a"/> and <paramref name="b"/> share, 3 pixels
    /// either side at 0.35, 0.5 and 0.65 of it, where the ray test is sure of both (a pixel's light is its green less the
    /// specular over the face's albedo, so face colours drop out).
    /// </summary>
    public static List<double> StepAcross(ScenarioFrame frame, Camera camera, Solid solid, double[] direction, int a, int b, double albedoA, double albedoB)
    {
        var offs = new List<double>();
        var toEye = ToVector(direction);
        foreach (var edge in solid.Edges([a]).Intersect(solid.Edges([b])))
        {
            var (p, q) = (camera.Project(solid.Vertices[edge.Lo]), camera.Project(solid.Vertices[edge.Hi]));
            if (Vector2.Distance(p, q) < 8)
            {
                continue;
            }

            var along = Vector2.Normalize(q - p);
            var across = new Vector2(-along.Y, along.X);
            foreach (var t in new[] { 0.35f, 0.5f, 0.65f })
            {
                var mid = Vector2.Lerp(p, q, t);
                var (u, v) = (mid + 3 * across, mid - 3 * across);
                var (fu, fv) = (solid.SeenNarrow(camera, 512, (int)u.X, (int)u.Y), solid.SeenNarrow(camera, 512, (int)v.X, (int)v.Y));
                if (fu == b && fv == a) { (u, v) = (v, u); }
                else if (!(fu == a && fv == b)) { continue; }

                offs.Add(Math.Abs(Light(frame, u, solid.Normal(a), toEye, albedoA) / Light(frame, v, solid.Normal(b), toEye, albedoB) - 1));
            }
        }

        return offs;
    }

    /// <summary>The ray test must give each of <paramref name="seen"/> at some probe, and none of <paramref name="hidden"/>.</summary>
    public static void Visible(string frame, Camera camera, Solid solid, (string, Vector3)[] probes, int[] seen, int[] hidden)
    {
        var shown = probes.Select(p => camera.Pixel(p.Item2)).Select(p => solid.SeenNarrow(camera, 512, p.X, p.Y)).Where(f => f >= 0).ToHashSet();
        foreach (var f in seen.Where(f => !shown.Contains(f))) { Note($"{frame}: face {f} should be in sight and no probe shows it"); }
        foreach (var f in hidden.Where(shown.Contains)) { Note($"{frame}: face {f} should be out of sight and a probe shows it"); }
    }

    /// <summary>The wireframe look: every new edge in sight is drawn in the edge colour, and the caption says what it holds.</summary>
    public static void Wire(ScenarioFrame wire, Camera camera, Solid solid, double[] direction, (string, Vector3)[] probes, int[] highlight, string caption, bool corners = true, float exclusion = 4)
    {
        Equal($"{wire.Name}: the caption", caption, wire.Caption);
        var lines = solid.AllEdges().Select(e => (camera.Project(solid.Vertices[e.Lo]), camera.Project(solid.Vertices[e.Hi]))).ToArray();
        Looked(wire, camera, solid, probes, f => highlight.Contains(f) ? Orange : Fill, lines, "the wireframe", corners, exclusion);
        var fresh = solid.Edges(highlight);
        foreach (var (lo, hi) in solid.FacingEdges(ToVector(direction)).Where(fresh.Contains))
        {
            var (a, b) = (solid.Vertices[lo], solid.Vertices[hi]);
            Drawn(wire, camera.Project(Vector3.Lerp(a, b, 0.2f)), camera.Project(Vector3.Lerp(a, b, 0.8f)), $"the new edge {lo}-{hi}");
        }
    }

    private static int Gap(Rgb a, Rgb b) => Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B);

    /// <summary>
    /// The wireframe line rule, measured on the slopes of these stages (T-316; the 1-pixel line is anti-aliased, so across short
    /// edges of any slope the closest pixel to the line's colour is up to 24 off it, over the standard 10): the brightest pixel
    /// within a pixel of the stretch is nearer the line colour than either fill, Fill or Orange.
    /// </summary>
    public static void Drawn(ScenarioFrame frame, Vector2 from, Vector2 to, string what)
    {
        if (new[] { from.X, from.Y, to.X, to.Y }.Any(c => c < 6 || c > 505)) { return; } // a stretch out of the frame (zoomed) is not drawn
        Rgb best = (0, 0, 0);
        var steps = Math.Max(2, (int)(Vector2.Distance(from, to) * 2));
        for (var i = 0; i <= steps; i++)
        {
            var at = Vector2.Lerp(from, to, i / (float)steps);
            for (var dx = -1; dx <= 1; dx++)
            for (var dy = -1; dy <= 1; dy++)
            {
                var (x, y) = ((int)at.X + dx, (int)at.Y + dy);
                if (x < 0 || y < 0 || x > 511 || y > 511) { continue; }
                var p = frame.Pixel(x, y);
                if (p.R + p.G + p.B > best.R + best.G + best.B) { best = (p.R, p.G, p.B); }
            }
        }

        var margin = Math.Min(Gap(best, Fill), Gap(best, Orange)) - Gap(best, Edge);
        if (margin <= 0) { Note($"{frame.Name}: {what}, <{from.X:0}, {from.Y:0}> to <{to.X:0}, {to.Y:0}>: the brightest pixel {best} is no nearer the line colour than the fills"); }
    }
}
