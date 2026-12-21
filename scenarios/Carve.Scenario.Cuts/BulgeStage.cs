using System.Diagnostics;
using System.Numerics;
using System.Text.Json;
using Carve.Debug;
using Carve.Scenario.Crate;
using Carve.Scenario.Shed;
using static Carve.Scenario.Shed.Checks;
using static Carve.Scenario.Cuts.CutsChecks;
using Rgb = (int R, int G, int B);

namespace Carve.Scenario.Cuts;

/// <summary>
/// T-358, bulge: the CRT face (samples/crt-face.carve) built through the tools as T-357 built it in Core: a 0.30 x 0.225 x
/// 0.02 box, dark grey with its +x side orange, its +z face the group <c>glass</c> with planar UVs into [0, 0, 0.5, 1] and
/// the other five faces box-projected into [0.5, 0, 1, 1], <c>glass</c> tessellated at 0.01, bulged 4 mm (dome), set smooth
/// with every edge between two original sides hard. Checked from <c>get_mesh</c>: the deepest offset along the axis is the
/// depth, every rim vertex and every vertex outside the group is unmoved bit for bit, the UVs and colours are kept, and
/// <c>check</c> is silent; then the file saved is the sample, and reopened it holds the same. Five frames, every pixel
/// worked from the geometry by the Cuts ray test (<see cref="Solid"/>): shaded (the orange side, contrast, a mirrored camera
/// that must fail), the profile from +x (the silhouette above the rim line, a flat-glass control that must fail), the
/// wireframe (<see cref="BulgePatch.Wire"/>), the checker (cells continuous across the glass) and the wireframe close on
/// a rim corner (the rim where it was, the interior dropped). The breaks (<see cref="BulgeBreak"/>) are run in this process
/// against the same frames and tabled in <c>bulge-breaks.md</c>; <c>CARVE_CUTS_BREAK</c> makes the main checks predict wrongly.
/// </summary>
internal sealed class BulgeStage : ICutsStage
{
    private const string Slab = "#2e3033", Orange = "#ff8c1a";
    private const double Depth = 0.004;

    private static readonly double[][] Box =
        [[-0.15, -0.1125, -0.01], [0.15, -0.1125, -0.01], [0.15, 0.1125, -0.01], [-0.15, 0.1125, -0.01], [-0.15, -0.1125, 0.01], [0.15, -0.1125, 0.01], [0.15, 0.1125, 0.01], [-0.15, 0.1125, 0.01]];

    private static readonly int[][] BoxFaces = [[0, 3, 2, 1], [4, 5, 6, 7], [0, 1, 5, 4], [3, 7, 6, 2], [0, 4, 7, 3], [1, 2, 6, 5]];

    private static readonly double[] ThreeQuarterView = [1, 0.5, 0.7];
    private static readonly double[] WireView = [1, 0.8, 0.5];
    private static readonly double[] RimView = [1, 0.9, 0.7];
    private static readonly double[] FromX = [1, 0, 0];
    private static readonly double[] Straight = [0.2, 0.15, 1];
    private static readonly double[] ProfileTarget = [0, 0, 0.01];
    private static readonly double[] CornerTarget = [0.14, 0.1, 0.011];

