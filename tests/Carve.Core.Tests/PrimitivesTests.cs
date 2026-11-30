using System.Numerics;
using Xunit;

namespace Carve.Core.Tests;

/// <summary>T-209: the primitive generators' counts, closure, winding, positions and the cube and barrel equalities.</summary>
[Trait("Tier", "unit")]
public sealed class PrimitivesTests
{
    public static TheoryData<string, int, int, int, int> Counts => new()
    {
        // kind, segments, rings, vertices, faces
        { "box", 0, 0, 8, 6 },
        { "cylinder", 3, 1, 6, 5 },
        { "cylinder", 16, 4, 80, 66 },
        { "cone", 3, 1, 4, 4 },
        { "cone", 16, 4, 65, 65 },
        { "sphere", 3, 2, 5, 6 },
        { "sphere", 16, 8, 114, 128 },
    };

    private static PrimitiveShape Make(string kind, int n, int rings) => kind switch
    {
        "box" => Primitives.Box(new Vector3(1, 2, 3), new Vector3(0, 1, 0)),
        "cylinder" => Primitives.Cylinder(0.5f, 1, n, rings, Vector3.Zero),
        "cone" => Primitives.Cone(0.5f, 1, n, rings, Vector3.Zero),
        _ => Primitives.Sphere(0.5f, n, rings, Vector3.Zero),
    };

    [Theory]
    [MemberData(nameof(Counts))]
    public void Counts_closed_outward_and_no_warnings(string kind, int n, int rings, int vertices, int faces)
    {
        var shape = Make(kind, n, rings);
        Assert.Equal(vertices, shape.Vertices.Count);
        Assert.Equal(faces, shape.Faces.Count);
        var (mesh, errors) = Primitives.Build(shape);
        Assert.Empty(errors);
        var health = MeshHealth.Create(mesh!);
        Assert.True(health.Ok, string.Join("; ", health.Problems.Select(p => p.ToString()).Concat(health.Warnings.Select(w => w.ToString()))));
        Assert.True(health.Stats.Closed);
        Assert.True(health.Stats.Volume > 0);
        Assert.Equal(shape.Seams.Count, mesh!.Seams.Count);
    }

    [Fact]
    public void Island_counts_follow_the_seams()
    {
        foreach (var (shape, islands) in new[] { (Make("box", 0, 0), 6), (Make("cylinder", 8, 4), 3), (Make("cone", 8, 3), 2), (Make("sphere", 8, 4), 1) })
            Assert.Equal(islands, Unwrap.Run(PolygonMesh.Create(shape.Vertices, shape.Faces).Mesh!.WithUvs(MeshUvs.None.WithSeams(shape.Seams, true)))!.Result!.Islands.Count);
    }

    [Fact]
    public void A_box_of_size_one_about_half_is_define_meshs_cube()
    {
        var shape = Primitives.Box(Vector3.One, new Vector3(0.5f));
        Assert.Equal(TestMeshes.CubeVertices, shape.Vertices);
        Assert.Equal(TestMeshes.CubeFaces, shape.Faces);
        Assert.Equal(12, shape.Seams.Count);
    }

    [Fact]
    public void A_cylinder_of_eight_segments_and_four_rings_has_the_barrels_topology_and_seams()
    {
        var shape = Primitives.Cylinder(0.5f, 1, 8, 4, Vector3.Zero);
        Assert.Equal(TestMeshes.Barrel().Faces.Select(f => f.Loop.ToArray()), shape.Faces);
        Assert.Equal(TestMeshes.BarrelSeams.Length, shape.Seams.Count);
        // k = 0 rather than the barrel's k = 2 column.
        Assert.Equal(new[] { (0, 8), (8, 16), (16, 24), (24, 32) }, shape.Seams.Take(4).ToArray());
    }

    [Fact]
    public void Positions_lie_at_their_angles_and_levels_about_the_centre()
    {
        var c = Primitives.Cylinder(2, 4, 4, 2, new Vector3(1, 10, 100));
        Assert.Equal(new Vector3(3, 8, 100), c.Vertices[0]);
        Assert.Equal(1, c.Vertices[1].X, 5);
        Assert.Equal(98, c.Vertices[1].Z, 5);          // k = 1 is -Z at a quarter turn
        Assert.Equal(10, c.Vertices[4].Y);
        Assert.Equal(12, c.Vertices[8].Y);
        var cone = Primitives.Cone(1, 2, 4, 2, Vector3.Zero);
        Assert.Equal(0.5f, cone.Vertices[4].X, 5);      // ring 1 narrows to half
        Assert.Equal(new Vector3(0, 1, 0), cone.Vertices[^1]);
        var s = Primitives.Sphere(1, 4, 2, Vector3.Zero);
        Assert.Equal(new Vector3(0, -1, 0), s.Vertices[0]);
        Assert.Equal(new Vector3(0, 1, 0), s.Vertices[^1]);
        Assert.Equal(1, s.Vertices[1].X, 5);
    }

    [Fact]
    public void Bad_sizes_radii_heights_and_counts_are_refused_by_the_generators()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Primitives.Box(new Vector3(-1, 1, 1), Vector3.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => Primitives.Cylinder(0, 1, 8, 1, Vector3.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => Primitives.Cylinder(1, -1, 8, 1, Vector3.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => Primitives.Cylinder(1, 1, 2, 1, Vector3.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => Primitives.Cone(1, 1, 8, 0, Vector3.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => Primitives.Cone(1, 1, 257, 1, Vector3.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => Primitives.Sphere(0.5f, 16, 1, Vector3.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => Primitives.Sphere(float.NaN, 16, 8, Vector3.Zero));
        Assert.Contains("the x extent -1 is not above 0", Assert.Throws<ArgumentOutOfRangeException>(() => Primitives.Box(new Vector3(-1, 1, 1), Vector3.Zero)).Message);
        Assert.Equal("1 is out of range; it must be 2 to 256", Primitives.CountProblem(1, Primitives.MinSphereRings, Primitives.MaxRings));
    }
}
