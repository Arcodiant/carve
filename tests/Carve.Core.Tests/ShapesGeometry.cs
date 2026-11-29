using System.Numerics;
using Carve.Scenario.Shapes;
using Xunit;

namespace Carve.Core.Tests;

/// <summary>
/// T-213's primitives stage worked through Carve.Core before any frame: the counts, the ids at known places, the islands and
/// the one coloured face of each kind, and the ray test of every probe the scenario will ask about (its own plan, camera
/// and probes, <see cref="ShapesPlan"/>). A planned count or check that cannot pass on this geometry is a stop, not a change.
/// </summary>
[Trait("Tier", "unit")]
public class ShapesGeometry
{
    private static PrimitiveShape Shape(ShapeKind k) => k.Kind switch
    {
        "box" => Primitives.Box(k.Size, k.Centre),
        "cylinder" => Primitives.Cylinder(k.Radius, k.Height, k.Segments, k.Rings, k.Centre),
        "cone" => Primitives.Cone(k.Radius, k.Height, k.Segments, k.Rings, k.Centre),
        _ => Primitives.Sphere(k.Radius, k.Segments, k.Rings, k.Centre),
    };

    public static TheoryData<string> Names => new(ShapesPlan.Kinds.Select(k => k.Name));

    [Theory]
    [MemberData(nameof(Names))]
    public void Counts_ids_and_islands(string name)
    {
        var k = ShapesPlan.Kinds.Single(x => x.Name == name);
        var shape = Shape(k);
        Assert.Equal(k.Vertices, shape.Vertices.Count);
        Assert.Equal(k.Faces, shape.Faces.Count);
        Assert.Equal(k.Islands, ShapesPlan.Islands([.. shape.Faces], shape.Seams));
        foreach (var (id, at) in ShapesPlan.Spots(k))
        {
            Assert.True(Vector3.Distance(shape.Vertices[id], at) < 1e-4f, $"{name} vertex {id} is {shape.Vertices[id]}, expected {at}");
        }
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void One_face_looks_toward_plus_x_plus_z(string name)
    {
        var k = ShapesPlan.Kinds.Single(x => x.Name == name);
        var shape = Shape(k);
        var face = ShapesPlan.ColouredFace([.. shape.Vertices], [.. shape.Faces]);
        var solid = new Carve.Scenario.Cuts.Solid([.. shape.Vertices], [.. shape.Faces.Select(f => (f, Array.Empty<int[]>()))]);
        Assert.True(Vector3.Dot(solid.Normal(face), Vector3.Normalize(new Vector3(1, 0, 1))) > 0.7f, $"{name} face {face}");
    }

    [Fact]
    public void Every_frame_has_probes_the_ray_test_is_sure_of()
    {
        var shapes = ShapesPlan.Kinds.Select(Shape).ToArray();
        var (solid, offsets) = ShapesPlan.Union([.. shapes.Select(s => (s.Vertices.ToArray(), s.Faces.ToArray()))]);
        var probes = ShapesPlan.Probes(solid);
        var directions = new[] { ShapesPlan.Front, ShapesPlan.BackLeft, ShapesPlan.Top }.Select(d => (d, 512)).Concat(ShapesPlan.Sheet.Select(d => (d, 512)));
        foreach (var (direction, size) in directions)
        {
            var camera = ShapesPlan.CameraOf(solid, direction, size);
            var (faces, guards) = (0, 0);
            foreach (var (name, at) in probes)
            {
                var (x, y) = camera.Pixel(at);
                var seen = solid.Seen(camera, size, x, y);
                if (seen == -2) continue;
                if (name == "outside") guards += seen == -1 ? 1 : 0; else faces++;
            }

            Assert.True(faces >= 40, $"{direction} at {size}: only {faces} face probes are sure");
            Assert.True(guards >= 6, $"{direction} at {size}: only {guards} guards are sure");
        }

        // From the front, each kind's coloured face is in sure sight at its centre or its second probe.
        var front = ShapesPlan.CameraOf(solid, ShapesPlan.Front, 512);
        for (var i = 0; i < shapes.Length; i++)
        {
            var face = offsets[i] + ShapesPlan.ColouredFace([.. shapes[i].Vertices], [.. shapes[i].Faces]);
            var sure = probes.Where(p => p.Name == $"face {face}").Count(p => { var (x, y) = front.Pixel(p.At); return solid.SeenNarrow(front, 512, x, y) == face; });
            Assert.True(sure >= 1, $"{ShapesPlan.Kinds[i].Name}: coloured face {face} has no sure probe from the front");
        }
    }
}
