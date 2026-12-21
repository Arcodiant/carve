using System.Diagnostics;
using System.Numerics;
using System.Text.Json;
using Carve.Debug;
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
/// <c>check</c> is silent; then the file saved is the sample, and reopened it holds the same. Seven frames, every pixel
/// worked from the geometry by the Cuts ray test (<see cref="Solid"/>): shaded (the orange side, the smooth glass's interpolated normals, contrast, a mirrored camera
/// and the orange on the other side, both of which must fail), the profile from +x (the silhouette above the rim line, a flat-glass control that must fail), the
/// wireframe (<see cref="BulgePatch.Wire"/>) and its close view of the glass's middle (the one wireframe whose lattice a flat glass misses), the checker (cells continuous across the glass) and the wireframe close on
/// a rim corner (the rim where it was, the interior dropped), and the section (<c>bulge-crt-section</c>, the piece cut through x = 0 and seen edge-on). The breaks (<see cref="BulgeBreak"/>) are run in this process
/// against the same frames and tabled in <c>bulge-breaks.md</c>; <c>CARVE_CUTS_BREAK</c> makes the main checks predict wrongly.
/// </summary>
internal sealed class BulgeStage : ICutsStage
{
    private const string Slab = "#2e3033", Orange = "#ff8c1a";
    private const double Depth = 0.004;

    private static readonly double[][] Box =
        [[-0.15, -0.1125, -0.01], [0.15, -0.1125, -0.01], [0.15, 0.1125, -0.01], [-0.15, 0.1125, -0.01], [-0.15, -0.1125, 0.01], [0.15, -0.1125, 0.01], [0.15, 0.1125, 0.01], [-0.15, 0.1125, 0.01]];

    private static readonly double[] ThreeQuarterView = [1, 0.5, 0.7];
    private static readonly double[] WireView = [1, 0.8, 0.5];
    private static readonly double[] RimView = [1, 0.9, 0.7];
    private static readonly double[] CloseView = [1, 1.15, 0.68];
    private static readonly double[] CloseTarget = [0.005, 0.002, 0.012];
    private const float CloseZoom = 6;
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
        await CallJsonAsync(driver, "define_mesh", new { name = "CRT face", vertices = Box, faces = BulgePatch.BoxFaces });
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
        var patch = new BulgePatch(before, glass, axis, Depth, ToVector(CornerTarget));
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
        var shaded = await ShadedAsync(driver, min, max, main, new HashSet<int>(glass));
        var profile = await ProfileAsync(driver, min, max, main, patch, after);
        var wire = await WireAsync(driver, min, max, main, new HashSet<int>(glass));
        var close = await CloseAsync(driver, min, max, main, new HashSet<int>(glass));
        var checker = await CheckerAsync(driver, min, max, after, glass);
        var rim = await RimAsync(driver, min, max, main, new HashSet<int>(glass), patch, after);
        var section = await SectionAsync(driver, min, max, main, after);

        // The breaks, against the same frames and the same numbers.
        Table(driver, patch, after, shaded, profile, wire, close, rim, section, checker, new HashSet<int>(glass));

        // Saved, the file is the sample; reopened, the numbers hold.
        var saved = Path.Combine(driver.RunFolder, "crt-face.carve");
        await CallTextAsync(driver, "save", new { path = saved });
        BulgePatch.CompareSample(driver, saved, "crt-face.carve");
        await CallJsonAsync(driver, "open", new { path = saved });
        var again = await Solid.ReadAsync(driver);
        patch.Numbers("reopened", patch.Predicted(again, BulgePatch.Selected));
        BulgePatch.SameVertices("reopened", after, again);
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

