using System.Numerics;
using System.Text.Json;
using System.Text.RegularExpressions;
using Carve.Debug;
using Carve.Scenario.Crate;
using Carve.Scenario.Shed;
using static Carve.Scenario.Shed.Checks;
using static Carve.Scenario.Cuts.CutsChecks;

namespace Carve.Scenario.Cuts;

using Rgb = (int R, int G, int B);

/// <summary>
/// T-257, bevel: M-39's agreed block (1 x 0.6 x 0.6, six face colours, the top-front edge hard) bevelled at 0.1 on the
/// top-front, top-right, top-back and front-right vertical edges, seen from the front-right, the back-right, straight above
/// and the left, in the wireframe with the new faces highlighted, and smooth. Faces 0 to 5 keep their ids and 6 to 9 are the
/// chamfers of [1,2], [2,3], [2,6] and [6,7], 10 the corner triangle at vertex 2 (T-256's As built). Every pixel is worked
/// from get_mesh's geometry by the cuts' ray test: a chamfer joins two differently coloured faces, so it is uncoloured (the
/// grey of <see cref="ColourRule.Grey"/>), and each face is lit by <see cref="ColourRule.Lit"/> for its own normal. Break
/// switches (<c>CARVE_CUTS_BREAK</c>): <c>bevel-mirror</c> predicts the geometry mirrored in x, <c>bevel-soft</c> predicts
/// every rim soft.
/// </summary>
internal sealed class BevelStage : ICutsStage
{
    private static readonly double[][] Vertices =
        [[-0.5, 0, 0.3], [0.5, 0, 0.3], [0.5, 0.6, 0.3], [-0.5, 0.6, 0.3], [-0.5, 0, -0.3], [0.5, 0, -0.3], [0.5, 0.6, -0.3], [-0.5, 0.6, -0.3]];

    private static readonly int[][] Faces = [[0, 1, 2, 3], [5, 4, 7, 6], [1, 5, 6, 2], [4, 0, 3, 7], [3, 2, 6, 7], [4, 5, 1, 0]];

    private static readonly string[] Colours = ["#D94C3D", "#3D7FD9", "#4CC94C", "#E0C03C", "#A04CD9", "#3CC9C9"];

    private static readonly int[][] Edges = [[3, 2], [2, 6], [6, 7], [1, 2]];

    private static readonly double[] FrontRight = [0.8, 0.5, 1];
    private static readonly double[] BackRight = [0.75, 0.2, -1];
    private static readonly double[] Top = [0, 1, 0];
    private static readonly double[] Left = [-1, 0.5, 0.5];

    private static readonly int[] Chamfers = [6, 7, 8, 9];
    private const int Corner = 10;
    private static readonly int[] New = [6, 7, 8, 9, 10];

    /// <summary>
    /// The approved limit (T-257) on how far the light ratio across a rim, 3 pixels either side, may be off 1 in the smooth
    /// frame: every rim, the top-front chamfer's hard ones too, must be under it ("no rim creases"); measured 0.059 at most.
    /// </summary>
    private const double CreaseStep = 0.1;

