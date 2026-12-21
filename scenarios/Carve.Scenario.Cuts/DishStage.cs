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
/// T-359, the dished key top (samples/key-top.carve), built through the tools as T-357 built it in Core: a 0.018 x 0.008 x
/// 0.018 box standing on y = 0, light grey with its -z side blue, its +y face the group <c>top</c> with planar UVs into
/// [0, 0, 0.5, 1] and the other five faces box-projected into [0.5, 0, 1, 1], <c>top</c> tessellated at 0.001, bulged -0.7 mm
/// (dome: a dish), the shading left flat. Checked from <c>get_mesh</c> as <see cref="BulgeStage"/> checks the CRT face (the
/// deepest offset along the axis, the rim and everything outside the group unmoved bit for bit, UVs and colours kept, <c>check</c>
/// silent); the file saved is the sample; reopened it holds the same, and a second <c>bulge</c> given the first one's rim angle
/// gives the same depth and is undone. Five frames, every pixel worked from the geometry by the Cuts ray test (<see cref="Solid"/>),
/// flat shading so each triangle of the dish has its own colour: shaded (the blue side, contrast, a camera mirrored in z that must
/// fail), the profile from +x slightly above (the dish seen over the near rim, a flat-top control that must fail), the wireframe,
/// the checker and the wireframe close on a rim corner. The breaks (<c>dish-sign</c>, <c>dish-rim-moved</c>, and the flat top as a
/// control) are run in this process against the same frames and tabled in <c>dish-breaks.md</c>.
/// </summary>
internal sealed class DishStage : ICutsStage
{
    private const string Key = "#b3b3b8", Blue = "#2a5fd6";
    private const double Depth = -0.0007;

    private static readonly double[][] Box =
        [[-0.009, 0, -0.009], [0.009, 0, -0.009], [0.009, 0.008, -0.009], [-0.009, 0.008, -0.009], [-0.009, 0, 0.009], [0.009, 0, 0.009], [0.009, 0.008, 0.009], [-0.009, 0.008, 0.009]];

    private static readonly int[][] BoxFaces = [[0, 3, 2, 1], [4, 5, 6, 7], [0, 1, 5, 4], [3, 7, 6, 2], [0, 4, 7, 3], [1, 2, 6, 5]];

    private static readonly double[] ThreeQuarterView = [0.5, 0.8, -1];
    private static readonly double[] WireView = [0.9, 1, -0.8];
    private static readonly double[] RimView = [0.8, 1, -0.7];
    private static readonly double[] ProfileView = [1, 0.07, 0];
    private static readonly double[] Straight = [0.15, 1, -0.45];
    private static readonly double[] ProfileTarget = [0, 0.008, 0];
    private static readonly double[] CornerTarget = [0.0085, 0.0075, -0.0085];
    private const float ProfileZoom = 2, CornerZoom = 4;