    public async Task RunAsync(ScenarioDriver driver)
    {
        var clock = Stopwatch.StartNew();
        // The build, call for call as BulgeSamplesTests builds the sample in Core.
        await CallJsonAsync(driver, "clear", new { });
        // define_mesh, not primitive (the person's ruling, 2026-12-20): the same 8 vertices and 6 faces as Core's Primitives.Box, without the seams primitive writes.
        // The tessellate below reads max_edge as a float (0.01f), the sample was built with the double 0.01 (BulgeSamplesTests), and the box's 0.30 edge makes that a different grid: see CompareSample.
        await CallJsonAsync(driver, "define_mesh", new { name = "CRT face", vertices = Box, faces = BoxFaces });
        await CallJsonAsync(driver, "set_colour", new { colour = Slab, faces = new[] { 0, 1, 2, 3, 4, 5 } });
        await CallJsonAsync(driver, "set_colour", new { colour = Orange, faces = new[] { 5 } });
        await CallJsonAsync(driver, "define_group", new { name = "glass", faces = new[] { 1 } });
        await CallJsonAsync(driver, "project_uvs", new { method = "planar", view = "+z", faces = new[] { 1 }, into = new[] { 0, 0, 0.5, 1 } });
        await CallJsonAsync(driver, "project_uvs", new { method = "box", faces = new[] { 0, 2, 3, 4, 5 }, into = new[] { 0.5, 0, 1, 1 } });
        var cut = await CallJsonAsync(driver, "tessellate", new { max_edge = 0.01, group = "glass" });
        Equal("tessellate: warnings", 0, cut.GetProperty("warnings").GetArrayLength());
        var before = await Solid.ReadAsync(driver);
        var dressedBefore = await BulgePatch.DressingAsync(driver);

        var bulged = await CallJsonAsync(driver, "bulge", new { group = "glass", depth = Depth, profile = "dome" });
        Equal("bulge: closed", true, bulged.GetProperty("closed").GetBoolean());
        Equal("bulge: warnings", 0, bulged.GetProperty("warnings").GetArrayLength());
        var patchReport = bulged.GetProperty("patches")[0];
        var axis = ToVector(patchReport.GetProperty("axis").EnumerateArray().Select(a => a.GetDouble()).ToArray());
        Equal("bulge: the axis", Vector3.UnitZ, axis);
        Equal("bulge: the depth reported", Depth, patchReport.GetProperty("depth").GetDouble());

        var after = await Solid.ReadAsync(driver);
        var glass = Enumerable.Range(0, before.Faces.Length).Where(f => f == 1 || f >= 6).ToArray();
        var patch = new BulgePatch(before, glass, axis, Depth);
        Equal("bulge: the faces of the glass", glass.Length, bulged.GetProperty("faces").GetInt32() - 6 + 1);
        Equal("bulge: the vertices moved", patch.Inside.Count - patch.Rim.Count, bulged.GetProperty("moved").GetProperty("count").GetInt32());
        var main = patch.Predicted(after, BulgePatch.Selected);
        patch.Numbers("bulge", main);
        Equal("bulge: UVs, colours and groups kept", dressedBefore, await BulgePatch.DressingAsync(driver));
        await BulgePatch.SilentAsync(driver, "bulge");
        UvFormula(after, glass, await BulgePatch.ReadUvsAsync(driver));

        await CallTextAsync(driver, "set_shading", new { shading = "smooth" });
        var shown = JsonDocument.Parse(await CallTextAsync(driver, "get_mesh", new { include = new[] { "edges" } })).RootElement;
        var hard = shown.GetProperty("edges").EnumerateArray().Select(e => (Edge: e.GetProperty("vertices").EnumerateArray().Select(v => v.GetInt32()).ToArray(), Faces: e.GetProperty("faces").EnumerateArray().Select(f => f.GetInt32()).ToArray()))
            .Where(e => e.Faces.Length == 2 && Side(e.Faces[0]) != Side(e.Faces[1])).Select(e => e.Edge).ToArray();
        Equal("mark_edges: the edges between two original sides", 116, hard.Length);
        await CallJsonAsync(driver, "mark_edges", new { edges = hard, hard = true });
        await BulgePatch.SilentAsync(driver, "smooth");

        // The frames.
        var (min, max) = BulgePatch.Bounds(after);
        await ShadedAsync(driver, min, max, main, new HashSet<int>(glass));
        var profile = await ProfileAsync(driver, min, max, main, patch, after);
        var wire = await WireAsync(driver, min, max, main, new HashSet<int>(glass));
        await CheckerAsync(driver, min, max, after, glass);
        var rim = await RimAsync(driver, min, max, main, new HashSet<int>(glass), patch, after);

        // The breaks, against the same frames and the same numbers.
        Table(driver, patch, after, profile, wire, rim, new HashSet<int>(glass));

        // Saved, the file is the sample; reopened, the numbers hold.
        var saved = Path.Combine(driver.RunFolder, "crt-face.carve");
        await CallTextAsync(driver, "save", new { path = saved });
        CompareSample(driver, saved, "crt-face.carve");
        await CallJsonAsync(driver, "open", new { path = saved });
        var again = await Solid.ReadAsync(driver);
        patch.Numbers("reopened", patch.Predicted(again, BulgePatch.Selected));
        for (var v = 0; v < after.Vertices.Length; v++) Equal($"reopened: vertex {v}", after.Vertices[v], again.Vertices[v]);
        Equal("reopened: UVs, colours and groups kept", dressedBefore, await BulgePatch.DressingAsync(driver));
        await BulgePatch.SilentAsync(driver, "reopened");
        await CallJsonAsync(driver, "clear", new { });
        Console.Error.WriteLine($"BULGE stage time {clock.Elapsed.TotalSeconds:F1} s");
    }

