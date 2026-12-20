using System.Globalization;
using System.Numerics;
using Carve.Debug;
using Carve.Scenario.Crate;
using Carve.Scenario.Shed;
using static Carve.Scenario.Shed.Checks;
using static Carve.Scenario.Cuts.CutsChecks;
using static Carve.Scenario.Cuts.CutsLook;

namespace Carve.Scenario.Cuts;

/// <summary>
/// T-316, corners at any vertex: a unit cube inset 0.12 on every face and recessed 0.08 (CrateBuild steps 3 and 4: 56
/// vertices, 54 faces), its 12 outer edges (found by <c>select</c>) bevelled at 0.02, segments 1 (6 edges at each corner, 3
/// bevelled: 72 vertices, 74 faces, T-311's corner by hand) and then 2 (strips of 2, each corner 3 triangles and a centre
/// triangle: 110 faces), seen close on the corner (1, 1, 1) at zoom 6, with the inset diagonals' slid points at 0.98 worked
/// by hand; then one panel mouth's four edges bevelled at 0.01, segments 1 (a 4-edge corner: 58 faces), close. Every pixel
/// is worked from get_mesh's positions; the cube's faces are coloured (T-374: six sides, walls, panels) and what the bevel adds is uncoloured, so grey. Break: <c>corner-mirror</c> predicts the geometry
/// mirrored in x.
/// </summary>
internal sealed class AnyVertexStage : ICutsStage
{
    private static readonly double[][] CubeVertices = [[0, 0, 0], [1, 0, 0], [1, 1, 0], [0, 1, 0], [0, 0, 1], [1, 0, 1], [1, 1, 1], [0, 1, 1]];
    private static readonly int[][] CubeFaces = [[0, 3, 2, 1], [4, 5, 6, 7], [0, 1, 5, 4], [3, 7, 6, 2], [0, 4, 7, 3], [1, 2, 6, 5]];
    private static readonly double[] CornerDirection = [0.9, 1, 1.1];
    private static readonly double[] MouthDirection = [0.6, 1, 0.8];
    private static readonly Vector3 Corner = new(1, 1, 1), Mouth = new(0.88f, 1, 0.88f);

    private static readonly string[] Sides = ["#D94C3D", "#3D7FD9", "#4CC94C", "#E0C03C", "#A04CD9", "#3CC9C9"];
    private const string Wall = "#3A4A6A", Panel = "#7A3A5E";

    private static string? FaceColour(int f) => f < 6 ? Panel : f < 30 ? Sides[(f - 6) / 4] : f < 54 ? Wall : null;

    private static string Number(double d) => d.ToString(CultureInfo.InvariantCulture);

