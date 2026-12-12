using Carve.Debug;
using static Carve.Scenario.Room.RoomWorld;
using static Carve.Scenario.Shed.Checks;

namespace Carve.Scenario.Room;

/// <summary>A mirrored placement in a copy is refused naming its line and the fix, and keeps nothing.</summary>
internal sealed class RefusedStage : IRoomStage
{
    public async Task RunAsync(ScenarioDriver driver)
    {
        var before = await CallTextAsync(driver, "get_parts", new { });
        var lines = (await File.ReadAllLinesAsync(ScriptPath)).ToList();
        lines.Add("place(part: beam(4), name: \"beam_mirrored\", parent: \"ceiling\", translation: [3, 2.75, 0], scale: [-1, 1, 1])");
        // The run's own copy, edited and put back: a placement is owned by the script file that made it.
        var original = await File.ReadAllTextAsync(ScriptPath);
        await File.WriteAllLinesAsync(ScriptPath, lines);
        await ExpectToolErrorAsync(driver, "run_script", new { path = ScriptPath }, $"line {lines.Count}", "scale", "would mirror the part", "a second part function");
        await File.WriteAllTextAsync(ScriptPath, original);
        Equal("the refused run keeps nothing", before, await CallTextAsync(driver, "get_parts", new { }));
    }
}
