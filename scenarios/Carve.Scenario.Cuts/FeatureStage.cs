using System.Numerics;
using System.Text.Json;
using Carve.Debug;
using Carve.Scenario.Shed;
using static Carve.Scenario.Shed.Checks;
using static Carve.Scenario.Cuts.Slab;

namespace Carve.Scenario.Cuts;

/// <summary>
/// T-276, displace's <c>refine.feature_level</c>: M-42's slab (4 x 0.5 x 4, its top in group <c>top</c>), given planar UVs from
/// above and displaced along y by a graph written into the run folder (one square, 1 inside, 110 of 256 texels across in the
/// middle: a hard step whose outline is off the refine's lattice) with <c>pin_border</c>, refined (tolerance 0.01,
/// <c>max_edge</c> 0.5, <c>min_edge</c> 0.04) without and with <c>feature_level</c> 0.5. From get_mesh: both stay closed with
/// the sides' corners kept; with the level the step's outline lies on mesh edges along it (RV-126: after the flip pass too),
/// so the top reads 0 a little outside the step and its full height a little inside, on every probe round the outline;
/// without it, a plain refine only crosses the outline in places. Each is seen in the wireframe and shaded from <c>[0.8, 0.4, 1]</c>, every probe worked by a ray test on the
/// mesh read back.
/// </summary>
internal sealed class FeatureStage : ICutsStage
{
    private const float Amount = 0.2f;

    // The refine's tolerance: feature_level simplifies its contour within it, so an outline point counts within it of an edge.
    private const float Tolerance = 0.01f;

    // The square's side, 110 of 256 texels, puts its outline on texel borders 73/64 and 183/64 across the 4 m top: off every
    // edge the refine's halvings of max_edge 0.5 reach above min_edge (multiples of 1/16).
    private const float Lo = 73 / 64f, Hi = 183 / 64f;

    private const string StepGraph = """
        { "version": 1, "size": 256, "seed": 0, "nodes": {
          "step": { "type": "shape", "params": { "count": [1, 1], "kind": "square", "size": 0.4296875 } },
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

        // The step covers x and z from Lo to Hi. 0.05 outside its outline the top is at 0, 0.05 inside at the step's height.
        static float Rise(Solid s, float x, float z) => TopHeight(s, x, z) - 0.5f; // the displacement: the top less the slab's 0.5
        float Miss(Solid s) => new[] { 1.3f, 2f, 2.7f }.Max(t => new[]
        {
            Math.Abs(Rise(s, Lo - 0.05f, t)), Math.Abs(Rise(s, Lo + 0.05f, t) - Amount), Math.Abs(Rise(s, Hi + 0.05f, t)), Math.Abs(Rise(s, Hi - 0.05f, t) - Amount),
            Math.Abs(Rise(s, t, Lo - 0.05f)), Math.Abs(Rise(s, t, Lo + 0.05f) - Amount), Math.Abs(Rise(s, t, Hi + 0.05f)), Math.Abs(Rise(s, t, Hi - 0.05f) - Amount),
        }.Max());
        var (missWith, missWithout) = (Miss(with), Miss(without));
        Equal($"feature_level: the top is 0 outside the step's outline and {Amount} inside it, 0.05 either side (worst {missWith:F3}, {missWithout:F3} without)", true, missWith <= 0.02f);
        var (onWith, onWithout) = (OnEdges(with), OnEdges(without));
        // Measured (RV-126): 1.000 with, 0.812 without; 0.910 with when the flip pass took the feature edges away.
        Equal($"feature_level: at least 0.98 of the outline on edges along it ({onWith:F3}; off at {Missed(with)})", true, onWith >= 0.98f);
        Equal($"feature_level: without it at most 0.9 of the outline on edges along it ({onWithout:F3})", true, onWithout <= 0.9f);
    }

    /// <summary>
    /// The share of the step's outline (x and z from Lo to Hi on the top) within <see cref="Tolerance"/> of a top edge along its
    /// side, seen from above:
    /// <c>feature_level</c> puts the outline on edges, a plain refine only crosses it.
    /// </summary>
    private static float OnEdges(Solid s) => Outline().Count(p => OnEdge(s, p)) / (float)Outline().Length;

    private static string Missed(Solid s) => string.Join(" ", Outline().Where(p => !OnEdge(s, p)).Select(p => $"({p.X:F3},{p.Z:F3})"));

    private static Vector3[] Outline() => Enumerable.Range(0, 100).Select(i => Lo + ((Hi - Lo) * (i + 0.5f) / 100))
        .SelectMany(t => new[] { new Vector3(Lo, 0, t), new Vector3(Hi, 0, t), new Vector3(t, 0, Lo), new Vector3(t, 0, Hi) }).ToArray();

    private static bool OnEdge(Solid s, Vector3 p)
    {
        static Vector3 Flat(Vector3 v) => new(v.X, 0, v.Z);
        var edges = s.Edges(Enumerable.Range(0, s.Faces.Length).Where(f => f is 0 or >= 6))
            .Select(e => (A: Flat(s.Vertices[e.Lo]), B: Flat(s.Vertices[e.Hi]))).Where(e => e.A != e.B).ToArray();
        var along = p.X == Lo || p.X == Hi ? Vector3.UnitZ : Vector3.UnitX; // the side's direction: an edge crossing it is no match
        return edges.Any(e => Solid.SegmentDistance(p, e.A, e.B) <= Tolerance && Math.Abs(Vector3.Dot(Vector3.Normalize(e.B - e.A), along)) > 0.98f);
    }

    private static async Task<JsonElement> DisplaceAsync(ScenarioDriver driver, object source, double? level)
    {
        await Slab.DefineAsync(driver, uvs: true);
        object refine = level is { } l
            ? new { tolerance = Tolerance, max_edge = 0.5, min_edge = 0.04, feature_level = l }
            : new { tolerance = Tolerance, max_edge = 0.5, min_edge = 0.04 };
        return await CallJsonAsync(driver, "displace", new
        {
            source, amount = Amount, midlevel = 0, axis = new[] { 0, 1, 0 }, group = "top", pin_border = true, refine,
        });
    }
}
