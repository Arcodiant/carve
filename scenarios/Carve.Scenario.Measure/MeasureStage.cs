using System.Numerics;
using Carve.Debug;
using static Carve.Scenario.Measure.Run;

namespace Carve.Scenario.Measure;

/// <summary>Stage 2: every measure kind and two cast_rays, each against the plan.</summary>
internal sealed class MeasureStage : IMeasureStage
{
    public async Task RunAsync(ScenarioDriver d)
    {
        var plan = await MeasurePlan.ReadAsync(d);

        var distance = await Ok(d, "measure", new { kind = "distance", a = "Wheel_FL", b = "Chassis" });
        Near("distance Wheel_FL-Chassis", plan.Distance("Wheel_FL", "Chassis"), distance.GetProperty("distance").GetDouble());

        var gap = await Ok(d, "measure", new { kind = "gap", a = "Cab", b = "Chassis", axis = "-y" });
        Near("gap Cab-Chassis along -y", plan.Gap("Cab", "Chassis", -Vector3.UnitY), gap.GetProperty("gap").GetDouble());

        var side = await Ok(d, "measure", new { kind = "gap", a = "Wheel_FL", b = "Chassis", axis = "-z" });
        Near("gap Wheel_FL-Chassis along -z", plan.Gap("Wheel_FL", "Chassis", -Vector3.UnitZ), side.GetProperty("gap").GetDouble());

        // Contact, not crossing: the cab's underside lies on the chassis top, nothing pierces, no pair.
        var overlap = await Ok(d, "measure", new { kind = "overlap", a = "Cab", b = "Chassis" });
        Equal("overlap Cab-Chassis crossing", plan.Crossing("Cab", "Chassis"), overlap.GetProperty("crossing").GetBoolean());
        Equal("overlap Cab-Chassis pairs", 0, overlap.GetProperty("pairs").GetArrayLength());
        Equal("overlap Cab-Chassis count", 0, overlap.GetProperty("count").GetInt32());
        Equal("overlap a_inside_b", false, overlap.GetProperty("a_inside_b").GetBoolean());
        Equal("overlap b_inside_a", false, overlap.GetProperty("b_inside_a").GetBoolean());

        var clear = await Ok(d, "measure", new { kind = "clearance", a = "Wheel_FL" });
        var (nearest, nearestAt) = plan.Parts.Keys.Where(k => k != "Wheel_FL").Select(k => (k, plan.Distance("Wheel_FL", k)!.Value)).MinBy(x => x.Item2);
        Equal("clearance Wheel_FL nearest", nearest, clear.GetProperty("nearest").GetString());
        Near("clearance Wheel_FL distance", nearestAt, clear.GetProperty("distance").GetDouble());

        await Ray(d, plan, "ray down from (0.5, 2, 0)", new { origin = new[] { 0.5, 2, 0 }, direction = new[] { 0, -1, 0 } }, []);
        await Ray(d, plan, "ray down from (0.5, 2, 0), Cab ignored", new { origin = new[] { 0.5, 2, 0 }, direction = new[] { 0, -1, 0 }, ignore = new[] { "Cab" } }, ["Cab"]);
    }

    private static async Task Ray(ScenarioDriver d, MeasurePlan plan, string what, object args, string[] ignore)
    {
        var want = plan.Ray(new Vector3(0.5f, 2, 0), -Vector3.UnitY, ignore);
        var got = (await Ok(d, "cast_ray", args)).GetProperty("hits").EnumerateArray().ToArray();
        Equal($"{what}: hit count", want.Count, got.Length);
        for (var i = 0; i < Math.Min(want.Count, got.Length); i++)
        {
            Equal($"{what}: hit {i} part", want[i].Part, got[i].GetProperty("part").GetString());
            Equal($"{what}: hit {i} face", want[i].Face, got[i].GetProperty("face").GetInt32());
            Equal($"{what}: hit {i} front", want[i].Front, got[i].GetProperty("front").GetBoolean());
            Near($"{what}: hit {i} distance", want[i].Distance, got[i].GetProperty("distance").GetDouble());
        }
    }
}
