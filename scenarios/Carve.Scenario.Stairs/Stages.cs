using System.Text.Json;
using Carve.Debug;
using static Carve.Scenario.Shed.Checks;
using static Carve.Scenario.Stairs.StairsWorld;

namespace Carve.Scenario.Stairs;

/// <summary>The script copied into the run folder, a hand-made landing defined and coloured, and the script run at its default of 8.</summary>
internal sealed class BuildStage : IStairsStage
{
    public async Task RunAsync(ScenarioDriver driver)
    {
        ScriptPath = Path.Combine(driver.RunFolder, "stairs.carvescript");
        File.Copy(Sample("stairs.carvescript"), ScriptPath);
        var landing = Boxes(8)[^1];
        await CallJsonAsync(driver, "define_mesh", new { name = "landing", vertices = landing.Vertices, faces = BoxFaces });
        await CallJsonAsync(driver, "set_colour", new { mesh = "landing", faces = new[] { 0, 1, 2, 3, 4 }, colour = LandingHex });
        var run = await CallJsonAsync(driver, "run_script", new { path = ScriptPath });
        Equal("the first run's statements (8 define_mesh)", 8, run.GetProperty("statements").GetInt32());
        await ModelIs(driver, 8, "after the first run at the default");
    }

    /// <summary>A file of samples/, found above the build folder as the gatehouse finds its.</summary>
    public static string Sample(string name)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Carve.slnx"))) directory = directory.Parent;
        return Path.Combine(directory?.FullName ?? throw new InvalidOperationException("Carve.slnx was not found above " + AppContext.BaseDirectory), "samples", name);
    }
}

/// <summary>Steps 4, 8 and 12, each seen from the right side and from three quarters, and the landing checked after each run.</summary>
internal sealed class SettingsStage : IStairsStage
{
    public async Task RunAsync(ScenarioDriver driver)
    {
        foreach (var steps in new[] { 4, 8, 12 })
        {
            var run = await CallJsonAsync(driver, "run_script", new { path = ScriptPath, @params = new { steps } });
            Equal($"steps {steps}: the run's statements", steps, run.GetProperty("statements").GetInt32());
            await ModelIs(driver, steps, $"steps {steps}");
            var side = await FrameAsync(driver, $"stairs-{steps}-side", steps, Side);
            var three = await FrameAsync(driver, $"stairs-{steps}-three-quarter", steps, ThreeQuarter);
            if (steps == 8)
            {
                Frames["side"] = side.Pixels;
                Frames["three-quarter"] = three.Pixels;
            }
        }
    }
}

/// <summary>A hand edit to a step is lost with a warning; a detached step is kept and a rerun that would make it is refused; undo brings it back.</summary>
internal sealed class EditStage : IStairsStage
{
    public async Task RunAsync(ScenarioDriver driver)
    {
        await CallJsonAsync(driver, "move", new { mesh = "step1", faces = new[] { 0 }, by = new[] { 0.0, 0.1, 0.0 } });
        var rerun = await CallJsonAsync(driver, "run_script", new { path = ScriptPath });
        Equal("the rerun after a hand edit warns of step1", true, rerun.GetProperty("warnings").EnumerateArray().Any(w => w.GetString()!.Contains("'step1'")));
        await ModelIs(driver, 8, "step1 rebuilt by the rerun");

        var before = await Snapshot(driver, 8);
        await CallJsonAsync(driver, "detach", new { meshes = new[] { "step2" } });
        var kept = await Snapshot(driver, 8);
        Equal("detach changes no mesh", before, kept);
        await ExpectToolErrorAsync(driver, "run_script", new { path = ScriptPath }, "step2", "line 15");
        Equal("the refused rerun leaves the model as it was", kept, await Snapshot(driver, 8));
        await CallJsonAsync(driver, "undo", new { });
        Equal("undo of the detach leaves the model as it was", before, await Snapshot(driver, 8));
        var again = await CallJsonAsync(driver, "run_script", new { path = ScriptPath });
        Equal("after the undo step2 is the script's again: the rerun is not refused and warns of nothing", false, again.TryGetProperty("warnings", out var w) && w.GetArrayLength() > 0);
    }
}

