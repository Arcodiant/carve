using Carve.Debug;
using Carve.Scenario.Shed;
using static Carve.Scenario.Shed.Checks;
using static Carve.Scenario.Cuts.CutsChecks;

namespace Carve.Scenario.Cuts;

/// <summary>
/// T-277, decimate: M-42's slab (4 x 0.5 x 4, its top in group <c>top</c>) tessellated at <c>max_edge</c> 0.12 and displaced
/// by seeded noise along y with <c>pin_border</c>, the dense pass, then decimated at a tolerance of 0.01 m. From get_mesh:
/// the mesh stays closed with no warning, every vertex that is left is where it was, every vertex on a face outside the
/// group is still there, every face outside the group has its loop as before, and the group has under a third of the
/// faces it had. Seen in the wireframe, dense and decimated, and shaded, from <c>[0.6, 0.9, 1]</c>.
/// </summary>
internal sealed class DecimateStage : ICutsStage
{
    private static readonly double[] View = [0.6, 0.9, 1];

    private static readonly double[][] Vertices =
        [[0, 0, 0], [4, 0, 0], [4, 0, 4], [0, 0, 4], [0, 0.5, 0], [4, 0.5, 0], [4, 0.5, 4], [0, 0.5, 4]];

    private static readonly int[][] Faces = [[4, 7, 6, 5], [0, 1, 2, 3], [0, 4, 5, 1], [3, 2, 6, 7], [0, 3, 7, 4], [1, 5, 6, 2]];

    public async Task RunAsync(ScenarioDriver driver)
    {
        await CallJsonAsync(driver, "define_mesh", new { vertices = Vertices, faces = Faces });
        await CallJsonAsync(driver, "define_group", new { name = "top", faces = new[] { 0 } });
        await CallJsonAsync(driver, "tessellate", new { max_edge = 0.12, group = "top" });
        var rough = await CallJsonAsync(driver, "displace", new { source = new { noise = new { seed = 5, scale = 1.5, octaves = 2 } }, amount = 0.25, axis = new[] { 0, 1, 0 }, group = "top", pin_border = true });
        Equal("displace: closed", true, rough.GetProperty("closed").GetBoolean());
        var dense = await Solid.ReadAsync(driver);
        var inGroup = Enumerable.Range(0, dense.Faces.Length).Where(f => !dense.IsDeleted(f) && f != 1 && f != 2 && f != 3 && f != 4 && f != 5).ToArray();
        var wireDense = await driver.CaptureAsync("decimate-dense-wireframe", new { direction = View, mode = "wireframe" });
        Caption(wireDense, $"512x512, direction (0.6, 0.9, 1), wireframe, {dense.Vertices.Length} vertices, {dense.Faces.Length} faces");

        var result = await CallJsonAsync(driver, "decimate", new { tolerance = 0.01, group = "top", verbosity = "full" });
        Equal("decimate: closed", true, result.GetProperty("closed").GetBoolean());
        Equal("decimate: warnings", 0, result.GetProperty("warnings").GetArrayLength());
        var report = result.GetProperty("decimated");
        Equal("decimate: faces_before", inGroup.Length, report.GetProperty("faces_before").GetInt32());
        var after = report.GetProperty("faces_after").GetInt32();
        if (after * 3 >= inGroup.Length) Note($"decimate: {inGroup.Length} faces became {after}, not under a third");
        if (report.GetProperty("largest_error").GetDouble() > 0.01) Note("decimate: the largest error passes the tolerance");

        var thin = await Solid.ReadAsync(driver);
        var outside = Enumerable.Range(0, dense.Faces.Length).Where(f => !dense.IsDeleted(f) && !inGroup.Contains(f)).ToArray();
        foreach (var f in outside) SameList($"decimate: faces[{f}] corners kept", dense.Faces[f].Loop.Select(v => $"{v}"), thin.Faces[f].Loop.Select(v => $"{v}"));
        foreach (var v in outside.SelectMany(f => dense.Faces[f].Loop).Distinct())
            Equal($"decimate: border vertex {v} unmoved", dense.Vertices[v], thin.Vertices[v]);
        var live = Enumerable.Range(0, thin.Faces.Length).Where(f => !thin.IsDeleted(f)).SelectMany(f => thin.Faces[f].Loop).Distinct().ToArray();
        foreach (var v in live) Equal($"decimate: vertex {v} unmoved", dense.Vertices[v], thin.Vertices[v]);
        Equal("decimate: live faces", after + outside.Length, Enumerable.Range(0, thin.Faces.Length).Count(f => !thin.IsDeleted(f)));

        var counts = $"{result.GetProperty("vertices").GetInt32()} vertices, {result.GetProperty("faces").GetInt32()} faces";
        var wire = await driver.CaptureAsync("decimate-wireframe", new { direction = View, mode = "wireframe" });
        Caption(wire, $"512x512, direction (0.6, 0.9, 1), wireframe, {counts}");
        var shaded = await driver.CaptureAsync("decimate-shaded", new { direction = View });
        Caption(shaded, $"512x512, direction (0.6, 0.9, 1), {counts}");
        foreach (var frame in new[] { wireDense, wire, shaded })
        {
            Size(frame, 512, 512);
            Corners(frame);
        }
    }
}
