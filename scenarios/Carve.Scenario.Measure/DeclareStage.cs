using Carve.Debug;
using static Carve.Scenario.Measure.Run;

namespace Carve.Scenario.Measure;

/// <summary>Stage 1: open the rover and declare its six relationships; each answer has broken [] and held counts up to 6, then get_parts' numbers are the plan's.</summary>
internal sealed class DeclareStage : IMeasureStage
{
    public async Task RunAsync(ScenarioDriver d)
    {
        await Ok(d, "clear", new { });
        await Ok(d, "open", new { path = Sample("rover.carve") });
        for (var i = 0; i < Declared.Length; i++)
        {
            var (held, broken, _, _) = Relations(await Ok(d, "relate", Declared[i]));
            Equal($"relate #{i + 1}: held", i + 1, held);
            Equal($"relate #{i + 1}: broken", "", string.Join(",", broken));
        }

        // Each relationship's measured number against the plan: seats 0, the wheel on the ground 0, centred 0, clear by 0.02, a mirror pair 0.
        var plan = await MeasurePlan.ReadAsync(d);
        var list = (await Ok(d, "get_parts", new { })).GetProperty("relationships").EnumerateArray().ToArray();
        Equal("get_parts lists six relationships", 6, list.Length);
        if (list.Length != 6) return;
        Equal("all six hold", true, list.All(r => r.GetProperty("holds").GetBoolean()));
        Near("cab-seat gap", plan.Gap("Cab", "Chassis", -System.Numerics.Vector3.UnitY), list[0].GetProperty("measured").GetProperty("gap").GetDouble());
        Near("mast-seat gap", plan.Gap("Mast", "Chassis", -System.Numerics.Vector3.UnitY), list[1].GetProperty("measured").GetProperty("gap").GetDouble());
        Near("wheel-down gap", plan.GroundGap("Wheel_FL"), list[2].GetProperty("measured").GetProperty("gap").GetDouble());
        Near("cab-centre offset z", plan.CentreZ("Cab") - plan.CentreZ("Chassis"), list[3].GetProperty("measured").GetProperty("offset").GetProperty("z").GetDouble());
        Near("wheel-clear distance", plan.Distance("Wheel_FL", "Chassis"), list[4].GetProperty("measured").GetProperty("distance").GetDouble());
        Near("front-pair worst", plan.SymmetricWorst("Wheel_FL", "Wheel_FR", 2, 0), list[5].GetProperty("measured").GetProperty("worst").GetDouble());
    }
}
