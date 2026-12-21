using System.Numerics;
using System.Text.Json;
using Carve.Debug;
using static Carve.Scenario.Shed.Checks;

namespace Carve.Scenario.Finish;

/// <summary>
/// <c>samples/rover.carve</c> opened, then finished as <c>FinishSamplesTests</c> (T-315) finishes it: Chassis, Cab and a wheel bevelled, the
/// mudguard solidified, bevelled and shared, Mast and Lamp hard on the angle recipe, every mesh smooth. Saved and compared by content
/// with <c>samples/rover-finished.carve</c>.
/// </summary>
internal static class RoverStage
{
    private static async Task<JsonElement> Part(ScenarioDriver driver, string name) =>
        (await CallJsonAsync(driver, "get_parts", new { })).GetProperty("parts").EnumerateArray().Single(p => p.GetProperty("name").GetString() == name);

    /// <summary>The chassis's front corner: the top of its +X, +Z end, a little inside.</summary>
    private static async Task<Vector3> CornerAsync(ScenarioDriver driver)
    {
        var max = (await Part(driver, "Chassis")).GetProperty("world_bounds").GetProperty("max");
        return new Vector3(max[0].GetSingle() - 0.05f, max[1].GetSingle() - 0.05f, max[2].GetSingle() - 0.05f);
    }

    private static async Task Round(ScenarioDriver driver, string mesh, string where, double width, int segments)
    {
        var edges = (await CallJsonAsync(driver, "select", new { mesh, kind = "edges", where })).GetProperty("edges");
        await CallJsonAsync(driver, "mark_edges", new { mesh, edges, hard = true });
        var r = await CallJsonAsync(driver, "bevel", new { mesh, edges, width, segments });
        Equal($"{mesh}: the bevel closes", true, r.GetProperty("closed").GetBoolean());
    }

    public static async Task RunAsync(ScenarioDriver driver)
    {
        var path = Path.Combine(driver.RunFolder, "work", "rover.carve");
        File.Copy(FinishStages.Sample("rover.carve"), path, true);
        await CallJsonAsync(driver, "open", new { path });
        var corner = await CornerAsync(driver);
        var before = await FinishWorld.RoverAsync(driver, _ => MeshShading.Flat);
        var beforeFrames = await FinishStages.ShootAsync(driver, "rover", "before", before, (FinishStages.FrontRight, FinishStages.BackLeft), corner, null);
        await ExportStage.ExportAsync(driver, "rover-before.glb", false);

        await Round(driver, "Chassis", "all", 0.04, 3);
        await Round(driver, "Cab", "b < 8 and angle > 30", 0.03, 2);
        await Round(driver, "Wheel_FL", "b < 32 and angle > 30", 0.03, 3);
        var mudguard = JsonDocument.Parse(File.ReadAllText(FinishStages.Sample("mudguard.carve"))).RootElement.GetProperty("meshes")[0];
        await CallJsonAsync(driver, "define_mesh", new
        {
            name = "Mudguard_FL",
            vertices = mudguard.GetProperty("vertices").EnumerateArray().Skip(18),
            faces = mudguard.GetProperty("faces").EnumerateArray().Take(8),
        });
        await CallJsonAsync(driver, "solidify", new { mesh = "Mudguard_FL", thickness = 0.03, offset = 1 });
        await CallJsonAsync(driver, "set_colour", new { mesh = "Mudguard_FL", colour = "#4B5320", faces = new { where = "all" } });
        await Round(driver, "Mudguard_FL", "(b < 18 or a >= 18) and angle > 30", 0.008, 2);
        await CallJsonAsync(driver, "define_part", new { part = "Mudguard_FL", parent = "Axle_F", translation = new[] { 0, 0, 0.72 } });
        foreach (var (name, axle, z) in new[] { ("Mudguard_FR", "Axle_F", -0.72), ("Mudguard_RL", "Axle_R", 0.72), ("Mudguard_RR", "Axle_R", -0.72) })
            await CallJsonAsync(driver, "define_part", new { part = name, parent = axle, translation = new[] { 0, 0, z }, rotation = z < 0 ? new[] { 0, 1, 0, 0 } : new[] { 0, 0, 0, 1 }, instance_of = "Mudguard_FL" });
        foreach (var mesh in new[] { "Mast", "Lamp" })
        {
            var sharp = (await CallJsonAsync(driver, "select", new { mesh, kind = "edges", where = "angle > 30" })).GetProperty("edges");
            await CallJsonAsync(driver, "mark_edges", new { mesh, edges = sharp, hard = true });
        }

        var shading = new Dictionary<string, MeshShading>();
        foreach (var (mesh, newlyHard) in new[] { ("Chassis", 0), ("Cab", 12), ("Mast", 0), ("Lamp", 0), ("Wheel_FL", 32), ("Mudguard_FL", 12) })
            shading[mesh] = await FinishStages.SmoothAndHardenAsync(driver, mesh, newlyHard);
        foreach (var mesh in shading.Keys)
        {
            var check = await CallJsonAsync(driver, "check", new { mesh });
            Equal($"check {mesh}: ok", true, check.GetProperty("ok").GetBoolean());
            Equal($"check {mesh}: no warning", 0, check.GetProperty("warnings").GetArrayLength());
        }

        var after = await FinishWorld.RoverAsync(driver, s => shading.GetValueOrDefault(s, MeshShading.Flat));
        await FinishStages.ShootAsync(driver, "rover", "after", after, (FinishStages.FrontRight, FinishStages.BackLeft), corner, beforeFrames);
        await FinishStages.SavedIsSampleAsync(driver, "rover-finished.carve");
        await ExportStage.ExportAsync(driver, "rover.glb", false);
        await ExportStage.ExportAsync(driver, "rover-scene.glb", true);
        await ExportStage.CompareAsync(driver, "rover", "rover-before.glb");
    }
}
