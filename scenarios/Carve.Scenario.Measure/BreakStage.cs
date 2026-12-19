using System.Numerics;
using Carve.Debug;
using static Carve.Scenario.Measure.Run;

namespace Carve.Scenario.Measure;

/// <summary>
/// Stage 3: two edits break relationships and the report says so. What is expected to break is worked by the plan on its own copy
/// of the edit: the Cab lifted 0.05 loses its seat; the Chassis widened to z +-0.65 swallows the wheel's inner face (z 0.62) but
/// stays centred, so only wheel-clear breaks (one symmetric move, so it is one edit).
/// </summary>
internal sealed class BreakStage : IMeasureStage
{
    public async Task RunAsync(ScenarioDriver d)
    {
        var plan = await MeasurePlan.ReadAsync(d);
        var scripts = Dir(d, "scripts");
        var lifted = plan.Raised("Cab", MeasurePlan.Lift);
        var widened = plan.Widened("Chassis", 0.05);
        var both = lifted.With("Wheel_FL", v => v - new Vector3(0, 0, 0.12f));
        var cabY = 0.8 + 0.05;

        // The lift.
        var lift = await Ok(d, "define_part", new { part = "Cab", translation = new[] { 0.5, cabY, 0 } });
        var (held, broken, fixedNames, blocks) = Relations(lift);
        Expect("lift", lifted, held, broken, fixedNames);
        if (blocks.Length == 1)
        {
            Equal("lift: cab-seat is new", true, blocks[0].GetProperty("new").GetBoolean());
            Near("lift: cab-seat gap", lifted.Gap("Cab", "Chassis", -Vector3.UnitY), blocks[0].GetProperty("measured").GetProperty("gap").GetDouble());
        }

        var (h2, b2, f2, _) = Relations(await Ok(d, "undo", new { }));
        Equal("lift undone: held", 6, h2);
        Equal("lift undone: broken", "", string.Join(",", b2));
        SameList("lift undone: fixed", ["cab-seat"], f2);

        // The widening: the +z face out 0.05 and its mirror partner with it, one symmetric move.
        (held, broken, fixedNames, _) = Relations(await Ok(d, "move", new { mesh = "Chassis", faces = new[] { 1 }, by = new[] { 0, 0, 0.05 }, symmetric = "z" }));
        Expect("widen", widened, held, broken, fixedNames);
        var check = System.Text.Json.JsonDocument.Parse(Text(await d.CallAsync("check", new { mesh = "Chassis" }))).RootElement; // check answers an error when not ok
        Equal("check after widening: a warning names wheel-clear", true,
            check.GetProperty("warnings").EnumerateArray().Any(w => w.GetString()!.StartsWith("relation wheel-clear:", StringComparison.Ordinal)));
        (h2, b2, f2, _) = Relations(await Ok(d, "undo", new { }));
        Equal("widening undone: held", 6, h2);
        SameList("widening undone: fixed", ["wheel-clear"], f2);

        // Both breaks in one script: one block. A script may not edit a hand-made mesh (T-247), so the second break is a placement:
        // Wheel_FL moved in to z 0.6 puts its inner face through the chassis side (wheel-clear) and off its mirror partner (front-pair).
        var scriptBoth = Path.Combine(scripts, "both.carvescript");
        await File.WriteAllTextAsync(scriptBoth, $"define_part(part: \"Cab\", translation: [0.5, {cabY}, 0])\ndefine_part(part: \"Wheel_FL\", translation: [0, 0, 0.6])\n");
        var answer = await Ok(d, "run_script", new { path = scriptBoth });
        Equal("one block for the whole script", 1, answer.GetRawText().Split("\"relations\"").Length - 1);
        (held, broken, fixedNames, _) = Relations(answer);
        Expect("both", both, held, broken, fixedNames);
        (h2, b2, f2, _) = Relations(await Ok(d, "undo", new { }));
        Equal("both undone: held", 6, h2);
        SameList("both undone: fixed", ["cab-seat", "front-pair", "wheel-clear"], f2.Order());
    }

    /// <summary>The block must name exactly what the plan says is broken in its copy of the edit; none fixed.</summary>
    private static void Expect(string what, MeasurePlan after, int held, string[] broken, string[] fixedNames)
    {
        var want = after.BrokenNames();
        SameList($"{what}: broken", want, broken);
        Equal($"{what}: held", 6 - want.Length, held);
        Equal($"{what}: fixed", "", string.Join(",", fixedNames));
    }
}
