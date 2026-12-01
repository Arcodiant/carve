using System.Numerics;
using System.Text.Json;
using Carve.Debug;
using Carve.Scenario.Shed;
using static Carve.Scenario.Shed.Checks;
using static Carve.Scenario.Cuts.CutsChecks;

namespace Carve.Scenario.Cuts;

/// <summary>
/// T-275, the height-fitting flips after a refined displace: M-42's slab (its top in group <c>top</c>) tessellated at
/// <c>max_edge</c> 0.25 and displaced along y by a diagonal ridge (a graph written into the run folder, T-279) with <c>pin_border</c>, once as it comes from <c>tessellate</c> and
/// once by <c>refine</c> with a tolerance too wide to split anything, so only the flips differ. From get_mesh: the same
/// vertices in the same places, still closed, the sides as they were, and some of the top's edges changed; each seen in the
/// wireframe from a slant, where the relief shows and a ridge crossing the lattice reads as a staircase of edges before and along edges after.
/// </summary>
internal sealed class FlipStage : ICutsStage
{
    private static readonly double[][] Vertices =
        [[0, 0, 0], [4, 0, 0], [4, 0, 4], [0, 0, 4], [0, 0.5, 0], [4, 0.5, 0], [4, 0.5, 4], [0, 0.5, 4]];

    private static readonly int[][] Faces = [[4, 7, 6, 5], [0, 1, 2, 3], [0, 4, 5, 1], [3, 2, 6, 7], [0, 3, 7, 4], [1, 5, 6, 2]];

    /// <summary>One tent (1 on its crest, 0 half a texture away) turned 45 degrees: a ridge across the slab's diagonal, crossing the lattice at a slant.</summary>
    private const string RidgeGraph = """
        { "version": 1, "size": 256, "seed": 0, "nodes": {
          "tent": { "type": "gradient", "params": { "axis": "u", "repeat": 1, "shape": "triangle" } },
          "ridge": { "type": "transform", "inputs": { "in": "tent" }, "params": { "rotation": 45 } },
          "ridge_out": { "type": "output", "inputs": { "in": "ridge" }, "params": { "name": "ridge" } } } }
        """;

    public async Task RunAsync(ScenarioDriver driver)
    {
        var graph = Path.Combine(driver.RunFolder, "ridge.texgraph");
        File.WriteAllText(graph, RidgeGraph);
        object Noise = new { graph, output = "ridge" };
        await CallJsonAsync(driver, "define_mesh", new { vertices = Vertices, faces = Faces });
        await CallJsonAsync(driver, "define_group", new { name = "top", faces = new[] { 0 } });
        await CallTextAsync(driver, "project_uvs", new { method = "planar", view = "+y", faces = new[] { 0 } });
        await CallJsonAsync(driver, "tessellate", new { max_edge = 0.25, group = "top" });
        var plain = await CallJsonAsync(driver, "displace", new { source = Noise, amount = 0.6, axis = new[] { 0, 1, 0 }, group = "top", pin_border = true });
        var before = await SeeAsync(driver, "flip-before", plain, "tessellated, not flipped");

        await CallJsonAsync(driver, "define_mesh", new { vertices = Vertices, faces = Faces });
        await CallJsonAsync(driver, "define_group", new { name = "top", faces = new[] { 0 } });
        await CallTextAsync(driver, "project_uvs", new { method = "planar", view = "+y", faces = new[] { 0 } });
        var flipped = await CallJsonAsync(driver, "displace", new
        {
            source = Noise, amount = 0.6, axis = new[] { 0, 1, 0 }, group = "top", pin_border = true,
            refine = new { tolerance = 1.0, max_edge = 0.25, min_edge = 0.25 },
        });
        var after = await SeeAsync(driver, "flip-after", flipped, "flipped by refine");

        Equal("flips: the same vertex count", before.Vertices.Length, after.Vertices.Length);
        Equal("flips: the same vertices, where they were", true, before.Vertices.SequenceEqual(after.Vertices));
        for (var f = 1; f < Faces.Length; f++)
            Equal($"flips: faces[{f}] as it was", true, before.Faces[f].Loop.SequenceEqual(after.Faces[f].Loop));
        var (a, b) = (EdgeSet(before), EdgeSet(after));
        Equal($"flips: {a.Except(b).Count()} edges changed", true, a.Except(b).Any());
        Equal("flips: as many edges as before", a.Count, b.Count);

        // The crest is the line through the highest top vertices; an edge crosses it when its ends lie more than 0.016 m to either side.
        var top = before.Vertices.Where(v => v.Y > 0.5f).ToArray();
        var crestY = top.Max(v => v.Y);
        var onCrest = top.Where(v => v.Y > crestY - 0.01f).ToArray();
        Equal("flips: a crest to test", true, onCrest.Length > 2);
        var (sum, diff) = (onCrest.Max(v => v.X + v.Z) - onCrest.Min(v => v.X + v.Z), onCrest.Max(v => v.X - v.Z) - onCrest.Min(v => v.X - v.Z));
        Func<Vector3, float> side = sum < diff ? v => (v.X + v.Z - onCrest.Average(c => c.X + c.Z)) / 1.4142135f : v => (v.X - v.Z - onCrest.Average(c => c.X - c.Z)) / 1.4142135f;
        int Across(Solid s) => EdgeSet(s).Count(e => side(s.Vertices[e.Item1]) * side(s.Vertices[e.Item2]) < 0 && Math.Min(Math.Abs(side(s.Vertices[e.Item1])), Math.Abs(side(s.Vertices[e.Item2]))) > 0.016f);
        var (crossBefore, crossAfter) = (Across(before), Across(after));
        Equal($"flips: edges across the ridge's crest, {crossAfter} after against {crossBefore} before", true, crossAfter < crossBefore);
    }

    private static HashSet<(int, int)> EdgeSet(Solid s) =>
        [.. s.Faces.Where(f => f.Loop.Length > 0).SelectMany(f => f.Loop.Select((v, i) => (v, w: f.Loop[(i + 1) % f.Loop.Length]))).Select(e => e.v < e.w ? (e.v, e.w) : (e.w, e.v))];

    /// <summary>Checks the mesh read back is closed, and takes its wireframe from a slant.</summary>
    private static async Task<Solid> SeeAsync(ScenarioDriver driver, string name, JsonElement report, string what)
    {
        Equal($"{what}: closed", true, report.GetProperty("closed").GetBoolean());
        var solid = await Solid.ReadAsync(driver);
        var wire = await driver.CaptureAsync($"{name}-wireframe", new { direction = new[] { 0.8, 0.7, 1 }, mode = "wireframe" });
        Caption(wire, $"512x512, direction (0.8, 0.7, 1), wireframe, {report.GetProperty("vertices").GetInt32()} vertices, {report.GetProperty("faces").GetInt32()} faces");
        return solid;
    }
}