    public async Task RunAsync(ScenarioDriver driver)
    {
        var clock = Stopwatch.StartNew();
        // The build, call for call as BulgeSamplesTests builds the sample in Core: define_mesh on Primitives.Box's vertices and faces (the person's ruling).
        await CallJsonAsync(driver, "clear", new { });
        await CallJsonAsync(driver, "define_mesh", new { name = "Key top", vertices = Box, faces = BoxFaces });
        await CallJsonAsync(driver, "set_colour", new { colour = Key, faces = new[] { 0, 1, 2, 3, 4, 5 } });
        await CallJsonAsync(driver, "set_colour", new { colour = Blue, faces = new[] { 0 } });
        await CallJsonAsync(driver, "define_group", new { name = "top", faces = new[] { 3 } });
        await CallJsonAsync(driver, "project_uvs", new { method = "planar", view = "+y", faces = new[] { 3 }, into = new[] { 0, 0, 0.5, 1 } });
        await CallJsonAsync(driver, "project_uvs", new { method = "box", faces = new[] { 0, 1, 2, 4, 5 }, into = new[] { 0.5, 0, 1, 1 } });
        // The tool reads max_edge as a float (B-39); the sample was built with the same widened value, so the saved file is the sample.
        var cut = await CallJsonAsync(driver, "tessellate", new { max_edge = 0.001, group = "top" });
        Equal("tessellate: warnings", 0, cut.GetProperty("warnings").GetArrayLength());
        var before = await Solid.ReadAsync(driver);
        var dressedBefore = await BulgePatch.DressingAsync(driver);

        var dished = await CallJsonAsync(driver, "bulge", new { group = "top", depth = Depth, profile = "dome" });
        Equal("bulge: closed", true, dished.GetProperty("closed").GetBoolean());
        Equal("bulge: warnings", 0, dished.GetProperty("warnings").GetArrayLength());
        var report = dished.GetProperty("patches")[0];
        var axis = ToVector(report.GetProperty("axis").EnumerateArray().Select(a => a.GetDouble()).ToArray());
        Equal("bulge: the axis", Vector3.UnitY, axis);
        Equal("bulge: the depth reported", Depth, report.GetProperty("depth").GetDouble());
        var angle = report.GetProperty("rim_angle").GetDouble();
        Console.Error.WriteLine($"DISH the first bulge reports rim_angle {angle}");

        var after = await Solid.ReadAsync(driver);
        var top = Enumerable.Range(0, before.Faces.Length).Where(f => f == 3 || f >= 6).ToArray();
        var patch = new BulgePatch(before, top, axis, Depth);
        Equal("bulge: the faces of the top", top.Length, dished.GetProperty("faces").GetInt32() - 6 + 1);
        Equal("bulge: the vertices moved", patch.Inside.Count - patch.Rim.Count, dished.GetProperty("moved").GetProperty("count").GetInt32());
        var main = patch.Predicted(after, BulgePatch.SelectedDish);
        patch.Numbers("dish", main);
        Equal("dish: UVs, colours and groups kept", dressedBefore, await BulgePatch.DressingAsync(driver));
        await BulgePatch.SilentAsync(driver, "dish");

        // The frames.
        var (min, max) = BulgePatch.Bounds(after);
        var lattice = new HashSet<int>(top);
        await ShadedAsync(driver, min, max, main);
        var profile = await ProfileAsync(driver, min, max, main, patch, after);
        var wire = await WireAsync(driver, min, max, main, lattice);
        await CheckerAsync(driver, min, max, after, top);
        var rim = await RimAsync(driver, min, max, main, lattice, patch, after);
        var section = await SectionAsync(driver, min, max, main, after);
        Table(driver, patch, after, profile, wire, rim, section, lattice);

        // Saved, the file is the sample; reopened, the numbers hold.
        var saved = Path.Combine(driver.RunFolder, "key-top.carve");
        await CallTextAsync(driver, "save", new { path = saved });
        CompareSample(driver, saved, "key-top.carve");
        await CallJsonAsync(driver, "open", new { path = saved });
        var again = await Solid.ReadAsync(driver);
        patch.Numbers("reopened", patch.Predicted(again, BulgePatch.SelectedDish));
        for (var v = 0; v < after.Vertices.Length; v++) Equal($"reopened: vertex {v}", after.Vertices[v], again.Vertices[v]);
        Equal("reopened: UVs, colours and groups kept", dressedBefore, await BulgePatch.DressingAsync(driver));
        await BulgePatch.SilentAsync(driver, "reopened");

        // One more bulge on the reopened key, by the first one's rim angle: the same depth within 1 %; then undone.
        var second = await CallJsonAsync(driver, "bulge", new { group = "top", rim_angle = angle, profile = "dome" });
        var depth = second.GetProperty("patches")[0].GetProperty("depth").GetDouble();
        Console.Error.WriteLine($"DISH the second bulge, rim_angle {angle}, reports depth {depth}");
        if (Math.Abs(depth - Depth) > Math.Abs(Depth) * 0.01) Note($"bulge by rim_angle {angle}: the depth is {depth}, expected {Depth} within 1 %");
        await CallJsonAsync(driver, "undo", new { });
        var undone = await Solid.ReadAsync(driver);
        for (var v = 0; v < after.Vertices.Length; v++) Equal($"undone: vertex {v}", after.Vertices[v], undone.Vertices[v]);

        await CallJsonAsync(driver, "clear", new { });
        Console.Error.WriteLine($"DISH stage time {clock.Elapsed.TotalSeconds:F1} s");
    }

