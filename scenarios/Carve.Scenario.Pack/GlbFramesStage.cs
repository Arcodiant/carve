using Carve.Debug;
using Carve.Scenario.Orcward;
using static Carve.Scenario.Pack.PackWorld;
using static Carve.Scenario.Shed.Checks;

namespace Carve.Scenario.Pack;

/// <summary>
/// The checker PNG as the parts' material (frames 7 to 9): <c>render</c> from the front, and the exported <c>terminal.glb</c> through <c>render_glb</c> from the front,
/// held to it by D-6's frame rule, and from the back left; the cells' colours by the Crate's colour rule in all three.
/// </summary>
internal sealed class GlbFramesStage : IPackStage
{
    public async Task RunAsync(ScenarioDriver driver)
    {
        var terminal = new Terminal(After);
        var glb = Path.Combine(driver.RunFolder, "game", "Content", "models", "terminal.glb");
        var rendered = await driver.CaptureAsync("render-material", new { view = "front" });
        PackLook.Model(rendered, terminal, PackLook.Front, true);
        var front = await driver.CaptureToolAsync("render_glb", "glb-front", new { path = glb, view = "front" });
        PackLook.Model(front, terminal, PackLook.Front, true);
        var back = await driver.CaptureToolAsync("render_glb", "glb-back-left", new { path = glb, direction = new[] { -1.6, 1.2, -2.2 } });
        PackLook.Model(back, terminal, PackLook.BackLeft, true);

        // The break holds the file against the same render with the UVs before the pack, as a file that lost the packed UVs would show.
        var against = Break == "glb-uvs-dropped" ? BeforeMaterial! : rendered;
        var compared = Comparison.Measure("glb-front", "good", against, front);
        Comparison.WriteTriptych(Path.Combine(driver.RunFolder, "compare", "glb-front.png"), against, front);
        Console.Error.WriteLine($"PACK glb-front against {against.Name}: {compared.Differing} of {compared.Total} pixels differ, largest patch {compared.LargestPatch}");
        if (compared.Fails) Note($"glb-front: differs from {against.Name} in {compared.Differing} of {compared.Total} pixels, largest patch {compared.LargestPatch} (D-6's rule)");
    }
}