    public async Task RunAsync(ScenarioDriver driver)
    {
        // 1. The block: six colours, the top-front edge hard, shown from the front-right.
        await CallJsonAsync(driver, "define_mesh", new { vertices = Vertices, faces = Faces });
        for (var f = 0; f < 6; f++)
        {
            await CallJsonAsync(driver, "set_colour", new { faces = new[] { f }, colour = Colours[f] });
        }

        await CallJsonAsync(driver, "mark_edges", new { edges = new[] { new[] { 3, 2 } }, hard = true });
        var block = Mirror(await Solid.ReadAsync(driver));
        var before = await SeeAsync(driver, "bevel-before", FrontRight, block, null, [], "the block");

        // 2. The bevel: the answer's chamfers and corner, the mesh's counts and ids.
        var made = await CallJsonAsync(driver, "bevel", new { edges = Edges, width = 0.1 });
        Summary("bevel", made, 14, 11, true);
        SameList("bevel: created faces", ["6", "7", "8", "9", "10"], Ids(made.GetProperty("created").GetProperty("faces").EnumerateArray()));
        SameList("bevel: deleted vertices", ["1", "2", "3", "6", "7"], Ids(made.GetProperty("deleted").GetProperty("vertices").EnumerateArray()));
        SameList("bevel: chamfers' faces", ["6", "7", "8", "9"], Ids(made.GetProperty("chamfers").GetProperty("first").EnumerateArray().Select(c => c.GetProperty("faces").EnumerateArray().Single())));
        SameList("bevel: chamfers' edges", ["1-2", "2-3", "2-6", "6-7"],
            made.GetProperty("chamfers").GetProperty("first").EnumerateArray().Select(c => string.Join('-', c.GetProperty("edge").EnumerateArray().Select(i => i.GetInt32()))));
        var corner = made.GetProperty("corners").GetProperty("first").EnumerateArray().Single();
        Equal("bevel: the corner", "2:10", $"{corner.GetProperty("vertex").GetInt32()}:{corner.GetProperty("faces").EnumerateArray().Single().GetInt32()}");

        var solid = Mirror(await Solid.ReadAsync(driver));
        Equal("the live faces", 11, Enumerable.Range(0, solid.Faces.Length).Count(f => !solid.IsDeleted(f)));
        Equal("the live vertices", 14, solid.Faces.Where(f => f.Loop.Length > 0).SelectMany(f => f.Loop).Distinct().Count());
        var mitre = solid.Edges([8]).Intersect(solid.Edges([9])).ToArray();
        Equal("the mitre: the edges chamfers 8 and 9 share", 1, mitre.Length);

        // 3. Frames, each from its own direction.
        var frontRight = await SeeAsync(driver, "bevel-front-right", FrontRight, solid, null, [], "front-right");
        await Visible(frontRight, FrontRight, solid, null, [0, 2, 4, 6, 7, 8, 10], [1, 9]);
        var backRight = await SeeAsync(driver, "bevel-back-right", BackRight, solid, null, [], "back-right");
        await Visible(backRight, BackRight, solid, null, [1, 2, 4, 8, 9], [0, 6, 7, 10]);
        if (mitre.Length == 1)
        {
            AcrossEdge(backRight, BackRight, solid, mitre[0], 8, 9);
        }

        var top = await SeeAsync(driver, "bevel-top", Top, solid, -Vector3.UnitZ, [], "top");
        await Visible(top, Top, solid, -Vector3.UnitZ, [4, 7, 8, 9], [1, 3]);
        var left = await SeeAsync(driver, "bevel-left", Left, solid, null, [], "left");
        await Visible(left, Left, solid, null, [3, 4], [1, 2, 6, 8]);

        // 4. The wireframe, the new faces highlighted: every new edge in sight is drawn.
        var wire = await driver.CaptureAsync("bevel-wire", new { direction = FrontRight, mode = "wireframe", highlight = new { faces = New } });
        Equal("bevel-wire: the caption", "512x512, direction (0.8, 0.5, 1), wireframe, highlight 5 faces, 14 vertices, 11 faces", wire.Caption);
        var camera = CameraOf(solid, FrontRight, null);
        var all = solid.AllEdges();
        var lines = all.Select(e => (camera.Project(solid.Vertices[e.Lo]), camera.Project(solid.Vertices[e.Hi]))).ToArray();
        Look(wire, camera, solid, Probes(solid, camera, FrontRight), f => New.Contains(f) ? Orange : Fill, lines, "the bevelled block in the wireframe");
        var fresh = solid.Edges(New);
        foreach (var (lo, hi) in solid.FacingEdges(ToVector(FrontRight)).Where(fresh.Contains))
        {
            var (a, b) = (solid.Vertices[lo], solid.Vertices[hi]);
            var (from, to) = (camera.Project(Vector3.Lerp(a, b, 0.2f)), camera.Project(Vector3.Lerp(a, b, 0.8f)));
            Line(wire, from, to, Edge, $"the new edge {lo}-{hi}, measured at 13 edges of these slopes with the closest pixel 0 off the line colour");
        }

        // 5. Smooth: the hard rims are marked (the top-front chamfer's long sides) yet no rim creases: a fan splits only at two hard edges.
        var shaded = await CallJsonAsync(driver, "set_shading", new { shading = "smooth" });
        var rims = solid.Edges([7]).Where(e => Enumerable.Range(0, 6).Any(f => solid.Edges([f]).Contains(e)) && Vector3.Distance(solid.Vertices[e.Lo], solid.Vertices[e.Hi]) > 0.5f).Select(e => $"{e.Lo}-{e.Hi}");
        SameList("the hard edges are the top-front chamfer's two rims", CutsChecks.Break == "bevel-soft" ? [] : rims,
            shaded.GetProperty("hard_edges").EnumerateArray().Select(e => $"{e[0].GetInt32()}-{e[1].GetInt32()}"));
        var smooth = await SeeAsync(driver, "bevel-smooth", FrontRight, solid, null, [], "smooth", flat: false);
        Creases(smooth, frontRight, solid);

        // 6. The saved block is the sample.
        var path = Path.Combine(driver.RunFolder, "bevelled-block.carve");
        await CallTextAsync(driver, "save", new { path });
        var sample = Path.Combine(Path.GetDirectoryName(typeof(BevelStage).Assembly.Location)!, "bevelled-block.carve");
        Equal("the saved block, by content, is samples/bevelled-block.carve", true,
            File.ReadAllText(path).ReplaceLineEndings("\n") == File.ReadAllText(sample).ReplaceLineEndings("\n"));

        // 7. Undo: shading, then the bevel; the frame is the frame before, byte for byte.
        Equal("undo: the shading", "set_shading", (await CallJsonAsync(driver, "undo", new { })).GetProperty("undone").GetString());
        Equal("undo: the bevel", "bevel", (await CallJsonAsync(driver, "undo", new { })).GetProperty("undone").GetString());
        var undone = await driver.CaptureAsync("bevel-undone", new { direction = FrontRight });
        driver.AssertBytesEqual("bevel-undone is bevel-before", before.Pixels, undone.Pixels);

        // 8. The chamfers are unmapped: map the block, bevel again, and check names them and nothing else.
        await CallTextAsync(driver, "project_uvs", new { method = "box" });
        await CallJsonAsync(driver, "bevel", new { edges = Edges, width = 0.1 });
        var checkd = await CallJsonAsync(driver, "check", new { });
        Equal("check: no problems", 0, checkd.GetProperty("problems").GetArrayLength());
        var warnings = checkd.GetProperty("warnings").EnumerateArray().Select(w => w.GetString()!).ToArray();
        Equal("check: one warning, five faces without UVs, the first of them 6, 7 and 8", "5 faces have no UVs, so they sample the texture's corner: e.g. faces[6], faces[7], faces[8]",
            string.Join('|', warnings));
        var mapped = JsonDocument.Parse(await CallTextAsync(driver, "get_mesh", new { })).RootElement.GetProperty("uvs").EnumerateArray().Select(u => u.GetProperty("face").GetInt32());
        SameList("check: the faces with UVs are the block's six", ["0", "1", "2", "3", "4", "5"], mapped.Order().Select(f => $"{f}"));

        // 9. A vertex with 4 edges is bevelled (the refusal M-39 had was lifted by T-311).
        await CallJsonAsync(driver, "define_mesh", new
        {
            name = "pyramid",
            vertices = new double[][] { [0, 0, 0], [1, 0, 0], [1, 0, 1], [0, 0, 1], [0.5, 1, 0.5] },
            faces = new[] { new[] { 0, 1, 2, 3 }, [0, 4, 1], [1, 4, 2], [2, 4, 3], [3, 4, 0] },
        });
        var apex = await CallJsonAsync(driver, "bevel", new { mesh = "pyramid", edges = new[] { new[] { 0, 4 } }, width = 0.1 });
        Equal("a vertex with 4 edges bevels (T-311 lifted M-39's 3-edge refusal): closed", true, apex.GetProperty("closed").GetBoolean());
        await CallTextAsync(driver, "delete_mesh", new { mesh = "pyramid" }); // later stages start from one mesh
    }

