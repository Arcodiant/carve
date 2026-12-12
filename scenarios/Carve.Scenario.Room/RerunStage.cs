using Carve.Debug;
using static Carve.Scenario.Room.RoomWorld;
using static Carve.Scenario.Shed.Checks;

namespace Carve.Scenario.Room;

/// <summary>The beam made 0.05 deeper in the run's copy and the script rerun: only the five beams are rebuilt and every instance follows; the model equals a run from clear; undo gives the room back.</summary>
internal sealed class RerunStage : IRoomStage
{
    public async Task RunAsync(ScenarioDriver driver)
    {
        var before = await CallTextAsync(driver, "get_parts", new { });
        var nested = new[] { "window_north", "window_north/glass", "door_west", "door_west/handle" };
        var meshesBefore = new List<string>();
        foreach (var name in nested) meshesBefore.Add(await CallTextAsync(driver, "get_mesh", new { mesh = name }));
        var script = await File.ReadAllTextAsync(ScriptPath);
        Equal("the beam's outline is in the script", true, script.Contains("rect(-0.1, 0.1, 0, 0.25)", StringComparison.Ordinal));
        await File.WriteAllTextAsync(ScriptPath, script.Replace("rect(-0.1, 0.1, 0, 0.25)", "rect(-0.1, 0.1, 0, 0.3)", StringComparison.Ordinal));

        var rerun = await CallJsonAsync(driver, "run_script", new { path = ScriptPath, verbosity = "full" });
        // The five beams, and the two parents whose bodies place children: T-291 runs such a body again (the filter's ruling A, 2026-12-07), its child keys still kept.
        SameList("rebuilt names the five beams and the two parents of children", RoomSpec.Beams.Concat(["window_north", "door_west"]).Order(), rerun.GetProperty("rebuilt").EnumerateArray().Select(n => n.GetString()!).Order());
        var kept = rerun.GetProperty("kept").EnumerateArray().Select(n => n.GetString()!).ToHashSet();
        Equal("kept holds no beam", false, kept.Overlaps(RoomSpec.Beams));
        Equal("kept holds a tile, both children and a wall", true, kept.IsSupersetOf(["tile_11_7", "window_north/glass", "door_west/handle", "wall_west"]));
        for (var i = 0; i < nested.Length; i++)
            Equal($"{nested[i]}'s mesh is as it was", meshesBefore[i], await CallTextAsync(driver, "get_mesh", new { mesh = nested[i] }));

        // Every beam, owner and instance, is 0.3 deep now (y 2.75..3.05); nothing else moved.
        await TreeIs(driver, "after the rerun", s => s.Name.StartsWith("beam_", StringComparison.Ordinal) ? s with { Max = [0.1, 0.3, 4] } : s);
        var after = await PartsAsync(driver);
        var original = System.Text.Json.JsonDocument.Parse(before).RootElement.GetProperty("parts").EnumerateArray().ToDictionary(p => p.GetProperty("name").GetString()!);
        Equal("every part but the beams is as it was", true, original.Where(p => !p.Key.StartsWith("beam_", StringComparison.Ordinal)).All(p => p.Value.GetRawText() == after[p.Key].GetRawText()));

        var rerunFile = Path.Combine(driver.RunFolder, "rerun.carve");
        var cleanFile = Path.Combine(driver.RunFolder, "from-clear.carve");
        await CallTextAsync(driver, "save", new { path = rerunFile });
        await CallJsonAsync(driver, "clear", new { });
        await CallJsonAsync(driver, "run_script", new { path = ScriptPath });
        await CallTextAsync(driver, "save", new { path = cleanFile });
        driver.AssertBytesEqual("the rerun against a run of the edited script from clear", await File.ReadAllBytesAsync(cleanFile), await File.ReadAllBytesAsync(rerunFile));

        foreach (var undone in new[] { "the run from clear", "clear", "the rerun" })
        {
            await CallJsonAsync(driver, "undo", new { });
        }

        Equal("undo gives the room back as the first run made it", before, await CallTextAsync(driver, "get_parts", new { }));
        await File.WriteAllTextAsync(ScriptPath, script);
    }
}
