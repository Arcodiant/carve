using Carve.Debug;
using static Carve.Scenario.Crate.CrateBuild;

namespace Carve.Scenario.Acceptance;

/// <summary>
/// T-334's frame step, run when <c>CARVE_LODS_FRAMES</c> names a round folder: its <c>windmill.carve</c> drawn with <c>render</c>
/// <c>{lod, compare: true}</c> for LODs 1 and 2 at 512 and 256, for a frame review. No numbers, no threshold: the person judges.
/// </summary>
internal static class LodsStep
{
    public static async Task RunAsync(ScenarioDriver driver, string round)
    {
        await CallTextAsync(driver, "open", new { path = Path.Combine(round, "windmill.carve") });
        foreach (var lod in new[] { 1, 2 })
        foreach (var size in new[] { 512, 256 })
            await driver.CaptureAsync($"compare-lod{lod}-{size}", new { lod, compare = true, size });
    }
}
