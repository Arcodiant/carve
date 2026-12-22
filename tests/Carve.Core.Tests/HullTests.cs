using System.Numerics;
using Xunit;

namespace Carve.Core.Tests;

/// <summary>B-52: the hull queries <c>check</c> and <c>get_parts</c> report (T-328), far from the origin and wound inward.</summary>
[Trait("Tier", "unit")]
public class HullTests
{
    /// <summary>The unit cube, each face split <paramref name="n"/> by <paramref name="n"/>, scaled, turned about y by 30 degrees and moved.</summary>
    private static PolygonMesh Box(float size, Vector3 at, int n = 5, bool inward = false)
    {
        var vertices = new List<Vector3>();
        var index = new Dictionary<(int, int, int), int>();
        int Vertex(int x, int y, int z)
        {
            if (index.TryGetValue((x, y, z), out var i)) return i;
            vertices.Add(new Vector3(x, y, z) / n);
            return index[(x, y, z)] = vertices.Count - 1;
        }
        var faces = new List<int[]>();
        foreach (var face in TestMeshes.CubeFaces)
        {
            var c = face.Select(i => TestMeshes.CubeVertices[i] * n).ToArray();
            var (u, v) = ((c[1] - c[0]) / n, (c[3] - c[0]) / n);
            for (var a = 0; a < n; a++)
                for (var b = 0; b < n; b++)
                {
                    int At(int da, int db) { var p = c[0] + u * (a + da) + v * (b + db); return Vertex((int)MathF.Round(p.X), (int)MathF.Round(p.Y), (int)MathF.Round(p.Z)); }
                    int[] loop = [At(0, 0), At(1, 0), At(1, 1), At(0, 1)];
                    faces.Add(inward ? [.. loop.Reverse()] : loop);
                }
        }
        var turn = Matrix4x4.CreateRotationY(MathF.PI / 6);
        return TestMeshes.Make(vertices.Select(p => Vector3.Transform((p - new Vector3(0.5f)) * size, turn) + at), faces);
    }

    [Theory]
    [InlineData(1f, 20f, 20f, 20f)] // 20 m out on every axis
    [InlineData(0.2f, 5f, 1.5f, -3.5f)]
    public void A_convex_box_far_from_the_origin_is_convex(float size, float x, float y, float z)
    {
        var box = Box(size, new Vector3(x, y, z));
        Assert.True(Hull.Convex(box, out var inward));
        Assert.False(inward);
    }

    [Fact]
    public void A_box_wound_inward_is_convex_and_said_to_be_inward()
    {
        Assert.True(Hull.Convex(Box(1, Vector3.Zero, inward: true), out var inward));
        Assert.True(inward);
        Assert.True(Hull.Convex(Box(1, new Vector3(20, 20, 20), inward: true), out inward));
        Assert.True(inward);
    }

    [Fact]
    public void A_dented_box_and_an_L_are_not_convex_either_way()
    {
        Vector3[] dentedVertices = [.. TestMeshes.CubeVertices, new(0.5f, 0.7f, 0.5f)];
        int[][] dentedFaces = [TestMeshes.CubeFaces[0], [8, 4, 7], [8, 7, 6], [8, 6, 5], [8, 5, 4], .. TestMeshes.CubeFaces[2..]];
        var dented = TestMeshes.Make(dentedVertices, dentedFaces);
        Assert.False(Hull.Convex(dented, out var inward));
        Assert.False(inward);
        Assert.False(Hull.Convex(TestMeshes.Make(dentedVertices, dentedFaces.Select(f => f.Reverse().ToArray())), out inward));
        Assert.False(inward);

        // An L in plan, 2 by 2 with the corner (1..2, 1..2) cut away, 1 high: the inner corner's faces have points on both sides.
        Vector2[] plan = [new(0, 0), new(2, 0), new(2, 1), new(1, 1), new(1, 2), new(0, 2)];
        Vector3[] lVertices = [.. plan.Select(p => new Vector3(p.X, 0, p.Y)), .. plan.Select(p => new Vector3(p.X, 1, p.Y))];
        List<int[]> lFaces = [[0, 1, 2, 3, 4, 5], [11, 10, 9, 8, 7, 6]];
        for (var i = 0; i < 6; i++) lFaces.Add([i, i + 6, (i + 1) % 6 + 6, (i + 1) % 6]);
        var l = TestMeshes.Make(lVertices, lFaces);
        Assert.False(Hull.Convex(l, out inward));
        Assert.False(inward);
        Assert.False(Hull.Convex(TestMeshes.Make(lVertices, lFaces.Select(f => f.Reverse().ToArray())), out inward));
        Assert.False(inward);
    }

    [Fact]
    public void A_flat_sheet_spans_no_volume_and_a_box_does()
    {
        Assert.True(Hull.Flat([new(0, 0, 0), new(1, 0, 0), new(1, 0, 1), new(0, 0, 1)]));
        Assert.False(Hull.Flat(Hull.Points(Box(1, new Vector3(20, 0, 0)))));
        Assert.Equal(8 + 6 * 16 + 12 * 4, Hull.Points(Box(1, Vector3.Zero)).Length); // corners, face interiors, edge interiors
    }
}