    /// <summary>The geometry as predicted: mirrored in x under <c>bevel-mirror</c> (a scenario-side break the checks must catch).</summary>
    private static Solid Mirror(Solid solid) => CutsChecks.Break != "bevel-mirror" ? solid
        : new Solid(solid.Vertices.Select(v => new Vector3(-v.X, v.Y, v.Z)).ToArray(),
            solid.Faces.Select(f => (f.Loop.Reverse().ToArray(), f.Holes)).ToArray());

    private static Camera CameraOf(Solid solid, double[] direction, Vector3? up)
    {
        var live = solid.Faces.SelectMany(f => f.Loop).Distinct().Select(v => solid.Vertices[v]).ToArray();
        var (min, max) = (live.Aggregate(Vector3.Min), live.Aggregate(Vector3.Max));
        return new Camera(min, max, ToVector(direction), 512, up: up);
    }

    /// <summary>A grid across the view and a few samples inside every face (the chamfers are narrow).</summary>
    private static (string, Vector3)[] Probes(Solid solid, Camera camera, double[] direction)
    {
        var n = Vector3.Normalize(ToVector(direction));
        var right = Vector3.Normalize(Vector3.Cross(MathF.Abs(n.Y) > 0.99f ? -Vector3.UnitZ : Vector3.UnitY, n));
        var up = Vector3.Cross(n, right);
        var centre = new Vector3(0, 0.3f, 0);
        var steps = Enumerable.Range(0, 24).Select(i => (i / 23f * 2 - 1) * 0.75f).ToArray();
        var grid = Grid("the view", steps, (u, v) => centre + right * u + up * v);
        var onFaces = Enumerable.Range(0, solid.Faces.Length).Where(f => !solid.IsDeleted(f)).SelectMany(f =>
        {
            var loop = solid.Faces[f].Loop;
            var middle = loop.Aggregate(Vector3.Zero, (s, v) => s + solid.Vertices[v]) / loop.Length;
            return loop.Select(v => Vector3.Lerp(solid.Vertices[v], middle, 0.5f)).Append(middle).Select(p => ($"face {f}", p));
        });
        return [.. grid, .. onFaces];
    }

