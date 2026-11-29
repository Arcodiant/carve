using System.Numerics;
using System.Text.Json;
using Carve.Debug;
using Carve.Scenario.Cuts;
using static Carve.Scenario.Cuts.CutsChecks;
using static Carve.Scenario.Shapes.ShapesChecks;
using static Carve.Scenario.Shapes.TurnMirrorChecks;
using static Carve.Scenario.Shed.Checks;

namespace Carve.Scenario.Shapes;

/// <summary>
/// T-214, <c>mirror</c>: half of an asymmetric shape (a box at x 0..1 with a knob extruded on its +z side and one face coloured, its
/// x = 0 face deleted) mirrored across x = 0. Before and after it is seen from the front, the top and a three-quarter; the wireframe
/// highlights the created faces and the welded seam and labels it. The created, welded and reflected ids come from
/// <see cref="TurnMirrorPlan.Mirror"/> over the mesh before the call; <c>check</c> warns of flipped UVs until <c>unwrap</c>.
/// </summary>
internal sealed class MirrorStage : IShapesStage
{
    private const string Hex = "#C09040";

    private static readonly (string Name, Vector3 Direction)[] Views = [("front", ShapesPlan.Front), ("top", ShapesPlan.Top), ("three-quarter", TurnMirrorPlan.ThreeQuarter)];

