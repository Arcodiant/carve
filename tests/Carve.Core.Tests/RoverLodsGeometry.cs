using System.Numerics;
using Carve.Rover;
using Xunit;

namespace Carve.Core.Tests;

/// <summary>
/// M-12's rover (<see cref="RoverLodsSpec"/>) worked through Carve.Core before any frame (T-331): the exact triangles of each
/// LOD against the hand count and the agreed budget, each part's own counts at each level, the faces the colours name, the windows
/// inside the cab's sides, and the collision level's eight convex parts.
/// </summary>
[Trait("Tier", "unit")]
public class RoverLodsGeometry
{
    private static readonly Model Rover = RoverLodsModel.Build();

    private static int Tris(PolygonMesh mesh) => mesh.Faces.Sum(f => f.TriangleCount);

    [Theory]
    [InlineData(0, 1248, 1500)]
    [InlineData(1, 608, 700)]
    [InlineData(2, 148, 200)]
    public void Each_LOD_draws_its_hand_counted_triangles_within_its_budget(int lod, int triangles, int budget)
    {
        Assert.Equal(triangles, RoverLodsSpec.LodList[lod].Triangles);
        Assert.Equal(budget, RoverLodsSpec.LodList[lod].Budget);
        Assert.Equal(triangles, Rover.LodTriangles(lod));
        Assert.True(triangles <= budget, $"LOD {lod} draws {triangles}, over its budget {budget}");
    }

    [Theory]
    [InlineData("Chassis", 0, 12)]
    [InlineData("Cab", 0, 12)]
    [InlineData("Cab", 2, 60)]
    [InlineData("Mast", 0, 12)]
    [InlineData("Lamp", 1, 28)]
    [InlineData("Wheel_FL", 0, 28)]
    [InlineData("Wheel_FL", 1, 124)]
    [InlineData("Wheel_FL", 2, 284)]
    public void Each_part_has_its_triangles_at_each_level(string part, int level, int triangles) =>
        Assert.Equal(triangles, Tris(Rover.LevelMesh(part, level)!));

    [Fact]
    public void The_levels_are_kept_as_agreed_and_every_LOD_resolves()
    {
        foreach (var part in Rover.Parts)
        {
            var expected = part.Name switch
            {
                "Cab" or "Wheel_FL" => [0, 1, 2],
                "Lamp" => [0, 1],
                "Chassis" or "Mast" => [0],
                _ => (int[])[],
            };
            Assert.Equal(expected, part.Levels.Select(l => l.Number));
        }
        Assert.All(Rover.Parts, p => Assert.Empty(Rover.PartProblems(p)));
        Assert.Equal([0, 1, 2], Rover.Lods.Select(l => l.Number));
        var perLod = Enumerable.Range(0, 3).Select(n => Rover.LodOccurrences(n).Select(o => (o.Part.Name, Tris(o.Mesh))).ToArray()).ToArray();
        Assert.Equal(["Chassis", "Cab", "Mast", "Lamp", "Wheel_FL", "Wheel_FR", "Wheel_RL", "Wheel_RR"], perLod[0].Select(p => p.Name));
        Assert.DoesNotContain(perLod[2], p => p.Name == "Lamp");
        Assert.All(perLod[1].Where(p => p.Name.StartsWith("Wheel")), p => Assert.Equal(124, p.Item2));
        Assert.All(perLod[2].Where(p => p.Name.StartsWith("Wheel")), p => Assert.Equal(28, p.Item2));
    }

    [Fact]
    public void The_wheel_and_cab_faces_the_spec_names_are_the_faces_it_means()
    {
        var wheel = Rover.Find("Wheel_FL")!;
        Assert.Equal((144, RoverLodsSpec.WheelFaces), (wheel.LiveVertexCount, wheel.LiveFaceCount));
        float Z(int face) => wheel.Vertices[wheel.Faces[face].Loop[0]].Z;
        // The boss: ring 26..49 at the cap's plane (z 0.1), boss walls 50..73, the rim's top ring 74..97 at 0.15, the dish's floor (cap 1) at 0.12.
        Assert.Equal(0.1f, Z(26), 1e-5f);
        Assert.Contains(wheel.Faces[50].Loop, v => Math.Abs(wheel.Vertices[v].Z - 0.15f) < 1e-5f);
        Assert.Equal(0.15f, Z(74), 1e-5f);
        Assert.Contains(wheel.Faces[98].Loop, v => Math.Abs(wheel.Vertices[v].Z - 0.12f) < 1e-5f);
        Assert.Equal(0.12f, Z(RoverSpec.WheelHubCap), 1e-5f);
        Assert.All(RoverLodsSpec.BossRimFaces, f => Assert.Equal(RoverSpec.LightGrey, wheel.Style!.Colours[f]));
        Assert.All(Enumerable.Range(0, RoverLodsSpec.WheelFaces).Except(RoverLodsSpec.BossRimFaces), f => Assert.Equal(RoverSpec.DarkGrey, wheel.Style!.Colours[f]));

        var cab = Rover.Find("Cab")!;
        Assert.Equal(RoverLodsSpec.CabFaces, cab.LiveFaceCount);
        // Each window is a recess in its side: its floor at 0.47 from the middle, its walls from the side (0.5) to the floor, all inside the face.
        foreach (var (floor, side) in new[] { (RoverLodsSpec.BoxPlusZ, 1f), (RoverLodsSpec.BoxMinusZ, -1f) })
        {
            var loop = cab.Faces[floor].Loop.Select(v => cab.Vertices[v]).ToArray();
            Assert.All(loop, p => Assert.Equal(side * 0.47f, p.Z, 1e-5f));
            Assert.All(loop, p => Assert.True(Math.Abs(p.X) <= 0.4f - RoverLodsSpec.WindowInset + 1e-5f && p.Y >= RoverLodsSpec.WindowInset - 1e-5f && p.Y <= 0.6f - RoverLodsSpec.WindowInset + 1e-5f));
        }
        Assert.All(RoverLodsSpec.GlassFaces, f => Assert.Equal(RoverLodsSpec.Glass, cab.Style!.Colours[f]));
        Assert.All(Enumerable.Range(0, RoverLodsSpec.CabFaces).Except(RoverLodsSpec.GlassFaces), f => Assert.Equal(RoverSpec.Sand, cab.Style!.Colours[f]));
    }

    [Fact]
    public void The_collision_level_is_the_blockout_eight_convex_parts_within_sixteen_points()
    {
        Assert.Equal(RoverLodsSpec.CollisionLevel, Rover.CollisionLevel);
        var parts = Rover.CollisionParts();
        Assert.Equal(RoverLodsSpec.CollisionParts, parts.Count);
        Assert.Equal(["Chassis", "Cab", "Mast", "Lamp", "Wheel_FL", "Wheel_FR", "Wheel_RL", "Wheel_RR"], parts.Select(p => p.Part.Name));
        Assert.All(parts, p => Assert.True(p.Mesh.LiveVertexCount <= RoverLodsSpec.CollisionMostPoints));
        Assert.Equal(12 * 4 + 28 * 4, parts.Sum(p => Tris(p.Mesh)));
    }
}
