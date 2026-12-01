using System.Numerics;
using System.Text.Json;
using Carve.Debug;
using Carve.Scenario.Shed;
using static Carve.Scenario.Shed.Checks;
using static Carve.Scenario.Cuts.CutsChecks;

namespace Carve.Scenario.Cuts;

/// <summary>
/// T-276, displace's <c>refine.feature_level</c>: M-42's slab (4 x 0.5 x 4, its top in group <c>top</c>), given planar UVs from
/// above and displaced along y by a graph written into the run folder (one square, 1 inside, 2 m across in the middle: a hard
/// step) with <c>pin_border</c>, refined (tolerance 0.01, <c>max_edge</c> 0.5, <c>min_edge</c> 0.04) without and with
/// <c>feature_level</c> 0.5. From get_mesh: both stay closed with the sides' corners kept; with the level the step's outline
/// lies on mesh edges, so the top reads 0 a little outside the step and its full height a little inside, on every probe round
/// the outline. Each is seen in the wireframe and shaded from <c>[0.8, 0.4, 1]</c>, every probe worked by a ray test on the
/// mesh read back.
/// </summary>
internal sealed class FeatureStage : ICutsStage
{
    private static readonly double[] View = [0.8, 0.4, 1];

    private static readonly double[][] Vertices =
        [[0, 0, 0], [4, 0, 0], [4, 0, 4], [0, 0, 4], [0, 0.5, 0], [4, 0.5, 0], [4, 0.5, 4], [0, 0.5, 4]];

    private static readonly int[][] Faces = [[4, 7, 6, 5], [0, 1, 2, 3], [0, 4, 5, 1], [3, 2, 6, 7], [0, 3, 7, 4], [1, 5, 6, 2]];

    private const float Amount = 0.2f;

    private const string StepGraph = """
        { "version": 1, "size": 256, "seed": 0, "nodes": {
          "step": { "type": "shape", "params": { "count": [1, 1], "kind": "square", "size": 0.5 } },
          "step_out": { "type": "output", "inputs": { "in": "step" }, "params": { "name": "step" } } } }
        """;

    public async Task RunAsync(ScenarioDriver driver)
    {
        var graph = Path.Combine(driver.RunFolder, "step.texgraph");
        File.WriteAllText(graph, StepGraph);
        var source = new { graph, output = "step" };
        var plain = await DisplaceAsync(driver, source, null);
        var without = await SeeAsync(driver, "feature-without", plain, "refined without feature_level");
        var featured = await DisplaceAsync(driver, source, 0.5);
        var with = await SeeAsync(driver, "feature-with", featured, "refined with feature_level 0.5");

        // The step covers x and z from 1 to 3. 0.05 outside its outline the top is at 0, 0.05 inside at the step's height.
        float Miss(Solid s) => new[] { 1.3f, 2f, 2.7f }.Max(t => new[]
        {
            Math.Abs(TopHeight(s, 0.95f, t)), Math.Abs(TopHeight(s, 1.05f, t) - Amount), Math.Abs(TopHeight(s, 3.05f, t)), Math.Abs(TopHeight(s, 2.95f, t) - Amount),
            Math.Abs(TopHeight(s, t, 0.95f)), Math.Abs(TopHeight(s, t, 1.05f) - Amount), Math.Abs(TopHeight(s, t, 3.05f)), Math.Abs(TopHeight(s, t, 2.95f) - Amount),
        }.Max());
        var (missWith, missWithout) = (Miss(with), Miss(without));
        Equal($"feature_level: the top is 0 outside the step's outline and {Amount} inside it, 0.05 either side (worst {missWith:F3}, {missWithout:F3} without)", true, missWith <= 0.02f);
        Equal($"feature_level: {with.Vertices.Length} vertices with it, {without.Vertices.Length} without", true, with.Vertices.Length > 0);
    }

