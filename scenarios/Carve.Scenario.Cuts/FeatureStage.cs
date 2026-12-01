using System.Text.Json;
using Carve.Debug;
using Carve.Scenario.Shed;
using static Carve.Scenario.Shed.Checks;
using static Carve.Scenario.Cuts.Slab;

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
        var without = await SeeAsync(driver, "feature-without", plain, "refined without feature_level", sidesOnPlane: false);
        var featured = await DisplaceAsync(driver, source, 0.5);
        var with = await SeeAsync(driver, "feature-with", featured, "refined with feature_level 0.5", sidesOnPlane: false);

        // The step covers x and z from 1 to 3. 0.05 outside its outline the top is at 0, 0.05 inside at the step's height.
        static float Rise(Solid s, float x, float z) => TopHeight(s, x, z) - 0.5f; // the displacement: the top less the slab's 0.5
        float Miss(Solid s) => new[] { 1.3f, 2f, 2.7f }.Max(t => new[]
        {
            Math.Abs(Rise(s, 0.95f, t)), Math.Abs(Rise(s, 1.05f, t) - Amount), Math.Abs(Rise(s, 3.05f, t)), Math.Abs(Rise(s, 2.95f, t) - Amount),
            Math.Abs(Rise(s, t, 0.95f)), Math.Abs(Rise(s, t, 1.05f) - Amount), Math.Abs(Rise(s, t, 3.05f)), Math.Abs(Rise(s, t, 2.95f) - Amount),
        }.Max());
        var (missWith, missWithout) = (Miss(with), Miss(without));
        Equal($"feature_level: the top is 0 outside the step's outline and {Amount} inside it, 0.05 either side (worst {missWith:F3}, {missWithout:F3} without)", true, missWith <= 0.02f);
        Equal($"feature_level: {with.Vertices.Length} vertices with it, {without.Vertices.Length} without", true, with.Vertices.Length > 0);
    }

    private static async Task<JsonElement> DisplaceAsync(ScenarioDriver driver, object source, double? level)
    {
        await Slab.DefineAsync(driver, uvs: true);
        object refine = level is { } l
            ? new { tolerance = 0.01, max_edge = 0.5, min_edge = 0.04, feature_level = l }
            : new { tolerance = 0.01, max_edge = 0.5, min_edge = 0.04 };
        return await CallJsonAsync(driver, "displace", new
        {
            source, amount = Amount, midlevel = 0, axis = new[] { 0, 1, 0 }, group = "top", pin_border = true, refine,
        });
    }
}