    /// <summary>
    /// The smooth glass's normal at each vertex, as Core's <c>Shading.Corners</c> works it: every edge inside the glass is soft and every
    /// edge to another original side is hard, so a glass vertex averages the normals of the glass pieces round it, each weighted by its
    /// corner angle there. The pieces are triangles.
    /// </summary>
    private static Dictionary<int, Vector3> GlassNormals(Solid solid, HashSet<int> glass)
    {
        var sums = new Dictionary<int, Vector3>();
        foreach (var f in glass.Where(f => !solid.IsDeleted(f) && solid.Faces[f].Loop.Length == 3))
        {
            var (loop, n) = (solid.Faces[f].Loop, solid.Normal(f));
            for (var k = 0; k < 3; k++)
            {
                var (at, next, previous) = (solid.Vertices[loop[k]], solid.Vertices[loop[(k + 1) % 3]], solid.Vertices[loop[(k + 2) % 3]]);
                var (a, b) = (next - at, previous - at);
                var angle = MathF.Atan2(Vector3.Cross(a, b).Length(), Vector3.Dot(a, b));
                sums[loop[k]] = sums.GetValueOrDefault(loop[k]) + (angle * n);
            }
        }

        return sums.ToDictionary(p => p.Key, p => Vector3.Normalize(p.Value));
    }

    /// <summary>
    /// A glass piece's colour at the point a ray meets it: the normal interpolated from its three corners' by the point's barycentric
    /// coordinates (the renderer's per-pixel normal, perspective-correct as the point is in space) and lit as a flat face is, the
    /// specular from the eye to the point (<see cref="CutsChecks.Lit(string, Vector3, Camera, Vector3)"/>).
    /// </summary>
    private static Rgb? GlassColour(Solid solid, Dictionary<int, Vector3> corners, Camera camera, int face, Vector3 p)
    {
        var loop = solid.Faces[face].Loop;
        if (loop.Length != 3) return null;
        var (a, b, c) = (solid.Vertices[loop[0]], solid.Vertices[loop[1]], solid.Vertices[loop[2]]);
        var (e1, e2, e3) = (b - a, c - a, p - a);
        var (d11, d12, d22, d31, d32) = (Vector3.Dot(e1, e1), Vector3.Dot(e1, e2), Vector3.Dot(e2, e2), Vector3.Dot(e3, e1), Vector3.Dot(e3, e2));
        var det = (d11 * d22) - (d12 * d12);
        var (wb, wc) = (((d22 * d31) - (d12 * d32)) / det, ((d11 * d32) - (d12 * d31)) / det);
        var n = ((1 - wb - wc) * corners[loop[0]]) + (wb * corners[loop[1]]) + (wc * corners[loop[2]]);
        return Lit(Slab, n, camera, p);
    }

    /// <summary>
    /// A face's colour at a point: the flat slab sides and the orange +x one as T-82's light gives them, the smooth glass by
    /// <see cref="GlassColour"/>. <paramref name="markOnTheOtherSide"/> predicts the orange on the -x side instead (a control that must fail).
    /// </summary>
    private static Func<int, Vector3, Rgb?> Colours(Solid solid, Camera camera, HashSet<int> glass, bool markOnTheOtherSide = false)
    {
        var corners = GlassNormals(solid, glass);
        return (face, p) => glass.Contains(face) ? GlassColour(solid, corners, camera, face, p) : face switch
        {
            0 or 2 or 3 => Lit(Slab, solid.Normal(face), camera, p),
            4 => Lit(markOnTheOtherSide ? Orange : Slab, solid.Normal(4), camera, p),
            5 => Lit(markOnTheOtherSide ? Slab : Orange, solid.Normal(5), camera, p),
            _ => null,
        };
    }

    /// <summary>The shaded frame, its camera and the probes it was looked at by, for the break table.</summary>
    private sealed record Shaded(ScenarioFrame Frame, Camera Camera, (string, Vector3)[] Probes);

