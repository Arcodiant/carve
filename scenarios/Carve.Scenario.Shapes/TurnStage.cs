using System.Numerics;
using Carve.Debug;
using Carve.Scenario.Cuts;
using static Carve.Scenario.Cuts.CutsChecks;
using static Carve.Scenario.Shapes.ShapesChecks;
using static Carve.Scenario.Shapes.TurnMirrorChecks;
using static Carve.Scenario.Shed.Checks;

namespace Carve.Scenario.Shapes;

/// <summary>
/// T-214, <c>rotate</c> and <c>scale</c>: a <c>primitive box</c> with its +x face extruded into a narrower arm and one face coloured,
/// so nothing in it is symmetric; its arm turned 30 degrees about <c>[1, 1, 0]</c> about the elbow, then the whole block scaled
/// by <c>[1, 0.5, 2]</c> about its corner, then undone twice. Each state is seen from the front and the back right, the turned one
/// also in the wireframe with the moved vertices highlighted; every position is predicted by <see cref="TurnMirrorPlan"/> from the
/// mesh before the step, and every pixel from get_mesh's geometry.
/// </summary>
internal sealed class TurnStage : IShapesStage
{
    private const string Hex = "#50A0C0";

    /// <summary>The front turned a little about y (kept from T-214, where it avoided a 45 degree edge under the old line rule; harmless under the presence rule).</summary>
    private static readonly Vector3 WireView = new(0.16f, 0.3f, 1);

    public async Task RunAsync(ScenarioDriver driver)
    {
        await CallJsonAsync(driver, "clear", new { });
        await CallJsonAsync(driver, "primitive", new { kind = "box", name = "Block", size = Arr(TurnMirrorPlan.BlockSize), centre = new[] { 0, 0, 0 } });
        await CallJsonAsync(driver, "extrude", new { faces = new[] { 5 }, distance = TurnMirrorPlan.ArmLength, inset = TurnMirrorPlan.ArmInset });
        var solid = await Solid.ReadAsync(driver);
        var faces = solid.Faces.Select(f => f.Loop).ToArray();
        var arm = TurnMirrorPlan.ArmFace(solid.Vertices, faces);
        var coloured = Colour(TurnMirrorPlan.ZFace(solid.Vertices, faces), Hex);
        await CallJsonAsync(driver, "set_colour", new { faces = coloured.Keys.ToArray(), colour = Hex });

        // 1. Before.
        var before = await Pair(driver, "turn-before", solid, coloured);

        // 2. The arm's end face turned 30 degrees about [1, 1, 0] through the elbow.
        var turned = await CallJsonAsync(driver, "rotate", new { faces = new[] { arm }, axis = Arr(TurnMirrorPlan.Axis), angle = TurnMirrorPlan.Angle, pivot = Arr(TurnMirrorPlan.Elbow), verbosity = "full" });
        var moved = turned.GetProperty("moved").EnumerateArray().Select(m => m.GetInt32()).ToArray();
        SameList("rotate: moved", faces[arm].Order().Select(v => $"{v}"), moved.Select(v => $"{v}"));
        var rotated = await Solid.ReadAsync(driver);
        Positions("rotate", TurnMirrorPlan.Turned(solid.Vertices, moved, TurnMirrorPlan.Elbow), rotated);
        await Pair(driver, "turn-rotated", rotated, coloured);

        var wire = await driver.CaptureAsync("turn-rotated-wireframe", new { direction = Arr(WireView), mode = "wireframe", highlight = new { vertices = moved } });
        CaptionHas(wire, "highlight 4 vertices");
        var camera = Wireframe(wire, WireView, rotated, [], false, "the turned block in the wireframe");
        if (Stars(wire, camera, rotated, moved, true) == 0)
        {
            Note($"{wire.Name}: no highlighted vertex is in sight");
        }

        // 3. The whole block scaled by [1, 0.5, 2] about its first corner.
        var corner = rotated.Vertices[0];
        var all = Enumerable.Range(0, rotated.Faces.Length).Where(f => !rotated.IsDeleted(f)).ToArray();
        var everything = all.SelectMany(f => rotated.Faces[f].Loop).Distinct().ToArray();
        var scaled = await CallJsonAsync(driver, "scale", new { faces = all, by = Arr(TurnMirrorPlan.By), pivot = Arr(corner), verbosity = "full" });
        Equal("scale: moved", everything.Length, scaled.GetProperty("moved").GetArrayLength());
        var stretched = await Solid.ReadAsync(driver);
        Positions("scale", TurnMirrorPlan.Scaled(rotated.Vertices, everything, corner), stretched);
        await Pair(driver, "turn-scaled", stretched, coloured);

        // 4. Undone twice: the front is byte-equal to the first.
        await CallJsonAsync(driver, "undo", new { });
        await CallJsonAsync(driver, "undo", new { });
        var undone = await driver.CaptureAsync("turn-undone-front", new { direction = Arr(ShapesPlan.Front) });
        driver.AssertBytesEqual("the front after two undos", before.Pixels, undone.Pixels);

        // 5. Refusals, each naming what is wrong; the mesh is as it was.
        await ExpectToolErrorAsync(driver, "rotate", new { faces = new[] { arm }, axis = new[] { 0, 0, 0 }, angle = 30 }, "axis");
        await ExpectToolErrorAsync(driver, "scale", new { faces = all, by = new[] { 1, -1, 1 } }, "by[1]", "mirror");
        var end = faces[arm];
        await ExpectToolErrorAsync(driver, "rotate", new { vertices = new[] { end[2] }, axis = "x", angle = 135, pivot = Arr(solid.Vertices[end[1]]) }, "is self-intersecting");
        SameList("the mesh after the refusals", solid.Vertices.Select(v => $"{v}"), (await Solid.ReadAsync(driver)).Vertices.Select(v => $"{v}"));
    }

    /// <summary>The front and the back right of one state, both checked; the front frame is returned.</summary>
    private static async Task<ScenarioFrame> Pair(ScenarioDriver driver, string name, Solid solid, Dictionary<int, string> coloured)
    {
        var front = await driver.CaptureAsync($"{name}-front", new { direction = Arr(ShapesPlan.Front) });
        Shaded(front, ShapesPlan.Front, solid, coloured, true, $"{name}, from the front");
        var back = await driver.CaptureAsync($"{name}-back-right", new { direction = Arr(TurnMirrorPlan.BackRight) });
        Shaded(back, TurnMirrorPlan.BackRight, solid, coloured, false, $"{name}, from the back right");
        return front;
    }

    private static void Positions(string what, Vector3[] expected, Solid actual)
    {
        for (var v = 0; v < expected.Length; v++)
        {
            if (Vector3.Distance(expected[v], actual.Vertices[v]) > 1e-4f)
            {
                Note($"{what}: vertex {v} is {actual.Vertices[v]}, expected {expected[v]}");
            }
        }
    }
}
