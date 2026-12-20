using System.Numerics;
using Carve.Debug;
using Carve.Scenario.Orcward;
using static Carve.Scenario.Shed.Checks;

namespace Carve.Scenario.Finish;

/// <summary>The model exported into the run's content folder, and <c>render_glb</c> compared with <c>render</c> under D-6's frame rule (Orcward's <see cref="Comparison"/>), with a control that must fail it.</summary>
internal static class ExportStage
{
    public static string Models(ScenarioDriver driver) => Path.Combine(driver.RunFolder, "game", "Content", "models");

    public static async Task ExportAsync(ScenarioDriver driver, string file, bool scene)
    {
        var report = await CallTextAsync(driver, "export", scene ? new { path = Path.Combine(Models(driver), file), mode = "scene" } : new { path = Path.Combine(Models(driver), file) });
        if (report.Contains("warning", StringComparison.OrdinalIgnoreCase) || !report.Contains(file)) Note($"export {file}: expected a clean report naming the file, got: {report}");
        await File.WriteAllTextAsync(Path.Combine(driver.RunFolder, $"export-{file}.txt"), report);
    }

    private static async Task<(string, ScenarioFrame, ScenarioFrame)> PairAsync(ScenarioDriver driver, string label, string glb, Vector3 direction)
    {
        var args = new { direction = new[] { direction.X, direction.Y, direction.Z } };
        var viaRender = await driver.CaptureAsync($"render-{label}", args);
        var viaGlb = await driver.CaptureToolAsync("render_glb", $"glb-{label}", new { path = Path.Combine(Models(driver), glb), direction = args.direction });
        return (label, viaRender, viaGlb);
    }

    /// <summary>
    /// The current model against <paramref name="glb"/> (its export, front-right and back-left): each pair passes the rule. The control is the
    /// current model against <paramref name="control"/>, the file before the finish: it must fail it.
    /// </summary>
    public static async Task CompareAsync(ScenarioDriver driver, string model, string control, FinishWorld _)
    {
        Directory.CreateDirectory(Path.Combine(driver.RunFolder, "compare"));
        foreach (var (name, direction) in new[] { ("front-right", FinishStages.FrontRight), ("back-left", FinishStages.BackLeft) })
        {
            var (label, a, b) = await PairAsync(driver, $"{model}-{name}", $"{model}.glb", direction);
            var r = Comparison.Measure(label, "export", a, b);
            Comparison.WriteTriptych(Path.Combine(driver.RunFolder, "compare", $"{label}.png"), a, b);
            Console.Error.WriteLine($"finish: {label}: render_glb differs from render at {r.Differing} px ({r.Percent:0.000} %), largest patch {r.LargestPatch}");
            if (r.Fails) Note($"{label}: render_glb fails D-6's rule against render, {r.Differing} px ({r.Percent:0.000} %), largest patch {r.LargestPatch} px");
        }

        var (cl, ca, cb) = await PairAsync(driver, $"{model}-control", control, FinishStages.FrontRight);
        var c = Comparison.Measure(cl, "control", ca, cb);
        Comparison.WriteTriptych(Path.Combine(driver.RunFolder, "compare", $"{cl}.png"), ca, cb);
        Console.Error.WriteLine($"finish: {cl}: {c.Differing} px ({c.Percent:0.000} %), largest patch {c.LargestPatch}");
        if (!c.Fails) Note($"{cl}: the file from before the finish passes D-6's rule against the finished model, {c.Differing} px: the rule cannot tell them apart");
    }
}
