using System.Numerics;
using Carve.Scenario.Cuts;
using Carve.Scenario.Shapes;
using Xunit;
using static Carve.Core.Tests.TestMeshes;

namespace Carve.Core.Tests;

/// <summary>
/// T-214's turn and mirror stages worked through Carve.Core before any frame: the arm, the turned and scaled positions, the ids a
/// mirror creates and welds, the refusals, and the ray test of every probe the scenario will ask about (its own plan, cameras and
/// probes, <see cref="TurnMirrorPlan"/>). A planned number that cannot pass on this geometry is a stop, not a change.
/// </summary>
[Trait("Tier", "unit")]
public class TurnMirrorGeometry
{
    private static Vector3[] Points(PolygonMesh m) => [.. m.Vertices];

    private static int[][] Loops(PolygonMesh m) => [.. Enumerable.Range(0, m.Faces.Count).Select(f => m.LiveFaces.Contains(f) ? m.Faces[f].Corners.ToArray() : [])];

    private static Solid SolidOf(PolygonMesh m) => new(Points(m), [.. Loops(m).Select(l => (l, Array.Empty<int[]>()))]);

    private static PolygonMesh Block() =>
        Ok(MeshEdits.Extrude(Make(Primitives.Box(TurnMirrorPlan.BlockSize, Vector3.Zero).Vertices, Primitives.Box(TurnMirrorPlan.BlockSize, Vector3.Zero).Faces), [5], TurnMirrorPlan.ArmLength, TurnMirrorPlan.ArmInset));

    private static PolygonMesh Half()
    {
        var box = Primitives.Box(TurnMirrorPlan.HalfSize, TurnMirrorPlan.HalfCentre);
        var knob = Ok(MeshEdits.Extrude(Make(box.Vertices, box.Faces), [1], TurnMirrorPlan.KnobLength, TurnMirrorPlan.KnobInset));
        return Ok(MeshDelete.Delete(knob, null, [4]));
    }

    private static void Near(Vector3[] expected, PolygonMesh actual, string what)
    {
        for (var v = 0; v < expected.Length; v++)
        {
            Assert.True(Vector3.Distance(expected[v], actual.Vertices[v]) <= 1e-4f, $"{what}: vertex {v} is {actual.Vertices[v]}, expected {expected[v]}");
        }
    }

    [Fact]
    public void The_turned_and_scaled_positions_are_Cores()
    {
        var block = Block();
        var arm = TurnMirrorPlan.ArmFace(Points(block), Loops(block));
        var turned = MeshEdits.Rotate(block, null, null, [arm], TurnMirrorPlan.Axis, TurnMirrorPlan.Angle, TurnMirrorPlan.Elbow);
        var rotated = Ok(turned);
        Near(TurnMirrorPlan.Turned(Points(block), turned.MovedVertices, TurnMirrorPlan.Elbow), rotated, "rotate");
        Assert.Equal(block.Faces[arm].Corners.Order(), turned.MovedVertices.Order());
        var all = rotated.LiveFaces.ToArray();
        var scaled = MeshEdits.Scale(rotated, null, null, all, TurnMirrorPlan.By, rotated.Vertices[0]);
        Near(TurnMirrorPlan.Scaled(Points(rotated), all.SelectMany(f => rotated.Faces[f].Corners).Distinct(), rotated.Vertices[0]), Ok(scaled), "scale");
    }

    [Fact]
    public void The_refusals_are_Cores()
    {
        var block = Block();
        var arm = TurnMirrorPlan.ArmFace(Points(block), Loops(block));
        Assert.False(MeshEdits.Rotate(block, null, null, [arm], Vector3.Zero, 30).Succeeded);
        Assert.False(MeshEdits.Scale(block, null, null, block.LiveFaces.ToArray(), new Vector3(1, -1, 1)).Succeeded);
        var end = block.Faces[arm].Corners.ToArray();
        var fold = MeshEdits.Rotate(block, [end[2]], null, null, Vector3.UnitX, 135, block.Vertices[end[1]]);
        Assert.False(fold.Succeeded);
        Assert.Contains("is self-intersecting", string.Join("; ", fold.Errors));
    }

