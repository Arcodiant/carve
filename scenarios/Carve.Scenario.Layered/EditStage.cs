using System.Text.Json;
using Carve.Debug;
using Carve.Scenario.Uvs;
using static Carve.Scenario.Crate.CrateBuild;

namespace Carve.Scenario.Layered;

/// <summary>
/// Stage 4: one layer edited and the others shown unchanged. <c>define_layer paint</c> again with a new colour (every other plank point byte-equal,
/// the painted planks redder; the load tests hold every texel outside paint's mask to the same in every slot, from the file saved here);
/// <c>move_layer dirt</c> under <c>paint</c> (the paint now covers the dirt beside the bands); <c>delete_layer dirt</c> then <c>undo</c> (back byte for byte);
/// an <c>extrude</c> of a painted plank (its walls join the paint's faces), undone.
/// </summary>
internal sealed class EditStage : ILayeredStage
{
    private const string Wood = LayerViewsStage.Material;
    private static readonly ViewCamera Camera = SeenStage.Views.Single(v => v.Name == "front").Camera;

    /// <summary>The paint layer's faces, as <c>get_mesh</c> reads them back.</summary>
    private static int[] PaintFaces(JsonElement e)
    {
        if (e.ValueKind == JsonValueKind.Object)
        {
            if (e.TryGetProperty("name", out var n) && n.GetString() == "paint" && e.TryGetProperty("mask", out var mask) && mask.TryGetProperty("faces", out var faces) && faces.ValueKind == JsonValueKind.Object)
                return [.. faces.EnumerateObject().SelectMany(p => p.Value.EnumerateArray().Select(i => i.GetInt32()))];
            foreach (var p in e.EnumerateObject()) { var found = PaintFaces(p.Value); if (found.Length > 0) return found; }
        }
        else if (e.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in e.EnumerateArray()) { var found = PaintFaces(item); if (found.Length > 0) return found; }
        }

