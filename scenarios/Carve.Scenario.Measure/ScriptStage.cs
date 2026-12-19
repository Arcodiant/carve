using Carve.Debug;
using static Carve.Scenario.Measure.Run;

namespace Carve.Scenario.Measure;

/// <summary>Stage 4: the session's script, run on an empty model, gives the same relationships and the same saved file.</summary>
internal sealed class ScriptStage : IMeasureStage
{
    public async Task RunAsync(ScenarioDriver d)
    {
        var work = Dir(d, "work");
        string File_(string n) => Path.Combine(work, n);
        var before = (await Ok(d, "get_parts", new { })).GetProperty("relationships").GetRawText();
        await Ok(d, "save", new { path = File_("before.carve") });
        var script = Path.Combine(work, "session.carvescript");
        await Ok(d, "save_script", new { path = script });
        await Ok(d, "clear", new { });
        await Ok(d, "run_script", new { path = script });
        var after = (await Ok(d, "get_parts", new { })).GetProperty("relationships").GetRawText();
        Equal("the script's relationships", before, after);
        await Ok(d, "save", new { path = File_("after.carve") });
        if (File.Exists(File_("before.carve")) && File.Exists(File_("after.carve")))
            d.AssertBytesEqual("the replayed script's saved file", File.ReadAllBytes(File_("before.carve")), File.ReadAllBytes(File_("after.carve")));
        else Note("the script stage did not save both files");
    }
}