/// <summary>The face budget and a bad line, each refused naming its line and keeping nothing.</summary>
internal sealed class BudgetStage : IStairsStage
{
    public async Task RunAsync(ScenarioDriver driver)
    {
        // Not steps: 50000 (about 41,667 meshes, past 600 s: each statement's cost grows with the mesh count, see the bug filed): three boxes, each subdivided to 98,304 faces, cross the budget on the third's last subdivide.
        var before = await Snapshot(driver, 8);
        var big = Path.Combine(driver.RunFolder, "slabs.carvescript");
        await File.WriteAllLinesAsync(big,
        [
            "# Three boxes, each subdivided to 98,304 faces: 294,912 faces in all, past the budget of 250,000.",
            "for i in 0..3 {",
            "  define_mesh(name: \"slab\" + str(i), vertices: [[0, 0, 0], [1, 0, 0], [1, 1, 0], [0, 1, 0], [0, 0, 1], [1, 0, 1], [1, 1, 1], [0, 1, 1]], faces: [[0, 3, 2, 1], [4, 5, 6, 7], [0, 1, 5, 4], [3, 7, 6, 2], [0, 4, 7, 3], [1, 2, 6, 5]])",
            "  subdivide(mesh: \"slab\" + str(i), levels: 3)",
            "  subdivide(mesh: \"slab\" + str(i), levels: 3)",
            "  subdivide(mesh: \"slab\" + str(i), levels: 1)",
            "}",
        ]);
        await ExpectToolErrorAsync(driver, "run_script", new { path = big }, "250,000 faces", "line 6");
        Equal("the face budget keeps nothing", before, await Snapshot(driver, 8));

        var bad = Path.Combine(driver.RunFolder, "stairs-bad.carvescript");
        var lines = File.ReadAllLines(ScriptPath).ToList();
        lines.Insert(6, "let tilt = missing * 2");
        await File.WriteAllLinesAsync(bad, lines);
        await ExpectToolErrorAsync(driver, "run_script", new { path = bad }, "line 7", "missing");
        Equal("the bad line keeps nothing", before, await Snapshot(driver, 8));
    }
}

/// <summary>Saved as version 11 beside the script, compared with the committed sample, reopened, and a changed script named by open.</summary>
internal sealed class SavedStage : IStairsStage
{
    public async Task RunAsync(ScenarioDriver driver)
    {
        var path = Path.Combine(driver.RunFolder, "stairs.carve");
        await CallTextAsync(driver, "save", new { path });
        driver.AssertBytesEqual("stairs.carve against samples/stairs.carve", await File.ReadAllBytesAsync(BuildStage.Sample("stairs.carve")), await File.ReadAllBytesAsync(path));
        Equal("the file is version 11", true, File.ReadAllText(path).Contains("\"carve\": 11"));

        var opened = await CallJsonAsync(driver, "open", new { path });
        Equal("a reopened file with its script unchanged names nothing out of date", false, opened.TryGetProperty("out_of_date", out _));
        foreach (var (name, direction) in new[] { ("side", Side), ("three-quarter", ThreeQuarter) })
        {
            var frame = await driver.CaptureAsync($"stairs-reopened-{name}", new { direction });
            driver.AssertBytesEqual($"the reopened {name} view against the 8-step frame", Frames[name], frame.Pixels);
        }

        await File.AppendAllTextAsync(ScriptPath, "# changed after the save\n");
        var stale = await CallJsonAsync(driver, "open", new { path });
        var note = stale.GetProperty("out_of_date").EnumerateArray().Single();
        Equal("open names the changed script", true, note.GetProperty("script").GetString()!.EndsWith("stairs.carvescript", StringComparison.Ordinal));
        Equal("open's state", "changed", note.GetProperty("state").GetString());
        Equal("open names the steps", true, note.GetProperty("meshes").EnumerateArray().Count() == 8);
    }
}
