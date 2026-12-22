using System.Text.Json;
using Carve.Debug;
using static Carve.Scenario.Pack.PackWorld;
using static Carve.Scenario.Shed.Checks;

namespace Carve.Scenario.Pack;

/// <summary>
/// Refusals that change nothing, a whole-unit offset accepted, then <c>undo</c> back through every step to the model before the pack, and the same call again:
/// the packed UVs come back exactly. The undo count is worked here: seven changes after the pack, then the pack itself.
/// </summary>
internal sealed class RefusedStage : IPackStage
{
    public async Task RunAsync(ScenarioDriver driver)
    {
        var steps = 0;

        // A fixed density too large to fit: refused, the islands that did not fit listed, every mesh's UVs as they were.
        await ExpectToolErrorAsync(driver, "pack_uvs", new { meshes = Packed, density = 3000 }, "cannot be placed", "not_fitted", "the largest density that fits is");
        await SameUvs(driver, "after the refused density", After);
        var notFitted = await driver.CaptureAsync("not-fitted", new { mode = "checker", view = "front" });
        driver.AssertBytesEqual("the frame after the refused density against after-checker", AfterChecker!.Pixels, notFitted.Pixels);

        // An unmapped face on a copy of the deck: refused naming it.
        var deck = After["deck"];
        var vertices = deck.V.Select(v => new[] { v.X, v.Y, v.Z }).Concat(new[] { new[] { 0f, 0.5f, 0f }, new[] { 0.1f, 0.5f, 0f }, new[] { 0f, 0.6f, 0f } }).ToArray();
        await CallJsonAsync(driver, "define_mesh", new { name = "deck_copy", vertices, faces = deck.F.Append([8, 9, 10]).ToArray() });
        await CallJsonAsync(driver, "project_uvs", new { mesh = "deck_copy", method = "box", faces = Enumerable.Range(0, 6).ToArray() });
        steps += 2;
        await ExpectToolErrorAsync(driver, "pack_uvs", new { meshes = new[] { "housing", "deck_copy" } }, "meshes['deck_copy'].faces[6]", "no UVs");
        await CallJsonAsync(driver, "delete_mesh", new { mesh = "deck_copy" });
        steps++;
        await SameUvs(driver, "after the refused unmapped face", After);

        // A fractional offset on door_b is refused, naming it; set back, a whole-unit offset is accepted.
        await CallJsonAsync(driver, "define_part", new { part = "door_b", uv_offset = new[] { 0.5, 0 } });
        steps++;
        var fractional = await driver.CallAsync("pack_uvs", PackArguments(After["deck"]));
        var text = fractional.Content.OfType<ModelContextProtocol.Protocol.TextContentBlock>().FirstOrDefault()?.Text ?? "";
        if (Break == "offset-allowed")
        {
            Equal($"a fractional offset is accepted (the break expects it): {text}", true, fractional.IsError is not true);
        }
        else
        {
            Equal("a fractional offset on door_b is refused", true, fractional.IsError is true && text.Contains("parts['door_b'].uv_offset") && text.Contains("whole units"));
            await SameUvs(driver, "after the refused offset", After);
        }

        await CallJsonAsync(driver, "define_part", new { part = "door_b", uv_offset = new[] { 0.0, 0 } });
        await CallJsonAsync(driver, "define_part", new { part = "door_b", uv_offset = new[] { 1.0, 0 } });
        steps += 2;
        var whole = await driver.CallAsync("pack_uvs", PackArguments(After["deck"]));
        Equal("a whole-unit offset is accepted", true, whole.IsError is not true);
        steps++;

        // Undo: the steps since the first pack, one at a time, return that pack's UVs; one more returns the model to before it.
        if (fractional.IsError is not true) steps++;
        for (var i = 0; i < steps; i++) await CallJsonAsync(driver, "undo", new { });
        await SameUvs(driver, "undo of every step after the pack leaves the pack", After);
        await CallJsonAsync(driver, "undo", new { });
        await SameUvs(driver, "undo of the pack restores every mesh's UVs exactly", Before);
        var undone = await driver.CaptureAsync("undone", new { mode = "checker", view = "front" });
        driver.AssertBytesEqual("the frame after the undo against before-checker", BeforeChecker!.Pixels, undone.Pixels);

        // The same call again lands where the first did (the pack is deterministic).
        var again = await CallJsonAsync(driver, "pack_uvs", PackArguments(Before["deck"]));
        await SameUvs(driver, "the pack repeated", After);
        Equal("the repeated pack's occupancy", Result.GetProperty("occupancy").GetDouble(), again.GetProperty("occupancy").GetDouble());
        Equal("the repeated pack's density", Result.GetProperty("density").GetDouble(), again.GetProperty("density").GetDouble());
    }
}
