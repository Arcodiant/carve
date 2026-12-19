using Carve.Debug;
using static Carve.Scenario.Measure.Run;

namespace Carve.Scenario.Measure;

/// <summary>Stage 5: the saved related rover is the sample, byte for byte, and opens with all six holding.</summary>
internal sealed class SavedStage : IMeasureStage
{
    public async Task RunAsync(ScenarioDriver d)
    {
        var saved = Path.Combine(Dir(d, "work"), "rover-related.carve");
        await Ok(d, "save", new { path = saved });
        if (!File.Exists(saved)) Note("save wrote no file");
        else if (!File.ReadAllBytes(saved).AsSpan().SequenceEqual(File.ReadAllBytes(Sample("rover-related.carve")))) Note("the saved rover differs from samples/rover-related.carve");

        await Ok(d, "clear", new { });
        var (held, broken, _, _) = Relations(await Ok(d, "open", new { path = saved }));
        Equal("reopened: held", 6, held);
        Equal("reopened: broken", "", string.Join(",", broken));
        var list = (await Ok(d, "get_parts", new { })).GetProperty("relationships").EnumerateArray().ToArray();
        Equal("reopened: six relationships, all holding", true, list.Length == 6 && list.All(r => r.GetProperty("holds").GetBoolean()));
    }
}