    [Fact]
    public void The_mirror_ids_are_Cores()
    {
        var half = Half();
        var plan = TurnMirrorPlan.Mirror(Points(half), Loops(half), 0, 0);
        var made = MeshMirror.Mirror(half, null, new MirrorPlane(0, 0));
        Assert.True(made.Succeeded, string.Join("; ", made.Errors));
        Assert.Equal(plan.NewVertices, made.NewVertices);
        Assert.Equal(plan.NewFaces, made.NewFaces);
        Assert.Equal(plan.Welded, MeshMirror.Welded(half, null, new MirrorPlane(0, 0)));
        foreach (var (id, at) in plan.At)
        {
            Assert.True(Vector3.Distance(made.Mesh!.Vertices[id], at) <= 1e-4f, $"vertex {id}");
        }

        for (var k = 0; k < plan.NewFaces.Length; k++)
        {
            Assert.Equal(plan.Loops[k], made.Mesh!.Faces[plan.NewFaces[k]].Corners.ToArray());
        }

        Assert.NotEmpty(plan.Welded);
        Assert.Equal(plan.Sources.Length * 2, made.Mesh!.LiveFaceCount);
    }

    [Fact]
    public void Every_frame_has_probes_the_ray_test_is_sure_of()
    {
        var block = Block();
        var arm = TurnMirrorPlan.ArmFace(Points(block), Loops(block));
        var rotated = Ok(MeshEdits.Rotate(block, null, null, [arm], TurnMirrorPlan.Axis, TurnMirrorPlan.Angle, TurnMirrorPlan.Elbow));
        var stretched = Ok(MeshEdits.Scale(rotated, null, null, rotated.LiveFaces.ToArray(), TurnMirrorPlan.By, rotated.Vertices[0]));
        var half = Half();
        var whole = Ok(MeshMirror.Mirror(half, null, new MirrorPlane(0, 0)));
        var cases = new[]
        {
            (block, new[] { ShapesPlan.Front, TurnMirrorPlan.BackRight }), (rotated, new[] { ShapesPlan.Front, TurnMirrorPlan.BackRight }), (stretched, new[] { ShapesPlan.Front, TurnMirrorPlan.BackRight }),
            (half, new[] { ShapesPlan.Front, ShapesPlan.Top, TurnMirrorPlan.ThreeQuarter }), (whole, new[] { ShapesPlan.Front, ShapesPlan.Top, TurnMirrorPlan.ThreeQuarter }),
        };
        foreach (var (mesh, directions) in cases)
        {
            var solid = SolidOf(mesh);
            var probes = TurnMirrorPlan.Probes(solid);
            foreach (var direction in directions)
            {
                var camera = ShapesPlan.CameraOf(solid, direction, 512);
                var (faces, guards) = (0, 0);
                foreach (var (name, at) in probes)
                {
                    var (x, y) = camera.Pixel(at);
                    var seen = solid.Seen(camera, 512, x, y);
                    if (seen == -2) continue;
                    if (seen == -1) guards++; else faces++;
                }

                Assert.True(faces >= 40, $"{direction}: only {faces} face probes are sure");
                Assert.True(guards >= 6, $"{direction}: only {guards} guards are sure");
            }
        }

        // The coloured face (the first looking most toward +z) is in sure sight from the front, in every state.
        foreach (var mesh in new[] { block, rotated, stretched, half })
        {
            var solid = SolidOf(mesh);
            var face = TurnMirrorPlan.ZFace(Points(mesh), Loops(mesh));
            var camera = ShapesPlan.CameraOf(solid, ShapesPlan.Front, 512);
            var sure = TurnMirrorPlan.Probes(solid).Where(p => p.Name == $"face {face}").Count(p => { var (x, y) = camera.Pixel(p.At); return solid.SeenNarrow(camera, 512, x, y) == face; });
            Assert.True(sure >= 1, $"coloured face {face} has no sure probe from the front");
        }
    }
}