    /// <summary>A flat-shaded face's colour at a point: the blue -z side (0) and the key's other faces, the dish's triangles each by its own normal.</summary>
    private static Func<int, Vector3, Rgb?> Colours(Solid solid, Camera camera) => (face, p) => Lit(face == 0 ? Blue : Key, solid.Normal(face), camera, p);

    // 1. Shaded from the three-quarter view above: the blue -z side in sight, the dish's triangles, contrast.
    private static async Task ShadedAsync(ScenarioDriver driver, Vector3 min, Vector3 max, Solid solid)
    {
        var camera = new Camera(min, max, ToVector(ThreeQuarterView), 512);
        var frame = await driver.CaptureAsync("dish-key-shaded", new { direction = ThreeQuarterView });
        Caption(frame, $"512x512, direction (0.5, 0.8, -1), {solid.Vertices.Length} vertices, {solid.Faces.Length} faces");
        var probes = BulgePatch.Plane((min + max) / 2, (max - min).Length() / 2, camera.Direction);
        Look(frame, camera, solid, probes, Colours(solid, camera), [], "the key top, shaded");
        Contrast(frame, camera, solid);

        // The blue side is on one side of the view: a camera mirrored in z must not match the frame.
        var mirrored = new Camera(min, max, new Vector3(0.5f, 0.8f, 1), 512);
        var failed = Noted(() => Look(frame, mirrored, solid, probes, Colours(solid, mirrored), [], "the mirrored camera"));
        if (failed == 0) Note($"{frame.Name}: a mirrored camera matched the frame: the blue side does not tell the view's sides apart");
        Console.Error.WriteLine($"DISH shaded: the mirrored camera noted {failed} failures");
    }

    private static Camera ProfileCamera(Vector3 min, Vector3 max) => new(min, max, ToVector(ProfileView), 512, false, null, ProfileZoom, ToVector(ProfileTarget));

    /// <summary>The point of the top above (x, z): where a ray straight down from over it meets the surface.</summary>
    private static Vector3 Surface(Solid solid, float x, float z)
    {
        var (o, d) = (new Vector3(x, 0.02f, z), -Vector3.UnitY);
        var face = solid.FirstHit(o, d);
        var n = solid.Normal(face);
        return o + d * (Vector3.Dot(solid.Vertices[solid.Faces[face].Loop[0]] - o, n) / Vector3.Dot(n, d));
    }

    /// <summary>
    /// A grazing view foreshortens each 1 mm triangle of the dish to a few pixels, too few for the 3-pixel rule of <see cref="Solid.Seen"/>:
    /// every row of every 24th column of rows 150 to 380 (the top and the rim wall) whose pixel and eight neighbours meet one face is held to that face's colour at the ray's hit
    /// (or the background, where it meets nothing). Returns how many pixels were tested.
    /// </summary>
    private static int Columns(ScenarioFrame frame, Camera camera, Solid solid, Func<int, Vector3, Rgb?> colours, string what)
    {
        var tested = 0;
        for (var x = 24; x < 504; x += 24)
        for (var y = 150; y < 380; y++)
        {
            var seen = solid.SeenNarrow(camera, frame.Width, x, y);
            if (seen == -2) continue;
            if (seen == -1) { Background(frame, (x, y), $"{what}: ({x}, {y}), which a ray meets nowhere"); continue; }
            var (o, d) = camera.Ray(x, y);
            var n = solid.Normal(seen);
            var hit = o + d * (Vector3.Dot(solid.Vertices[solid.Faces[seen].Loop[0]] - o, n) / Vector3.Dot(n, d));
            tested++;
            if (colours(seen, hit) is { } colour) Colour(frame, (x, y), colour, Exact, $"{what}: ({x}, {y}), face {seen}");
        }

        return tested;
    }

