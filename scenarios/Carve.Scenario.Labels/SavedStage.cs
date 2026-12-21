using Carve.Debug;
using Carve.Scenario.Orcward;
using static Carve.Scenario.Crate.CrateBuild;

namespace Carve.Scenario.Labels;

/// <summary>
/// Stage 4: the relabelled model saved as <c>labels.carve</c> in the run folder (held to <c>samples/labels.carve</c>), reopened with the four frames
/// byte-identical to stage 3's, exported into <c>game/Content/models/labels.glb</c>, and <c>render_glb</c> against <c>render</c> front and three-quarter under
/// D-6's rule, with the control that must fail it (the three-quarter glb against the front).
/// </summary>
internal sealed class SavedStage : ILabelsStage
{
    public async Task RunAsync(LabelsRun run)
    {
        var driver = run.Driver;
        var saved = run.InRun("labels.carve");
        await CallTextAsync(driver, "save", new { path = saved });
        var sample = Path.Combine(run.Here, "labels.carve");
        if (File.Exists(sample))
        {
            if (!File.ReadAllBytes(saved).AsSpan().SequenceEqual(File.ReadAllBytes(sample))) run.Note("the saved labels.carve is not byte for byte samples/labels.carve");
        }
        else run.Note("samples/labels.carve is not committed beside the scenario");

        var reopened = await CallJsonAsync(driver, "open", new { path = saved });
        if (reopened.TryGetProperty("material_warnings", out var w) && w.GetArrayLength() != 0) run.Note($"open: material warnings {w}");
        var expected = LabelsRun.Break == "parameters-dropped" ? run.Seen : run.Relabelled;
        foreach (var cam in Cameras.All)
        {
            var again = await driver.CaptureAsync("labels-" + cam.Name + "-reopened", cam.Args);
            if (!expected[cam.Name].Pixels.AsSpan().SequenceEqual(again.Pixels)) run.Note($"{cam.Name}: the frame after save and open is not byte-identical");
        }

        var content = run.InRun(Path.Combine("game", "Content", "models"));
        Directory.CreateDirectory(content);
        var glb = Path.Combine(content, "labels.glb");
        var exported = await CallTextAsync(driver, "export", new { path = glb });
        await File.WriteAllTextAsync(run.InRun("export-result.txt"), exported);
        if (exported.Contains("warning", StringComparison.OrdinalIgnoreCase) || !exported.Contains("labels.glb", StringComparison.Ordinal)) run.Note($"export: expected a clean report of labels.glb, got: {exported}");
        var beside = Directory.GetFiles(run.InRun("game"), "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(run.InRun("game"), f).Replace('\\', '/')).ToArray();
        if (!beside.SequenceEqual(["Content/models/labels.glb"])) run.Note($"export: the content folder holds {string.Join(", ", beside)}, expected labels.glb alone");

        var rows = new List<Comparison.Result>();
        var glbFrames = new Dictionary<string, ScenarioFrame>();
        foreach (var name in new[] { "front", "three-quarter" })
        {
            var cam = Cameras.All.Single(c => c.Name == name);
            var d = new[] { cam.Direction.X, cam.Direction.Y, cam.Direction.Z };
            var frame = glbFrames[name] = await driver.CaptureToolAsync("render_glb", $"labels-{name}-glb", new { path = glb, direction = d, size = Cam.Size });
            rows.Add(Comparison.Measure($"labels-{name}", "good", run.Relabelled[name], frame));
        }

        rows.Add(Comparison.Measure("three-quarter-glb-against-front", "control", run.Relabelled["front"], glbFrames["three-quarter"]));
        foreach (var r in rows) run.Log.Add($"render_glb {r.Kind} {r.Name}: {r.Differing} of {r.Total} differ, largest patch {r.LargestPatch}, fails {r.Fails}");
        foreach (var r in rows.Where(r => r.Kind == "good" && r.Fails)) run.Note($"{r.Name}: render_glb differs from render in {r.Differing} of {r.Total} pixels, largest patch {r.LargestPatch} (D-6's rule: 0.5 % or a patch of {Comparison.PatchLimit})");
        foreach (var r in rows.Where(r => r.Kind == "control" && !r.Fails)) run.Note($"the control {r.Name} passes the frame rule, so the rule cannot tell two views apart");
    }
}
