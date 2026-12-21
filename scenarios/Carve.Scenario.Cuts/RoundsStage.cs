using System.Numerics;
using Carve.Debug;
using Carve.Scenario.Crate;
using Carve.Scenario.Shed;
using static Carve.Scenario.Shed.Checks;
using static Carve.Scenario.Cuts.CutsChecks;
using static Carve.Scenario.Cuts.CutsLook;

namespace Carve.Scenario.Cuts;

using Rgb = (int R, int G, int B);

/// <summary>
/// T-316, rounds: M-39's block (1 x 0.6 x 0.6, six face colours, the top-front edge hard) with its four edges bevelled at 0.1,
/// segments 3 (T-312: 31 vertices, 25 faces; strips 6 to 17 by edge in ascending (lo, hi) order, each rim to rim from the face
/// that runs lo to hi; the corner patch 18 to 24). Every pixel is worked from get_mesh's positions by the cuts' ray test: a
/// strip joins two differently coloured faces, so it is grey, and its normal is the circle's chord (<see cref="RoundsPlan"/>,
/// not the mesh's), each strip's vertices lying on that circle. Break switches (<c>CARVE_CUTS_BREAK</c>): <c>rounds-mirror</c>
/// predicts the geometry mirrored in x, <c>rounds-bezier</c> the arcs on a quadratic Bezier, <c>rounds-soft</c>
/// the hard rims soft; <c>rounds-patch-hard</c> (B-46) marks the 9 strip-to-patch lines hard; <c>rounds-hard-frame</c> (B-37) draws the smooth
/// frame with the soft rims and the edges between segments marked hard. (The two hard rims marked soft draw the same frame to the byte: at each of
/// their ends the faces either side are still joined round the vertex through soft edges, so they share a normal as they are.)
/// </summary>
internal sealed class RoundsStage : ICutsStage
{
    private static readonly double[][] Vertices =
        [[-0.5, 0, 0.3], [0.5, 0, 0.3], [0.5, 0.6, 0.3], [-0.5, 0.6, 0.3], [-0.5, 0, -0.3], [0.5, 0, -0.3], [0.5, 0.6, -0.3], [-0.5, 0.6, -0.3]];

    private static readonly int[][] Faces = [[0, 1, 2, 3], [5, 4, 7, 6], [1, 5, 6, 2], [4, 0, 3, 7], [3, 2, 6, 7], [4, 5, 1, 0]];

    private static readonly string[] Colours = ["#D94C3D", "#3D7FD9", "#4CC94C", "#E0C03C", "#A04CD9", "#3CC9C9"];

    private static readonly int[][] Edges = [[3, 2], [2, 6], [6, 7], [1, 2]];

    private const float Width = 0.1f;
    private const int K = 3;

    private static readonly double[] FrontRight = [0.8, 0.5, 1];
    private static readonly double[] BackRight = [0.75, 0.35, -1];
    private static readonly double[] Top = [0, 1, 0];

    /// <summary>The limit on how far the light ratio across a soft rim or between segments may be off 1 (T-257's, 0.1; measured below it).</summary>
    private const double CreaseStep = 0.1;

    private static bool Bezier => Break == "rounds-bezier";

    private static Vector3 V(int i) => new((float)Vertices[i][0], (float)Vertices[i][1], (float)Vertices[i][2]);

    /// <summary>A block face's outward normal and whether its loop runs from <paramref name="lo"/> to <paramref name="hi"/>.</summary>
    private static (Vector3 Normal, bool Runs) BlockFace(int face, int lo, int hi)
    {
        var loop = Faces[face];
        var normal = Vector3.Zero;
        for (var i = 0; i < loop.Length; i++)
        {
            normal += Vector3.Cross(V(loop[i]), V(loop[(i + 1) % loop.Length]));
        }

        var runs = Enumerable.Range(0, loop.Length).Any(i => loop[i] == lo && loop[(i + 1) % loop.Length] == hi);
        return (Vector3.Normalize(normal), runs);
    }