    // 2. The profile from +x, 4 degrees above, zoomed 2 on the top: the near rim line, and the dish seen over it, a drop below the rim line at each probe.
    // The silhouette of a dish is its rim (a dish cannot rise above its own rim), so the frame's evidence is the dish's triangles over the near rim, not an outline.
    private static async Task<ScenarioFrame> ProfileAsync(ScenarioDriver driver, Vector3 min, Vector3 max, Solid solid, BulgePatch patch, Solid after)
    {
        var camera = ProfileCamera(min, max);
        var frame = await driver.CaptureAsync("dish-key-profile", new { direction = ProfileView, zoom = ProfileZoom, target = ProfileTarget });
        Caption(frame, $"512x512, direction (1, 0.07, 0), zoom 2, target (0, 0.008, 0), {solid.Vertices.Length} vertices, {solid.Faces.Length} faces");
        var colours = Colours(solid, camera);
        var tested = Columns(frame, camera, solid, colours, "the key top's profile");
        Console.Error.WriteLine($"DISH profile: {tested} pixels of the dish and the rim wall checked");
        if (tested < 200) Note($"{frame.Name}: only {tested} pixels were surely a face");
        var flat = patch.Predicted(after, BulgeBreak.Flat);
        var drops = new List<int>();
        foreach (var z in new[] { 0f, 0.004f, -0.004f })
        {
            // The rim line (the rim's height, where a flat top would stand) and the dish's lowest point at that z, each a pixel row in the frame.
            var rimRow = camera.Pixel(new Vector3(0, 0.008f, z)).Y;
            var dishRow = camera.Pixel(Surface(solid, 0, z)).Y;
            var flatRow = camera.Pixel(Surface(flat, 0, z)).Y;
            drops.Add(dishRow - rimRow);
            var (x, y) = camera.Pixel(Surface(solid, 0, z));
            NotBackground(frame, (x, y), $"the dish at z {z}");
            Console.Error.WriteLine($"DISH profile z {z}: rim line row {rimRow}, dish row {dishRow} ({dishRow - rimRow} px below), flat top row {flatRow}");
            if (dishRow - rimRow < 8) Note($"{frame.Name}: the dish is only {dishRow - rimRow} px below the rim line at z {z}: the flat control cannot tell");
        }

        return frame;
    }

    // 3. The wireframe from a three-quarter view above (direction found by trying: three others had a lattice edge past even the 3/4 allowance, so the camera moved): the lattice edges of the top's pieces, and the box's other edges.
    private static async Task<ScenarioFrame> WireAsync(ScenarioDriver driver, Vector3 min, Vector3 max, Solid solid, HashSet<int> lattice)
    {
        var camera = new Camera(min, max, ToVector(WireView), 512);
        var frame = await driver.CaptureAsync("dish-key-wireframe", new { direction = WireView, mode = "wireframe" });
        Caption(frame, $"512x512, direction (0.9, 1, -0.8), wireframe, {solid.Vertices.Length} vertices, {solid.Faces.Length} faces");
        Size(frame, 512, 512);
        Corners(frame);
        var (nLattice, allowed, others) = BulgePatch.Wire(frame, camera, solid, lattice, "the key top's edges");
        Console.Error.WriteLine($"DISH wireframe: {nLattice} lattice edges checked, {allowed} needed the 3/4-coverage allowance; {others} other edges checked plain");
        if (nLattice < 500) Note($"{frame.Name}: only {nLattice} lattice edges were in sight");
        return frame;
    }

    // 4. The checker from above: each cell of the top's columns is its column's hue, and the cells alternate in light.
    private static async Task CheckerAsync(ScenarioDriver driver, Vector3 min, Vector3 max, Solid solid, int[] top)
    {
        var camera = new Camera(min, max, ToVector(Straight), 512);
        var frame = await driver.CaptureAsync("dish-key-checker", new { direction = Straight, mode = "checker" });
        Caption(frame, $"512x512, direction (0.15, 1, -0.45), checker, {solid.Vertices.Length} vertices, {solid.Faces.Length} faces");
        Size(frame, 512, 512);
        Corners(frame);
        var (tested, cells, pairs) = BulgePatch.Checker(frame, camera, solid, top, await BulgePatch.ReadUvsAsync(driver));
        Console.Error.WriteLine($"DISH checker: {tested} samples in {cells} cells, {pairs} light-over-dark pairs");
        if (cells < 8 || pairs < 3) Note($"{frame.Name}: only {cells} cells and {pairs} pairs were in clear sight");
    }

