using Carve.Debug;
using Carve.Scenario.Shed;
using static Carve.Scenario.Shed.Checks;
using static Carve.Scenario.Cuts.Slab;

namespace Carve.Scenario.Cuts;

/// <summary>
/// T-274, displace's <c>refine</c>: M-42's slab (4 x 0.5 x 4, its top in group <c>top</c>) displaced along y by seeded noise
/// with <c>pin_border</c> twice, first after a uniform <c>tessellate</c> at <c>max_edge</c> 0.1, then refined in the same
/// edit (tolerance 0.01, <c>max_edge</c> 0.4, <c>min_edge</c> 0.05). From get_mesh: both stay closed, the sides' corners
/// and loops round the top are where they were, the refined top has fewer vertices than the uniform one, and its height is the uniform's within 0.03 to 0.1 from the rim. Each is seen
/// in the wireframe and shaded from <c>[0.8, 0.4, 1]</c>, every probe on a grid through the slab worked by a ray test on
/// the mesh read back: the slab where a ray meets it, the background where none does.
/// </summary>
internal sealed class RefineStage : ICutsStage
{
    private static readonly object Noise = new { noise = new { seed = 5, scale = 1.5, octaves = 2 } };

    public async Task RunAsync(ScenarioDriver driver)
    {
        await Slab.DefineAsync(driver);
        await CallJsonAsync(driver, "tessellate", new { max_edge = 0.1, group = "top" });
        var uniform = await CallJsonAsync(driver, "displace", new { source = Noise, amount = 0.5, axis = new[] { 0, 1, 0 }, group = "top", pin_border = true });
        var even = await SeeAsync(driver, "refine-uniform", uniform, "uniform at max_edge 0.1", sidesOnPlane: true);

        await Slab.DefineAsync(driver);
        var refined = await CallJsonAsync(driver, "displace", new
        {
            source = Noise, amount = 0.5, axis = new[] { 0, 1, 0 }, group = "top", pin_border = true,
            refine = new { tolerance = 0.01, max_edge = 0.4, min_edge = 0.05 },
            verbosity = "full",
        });
        // RV-126: the cliff to the pinned rim is accepted, so it is not counted over tolerance.
        Equal("refine: over_tolerance", 0, refined.TryGetProperty("over_tolerance", out var over) ? over.GetInt32() : -1);
        var fine = await SeeAsync(driver, "refine-refined", refined, "refined, tolerance 0.01", sidesOnPlane: true);
        Equal($"refine: {fine.Vertices.Length} vertices refined, fewer than {even.Vertices.Length} uniform", true, fine.Vertices.Length < even.Vertices.Length);
        // The relief is kept up to the rim: on a 39 x 39 grid from 0.1 to 3.9, the refined top's height is the uniform one's
        // within 0.03 (the tolerance 0.01 and what uniform's own 0.1 triangles miss).
        var worst = (from i in Enumerable.Range(1, 39) from j in Enumerable.Range(1, 39)
                     select Math.Abs(TopHeight(fine, i * 0.1f, j * 0.1f) - TopHeight(even, i * 0.1f, j * 0.1f))).Max();
        Equal($"refine: refined top within 0.03 of uniform's (worst {worst:F3})", true, worst <= 0.03);
    }
}
