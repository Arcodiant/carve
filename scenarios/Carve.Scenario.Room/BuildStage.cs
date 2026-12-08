using System.Diagnostics;
using Carve.Debug;
using static Carve.Scenario.Room.RoomWorld;
using static Carve.Scenario.Shed.Checks;

namespace Carve.Scenario.Room;

/// <summary>The sample copied into the run folder and run; its tree held to RoomSpec, and check silent on every mesh, the niche's included.</summary>
internal sealed class BuildStage : IRoomStage
{
    public async Task RunAsync(ScenarioDriver driver)
    {
        ScriptPath = Path.Combine(driver.RunFolder, "stone-room.carvescript");
        File.Copy(Sample("stone-room.carvescript"), ScriptPath);
        var clock = Stopwatch.StartNew();
        var run = await CallJsonAsync(driver, "run_script", new { path = ScriptPath });
        clock.Stop();
        Console.Error.WriteLine($"room: the build stage's run_script took {clock.ElapsedMilliseconds} ms");
        if (clock.Elapsed > TimeSpan.FromSeconds(60))
        {
            Note($"the build took {clock.Elapsed.TotalSeconds:F0} s, past 60 s (B-19): tell the person");
        }

        var parts = run.GetProperty("parts");
        Equal("the call keys built (beam, tile, 4 walls, window, glass, door, handle, niche, boards, empty)", 13, parts.GetProperty("built").GetInt32());
        Equal("the instances (4 beams, 95 tiles)", 99, parts.GetProperty("instances").GetInt32());
        await TreeIs(driver, "after the run", s => s);
        foreach (var owner in RoomSpec.Owners)
        {
            var check = await CallJsonAsync(driver, "check", new { mesh = owner.Name });
            Equal($"check on {owner.Name}: warnings {check.GetProperty("warnings")}", 0, check.GetProperty("warnings").GetArrayLength());
            Equal($"check on {owner.Name}: problems", 0, check.GetProperty("problems").GetArrayLength());
        }
    }
}
