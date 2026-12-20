using System.Numerics;
using Carve.Debug;
using Carve.Scenario.Crate;
using static Carve.Scenario.Shed.Checks;

namespace Carve.Scenario.Finish;

/// <summary>The crate <see cref="CrateBuild"/> makes, before and after the calls <c>FinishSamplesTests</c> (T-315) makes, saved and compared by content with <c>samples/crate-bevelled.carve</c>.</summary>
internal static class CrateStage
{
    private static readonly Vector3 Corner = new(0.99f, 0.79f, 0.03f);

    public static async Task RunAsync(ScenarioDriver driver)
    {
        await CrateBuild.BuildAsync(driver);
        var before = await FinishWorld.CrateAsync(driver, MeshShading.Flat);
        var beforeFrames = await FinishStages.ShootAsync(driver, "crate", "before", before, Corner, null);
        await ExportStage.ExportAsync(driver, "crate-before.glb", false);

        // The calls of FinishSamplesTests: the outer box edges hard and bevelled twice round, then the panel mouths, then smooth.
        var box = (await CallJsonAsync(driver, "select", new { kind = "edges", where = "b < 8" })).GetProperty("edges");
        Equal("the crate's outer box edges", 12, box.GetArrayLength());
        await CallJsonAsync(driver, "mark_edges", new { edges = box, hard = true });
        await CallJsonAsync(driver, "bevel", new { edges = box, width = 0.02, segments = 2 });
        var mouths = (await CallJsonAsync(driver, "select", new { kind = "edges", where = "a >= 8 and b < 32 and angle > 30" })).GetProperty("edges");
        Equal("the crate's panel-mouth edges", 24, mouths.GetArrayLength());
        await CallJsonAsync(driver, "mark_edges", new { edges = mouths, hard = true });
        await CallJsonAsync(driver, "bevel", new { edges = mouths, width = 0.01, segments = 1 });
        var shading = MeshShading.Of(await CallJsonAsync(driver, "set_shading", new { shading = "smooth" }));
        var check = await CallJsonAsync(driver, "check", new { });
        Equal("check: ok", true, check.GetProperty("ok").GetBoolean());
        Equal("check: 136 vertices, 150 faces", (136, 150), (check.GetProperty("stats").GetProperty("vertices").GetInt32(), check.GetProperty("stats").GetProperty("faces").GetInt32()));

        var after = await FinishWorld.CrateAsync(driver, shading);
        await FinishStages.ShootAsync(driver, "crate", "after", after, Corner, beforeFrames);
        await FinishStages.SavedIsSampleAsync(driver, "crate-bevelled.carve");
        await ExportStage.ExportAsync(driver, "crate.glb", false);
        await ExportStage.CompareAsync(driver, "crate", "crate-before.glb", after);
    }
}