        return [];
    }

    private static async Task Paint(ScenarioDriver driver, LayeredRun run, string colour, int[] faces) =>
        await CallJsonAsync(driver, "define_layer", new
        {
            material = Wood, name = "paint", base_colour = colour, roughness = 0.6, mode = "mix",
            mask = new { faces = new Dictionary<string, int[]> { ["crate"] = faces }, breakup = new { graph = run.InRun(Path.Combine("graphs", "breakup.texgraph")), output = "speckle", size = 1024 } },
        });

    public async Task RunAsync(LayeredRun run)
    {
        var driver = run.Driver;
        var mesh = await Scene.ReadOneAsync(driver, "crate");
        var scene = await Scene.ReadAsync(driver, "crate");
        var others = run.Planks.Except(run.Paint).ToArray();
        var shot = run.Shots["layered-seen-front"];
        var before = run.Frames["layered-seen-front"];

        (byte R, byte G, byte B, byte A)[] Look(ScenarioFrame f, IEnumerable<int> faces, float? y) => [.. LayerViewsStage.Seen(f, scene, mesh, Camera, Px.At(mesh, faces, y)).Select(e => e.Pixel)];
        bool Same(ScenarioFrame a, ScenarioFrame b, IEnumerable<int> faces, float? y) => Look(a, faces, y).SequenceEqual(Look(b, faces, y));
        void Untouched(string what, ScenarioFrame a, ScenarioFrame b)
        {
            foreach (var y in new float?[] { null, 0.09f, 0.51f })
            {
                if (Look(a, others, y).Length < 2) { run.Note($"{what}: sees too few unpainted plank points at {y}"); continue; }
                if (!Same(a, b, others, y)) run.Note($"{what}: a pixel of an unpainted plank at height {(y?.ToString() ?? "mid")} changed");
            }
        }

        // 1. The paint again, a new colour. The edit-leaks break widens its mask by one front plank that was not painted (the frame the check reads sees the front).
        var leak = LayeredRun.Break == "edit-leaks" ? [.. run.Paint, others.First(f => mesh.Centre(f).Z > 0.29f)] : run.Paint;
        await Paint(driver, run, "#B02020", leak);
        await CallTextAsync(driver, "save", new { path = run.InRun("crate-repainted.carve") });
        var repainted = await driver.CaptureAsync("layered-edit-repainted", shot);
        // The cover is a 0.065 luma change a full frame hides: the same close on a painted front plank's lower end before the move and after it.
        var front = run.Paint.First(f => mesh.Centre(f).Z > 0.29f);
        var closeShot = new { direction = new[] { 0.2, 0.45, 1.0 }, zoom = 5.0, target = new[] { mesh.Centre(front).X, 0.1, 0.3 }, size = ViewCamera.Size };
        await driver.CaptureAsync("layered-edit-repainted-close", closeShot);
        Untouched("edit paint", before, repainted);
        var (was, now) = (Look(before, run.Paint, null), Look(repainted, run.Paint, null));
        if (was.Length < 2) run.Note("edit paint: sees too few painted plank points");
        else run.AtLeast("edit paint: red on the painted planks (R less the mean of G and B), after minus before", now.Average(Px.Red), was.Average(Px.Red), Thresholds.RepaintGap);

        // 2. The dirt moved under the paint: the paint covers it where they meet, beside the bands of the painted planks.
        if (LayeredRun.Break != "order-ignored") await CallJsonAsync(driver, "move_layer", new { material = Wood, name = "dirt", index = 0 });
        var moved = await driver.CaptureAsync("layered-edit-dirt-under-paint", shot);
        await driver.CaptureAsync("layered-edit-dirt-under-paint-close", closeShot);
        Untouched("edit move_layer", repainted, moved);
        double Near(ScenarioFrame f) => new[] { 0.09f, 0.51f }.SelectMany(y => Look(f, run.Paint, y)).ToArray() is { Length: > 3 } l ? l.Average(Px.Luma) : double.NaN;
        run.AtLeast("edit move_layer: luma 1 cm from the bands on the painted planks, dirt under the paint minus over it", Near(moved), Near(repainted), Thresholds.CoverGap);

        // 3. delete_layer then undo: back byte for byte.
        var withDirt = (await Scene.ReadOneAsync(driver, "crate")).Raw.GetRawText();
        await CallJsonAsync(driver, "delete_layer", new { material = Wood, name = "dirt" });
        var deleted = await driver.CaptureAsync("layered-edit-dirt-deleted", shot);
        if (deleted.Pixels.AsSpan().SequenceEqual(moved.Pixels)) run.Note("edit delete_layer: the frame did not change with the dirt layer gone");
        await CallJsonAsync(driver, "undo", new { });
        var undone = await driver.CaptureAsync("layered-edit-dirt-undone", shot);
        if (!undone.Pixels.AsSpan().SequenceEqual(moved.Pixels)) run.Note("edit undo: the frame after delete_layer and undo is not byte-identical");
        if ((await Scene.ReadOneAsync(driver, "crate")).Raw.GetRawText() != withDirt) run.Note("edit undo: get_mesh after delete_layer and undo differs");

        // 4. An extrude of a painted plank: its walls join the paint's faces.
        var face = run.Paint[0];
        var count = mesh.Faces.Length;
        var paintBefore = PaintFaces(await CallJsonAsync(driver, "get_mesh", new { }));
        await CallJsonAsync(driver, "extrude", new { faces = new[] { face }, distance = 0.02 });
        var paintAfter = PaintFaces(await CallJsonAsync(driver, "get_mesh", new { }));
        var walls = paintAfter.Except(paintBefore).Order().ToArray();
        run.Log.Add($"edit extrude: paint faces {paintBefore.Length} before, {paintAfter.Length} after; new {string.Join(",", walls)}");
        if (walls.Length != 4 || walls.Any(w => w < count)) run.Note($"edit extrude: a painted plank's four walls should join the paint's faces; new ids {string.Join(",", walls)} (mesh had {count} faces)");
        await CallJsonAsync(driver, "undo", new { });
        if (PaintFaces(await CallJsonAsync(driver, "get_mesh", new { })).Length != paintBefore.Length) run.Note("edit extrude: undo did not take the walls out of the paint's faces");
    }
}
