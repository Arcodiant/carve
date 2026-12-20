using Carve.Debug;
using Carve.Scenario.Orcward;
using Carve.Scenario.Uvs;
using static Carve.Scenario.Crate.CrateBuild;

namespace Carve.Scenario.Layered;

/// <summary>
/// Stage 3: the seen crate saved as <c>crate-layered.carve</c> in the run folder (the load tests hold it to the sample), reopened with <c>get_mesh</c> the same
/// and the seen frames byte-identical, exported into <c>game/Content/models/</c>, and <c>render_glb</c> against <c>render</c> front and three-quarter under
/// D-6's rule, with the control that must fail it (the three-quarter glb against the front).
/// </summary>
internal sealed class SavedStage : ILayeredStage
{
    public async Task RunAsync(LayeredRun run)
    {
        var driver = run.Driver;
        var before = await Scene.ReadOneAsync(driver, "crate");
        await CallTextAsync(driver, "save", new { path = run.InRun("crate-layered.carve") });
        await CallJsonAsync(driver, "open", new { path = run.InRun("crate-layered.carve") });
        var reopened = await Scene.ReadOneAsync(driver, "crate");
        if (reopened.Raw.GetRawText() != before.Raw.GetRawText()) run.Note("get_mesh after save and open differs from before");
        foreach (var name in run.Shots.Keys.ToArray())
        {
            var again = await driver.CaptureAsync(name + "-reopened", run.Shots[name]);
            if (!run.Frames[name].Pixels.AsSpan().SequenceEqual(again.Pixels)) run.Note($"{name}: the frame after save and open is not byte-identical");
        }

        var content = run.InRun(Path.Combine("game", "Content", "models"));
        Directory.CreateDirectory(content);
        var glb = Path.Combine(content, "crate-layered.glb");
        var exported = await CallTextAsync(driver, "export", new { path = glb });
        await File.WriteAllTextAsync(run.InRun("export-result.txt"), exported);
        if (exported.Contains("warning", StringComparison.OrdinalIgnoreCase) || !exported.Contains("crate-layered.glb", StringComparison.Ordinal)) run.Note($"export: expected a clean report of crate-layered.glb, got: {exported}");

        var rows = new List<Comparison.Result>();
        var glbFrames = new Dictionary<string, ScenarioFrame>();
        foreach (var view in new[] { "front", "three-quarter" })
        {
            var name = "layered-seen-" + view;
            var c = SeenStage.Views.Single(v => v.Name == view).Camera.Direction;
            var d = new[] { c.X, c.Y, c.Z };
            var frame = glbFrames[view] = await driver.CaptureToolAsync("render_glb", name + "-glb", new { path = glb, direction = d, size = ViewCamera.Size });
            rows.Add(Comparison.Measure(name, "good", run.Frames[name], frame));
        }

        rows.Add(Comparison.Measure("three-quarter-glb-against-front", "control", run.Frames["layered-seen-front"], glbFrames["three-quarter"]));
        foreach (var r in rows) run.Log.Add($"render_glb {r.Kind} {r.Name}: {r.Differing} of {r.Total} differ, largest patch {r.LargestPatch}, fails {r.Fails}");
        foreach (var r in rows.Where(r => r.Kind == "good" && r.Fails)) run.Note($"{r.Name}: render_glb differs from render in {r.Differing} of {r.Total} pixels, largest patch {r.LargestPatch} (D-6's rule: 0.5 % or a patch of {Comparison.PatchLimit})");
        foreach (var r in rows.Where(r => r.Kind == "control" && !r.Fails)) run.Note($"the control {r.Name} passes the frame rule, so the rule cannot tell two views apart");
    }
}