    /// <summary>The original side a face belongs to: a piece of the glass (id 6 or over) is the +z face, 1.</summary>
    private static int Side(int face) => face < 6 ? face : 1;

    /// <summary>The glass's planar UVs are the formula the sample states: u = (x + 0.15) / 0.3 * 0.5, v = 0.5 - y / 0.6, the bulge having moved z only.</summary>
    private static void UvFormula(Solid after, int[] glass, Dictionary<int, Vector2[]> uvs)
    {
        foreach (var f in glass)
        {
            var loop = after.Faces[f].Loop;
            for (var k = 0; k < loop.Length; k++)
            {
                var p = after.Vertices[loop[k]];
                var want = new Vector2((p.X + 0.15f) / 0.3f * 0.5f, 0.5f - p.Y / 0.6f);
                if (Vector2.Distance(want, uvs[f][k]) > 1e-5f) Note($"uvs: glass face {f} corner {k} at {p} is {uvs[f][k]}, the planar formula gives {want}");
            }
        }
    }

    /// <summary>A flat face's colour at a point: T-82's light along the camera's axis, the specular from the eye to that point (<see cref="CutsChecks.Lit(string, Vector3, Camera, Vector3)"/>).</summary>
    private static Func<int, Vector3, Rgb?> Colours(Solid solid, Camera camera) => (face, p) => face switch
    {
        0 or 2 or 3 or 4 => Lit(Slab, solid.Normal(face), camera, p),
        5 => Lit(Orange, solid.Normal(5), camera, p),
        _ => null,
    };