    public async Task RunAsync(ScenarioDriver driver)
    {
        await CallJsonAsync(driver, "clear", new { });
        await CallJsonAsync(driver, "primitive", new { kind = "box", name = "Half", size = Arr(TurnMirrorPlan.HalfSize), centre = Arr(TurnMirrorPlan.HalfCentre) });
        await CallJsonAsync(driver, "extrude", new { faces = new[] { 1 }, distance = TurnMirrorPlan.KnobLength, inset = TurnMirrorPlan.KnobInset });
        var built = await Solid.ReadAsync(driver);
        var coloured = Colour(TurnMirrorPlan.ZFace(built.Vertices, built.Faces.Select(f => f.Loop).ToArray()), Hex);
        await CallJsonAsync(driver, "set_colour", new { faces = coloured.Keys.ToArray(), colour = Hex });

        // A face in the plane is refused; then it is deleted, which leaves the half.
        await ExpectToolErrorAsync(driver, "mirror", new { axis = "x", faces = new[] { 4 } }, "4");
        await CallJsonAsync(driver, "delete", new { faces = new[] { 4 } });
        var half = await Solid.ReadAsync(driver);

        foreach (var (name, direction) in Views)
        {
            var frame = await driver.CaptureAsync($"mirror-before-{name}", new { direction = Arr(direction) });
            Shaded(frame, direction, half, coloured, name == "front", $"the half, from the {name}");
        }

        var plan = TurnMirrorPlan.Mirror(half.Vertices, half.Faces.Select(f => f.Loop).ToArray(), 0, 0);
        var made = await CallJsonAsync(driver, "mirror", new { axis = "x" });
        var liveFaces = half.Faces.Count(f => f.Loop.Length > 0);
        Summary("mirror", made, half.Faces.SelectMany(f => f.Loop).Distinct().Count() + plan.NewVertices.Length, liveFaces * 2, true);
        SameList("mirror: welded", plan.Welded.Select(v => $"{v}"), Ids(made.GetProperty("welded").EnumerateArray()));
        SameList("mirror: created vertices", plan.NewVertices.Select(v => $"{v}"), Ids(made.GetProperty("created").GetProperty("vertices").EnumerateArray()));
        SameList("mirror: created faces", plan.NewFaces.Select(f => $"{f}"), Ids(made.GetProperty("created").GetProperty("faces").EnumerateArray()));
        var whole = await Solid.ReadAsync(driver);
        foreach (var (id, at) in plan.At)
        {
            if (id >= whole.Vertices.Length)
            {
                Note($"mirror: vertex {id} is not in the mesh, expected {at}");
            }
            else if (Vector3.Distance(whole.Vertices[id], at) > 1e-4f)
            {
                Note($"mirror: vertex {id} is {whole.Vertices[id]}, expected {at}");
            }
        }

        for (var k = 0; k < plan.NewFaces.Length; k++)
        {
            SameList($"mirror: face {plan.NewFaces[k]}'s loop", plan.Loops[k].Select(v => $"{v}"), whole.Faces[plan.NewFaces[k]].Loop.Select(v => $"{v}"));
        }

        // The copy of a coloured face is coloured too.
        var all = new Dictionary<int, string>(coloured);
        foreach (var (face, hex) in coloured)
        {
            all[plan.NewFaces[Array.IndexOf(plan.Sources, face)]] = hex;
        }

        foreach (var (name, direction) in Views)
        {
            var frame = await driver.CaptureAsync($"mirror-after-{name}", new { direction = Arr(direction) });
            Shaded(frame, direction, whole, all, name == "front", $"the whole, from the {name}");
        }

        var wire = await driver.CaptureAsync("mirror-wireframe", new { direction = Arr(ShapesPlan.Front), mode = "wireframe", labels = "vertices", highlight = new { faces = plan.NewFaces, vertices = plan.Welded } });
        CaptionHas(wire, $"highlight {plan.NewFaces.Length} faces, {plan.Welded.Length} vertices");
        var camera = Wireframe(wire, ShapesPlan.Front, whole, [.. plan.NewFaces], [.. plan.Welded], true, "the mirrored shape in the wireframe");
        // Each welded vertex in sight is a white dot with its id above and to the right.
        foreach (var v in plan.Welded)
        {
            var first = whole.FirstHit(camera.Eye, whole.Vertices[v] - camera.Eye);
            if (first < 0 || !whole.Faces[first].Loop.Contains(v))
            {
                continue;
            }

            var (x, y) = camera.Pixel(whole.Vertices[v]);
            if (!WhiteIn(wire, (x - 2, y - 2, 5, 5)) || !WhiteIn(wire, (x + 3, y - 18, 8 * $"{v}".Length + 4, 18)))
            {
                Note($"{wire.Name}: welded vertex {v} has no white dot and id at {camera.Project(whole.Vertices[v])}");
            }
        }

        // check: the copied UVs wind the other way, and unwrap mends them.
        var flipped = await WarningsAsync(driver);
        if (!flipped.Any(w => w.Contains("flipped UVs")))
        {
            Note($"check after mirror: expected a flipped-UV warning, got [{string.Join("; ", flipped)}]");
        }

        await CallJsonAsync(driver, "unwrap", new { });
        var mended = await WarningsAsync(driver);
        if (mended.Any(w => w.Contains("flipped UVs")))
        {
            Note($"check after unwrap: the flipped-UV warning is still there: [{string.Join("; ", mended)}]");
        }

        // A weighted mesh is refused.
        await CallJsonAsync(driver, "primitive", new { kind = "box", name = "Rigged" });
        await CallJsonAsync(driver, "define_skeleton", new { bones = new object[] { new { name = "hips", parent = (string?)null, position = new[] { 0, 1, 0 }, rotation = new[] { 0, 0, 0, 1 } } } });
        await CallJsonAsync(driver, "set_weights", new { mesh = "Rigged", vertices = Enumerable.Range(0, 8).ToArray(), weights = new { hips = 1 } });
        await ExpectToolErrorAsync(driver, "mirror", new { axis = "x", mesh = "Rigged" }, "weights");
        await CallJsonAsync(driver, "clear", new { });
    }

    private static async Task<string[]> WarningsAsync(ScenarioDriver driver)
    {
        var check = await CallJsonAsync(driver, "check", new { mesh = "Half" });
        return [.. check.GetProperty("warnings").EnumerateArray().Select(w => w.ToString())];
    }
}