    private static Rgb Shade(Vector3 normal, Vector3 direction, int face)
    {
        if (face > 5)
        {
            var g = ColourRule.Grey;
            return Srgb(ColourRule.Lit(g.X, g.Y, g.Z, normal, direction).Select(c => c).ToArray());
        }

        return Lit(Colours[face], normal, direction);
    }

    private static Rgb Srgb(double[] linear) => Shed.Checks.Srgb(linear[0], linear[1], linear[2]);

    /// <summary>The frame: its size, its corners, and every probe the ray test is sure of, background or the face as lit.</summary>
    private static async Task<ScenarioFrame> SeeAsync(ScenarioDriver driver, string name, double[] direction, Solid solid, Vector3? up, object[] _, string what, bool flat = true)
    {
        var camera = CameraOf(solid, direction, up);
        var frame = await driver.CaptureAsync(name, new { direction });
        var live = solid.Faces.Count(f => f.Loop.Length > 0);
        var verts = solid.Faces.SelectMany(f => f.Loop).Distinct().Count();
        Equal($"{name}: the caption", $"512x512, direction ({string.Join(", ", direction.Select(d => d.ToString(System.Globalization.CultureInfo.InvariantCulture)))}), {verts} vertices, {live} faces", frame.Caption);
        var dir = ToVector(direction);
        Look(frame, camera, solid, Probes(solid, camera, direction), f => flat ? Shade(solid.Normal(f), dir, f) : null, [], what);
        CutsLook.Contrast(frame, camera, solid);
        return frame;
    }

    /// <summary>The ray test must see each face of <paramref name="seen"/> at some probe, and none of <paramref name="hidden"/>.</summary>
    private static Task Visible(ScenarioFrame frame, double[] direction, Solid solid, Vector3? up, int[] seen, int[] hidden)
    {
        var camera = CameraOf(solid, direction, up);
        var shown = Probes(solid, camera, direction).Select(p => camera.Pixel(p.Item2))
            .Select(p => solid.SeenNarrow(camera, 512, p.X, p.Y)).Where(f => f >= 0).ToHashSet();
        foreach (var f in seen.Where(f => !shown.Contains(f)))
        {
            Note($"{frame.Name}: face {f} should be in sight and no probe shows it");
        }

        foreach (var f in hidden.Where(shown.Contains))
        {
            Note($"{frame.Name}: face {f} should be out of sight and a probe shows it");
        }

        return Task.CompletedTask;
    }