    /// <summary>A 40 x 40 grid on the plane through the bounds' centre facing the eye, reaching past the silhouette on every side.</summary>
    private static (string, Vector3)[] Plane(Vector3 min, Vector3 max, Vector3 toEye)
    {
        var centre = (min + max) / 2;
        var radius = (max - min).Length() / 2;
        var n = Vector3.Normalize(toEye);
        var right = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, n));
        var up = Vector3.Cross(n, right);
        var steps = Enumerable.Range(0, 40).Select(i => (i / 39f * 2 - 1) * radius).ToArray();
        return [.. Grid("the plane", steps, (u, v) => centre + right * u + up * v)];
    }

    // 1. Shaded from the three-quarter view: the orange +x side in sight, each flat face its predicted colour, the glass seen, contrast.
    private static async Task ShadedAsync(ScenarioDriver driver, Vector3 min, Vector3 max, Solid solid, HashSet<int> glass)
    {
        var camera = new Camera(min, max, ToVector(ThreeQuarterView), 512);
        var frame = await driver.CaptureAsync("bulge-crt-shaded", new { direction = ThreeQuarterView });
        Caption(frame, $"512x512, direction (1, 0.5, 0.7), {solid.Vertices.Length} vertices, {solid.Faces.Length} faces");
        var probes = Plane(min, max, camera.Direction);
        var colours = Colours(solid, camera);
        Look(frame, camera, solid, probes, colours, [], "the CRT face, shaded");
        Contrast(frame, camera, solid);

        // The +x side is orange and sits on one side of the view: a mirrored camera must not match the frame.
        var mirrored = new Camera(min, max, new Vector3(-1, 0.5f, 0.7f), 512);
        var mirroredColours = Colours(solid, mirrored);
        var failed = Noted(() => Look(frame, mirrored, solid, probes, mirroredColours, [], "the mirrored camera"));
        if (failed == 0) Note($"{frame.Name}: a mirrored camera matched the frame: the orange side does not tell the view's sides apart");
        Console.Error.WriteLine($"BULGE shaded: the mirrored camera noted {failed} failures");
    }

    private static Camera ProfileCamera(Vector3 min, Vector3 max) => new(min, max, ToVector(FromX), 512, false, null, 2, ToVector(ProfileTarget));

    private static IEnumerable<Vector3> ProfileProbes() => new[] { 0f, 0.04f, -0.04f }.Select(y => new Vector3(0, y, 0.01f));

    // 2. The profile from +x, zoomed 2 on the rim line: the silhouette above it.
    private static async Task<ScenarioFrame> ProfileAsync(ScenarioDriver driver, Vector3 min, Vector3 max, Solid solid, BulgePatch patch, Solid after)
    {
        var camera = ProfileCamera(min, max);
        var frame = await driver.CaptureAsync("bulge-crt-profile", new { direction = FromX, zoom = 2, target = ProfileTarget });
        Caption(frame, $"512x512, direction (1, 0, 0), zoom 2, target (0, 0, 0.01), {solid.Vertices.Length} vertices, {solid.Faces.Length} faces");
        Size(frame, 512, 512);
        Corners(frame);
        var columns = BulgePatch.Silhouette(frame, camera, solid, ProfileProbes(), "the glass's profile");
        var flat = BulgePatch.Silhouette(frame, camera, patch.Predicted(after, BulgeBreak.Flat), [], "");
        var flatColumns = ProfileProbes().Select(p => BulgePatch.Boundary(patch.Predicted(after, BulgeBreak.Flat), camera, camera.Pixel(p).Y)).ToArray();
        Console.Error.WriteLine($"BULGE profile: silhouette columns {string.Join(", ", columns)}; flat glass would start at {string.Join(", ", flatColumns)}");
        var rise = columns.Zip(flatColumns, (c, f) => Math.Abs(f - c)).ToArray();
        if (rise[0] < 8) Note($"{frame.Name}: the glass rises only {rise[0]} pixels above the rim line at the centre: the flat control cannot tell");
        return frame;
    }

    // 3. The wireframe from a three-quarter view with the glass's near-upright lattice edges off half-pixel positions: the lattice edges and the rest.
    private static async Task<ScenarioFrame> WireAsync(ScenarioDriver driver, Vector3 min, Vector3 max, Solid solid, HashSet<int> glass)
    {
        var camera = new Camera(min, max, ToVector(WireView), 512);
        var frame = await driver.CaptureAsync("bulge-crt-wireframe", new { direction = WireView, mode = "wireframe" });
        Caption(frame, $"512x512, direction (1, 0.8, 0.5), wireframe, {solid.Vertices.Length} vertices, {solid.Faces.Length} faces");
        Size(frame, 512, 512);
        Corners(frame);
        var (lattice, allowed, others) = BulgePatch.Wire(frame, camera, solid, glass, "the CRT face's edges");
        Console.Error.WriteLine($"BULGE wireframe: {lattice} lattice edges checked, {allowed} needed the 3/4-coverage allowance; {others} other edges checked plain");
        if (lattice < 500) Note($"{frame.Name}: only {lattice} lattice edges were in sight");
        return frame;
    }

    // 4. The checker from nearly straight on: each cell of the glass's columns is its column's hue, and the cells alternate in light.
    private static async Task CheckerAsync(ScenarioDriver driver, Vector3 min, Vector3 max, Solid solid, int[] glass)
    {
        var camera = new Camera(min, max, ToVector(Straight), 512);
        var frame = await driver.CaptureAsync("bulge-crt-checker", new { direction = Straight, mode = "checker" });
        Caption(frame, $"512x512, direction (0.2, 0.15, 1), checker, {solid.Vertices.Length} vertices, {solid.Faces.Length} faces");
        Size(frame, 512, 512);
        Corners(frame);
        var uvs = await BulgePatch.ReadUvsAsync(driver);
        // A point of the glass at a UV, found in the triangle whose UVs hold it.
        (int Face, Vector3 At)? At(Vector2 uv)
        {
            foreach (var f in glass)
            {
                var (loop, t) = (solid.Faces[f].Loop, uvs[f]);
                var (d, e) = (t[1] - t[0], t[2] - t[0]);
                var det = d.X * e.Y - d.Y * e.X;
                if (Math.Abs(det) < 1e-12f) continue;
                var q = uv - t[0];
                var (s, r) = ((q.X * e.Y - q.Y * e.X) / det, (d.X * q.Y - d.Y * q.X) / det);
                if (s < 0 || r < 0 || s + r > 1) continue;
                var (a, b, c) = (solid.Vertices[loop[0]], solid.Vertices[loop[1]], solid.Vertices[loop[2]]);
                return (f, a + s * (b - a) + r * (c - a));
            }

            return null;
        }

        var centres = new Dictionary<(int, int), (int X, int Y)>();
        int tested = 0, cells = 0;
        for (var column = 0; column < 4; column++)
        for (var row = 0; row < 8; row++)
        {
            foreach (var (fu, fv) in new[] { (0.5f, 0.5f), (0.3f, 0.3f), (0.7f, 0.3f), (0.3f, 0.7f), (0.7f, 0.7f) })
            {
                if (At(new Vector2((column + fu) / 8, (row + fv) / 8)) is not { } hit) continue;
                var (x, y) = camera.Pixel(hit.At);
                var (o, d) = camera.Ray(x, y);
                if (solid.FirstHit(o, d) != hit.Face) continue;
                var p = frame.Pixel(x, y);
                var (ok, expected, nearest) = CheckerColours.Judge(p.R, p.G, p.B, true, column, row);
                tested++;
                if (!ok) Note($"{frame.Name}: the glass at uv ({(column + fu) / 8:F3}, {(row + fv) / 8:F3}), pixel ({x}, {y}) is {p}: expected {expected}, the nearest hue is column {nearest}");
                if (fu == 0.5f) { centres[(column, row)] = (x, y); cells++; }
            }
        }

        var pairs = 0;
        foreach (var ((column, row), light) in centres.Where(c => (c.Key.Item1 + c.Key.Item2) % 2 == 0))
        {
            if (!centres.TryGetValue((column, row + 1), out var dark)) continue;
            pairs++;
            var (lp, dp) = (frame.Pixel(light.X, light.Y), frame.Pixel(dark.X, dark.Y));
            if (CheckerColours.Value(lp.R, lp.G, lp.B) <= CheckerColours.Value(dp.R, dp.G, dp.B))
                Note($"{frame.Name}: the light cell ({column}, {row}) at {light} is {lp}, no brighter than the dark cell below it at {dark}, {dp}");
        }

        Console.Error.WriteLine($"BULGE checker: {tested} samples in {cells} cells, {pairs} light-over-dark pairs");
        if (cells < 8 || pairs < 3) Note($"{frame.Name}: only {cells} cells and {pairs} pairs were in clear sight");
    }

    private static Camera RimCamera(Vector3 min, Vector3 max) => new(min, max, ToVector(RimView), 512, false, null, 8, ToVector(CornerTarget));

    // 5. The wireframe, zoom 8 on the +x +y rim corner: the rim lines where the box has them, the interior lattice dropped.
    private static async Task<ScenarioFrame> RimAsync(ScenarioDriver driver, Vector3 min, Vector3 max, Solid solid, HashSet<int> glass, BulgePatch patch, Solid after)
    {
        var camera = RimCamera(min, max);
        var frame = await driver.CaptureAsync("bulge-crt-rim", new { direction = RimView, zoom = 8, target = CornerTarget, mode = "wireframe" });
        Caption(frame, $"512x512, direction (1, 0.9, 0.7), wireframe, zoom 8, target (0.14, 0.1, 0.011), {solid.Vertices.Length} vertices, {solid.Faces.Length} faces");
        Size(frame, 512, 512);
        var (lattice, allowed, others) = BulgePatch.Wire(frame, camera, solid, glass, "the rim corner's edges");
        var flat = patch.Predicted(after, BulgeBreak.Flat);
        // The drop: the interior vertices in the frame are this many pixels from where flat glass would put them.
        var drops = patch.Inside.Where(v => !patch.Rim.Contains(v)).Select(v => (camera.Project(after.Vertices[v]), camera.Project(flat.Vertices[v])))
            .Where(p => p.Item1.X is > 6 and < 505 && p.Item1.Y is > 6 and < 505).Select(p => Vector2.Distance(p.Item1, p.Item2)).ToArray();
        var rimPixels = patch.Rim.Select(v => camera.Project(after.Vertices[v])).Count(p => p.X is > 6 and < 505 && p.Y is > 6 and < 505);
        Console.Error.WriteLine($"BULGE rim: {lattice} lattice edges ({allowed} on the allowance) and {others} other edges checked; {drops.Length} interior vertices in frame, dropped {(drops.Length > 0 ? drops.Min() : 0):F1} to {(drops.Length > 0 ? drops.Max() : 0):F1} px; {rimPixels} rim vertices in frame");
        if (others < 1 || rimPixels < 4) Note($"{frame.Name}: only {others} rim edges and {rimPixels} rim vertices in sight");
        if (drops.Length == 0 || drops.Max() < 3) Note($"{frame.Name}: the interior drops under 3 pixels from flat: the flat control cannot tell");
        return frame;
    }

    private static void Table(ScenarioDriver driver, BulgePatch patch, Solid after, ScenarioFrame profile, ScenarioFrame wire, ScenarioFrame rim, HashSet<int> glass)
    {
        var (min, max) = BulgePatch.Bounds(after);
        var lines = new List<string> { "| break | numbers | profile | wireframe | rim corner | caught |", "|---|---|---|---|---|---|" };
        foreach (var wrong in new[] { BulgeBreak.None, BulgeBreak.Flat, BulgeBreak.Sign, BulgeBreak.RimMoved })
        {
            var predicted = patch.Predicted(after, wrong);
            var n = Noted(() => patch.Numbers("break", predicted));
            var p = Noted(() => BulgePatch.Silhouette(profile, ProfileCamera(min, max), predicted, ProfileProbes(), "break"));
            var w = Noted(() => BulgePatch.Wire(wire, new Camera(min, max, ToVector(WireView), 512), predicted, glass, "break"));
            var r = Noted(() => BulgePatch.Wire(rim, RimCamera(min, max), predicted, glass, "break"));
            var caught = n + p + w + r > 0;
            lines.Add($"| {(wrong == BulgeBreak.None ? "none (the real prediction)" : wrong)} | {n} | {p} | {w} | {r} | {(caught ? "yes" : "no")} |");
            if (wrong == BulgeBreak.None && caught) Note($"the break table: the real prediction noted {n + p + w + r} failures");
            if (wrong != BulgeBreak.None && !caught) Note($"the break table: {wrong} was not caught by any check");
        }

        File.WriteAllLines(Path.Combine(driver.RunFolder, "bulge-breaks.md"), lines);
        foreach (var l in lines) Console.Error.WriteLine("BULGE " + l);
    }

    /// <summary>The sample is the file the scenario saved, byte for byte (the writer is deterministic), kept beside this assembly by the project file.</summary>
    private static void CompareSample(ScenarioDriver driver, string saved, string name)
    {
        var sample = Path.Combine(Path.GetDirectoryName(typeof(BulgeStage).Assembly.Location) ?? AppContext.BaseDirectory, name);
        if (!File.Exists(sample)) driver.Fail($"samples/{name} is missing: copy {saved} there");
        if (!File.ReadAllBytes(sample).AsSpan().SequenceEqual(File.ReadAllBytes(saved))) Note($"samples/{name} is not what the scenario builds: {saved} differs");
    }
}