    private static Camera RimCamera(Vector3 min, Vector3 max) => new(min, max, ToVector(RimView), 512, false, null, CornerZoom, ToVector(CornerTarget));

    // 5. The wireframe, zoom 4 on the +x -z rim corner: the rim lines where the box has them, the interior dropped.
    private static async Task<ScenarioFrame> RimAsync(ScenarioDriver driver, Vector3 min, Vector3 max, Solid solid, HashSet<int> lattice, BulgePatch patch, Solid after)
    {
        var camera = RimCamera(min, max);
        var frame = await driver.CaptureAsync("dish-key-rim", new { direction = RimView, zoom = CornerZoom, target = CornerTarget, mode = "wireframe" });
        Caption(frame, $"512x512, direction (0.8, 1, -0.7), wireframe, zoom 4, target (0.0085, 0.0075, -0.0085), {solid.Vertices.Length} vertices, {solid.Faces.Length} faces");
        Size(frame, 512, 512);
        var (nLattice, allowed, others) = BulgePatch.Wire(frame, camera, solid, lattice, "the rim corner's edges");
        var flat = patch.Predicted(after, BulgeBreak.Flat);
        var drops = patch.Inside.Where(v => !patch.Rim.Contains(v)).Select(v => (camera.Project(after.Vertices[v]), camera.Project(flat.Vertices[v])))
            .Where(p => p.Item1.X is > 6 and < 505 && p.Item1.Y is > 6 and < 505).Select(p => Vector2.Distance(p.Item1, p.Item2)).ToArray();
        var rimPixels = patch.Rim.Select(v => camera.Project(after.Vertices[v])).Count(p => p.X is > 6 and < 505 && p.Y is > 6 and < 505);
        Console.Error.WriteLine($"DISH rim: {nLattice} lattice edges ({allowed} on the allowance) and {others} other edges checked; {drops.Length} interior vertices in frame, dropped {(drops.Length > 0 ? drops.Min() : 0):F1} to {(drops.Length > 0 ? drops.Max() : 0):F1} px; {rimPixels} rim vertices in frame");
        if (others < 1 || rimPixels < 4) Note($"{frame.Name}: only {others} other edges and {rimPixels} rim vertices in sight");
        if (drops.Length == 0 || drops.Max() < 3) Note($"{frame.Name}: the interior drops under 3 pixels from flat: the flat control cannot tell");
        return frame;
    }

    /// <summary>
    /// The section's scans: columns down the cap at nine places along z, from the background over the far rim to the cap,
    /// each a quarter millimetre off the 1 mm lattice: a ray along a lattice line runs on the edges between triangles, where
    /// the ray test's even-odd rule may let it through both (at z = 0 it fell through the dish to the far side).
    /// </summary>
    private static Section.Scan[] SectionScans(Camera camera) =>
        Enumerable.Range(-4, 9).Select(k => new Section.Scan($"the column at z {(k * 0.002) + 0.00025:F5}", false, camera.Pixel(new Vector3(0, 0.004f, (k * 0.002f) + 0.00025f)).X)).ToArray();

    /// <summary>The far top seen edge-on past the cut: each flat triangle lit with the one view direction of the orthographic frame.</summary>
    private static Func<int, Vector3, Rgb?> SectionColours(Solid solid) => (face, _) => Lit(face == 0 ? Blue : Key, solid.Normal(face), ToVector(Section.View));

    /// <summary>What lies beyond the cap's dished edge: the top, flat, seen edge-on (the luma the cap is told from).</summary>
    private static Rgb Beyond => Lit(Key, Vector3.UnitY, ToVector(Section.View));