    public async Task RunAsync(ScenarioDriver driver)
    {
        await CallJsonAsync(driver, "define_mesh", new { vertices = Vertices, faces = Faces });
        for (var f = 0; f < 6; f++)
        {
            await CallJsonAsync(driver, "set_colour", new { faces = new[] { f }, colour = Colours[f] });
        }

        await CallJsonAsync(driver, "mark_edges", new { edges = new[] { new[] { 3, 2 } }, hard = true });

        // 1. The round: the answer's strips and patch, the mesh's counts and ids.
        var made = await CallJsonAsync(driver, "bevel", new { edges = Edges, width = Width, segments = K });
        Summary("rounds", made, 31, 25, true);
        SameList("rounds: created faces", Enumerable.Range(6, 19).Select(i => $"{i}"), Ids(made.GetProperty("created").GetProperty("faces").EnumerateArray()));
        var strips = made.GetProperty("chamfers").GetProperty("first").EnumerateArray().ToDictionary(
            c => (c.GetProperty("edge")[0].GetInt32(), c.GetProperty("edge")[1].GetInt32()),
            c => c.GetProperty("faces").EnumerateArray().Select(i => i.GetInt32()).ToArray());
        SameList("rounds: strips", ["1-2:6,7,8", "2-3:9,10,11", "2-6:12,13,14", "6-7:15,16,17"], strips.Select(s => $"{s.Key.Item1}-{s.Key.Item2}:{string.Join(',', s.Value)}"));
        var corner = made.GetProperty("corners").GetProperty("first").EnumerateArray().Single();
        Equal("rounds: the corner", "2:18,19,20,21,22,23,24", $"{corner.GetProperty("vertex").GetInt32()}:{string.Join(',', corner.GetProperty("faces").EnumerateArray().Select(i => i.GetInt32()))}");
        var patch = corner.GetProperty("faces").EnumerateArray().Select(i => i.GetInt32()).ToArray();

        var real = await Solid.ReadAsync(driver);
        var solid = Mirrored(real, "rounds-mirror");
        Equal("the live faces", 25, Enumerable.Range(0, solid.Faces.Length).Count(f => !solid.IsDeleted(f)));

        // 2. Each strip's vertices lie on its edge's circle, at the arc's equal angles, and its quads' normals are the chords'.
        var stripNormal = new Dictionary<int, Vector3>();
        var neighbours = new Dictionary<(int, int), (int N1, int N2)>();
        foreach (var ((lo, hi), faces) in strips)
        {
            var both = Enumerable.Range(0, 6).Where(f => Faces[f].Contains(lo) && Faces[f].Contains(hi)).ToArray();
            var first = both.First(f => BlockFace(f, lo, hi).Runs);
            var (n1, n2) = (BlockFace(first, lo, hi).Normal, BlockFace(both.Single(f => f != first), lo, hi).Normal);
            neighbours[(lo, hi)] = (first, both.Single(f => f != first));
            var axis = V(hi) - V(lo);
            for (var j = 0; j < K; j++)
            {
                stripNormal[faces[j]] = RoundsPlan.StripNormal(n1, n2, j, K, Bezier);
                foreach (var v in solid.Faces[faces[j]].Loop)
                {
                    var off = Math.Min(RoundsPlan.Off(solid.Vertices[v], V(lo), axis, n1, n2, Width, j, K, Bezier), RoundsPlan.Off(solid.Vertices[v], V(lo), axis, n1, n2, Width, j + 1, K, Bezier));
                    if (off > 2e-3)
                    {
                        Note($"rounds: vertex {v} of strip {faces[j]} (edge {lo}-{hi}, segment {j}) is {off:0.0000} widths off the {(Bezier ? "Bezier" : "circle")}'s arc points {j} and {j + 1}");
                    }
                }
            }
        }

        Func<int, Rgb?> Colour(double[] direction) => f =>
            f < 6 ? Lit(Colours[f], solid.Normal(f), ToVector(direction))
            : Shade(null, stripNormal.TryGetValue(f, out var n) ? n : solid.Normal(f), ToVector(direction));

        var centre = new Vector3(0, 0.3f, 0);
        async Task<(ScenarioFrame, Camera, (string, Vector3)[])> SeeAsync(string name, double[] direction, Vector3? up, bool flat = true)
        {
            var camera = CameraOf(solid, direction, up);
            var frame = await driver.CaptureAsync(name, new { direction });
            Equal($"{name}: the caption", $"512x512, direction ({string.Join(", ", direction.Select(d => d.ToString(System.Globalization.CultureInfo.InvariantCulture)))}), {Counts(solid)}", frame.Caption);
            var probes = Probes(solid, direction, up, centre, 0.75f);
            Looked(frame, camera, solid, probes, flat ? Colour(direction) : _ => null, [], name);
            Contrast(frame, camera, solid);
            return (frame, camera, probes);
        }

        // 3. Frames, each from its own direction.
        var (_, fc, fp) = await SeeAsync("rounds-front-right", FrontRight, null);
        Visible("rounds-front-right", fc, solid, fp, [patch[^1], .. strips[(1, 2)], .. strips[(2, 3)], .. strips[(2, 6)]], []);
        var (_, bc, bp) = await SeeAsync("rounds-back-right", BackRight, null);
        Visible("rounds-back-right", bc, solid, bp, [strips[(2, 6)][1], strips[(6, 7)][1]], [patch[^1], strips[(1, 2)][1], 0]);
        var (_, tc, tp) = await SeeAsync("rounds-top", Top, -Vector3.UnitZ);
        Visible("rounds-top", tc, solid, tp, [4, strips[(2, 6)][0], strips[(2, 3)][2]], []);

        // 4. The wireframe, the new faces highlighted: every new edge in sight is drawn.
        var wire = await driver.CaptureAsync("rounds-wire", new { direction = FrontRight, mode = "wireframe", highlight = new { faces = Enumerable.Range(6, 19).ToArray() } });
        Wire(wire, fc, solid, FrontRight, fp, Enumerable.Range(6, 19).ToArray(), "512x512, direction (0.8, 0.5, 1), wireframe, highlight 19 faces, 31 vertices, 25 faces");

        // 5. Smooth: the hard rims are the top-front round's two, and none lies between segments or on a soft round.
        var toPatch = strips.SelectMany(s => s.Value).SelectMany(sf => patch.SelectMany(pf => Between(sf, pf))).Distinct().ToArray();
        if (Break == "rounds-patch-hard") await CallJsonAsync(driver, "mark_edges", new { edges = toPatch.Select(e => new[] { e.Item1, e.Item2 }).ToArray(), hard = true });
        var shaded = await CallJsonAsync(driver, "set_shading", new { shading = "smooth" });
        var hard = shaded.GetProperty("hard_edges").EnumerateArray().Select(e => (Math.Min(e[0].GetInt32(), e[1].GetInt32()), Math.Max(e[0].GetInt32(), e[1].GetInt32()))).ToHashSet();
        (int, int)[] Between(int a, int b) => real.Edges([a]).Intersect(real.Edges([b])).ToArray();
        var top = strips[(2, 3)];
        var (front, upper) = neighbours[(2, 3)];
        var hardRims = Between(top[0], front).Concat(Between(top[K - 1], upper)).ToArray();
        var softRims = strips.Where(s => s.Key != (2, 3)).SelectMany(s => Between(s.Value[0], neighbours[s.Key].N1).Concat(Between(s.Value[K - 1], neighbours[s.Key].N2))).ToArray();
        var between = strips.SelectMany(s => Enumerable.Range(0, K - 1).SelectMany(j => Between(s.Value[j], s.Value[j + 1]))).ToArray();
        Equal("the top-front round's two rims are hard", Break == "rounds-soft" ? 0 : 2, hardRims.Count(hard.Contains));
        Equal("no soft round's rim is hard", 0, softRims.Count(hard.Contains));
        Equal("no edge between segments is hard", 0, between.Count(hard.Contains));
        // B-46: the lines between a strip and the corner patch (B-38's fault: they came out hard at 2 or more segments).
        Equal("the strip-to-patch lines found", 9, toPatch.Length);
        Equal("no strip-to-patch line is hard", 0, toPatch.Count(hard.Contains));
        if (Break == "rounds-hard-frame")
        {
            await CallJsonAsync(driver, "mark_edges", new { edges = softRims.Concat(between).Select(e => new[] { e.Item1, e.Item2 }).ToArray(), hard = true });
        }

        var (smooth, sc, _) = await SeeAsync("rounds-smooth", FrontRight, null, flat: false);
        double Albedo(int f) => f < 6 ? ColourRule.Linear(Convert.ToInt32(Colours[f][3..5], 16)) : ColourRule.Grey.Y;
        double Worst(IEnumerable<(int A, int B)> pairs) => pairs.SelectMany(p => StepAcross(smooth, sc, solid, FrontRight, p.A, p.B, Albedo(p.A), Albedo(p.B))).DefaultIfEmpty(-1).Max();
        var hardStep = Worst([(top[0], front), (top[K - 1], upper)]);
        var softStep = Worst(strips.Where(s => s.Key != (2, 3)).SelectMany(s => new[] { (s.Value[0], neighbours[s.Key].N1), (s.Value[K - 1], neighbours[s.Key].N2) }));
        var innerStep = Worst(strips.SelectMany(s => Enumerable.Range(0, K - 1).Select(j => (s.Value[j], s.Value[j + 1]))));
        Console.Error.WriteLine($"STEP rounds-smooth: hard rims {hardStep:0.000}, soft rims {softStep:0.000}, between segments {innerStep:0.000} (light ratio off 1)");
        Equal("the hard rims were measured", true, hardStep >= 0);
        Equal("the soft rims were measured", true, softStep >= 0);
        Equal("the edges between segments were measured", true, innerStep >= 0);
        Equal($"the soft rims read as no crease ({softStep:0.000} under {CreaseStep})", true, softStep < CreaseStep);
        Equal($"no crease between segments ({innerStep:0.000} under {CreaseStep})", true, innerStep < CreaseStep);
        Equal($"the step across a hard rim ({hardStep:0.000}) is at least that across a soft one ({softStep:0.000})", true, hardStep >= softStep);
    }
}