    private static async Task<JsonElement> DisplaceAsync(ScenarioDriver driver, object source, double? level)
    {
        await CallJsonAsync(driver, "define_mesh", new { vertices = Vertices, faces = Faces });
        await CallJsonAsync(driver, "define_group", new { name = "top", faces = new[] { 0 } });
        await CallTextAsync(driver, "project_uvs", new { method = "planar", view = "+y", faces = new[] { 0 } });
        object refine = level is { } l
            ? new { tolerance = 0.01, max_edge = 0.5, min_edge = 0.04, feature_level = l }
            : new { tolerance = 0.01, max_edge = 0.5, min_edge = 0.04 };
        return await CallJsonAsync(driver, "displace", new
        {
            source, amount = Amount, midlevel = 0, axis = new[] { 0, 1, 0 }, group = "top", pin_border = true, refine,
        });
    }

    /// <summary>Checks the mesh read back and its wireframe and shaded frames.</summary>
    private static async Task<Solid> SeeAsync(ScenarioDriver driver, string name, JsonElement report, string what)
    {
        Equal($"{what}: closed", true, report.GetProperty("closed").GetBoolean());
        var solid = await Solid.ReadAsync(driver);
        for (var f = 1; f < Faces.Length; f++)
            SameList($"{what}: faces[{f}] corners kept", Faces[f].Select(v => $"{v}"), solid.Faces[f].Loop.Where(v => v < Vertices.Length).Select(v => $"{v}"));
        for (var v = 0; v < Vertices.Length; v++) Equal($"{what}: vertex {v} unmoved", ToVector(Vertices[v]), solid.Vertices[v]);

        var bounds = report.GetProperty("bounds");
        Vector3 Corner(string key) => new(bounds.GetProperty(key)[0].GetSingle(), bounds.GetProperty(key)[1].GetSingle(), bounds.GetProperty(key)[2].GetSingle());
        var (min, max) = (Corner("min"), Corner("max"));
        var camera = new Camera(min, max, ToVector(View), 512);
        var probes = Probes(min, max, ToVector(View));
        var counts = $"{report.GetProperty("vertices").GetInt32()} vertices, {report.GetProperty("faces").GetInt32()} faces";
        var wire = await driver.CaptureAsync($"{name}-wireframe", new { direction = View, mode = "wireframe" });
        Caption(wire, $"512x512, direction (0.8, 0.4, 1), wireframe, {counts}");
        Look(wire, camera, solid, probes, _ => null, [], $"{what}, in the wireframe");
        var shaded = await driver.CaptureAsync($"{name}-shaded", new { direction = View });
        Caption(shaded, $"512x512, direction (0.8, 0.4, 1), {counts}");
        Look(shaded, camera, solid, probes, _ => null, [], $"{what}, shaded");
        return solid;
    }

    /// <summary>The displacement at (x, z) (the top's height less the slab's 0.5), from the top triangle (face 0 or a new face) it lies in.</summary>
    private static float TopHeight(Solid solid, float x, float z)
    {
        for (var f = 0; f < solid.Faces.Length; f++)
        {
            if (f is > 0 and < 6) continue;
            var l = solid.Faces[f].Loop;
            var (a, b, c) = (solid.Vertices[l[0]], solid.Vertices[l[1]], solid.Vertices[l[2]]);
            static float Cross(Vector3 p, Vector3 q, float px, float pz) => (q.X - p.X) * (pz - p.Z) - (q.Z - p.Z) * (px - p.X);
            var area = Cross(a, b, c.X, c.Z);
            var (wa, wb) = (Cross(b, c, x, z) / area, Cross(c, a, x, z) / area);
            if (wa < -1e-6f || wb < -1e-6f || 1 - wa - wb < -1e-6f) continue;
            return wa * a.Y + wb * b.Y + (1 - wa - wb) * c.Y - 0.5f;
        }
        throw new InvalidOperationException($"({x}, {z}) is on no top triangle");
    }

    /// <summary>A 32 x 32 grid on the plane through the bounds' centre facing the eye, reaching past the silhouette on every side.</summary>
    private static (string, Vector3)[] Probes(Vector3 min, Vector3 max, Vector3 toEye)
    {
        var centre = (min + max) / 2;
        var radius = (max - min).Length() / 2;
        var n = Vector3.Normalize(toEye);
        var right = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, n));
        var up = Vector3.Cross(n, right);
        var steps = Enumerable.Range(0, 32).Select(i => (i / 31f * 2 - 1) * radius).ToArray();
        return [.. Grid("the slab's plane", steps, (u, v) => centre + right * u + up * v)];
    }
}