    // 6. T-393: the section through x = 0 seen edge-on from +x, orthographic at 1024: the cap's top edge dips 0.7 mm in
    // the middle under the straight far rim, the far half of the dish filling the gap between them.
    private static async Task<(ScenarioFrame Frame, Camera Camera)> SectionAsync(ScenarioDriver driver, Vector3 min, Vector3 max, Solid solid, Solid after)
    {
        var clock = Stopwatch.StartNew();
        var (frame, camera, counts) = await Section.CaptureAsync(driver, "dish-key-section", min, max);
        Caption(frame, $"1024x1024, direction (1, 0, 0), orthographic, {counts}");
        var undone = await Solid.ReadAsync(driver);
        for (var v = 0; v < after.Vertices.Length; v++) Equal($"section: undo, vertex {v}", after.Vertices[v], undone.Vertices[v]);
        var scans = SectionScans(camera);
        var held = Section.Check(frame, camera, solid, scans, Beyond, SectionColours(solid), "the key top's section");
        var (curve, _) = Section.Legible(frame, camera, solid, scans, Beyond);
        Console.Error.WriteLine($"DISH section: {held} pixels held by the cap's edge, the edge moves {curve} px from the rim columns to the middle, {clock.Elapsed.TotalSeconds:F1} s with the capture");
        return (frame, camera);
    }

    private static void Table(ScenarioDriver driver, BulgePatch patch, Solid after, ScenarioFrame profile, ScenarioFrame wire, ScenarioFrame rim, (ScenarioFrame Frame, Camera Camera) section, HashSet<int> lattice)
    {
        var (min, max) = BulgePatch.Bounds(after);
        var lines = new List<string> { "| break | numbers | profile | wireframe | rim corner | section | caught |", "|---|---|---|---|---|---|---|" };
        foreach (var wrong in new[] { BulgeBreak.None, BulgeBreak.Flat, BulgeBreak.Sign, BulgeBreak.RimMoved })
        {
            var predicted = patch.Predicted(after, wrong);
            var n = Noted(() => patch.Numbers("break", predicted));
            var camera = ProfileCamera(min, max);
            var p = Noted(() => Columns(profile, camera, predicted, Colours(predicted, camera), "break"));
            var w = Noted(() => BulgePatch.Wire(wire, new Camera(min, max, ToVector(WireView), 512), predicted, lattice, "break"));
            var r = Noted(() => BulgePatch.Wire(rim, RimCamera(min, max), predicted, lattice, "break"));
            var c = Noted(() => Section.Check(section.Frame, section.Camera, predicted, SectionScans(section.Camera), Beyond, SectionColours(predicted), "break"));
            var caught = n + p + w + r + c > 0;
            if (wrong is BulgeBreak.Flat or BulgeBreak.Sign && c == 0) Note($"the break table: the section did not catch {wrong}");
            var name = wrong switch { BulgeBreak.None => "none (the real prediction)", BulgeBreak.Flat => "flat top (control)", BulgeBreak.Sign => "dish-sign (a dome)", _ => "dish-rim-moved" };
            lines.Add($"| {name} | {n} | {p} | {w} | {r} | {c} | {(caught ? "yes" : "no")} |");
            if (wrong == BulgeBreak.None && caught) Note($"the break table: the real prediction noted {n + p + w + r + c} failures");
            if (wrong != BulgeBreak.None && !caught) Note($"the break table: {wrong} was not caught by any check");
        }

        File.WriteAllLines(Path.Combine(driver.RunFolder, "dish-breaks.md"), lines);
        foreach (var l in lines) Console.Error.WriteLine("DISH " + l);
    }

    /// <summary>The sample is the file the scenario saved, byte for byte (the writer is deterministic), kept beside this assembly by the project file.</summary>
    private static void CompareSample(ScenarioDriver driver, string saved, string name)
    {
        var sample = Path.Combine(Path.GetDirectoryName(typeof(DishStage).Assembly.Location) ?? AppContext.BaseDirectory, name);
        if (!File.Exists(sample)) driver.Fail($"samples/{name} is missing: copy {saved} there");
        if (!File.ReadAllBytes(sample).AsSpan().SequenceEqual(File.ReadAllBytes(saved))) Note($"samples/{name} is not what the scenario builds: {saved} differs");
    }
}