    // 1. Shaded from the three-quarter view: the orange +x side in sight, each flat face its predicted colour, the smooth glass its interpolated one, contrast.
    private static async Task<Shaded> ShadedAsync(ScenarioDriver driver, Vector3 min, Vector3 max, Solid solid, HashSet<int> glass)
    {
        var camera = new Camera(min, max, ToVector(ThreeQuarterView), 512);
        var frame = await driver.CaptureAsync("bulge-crt-shaded", new { direction = ThreeQuarterView });
        Caption(frame, $"512x512, direction (1, 0.5, 0.7), {solid.Vertices.Length} vertices, {solid.Faces.Length} faces");
        var probes = BulgePatch.Plane((min + max) / 2, (max - min).Length() / 2, camera.Direction);
        Look(frame, camera, solid, probes, Colours(solid, camera, glass), [], "the CRT face, shaded");
        Contrast(frame, camera, solid);

        // The +x side is orange and sits on one side of the view: a mirrored camera must not match the frame.
        var mirrored = new Camera(min, max, new Vector3(-1, 0.5f, 0.7f), 512);
        var mirroredColours = Colours(solid, mirrored, glass);
        var failed = Noted(() => Look(frame, mirrored, solid, probes, mirroredColours, [], "the mirrored camera"));
        if (failed == 0) Note($"{frame.Name}: a mirrored camera matched the frame: the view's sides are not told apart");
        Console.Error.WriteLine($"BULGE shaded: the mirrored camera noted {failed} failures");

        // The mark's own part: the same camera, the orange predicted on the -x side (the opposite one) instead of the +x side.
        var swapped = Noted(() => Look(frame, camera, solid, probes, Colours(solid, camera, glass, true), [], "the mark on the -x side"));
        if (swapped == 0) Note($"{frame.Name}: the orange predicted on the -x side matched the frame: the mark does not tell the sides apart");
        Console.Error.WriteLine($"BULGE shaded: the orange on the -x side noted {swapped} failures");

        // The contrast control: the orange side alone is flat, its luma spread under the floor.
        var flat = Noted(() => Contrast(frame, camera, solid, f => f == 5));
        if (flat == 0) Note($"{frame.Name}: the contrast of one flat face passed: the contrast check cannot fail");
        return new Shaded(frame, camera, probes);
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

    private static Camera CloseCamera(Vector3 min, Vector3 max) => new(min, max, ToVector(CloseView), 512, false, null, CloseZoom, ToVector(CloseTarget));

    // 3b. The wireframe zoomed 6 on the middle of the glass: where the dome stands 4 mm off the rim line, so a flat glass puts the lattice edges tens of pixels from the frame's (direction and target found by trying: at the others tried a lattice edge fell on a pixel boundary, past even the 3/4 allowance; the shaded colours cannot tell: the glass is dark and its tilt of 3 degrees moves a pixel by 1 level, under the colour limit of 2).
    private static async Task<ScenarioFrame> CloseAsync(ScenarioDriver driver, Vector3 min, Vector3 max, Solid solid, HashSet<int> glass)
    {
        var camera = CloseCamera(min, max);
        var frame = await driver.CaptureAsync("bulge-crt-wire-close", new { direction = CloseView, zoom = CloseZoom, target = CloseTarget, mode = "wireframe" });
        Caption(frame, $"512x512, direction (1, 1.15, 0.68), wireframe, zoom 6, target (0.005, 0.002, 0.012), {solid.Vertices.Length} vertices, {solid.Faces.Length} faces");
        Size(frame, 512, 512);
        var (lattice, allowed, others) = BulgePatch.Wire(frame, camera, solid, glass, "the glass's middle");
        Console.Error.WriteLine($"BULGE close wireframe: {lattice} lattice edges checked, {allowed} needed the 3/4-coverage allowance; {others} other edges checked plain");
        if (lattice < 100) Note($"{frame.Name}: only {lattice} lattice edges were in sight");
        return frame;
    }

    // 4. The checker from nearly straight on: each cell of the glass's columns is its column's hue, and the cells alternate in light.
    private static async Task<Checked> CheckerAsync(ScenarioDriver driver, Vector3 min, Vector3 max, Solid solid, int[] glass)
    {
        var camera = new Camera(min, max, ToVector(Straight), 512);
        var frame = await driver.CaptureAsync("bulge-crt-checker", new { direction = Straight, mode = "checker" });
        Caption(frame, $"512x512, direction (0.2, 0.15, 1), checker, {solid.Vertices.Length} vertices, {solid.Faces.Length} faces");
        Size(frame, 512, 512);
        Corners(frame);
        var uvs = await BulgePatch.ReadUvsAsync(driver);
        var (tested, cells, pairs) = BulgePatch.Checker(frame, camera, solid, glass, uvs);
        Console.Error.WriteLine($"BULGE checker: {tested} samples in {cells} cells, {pairs} light-over-dark pairs");
        if (cells < 8 || pairs < 3) Note($"{frame.Name}: only {cells} cells and {pairs} pairs were in clear sight");
        var failed = BulgePatch.CheckerControl(frame, camera, solid, glass, uvs);
        Console.Error.WriteLine($"BULGE checker: the mirrored UVs noted {failed} failures");
        return new Checked(frame, camera, uvs);
    }

    /// <summary>The checker frame, its camera and the UVs it was held to, for the break table.</summary>
    private sealed record Checked(ScenarioFrame Frame, Camera Camera, Dictionary<int, Vector2[]> Uvs);

    private static Camera RimCamera(Vector3 min, Vector3 max) => new(min, max, ToVector(RimView), 512, false, null, 8, ToVector(CornerTarget));

    // 5. The wireframe, zoom 8 on the +x +y rim corner: the rim lines where the box has them, the interior lattice dropped.
    private static async Task<ScenarioFrame> RimAsync(ScenarioDriver driver, Vector3 min, Vector3 max, Solid solid, HashSet<int> glass, BulgePatch patch, Solid after)
    {
        var camera = RimCamera(min, max);
        var frame = await driver.CaptureAsync("bulge-crt-rim", new { direction = RimView, zoom = 8, target = CornerTarget, mode = "wireframe" });
        Caption(frame, $"512x512, direction (1, 0.9, 0.7), wireframe, zoom 8, target (0.14, 0.1, 0.011), {solid.Vertices.Length} vertices, {solid.Faces.Length} faces");
        Size(frame, 512, 512);
        var (lattice, allowed, others) = BulgePatch.Wire(frame, camera, solid, glass, "the rim corner's edges");
        // The drop: the interior vertices in the frame are this many pixels from where flat glass would put them.
        var (count, least, most, rimPixels) = patch.RimDrop(camera, after);
        Console.Error.WriteLine($"BULGE rim: {lattice} lattice edges ({allowed} on the allowance) and {others} other edges checked; {count} interior vertices in frame, dropped {least:F1} to {most:F1} px; {rimPixels} rim vertices in frame");
        if (others < 1 || rimPixels < 4) Note($"{frame.Name}: only {others} rim edges and {rimPixels} rim vertices in sight");
        if (count == 0 || most < 3) Note($"{frame.Name}: the interior drops under 3 pixels from flat: the flat control cannot tell");
        return frame;
    }

    /// <summary>The section's scans: rows across the cap at nine heights along y, the glass's edge on the left (+z is screen left from +x).</summary>
    private static Section.Scan[] SectionScans(Camera camera) =>
        Enumerable.Range(-4, 9).Select(k => new Section.Scan($"the row at y {k * 0.0225:F4}", true, camera.Pixel(new Vector3(0, k * 0.0225f, 0)).Y)).ToArray();

    // 6. T-393: the section through x = 0 seen edge-on from +x, orthographic at 1024: the cap, light grey on the background,
    // its glass edge bowed out 4 mm in the middle against its straight back edge.
    private static async Task<(ScenarioFrame Frame, Camera Camera)> SectionAsync(ScenarioDriver driver, Vector3 min, Vector3 max, Solid solid, Solid after)
    {
        var clock = Stopwatch.StartNew();
        var (frame, camera, counts) = await Section.CaptureAsync(driver, "bulge-crt-section", min, max);
        Caption(frame, $"1024x1024, direction (1, 0, 0), orthographic, {counts}");
        var undone = await Solid.ReadAsync(driver);
        BulgePatch.SameVertices("section: undo", after, undone);
        var scans = SectionScans(camera);
        var held = Section.Check(frame, camera, solid, scans, Fill, (_, _) => null, "the CRT face's section");
        var (curve, _) = Section.Legible(frame, camera, solid, scans);
        Console.Error.WriteLine($"BULGE section: {held} pixels held by the cap's edge, the edge moves {curve} px from the rim rows to the middle, {clock.Elapsed.TotalSeconds:F1} s with the capture");
        return (frame, camera);
    }

    private static void Table(ScenarioDriver driver, BulgePatch patch, Solid after, Shaded shaded, ScenarioFrame profile, ScenarioFrame wire, ScenarioFrame close, ScenarioFrame rim, (ScenarioFrame Frame, Camera Camera) section, Checked checker, HashSet<int> glass)
    {
        var (min, max) = BulgePatch.Bounds(after);
        var lines = new List<string> { "| break | numbers | shaded | profile | wireframe | close wire | rim corner | section | legible | contrast | checker | caught |", "|---|---|---|---|---|---|---|---|---|---|---|---|" };
        foreach (var wrong in new[] { BulgeBreak.None, BulgeBreak.Flat, BulgeBreak.Sign, BulgeBreak.RimMoved })
        {
            var predicted = patch.Predicted(after, wrong);
            var n = Noted(() => patch.Numbers("break", predicted));
            var sh = Noted(() => Look(shaded.Frame, shaded.Camera, predicted, shaded.Probes, Colours(predicted, shaded.Camera, glass), [], "break"));
            var p = Noted(() => BulgePatch.Silhouette(profile, ProfileCamera(min, max), predicted, ProfileProbes(), "break"));
            var w = Noted(() => BulgePatch.Wire(wire, new Camera(min, max, ToVector(WireView), 512), predicted, glass, "break"));
            var cw = Noted(() => BulgePatch.Wire(close, CloseCamera(min, max), predicted, glass, "break"));
            var r = Noted(() => BulgePatch.Wire(rim, RimCamera(min, max), predicted, glass, "break"));
            var c = Noted(() => Section.Check(section.Frame, section.Camera, predicted, SectionScans(section.Camera), Fill, (_, _) => null, "break"));
            var l = Noted(() => Section.Legible(section.Frame, section.Camera, predicted, SectionScans(section.Camera)));
            var caught = n + sh + p + w + cw + r + c + l > 0;
            lines.Add($"| {(wrong == BulgeBreak.None ? "none (the real prediction)" : wrong)} | {n} | {sh} | {p} | {w} | {cw} | {r} | {c} | {l} | - | - | {(caught ? "yes" : "no")} |");
            if (wrong == BulgeBreak.None && caught) Note($"the break table: the real prediction noted {n + sh + p + w + cw + r + c + l} failures");
            if (wrong is BulgeBreak.Flat or BulgeBreak.Sign && c == 0) Note($"the break table: the section did not catch {wrong}");
            if (wrong is BulgeBreak.Flat or BulgeBreak.Sign && cw == 0) Note($"the break table: the close wireframe did not catch {wrong}");
            if (wrong is BulgeBreak.Flat or BulgeBreak.Sign && l == 0) Note($"the break table: the section's legibility did not catch {wrong}");
            if (wrong == BulgeBreak.RimMoved && r == 0) Note($"the break table: the rim frame did not catch {wrong}");
            if (wrong != BulgeBreak.None && !caught) Note($"the break table: {wrong} was not caught by any check");
        }

        // The controls of the checks that no wrong mesh reaches: each must fail.
        var mirrored = new Camera(min, max, new Vector3(-1, 0.5f, 0.7f), 512);
        var side = Noted(() => Look(shaded.Frame, mirrored, after, shaded.Probes, Colours(after, mirrored, glass), [], "break"));
        var mark = Noted(() => Look(shaded.Frame, shaded.Camera, after, shaded.Probes, Colours(after, shaded.Camera, glass, true), [], "break"));
        var contrast = Noted(() => Contrast(shaded.Frame, shaded.Camera, after, f => f == 5));
        var uvs = Noted(() => BulgePatch.Checker(checker.Frame, checker.Camera, after, [.. glass], checker.Uvs.ToDictionary(u => u.Key, u => u.Value.Select(v => new Vector2(0.5f - v.X, v.Y)).ToArray())));
        foreach (var (name, cells, count) in new[] { ("control: the mirrored camera", "| - | " + side + " | - | - | - | - | - | - | - | - |", side), ("control: the mark on the -x side", "| - | " + mark + " | - | - | - | - | - | - | - | - |", mark), ("control: contrast of the orange side alone", "| - | - | - | - | - | - | - | - | " + contrast + " | - |", contrast), ("control: the checker's UVs mirrored", "| - | - | - | - | - | - | - | - | - | " + uvs + " |", uvs) })
        {
            lines.Add($"| {name} {cells} {(count > 0 ? "yes" : "no")} |");
            if (count == 0) Note($"the break table: {name} was not caught");
        }

        File.WriteAllLines(Path.Combine(driver.RunFolder, "bulge-breaks.md"), lines);
        foreach (var line in lines) Console.Error.WriteLine("BULGE " + line);
    }
}