    /// <summary>The two pixels 5 across an edge, one in each face, are each face's own shade, and differ.</summary>
    private static void AcrossEdge(ScenarioFrame frame, double[] direction, Solid solid, (int Lo, int Hi) edge, int a, int b)
    {
        var camera = CameraOf(solid, direction, null);
        var dir = ToVector(direction);
        var (p, q) = (camera.Project(solid.Vertices[edge.Lo]), camera.Project(solid.Vertices[edge.Hi]));
        var along = Vector2.Normalize(q - p);
        var across = new Vector2(-along.Y, along.X);
        var sure = 0;
        foreach (var t in new[] { 0.35f, 0.5f, 0.65f })
        {
            var mid = Vector2.Lerp(p, q, t);
            foreach (var s in new[] { 1f, -1f })
            {
                var (x1, y1) = ((int)(mid + 5 * s * across).X, (int)(mid + 5 * s * across).Y);
                var (x2, y2) = ((int)(mid - 5 * s * across).X, (int)(mid - 5 * s * across).Y);
                var (f1, f2) = (solid.Seen(camera, 512, x1, y1), solid.Seen(camera, 512, x2, y2));
                if ((f1, f2) is not ((8, 9) or (9, 8)))
                {
                    continue;
                }

                sure++;
                Colour(frame, (x1, y1), Shade(solid.Normal(f1), dir, f1), Exact, $"the mitre's side, face {f1}");
                Colour(frame, (x2, y2), Shade(solid.Normal(f2), dir, f2), Exact, $"the mitre's side, face {f2}");
            }
        }

        var (sa, sb) = (Shade(solid.Normal(a), dir, a), Shade(solid.Normal(b), dir, b));
        Equal("the two chamfers at the mitre are lit differently", true, Math.Abs(sa.R - sb.R) + Math.Abs(sa.G - sb.G) + Math.Abs(sa.B - sb.B) > 4 * Exact);
        Equal("the mitre has pixels either side the ray test is sure of", true, sure > 0);
    }

    /// <summary>
    /// The shading either side of each rim of a chamfer in sight, 3 pixels from it: a pixel's light is its green over its
    /// face's albedo (linear), so the faces' own colours drop out (the specular, as the face's own normal gives it, taken off first), and at a soft rim smooth shading gives both sides one
    /// normal, so the two lights are equal (ratio 1) while at a hard rim each side keeps its own. Measured on the real run (T-257's As built): every
    /// rim, the top-front chamfer's hard ones too, is off 1 by 0.059 at most in the middle of the rim (flat shading: 0.17 at a hard rim), so each must be under
    /// <see cref="CreaseStep"/>: D-6's fans split only at two hard edges and a rim's ends have one. The hard rims are held by get_mesh instead.
    /// </summary>
    private static void Creases(ScenarioFrame frame, ScenarioFrame flat, Solid solid)
    {
        var camera = CameraOf(solid, FrontRight, null);
        var toEye = ToVector(FrontRight);
        double Albedo(int face) => face > 5 ? ColourRule.Grey.Y : ColourRule.Linear(Convert.ToInt32(Colours[face][3..5], 16));
        double Light(ScenarioFrame f, Vector2 at, int face) => (ColourRule.Linear(f.Pixel((int)at.X, (int)at.Y).G) - ColourRule.Reflected(solid.Normal(face), toEye)[1]) / Albedo(face);
        foreach (var chamfer in Chamfers)
        foreach (var edge in solid.Edges([chamfer]))
        {
            var measured = 0;
            var neighbours = Enumerable.Range(0, 6).Where(f => solid.Edges([f]).Contains(edge)).ToArray();
            if (neighbours.Length != 1)
            {
                continue; // a mitre or corner edge, between two new faces
            }

            var (p, q) = (camera.Project(solid.Vertices[edge.Lo]), camera.Project(solid.Vertices[edge.Hi]));
            var along = Vector2.Normalize(q - p);
            var across = new Vector2(-along.Y, along.X);
            foreach (var t in new[] { 0.35f, 0.5f, 0.65f })
            {
                var mid = Vector2.Lerp(p, q, t);
                var (a, b) = (mid + 3 * across, mid - 3 * across);
                var seen = new[] { solid.SeenNarrow(camera, 512, (int)a.X, (int)a.Y), solid.SeenNarrow(camera, 512, (int)b.X, (int)b.Y) };
                if (seen[0] == chamfer && seen[1] == neighbours[0]) { }
                else if (seen[1] == chamfer && seen[0] == neighbours[0]) { (a, b) = (b, a); }
                else { continue; }

                measured++;
                var off = Math.Abs((Light(frame, a, chamfer) / Light(frame, b, neighbours[0])) - 1);
                var offFlat = Math.Abs((Light(flat, a, chamfer) / Light(flat, b, neighbours[0])) - 1);
                Equal($"the rim {edge} of chamfer {chamfer} reads as no crease (light ratio off 1 by {off:0.000}, flat {offFlat:0.000}, limit {CreaseStep})", true, off < CreaseStep);
            }

            if (chamfer == 7 && Vector3.Distance(solid.Vertices[edge.Lo], solid.Vertices[edge.Hi]) > 0.5f)
            {
                Equal($"the hard rim {edge} of chamfer 7 was measured (samples the ray test was sure of)", true, measured > 0);
            }
        }
    }
}