    public async Task RunAsync(ScenarioDriver driver)
    {
        await CallJsonAsync(driver, "define_mesh", new { vertices = CubeVertices, faces = CubeFaces });
        Summary("inset", await CallJsonAsync(driver, "extrude", new { faces = new[] { 0, 1, 2, 3, 4, 5 }, distance = 0, inset = 0.12 }), 32, 30, true);
        Summary("recess", await CallJsonAsync(driver, "extrude", new { faces = new[] { 0, 1, 2, 3, 4, 5 }, distance = -0.08 }), 56, 54, true);

        // T-374: each cube side's four frame faces (6 to 29, four a side in order) have the side's colour, the recess walls (30 to 53) one dark colour and the panels (0 to 5) another; what a bevel adds joins unlike colours, so is uncoloured grey and stands out.
        for (var side = 0; side < 6; side++) { await CallJsonAsync(driver, "set_colour", new { faces = Enumerable.Range(6 + 4 * side, 4).ToArray(), colour = Sides[side] }); }
        await CallJsonAsync(driver, "set_colour", new { faces = Enumerable.Range(30, 24).ToArray(), colour = Wall });
        await CallJsonAsync(driver, "set_colour", new { faces = Enumerable.Range(0, 6).ToArray(), colour = Panel });
        var outer = (await CallJsonAsync(driver, "select", new { kind = "edges", where = "b < 8" })).GetProperty("edges");
        Equal("select: the outer edges", 12, outer.GetArrayLength());

        async Task<Solid> FrameAsync(string name, double[] direction, Vector3 target, Solid solid, string wire = "", int[]? highlight = null, int zoom = 6)
        {
            var camera = CameraOf(solid, direction, null, false, zoom, target);
            var args = highlight is null
                ? (object)new { direction, zoom, target = new[] { target.X, target.Y, target.Z } }
                : new { direction, zoom, target = new[] { target.X, target.Y, target.Z }, mode = "wireframe", highlight = new { faces = highlight } };
            var frame = await driver.CaptureAsync(name, args);
            var live = solid.Faces.Count(f => f.Loop.Length > 0);
            var verts = solid.Faces.SelectMany(f => f.Loop).Distinct().Count();
            var dir = ToVector(direction);
            var probes = Probes(solid, direction, null, target, 0.72f / zoom);
            var caption = $"512x512, direction ({string.Join(", ", direction.Select(Number))}), {wire}zoom {zoom}, target ({Number(Math.Round(target.X, 4))}, {Number(target.Y)}, {Number(Math.Round(target.Z, 4))}), {verts} vertices, {live} faces";
            if (highlight is null)
            {
                Equal($"{name}: the caption", caption, frame.Caption);
                Looked(frame, camera, solid, probes, f => Shade(FaceColour(f), solid.Normal(f), dir), [], name, corners: false);
                Contrast(frame, camera, solid);
            }
            else
            {
                Equal($"{name}: the caption", $"512x512, direction ({string.Join(", ", direction.Select(Number))}), wireframe, highlight {highlight.Length} faces, zoom {zoom}, target ({Number(Math.Round(target.X, 4))}, {Number(target.Y)}, {Number(Math.Round(target.Z, 4))}), {verts} vertices, {live} faces", frame.Caption);
                Wire(frame, camera, solid, direction, probes, highlight, frame.Caption!, corners: false, exclusion: 10);
            }

            return solid;
        }

        // The inset diagonals at the corner (1, 1, 1) slide 0.02 x sqrt 2 along themselves, to 0.02 in on two axes.
        void Slid(string what, Solid solid)
        {
            foreach (var p in new[] { new Vector3(0.98f, 1, 0.98f), new(0.98f, 0.98f, 1), new(1, 0.98f, 0.98f) })
            {
                Equal($"{what}: a vertex at the diagonal's slid point {p}", true, solid.Faces.SelectMany(f => f.Loop).Distinct().Any(v => Vector3.Distance(solid.Vertices[v], p) < 1e-4));
            }
        }

        static int Euler(Solid s) => s.Faces.SelectMany(f => f.Loop).Distinct().Count() - s.AllEdges().Length + s.Faces.Count(f => f.Loop.Length > 0);

        // 1. Segments 1: 3 chamfers, a corner triangle, and the diagonals' points.
        var one = await CallJsonAsync(driver, "bevel", new { edges = outer, width = 0.02, segments = 1 });
        Summary("segments 1", one, 72, 74, true);
        var solid1 = Mirrored(await Solid.ReadAsync(driver), "corner-mirror");
        Equal("segments 1: the surface is a sphere's (V - E + F)", 2, Euler(solid1));
        Slid("segments 1", solid1);
        await FrameAsync("corner-seg1", CornerDirection, Corner, solid1);
        Equal("undo: the bevel", "bevel", (await CallJsonAsync(driver, "undo", new { })).GetProperty("undone").GetString());

        // 2. Segments 2: each corner 3 triangles round a centre triangle, the same slid points.
        var two = await CallJsonAsync(driver, "bevel", new { edges = outer, width = 0.02, segments = 2 });
        Equal("segments 2: faces", 110, two.GetProperty("faces").GetInt32());
        Equal("segments 2: closed", true, two.GetProperty("closed").GetBoolean());
        var solid2 = Mirrored(await Solid.ReadAsync(driver), "corner-mirror");
        Equal("segments 2: the surface is a sphere's (V - E + F)", 2, Euler(solid2));
        Slid("segments 2", solid2);
        await FrameAsync("corner-seg2", CornerDirection, Corner, solid2);
        var fresh = Enumerable.Range(54, 56).ToArray();
        SameList("segments 2: created faces", fresh.Select(i => $"{i}"), Ids(two.GetProperty("created").GetProperty("faces").EnumerateArray()));
        await FrameAsync("corner-seg2-wire", CornerDirection, Corner, solid2, wire: "wireframe, ", highlight: fresh);
        Equal("undo: the bevel", "bevel", (await CallJsonAsync(driver, "undo", new { })).GetProperty("undone").GetString());

        // 3. One panel mouth, the top's: its four edges, straight through the mouth's 4-edge corners.
        var mouths = (await CallJsonAsync(driver, "select", new { kind = "edges", where = "a >= 8 and b < 32 and angle > 30" })).GetProperty("edges");
        Equal("select: the six mouths' edges", 24, mouths.GetArrayLength());
        var plain = await Solid.ReadAsync(driver);
        var top = mouths.EnumerateArray().Select(e => new[] { e[0].GetInt32(), e[1].GetInt32() })
            .Where(e => e.All(v => Math.Abs(plain.Vertices[v].Y - 1) < 1e-4)).ToArray();
        Equal("the top mouth has four edges", 4, top.Length);
        var made = await CallJsonAsync(driver, "bevel", new { edges = top, width = 0.01, segments = 1 });
        Equal("mouth: faces (4 strips, no corner: the bevel passes straight through each 4-edge vertex)", 58, made.GetProperty("faces").GetInt32());
        Equal("mouth: closed", true, made.GetProperty("closed").GetBoolean());
        var solidM = Mirrored(await Solid.ReadAsync(driver), "corner-mirror");
        Equal("mouth: the surface is a sphere's (V - E + F)", 2, Euler(solidM));
        await FrameAsync("mouth-bevel", MouthDirection, Mouth, solidM, zoom: 8);
    }
}
