using Carve.Debug;
using static Carve.Scenario.Crate.CrateBuild;

namespace Carve.Scenario.Acceptance;

/// <summary>
/// T-250's frame step, run when <c>CARVE_MODEL_SCRIPT_RUN</c> names a fence round folder: <c>fence.carve</c> and <c>fence-7.carve</c>
/// drawn with <c>render</c> from the front and from the staircase scenario's three-quarter direction, for a frame review. The numbers
/// are <c>tests/Carve.ModelScriptAcceptance.Tests</c>'s; this step only draws.
/// </summary>
internal static class FenceStep
{
    public static async Task RunAsync(ScenarioDriver driver, string round)
    {
        foreach (var file in new[] { "fence", "fence-7" })
        {
            await CallTextAsync(driver, "open", new { path = Path.Combine(round, file + ".carve") });
            foreach (var (name, direction) in new[] { ("front", new[] { 0.0, 0.0, 1.0 }), ("three-quarter", new[] { 0.6, 0.35, 1.0 }) })
                await driver.CaptureAsync($"{file}-{name}", new { direction, size = 512 });
        }
    }
}
