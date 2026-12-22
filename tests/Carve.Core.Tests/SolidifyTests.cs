using System.Numerics;
using Carve.Core;
using Xunit;

namespace Carve.Core.Tests;

/// <summary>
/// Solidify (T-313): a quad at three offsets worked by hand, the mudguard strip, a hollow cube, a bent strip, each layer
/// ruling, every refusal, the turned copy, determinism, and that <c>MeshSolidify.cs</c> is written on the atoms alone.
/// </summary>
[Trait("Tier", "unit")]
public class SolidifyTests
{
    private static readonly Quaternion Tilt = Quaternion.CreateFromAxisAngle(Vector3.Normalize(new Vector3(1, 2, 3)), 37 * MathF.PI / 180);

    private static readonly Vector3[] QuadPoints = [new(0, 0, 0), new(1, 0, 0), new(1, 1, 0), new(0, 1, 0)];

    private static PolygonMesh Quad() => PolygonMesh.Create(QuadPoints, new Face[] { new([0, 1, 2, 3]) }).Mesh!;

    // Unit cube about the origin, faces outward: 0 BFL, 1 BFR, 2 TFR, 3 TFL, 4 BBL, 5 BBR, 6 TBR, 7 TBL.
    private static readonly Vector3[] CubePoints =
    [
        new(-.5f, -.5f, .5f), new(.5f, -.5f, .5f), new(.5f, .5f, .5f), new(-.5f, .5f, .5f),
        new(-.5f, -.5f, -.5f), new(.5f, -.5f, -.5f), new(.5f, .5f, -.5f), new(-.5f, .5f, -.5f),
    ];

    private static readonly Face[] CubeFaces =
        [new([0, 1, 2, 3]), new([5, 4, 7, 6]), new([1, 5, 6, 2]), new([4, 0, 3, 7]), new([3, 2, 6, 7]), new([4, 5, 1, 0])];

    private static PolygonMesh Cube() => PolygonMesh.Create(CubePoints, CubeFaces).Mesh!;

    // The bent strip: leg A in z = 0 (normal +z), leg B in x = 1 (normal -x), crease 1-2 at 90 degrees.
    private static readonly Vector3[] BentPoints = [new(0, 0, 0), new(1, 0, 0), new(1, 1, 0), new(0, 1, 0), new(1, 0, 1), new(1, 1, 1)];

    private static PolygonMesh Bent(Quaternion? turn = null) =>
        PolygonMesh.Create(BentPoints.Select(p => turn is { } q ? Vector3.Transform(p, q) : p).ToArray(),
            new Face[] { new([0, 1, 2, 3]), new([2, 1, 4, 5]) }).Mesh!;

    private static PolygonMesh Solid(PolygonMesh mesh, float thickness, float offset)
    {
        var result = MeshSolidify.Solidify(mesh, thickness, offset);
        Assert.True(result.Succeeded, string.Join("; ", result.Errors));
        return result.Mesh!;
    }

    private static void Clean(PolygonMesh before, PolygonMesh after)
    {
        var had = MeshHealth.Create(before).Problems.Select(p => p.Check).ToHashSet();
        Assert.DoesNotContain(MeshHealth.Create(after).Problems, p => !had.Contains(p.Check));
    }

    private static void Near(Vector3 expected, Vector3 actual) => Assert.True(Vector3.Distance(expected, actual) < 1e-5f, $"{expected} vs {actual}");

    private static bool Hard(PolygonMesh m, int a, int b) => m.HardEdges.Contains((Math.Min(a, b), Math.Max(a, b)));

    /// <summary>Signed volume of a closed mesh by the divergence theorem (positive when the faces point out).</summary>
    private static double Volume(PolygonMesh m) =>
        m.LiveFaces.Sum(f =>
        {
            var c = m.Faces[f].Loop.Select(v => m.Vertices[v]).ToArray();
            return Enumerable.Range(1, c.Length - 2).Sum(i => Vector3.Dot(c[0], Vector3.Cross(c[i], c[i + 1])) / 6.0);
        });

    [Theory]
    [InlineData(-1f, 0f, -0.1f)]
    [InlineData(0f, 0.05f, -0.05f)]
    [InlineData(1f, 0.1f, 0f)]
    public void A_quad_becomes_a_closed_box_of_8_vertices_and_6_faces(float offset, float outer, float inner)
    {
        var quad = Quad();
        var result = MeshSolidify.Solidify(quad, 0.1f, offset);
        var m = result.Mesh!;
        Assert.Equal(8, m.Vertices.Count);
        Assert.Equal(6, m.Faces.Count);
        for (var i = 0; i < 4; i++)
        {
            Near(new Vector3(QuadPoints[i].X, QuadPoints[i].Y, outer), m.Vertices[i]);
            Near(new Vector3(QuadPoints[i].X, QuadPoints[i].Y, inner), m.Vertices[4 + i]);
        }
        Assert.Equal([0, 1, 2, 3], m.Faces[0].Loop);
        Assert.Equal([4, 7, 6, 5], m.Faces[1].Loop);
        // Rims in edge order (0-1, 0-3, 1-2, 2-3), each [a, a', b', b] as its face runs the edge.
        Assert.Equal([0, 4, 5, 1], m.Faces[2].Loop);
        Assert.Equal([3, 7, 4, 0], m.Faces[3].Loop);
        Assert.Equal([1, 5, 6, 2], m.Faces[4].Loop);
        Assert.Equal([2, 6, 7, 3], m.Faces[5].Loop);
        Assert.Equal(offset == -1 ? [] : new[] { 0, 1, 2, 3 }, result.MovedVertices);
        Assert.Equal([4, 5, 6, 7], result.NewVertices);
        Assert.Equal([1, 2, 3, 4, 5], result.NewFaces);
        foreach (var (a, b) in new[] { (0, 1), (0, 3), (1, 2), (2, 3) })
        {
            Assert.True(Hard(m, a, b));
            Assert.True(Hard(m, a + 4, b + 4));
        }
        Assert.False(Hard(m, 0, 4));
        Assert.Equal(8, m.HardEdges.Count);
        Assert.Equal(0.1 * 1 * 1, Volume(m), 5);
        Clean(quad, m);
        Assert.Empty(MeshHealth.Create(m).Problems);
    }

    [Fact]
    public void The_mudguard_strip_is_even_closed_and_has_four_rim_runs()
    {
        const float R = 0.46f, T = 0.03f;
        var points = new List<Vector3>();
        for (var k = 0; k <= 8; k++)
        {
            var a = (15 + 18.75f * k) * MathF.PI / 180;
            points.Add(new(R * MathF.Cos(a), R * MathF.Sin(a), -0.11f));
            points.Add(new(R * MathF.Cos(a), R * MathF.Sin(a), 0.18f));
        }
        var faces = Enumerable.Range(0, 8).Select(k => new Face([2 * k, 2 * k + 2, 2 * k + 3, 2 * k + 1])).ToArray();
        var strip = PolygonMesh.Create(points, faces).Mesh!;
        var result = MeshSolidify.Solidify(strip, T, 1);
        var m = result.Mesh!;
        Assert.Equal(36, m.Vertices.Count);
        Assert.Equal(8 + 8 + 18, m.Faces.Count);
        // The second shell stays on the original radius; the first stands its share from every original face's plane.
        for (var i = 0; i < 18; i++)
        {
            var inner = m.Vertices[18 + i];
            Assert.Equal(R, MathF.Sqrt(inner.X * inner.X + inner.Y * inner.Y), 1e-5f);
            Near(points[i], inner);
        }
        for (var f = 0; f < 8; f++)
        {
            var n = strip.FaceNormal(f);
            foreach (var v in strip.Faces[f].Loop)
                Assert.Equal(T, Vector3.Dot(m.Vertices[v] - points[v], n) + 0, 1e-5f);
            foreach (var v in strip.Faces[f].Loop)
                Assert.Equal(T, Vector3.Dot(m.Vertices[v] - m.Vertices[18 + v], n), 1e-5f);
        }
        // An interior corner stands R + T / cos(half the 18.75 degrees) out, along the radius.
        var corner = m.Vertices[2];
        Assert.Equal(R + T / MathF.Cos(9.375f * MathF.PI / 180), MathF.Sqrt(corner.X * corner.X + corner.Y * corner.Y), 1e-5f);
        // Rims: 8 along each rail, 1 at each end.
        var rims = Enumerable.Range(16, 18).Select(f => m.Faces[f].Loop.Select(v => points[v % 18]).ToArray()).ToArray();
        Assert.Equal(8, rims.Count(r => r.All(p => p.Z < -0.1f)));
        Assert.Equal(8, rims.Count(r => r.All(p => p.Z > 0.17f)));
        Assert.Equal(2, rims.Count(r => r.Select(p => p.Z).Distinct().Count() == 2));
        Assert.Empty(MeshHealth.Create(m).Problems);
    }

    [Fact]
    public void A_cube_at_offset_minus_1_is_hollow_with_the_inner_faces_a_thickness_in()
    {
        var m = Solid(Cube(), 0.1f, -1);
        Assert.Equal(16, m.Vertices.Count);
        Assert.Equal(12, m.Faces.Count);
        for (var i = 0; i < 8; i++)
        {
            Near(CubePoints[i], m.Vertices[i]);
            Near(CubePoints[i] * 0.8f, m.Vertices[8 + i]);
        }
        for (var f = 0; f < 6; f++)
            Assert.Equal(0.1f, Vector3.Dot(m.Vertices[CubeFaces[f].Loop[0]] - m.Vertices[m.Faces[6 + f].Loop[0]], Cube().FaceNormal(f)), 1e-5f);
        Assert.Equal(1 - 0.8 * 0.8 * 0.8, Volume(m), 5);
        // MeshHealth calls the cavity shell inside-out (it does not nest shells): the only problem it finds.
        Assert.Equal(["inside-out"], MeshHealth.Create(m).Problems.Select(p => p.Check));
    }

    [Fact]
    public void A_bent_strip_is_even_on_both_legs()
    {
        var bent = Bent();
        const float T = 0.1f;
        var m = Solid(bent, T, 0);
        for (var f = 0; f < 2; f++)
        {
            var n = bent.FaceNormal(f);
            for (var j = 0; j < bent.Faces[f].Loop.Count; j++)
            {
                var v = bent.Faces[f].Loop[j];
                Assert.Equal(T / 2, Vector3.Dot(m.Vertices[v] - BentPoints[v], n), 1e-5f);
                Assert.Equal(-T / 2, Vector3.Dot(m.Vertices[6 + v] - BentPoints[v], n), 1e-5f);
            }
        }
        // The crease vertex 1 (1,0,0) meets the moved planes z = 0.05 and x = 1 - 0.05 at (0.95, 0, 0.05).
        Near(new Vector3(0.95f, 0, 0.05f), m.Vertices[1]);
        Near(new Vector3(1.05f, 0, -0.05f), m.Vertices[6 + 1]);
        Assert.Empty(MeshHealth.Create(m).Problems);
    }

    [Fact]
    public void Every_layer_follows_its_ruling()
    {
        var bent = Bent();
        var layered = bent
            .WithStyle(FaceStyle.None.WithColour([0], "#C8503C").WithMaterial([1], "oak").WithGroup("a", [0]).WithGroup("both", [0, 1]))
            .WithWeights(VertexWeights.Of(Enumerable.Range(0, 6).Select(v => KeyValuePair.Create(v, new[] { new Influence(0, v / 8.0 + 0.05), new Influence(1, 0.95 - v / 8.0) }))))
            .WithShade(MeshShade.Of(ShadingMode.Smooth, [(1, 2)]))
            .WithUvs(MeshUvs.None
                .WithFace(0, [new(0, 0), new(1, 0), new(1, 1), new(0, 1)])
                .WithFace(1, [new(5, 5), new(6, 5), new(6, 6), new(5, 6)])
                .WithSeams([(0, 3)], true))
            .WithTargets(MorphTargets.Of([MorphTarget.Of("Bulge", Enumerable.Range(0, 6).Select(v => KeyValuePair.Create(v, new Vector3(0, 0.01f * (v + 1), 0))))]));
        var m = Solid(layered, 0.1f, 0.5f);
        // Faces 2, 3 are the second shell (sources 0, 1), 4.. the rims. Second-shell vertices 6..11 stand over 0..5.
        Assert.Equal("#C8503C", m.Style!.Colours[2]);
        Assert.Equal("oak", m.Style.Materials[3]);
        foreach (var rim in Enumerable.Range(4, 6))
        {
            Assert.Equal(m.Style.Colours.GetValueOrDefault(Source(m, rim)), m.Style.Colours.GetValueOrDefault(rim));
            Assert.Equal(m.Style.Materials.GetValueOrDefault(Source(m, rim)), m.Style.Materials.GetValueOrDefault(rim));
        }
        Assert.Equal(["a", "both"], m.Style.Groups.Where(g => g.Faces.Contains(2)).Select(g => g.Name));
        Assert.Equal(["both"], m.Style.Groups.Where(g => g.Faces.Contains(3)).Select(g => g.Name));
        foreach (var rim in Enumerable.Range(4, 6))
            Assert.Equal(m.Style.Groups.Where(g => g.Faces.Contains(Source(m, rim))).Select(g => g.Name), m.Style.Groups.Where(g => g.Faces.Contains(rim)).Select(g => g.Name));
        // Corner UVs copied in reversed order: the face [8, 11, 10, 9] over [0, 3, 2, 1] takes uvs of corners 0, 3, 2, 1.
        Assert.Equal([new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0)], m.Uvs!.Of(2));
        Assert.Equal([new Vector2(5, 5), new Vector2(5, 6), new Vector2(6, 6), new Vector2(6, 5)], m.Uvs.Of(3));
        Assert.Equal([new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1)], m.Uvs.Of(0));
        foreach (var rim in Enumerable.Range(4, 6)) Assert.Null(m.Uvs.Of(rim));
        // The crease is hard on the first shell and its copy; the seam copied edge for edge.
        Assert.True(Hard(m, 1, 2));
        Assert.True(Hard(m, 6 + 1, 6 + 2));
        Assert.Contains((0, 3), m.Seams);
        Assert.Contains((6 + 0, 6 + 3), m.Seams);
        Assert.DoesNotContain((6 + 1, 6 + 2), m.Seams);
        // Rim lips: both long edges of every rim are hard (every boundary edge, on both shells).
        foreach (var (a, b) in new[] { (0, 1), (1, 4), (4, 5), (5, 2), (2, 3), (3, 0) })
        {
            Assert.True(Hard(m, a, b));
            Assert.True(Hard(m, 6 + a, 6 + b));
        }
        Assert.False(Hard(m, 0, 6));
        // Weights and targets: a second-shell vertex is an Offset of its source.
        for (var v = 0; v < 6; v++)
        {
            Assert.Equal(layered.Weights!.Of(v).ToArray(), m.Weights!.Of(6 + v).ToArray());
            Assert.Equal(layered.Targets!.All[0].DeltaOf(v), m.Targets!.All[0].DeltaOf(6 + v));
            Assert.Equal(layered.Targets.All[0].DeltaOf(v), m.Targets.All[0].DeltaOf(v));
        }
    }

    // M-30's face masks: the second shell and the rims follow their source face's mask, as they follow its groups.
    [Fact]
    public void A_face_mask_is_carried_as_groups_are()
    {
        var m = Solid(Bent().WithStyle(FaceStyle.None.WithGroup("g", [0]).WithFaceMask("m", "l", [0])), 0.1f, 0.5f);
        int[] expected = [0, 2, .. Enumerable.Range(4, 6).Where(rim => Source(m, rim) == 0)];
        Assert.Equal(expected, m.Style!.FacesOfMask("m", "l"));
        Assert.Equal(m.Style.Groups.Single().Faces, m.Style.FacesOfMask("m", "l"));
    }

    // The face a rim stands on: the original face holding its original-shell edge.
    private static int Source(PolygonMesh m, int rim) =>
        Enumerable.Range(0, 2).Single(f => m.Faces[rim].Loop.Where(v => v < 6).All(v => m.Faces[f].Loop.Contains(v)));

    [Fact]
    public void A_closed_mesh_copies_a_soft_edge_as_soft()
    {
        var cube = Cube().WithShade(MeshShade.Of(ShadingMode.Smooth, [(0, 1)]));
        var m = Solid(cube, 0.1f, -1);
        Assert.Equal([(0, 1), (8, 9)], m.HardEdges.Order());
    }

    [Fact]
    public void A_turned_copy_gives_the_turned_result()
    {
        var plain = Solid(Bent(), 0.1f, 0.3f);
        var turned = Solid(Bent(Tilt), 0.1f, 0.3f);
        Assert.Equal(plain.Faces, turned.Faces);
        for (var i = 0; i < plain.Vertices.Count; i++) Near(Vector3.Transform(plain.Vertices[i], Tilt), turned.Vertices[i]);
    }

    [Fact]
    public void The_same_solidify_twice_gives_equal_bytes()
    {
        static string Bytes(PolygonMesh m) => CarveFile.Write(Model.Empty.With("m", m));
        Assert.Equal(Bytes(Solid(Bent(), 0.1f, 0.3f)), Bytes(Solid(Bent(), 0.1f, 0.3f)));
    }

    [Theory]
    [InlineData(0f, 0f, "thickness")]
    [InlineData(-0.1f, 0f, "thickness")]
    [InlineData(float.NaN, 0f, "thickness")]
    [InlineData(float.PositiveInfinity, 0f, "thickness")]
    [InlineData(0.1f, 1.5f, "offset")]
    [InlineData(0.1f, -1.01f, "offset")]
    [InlineData(0.1f, float.NaN, "offset")]
    public void A_bad_number_is_refused_by_name(float thickness, float offset, string element)
    {
        var result = MeshSolidify.Solidify(Quad(), thickness, offset);
        Assert.False(result.Succeeded);
        Assert.Equal(element, Assert.Single(result.Errors).Element);
    }

    [Fact]
    public void A_face_with_holes_is_refused()
    {
        var points = new[] { new Vector3(0, 0, 0), new(4, 0, 0), new(4, 4, 0), new(0, 4, 0), new(1, 1, 0), new(1, 3, 0), new(3, 3, 0), new(3, 1, 0) };
        var holed = PolygonMesh.Create(points, new[] { new Face([0, 1, 2, 3], [[4, 5, 6, 7]]) }).Mesh!;
        var result = MeshSolidify.Solidify(holed, 0.1f, 0);
        Assert.Equal("faces[0]", Assert.Single(result.Errors).Element);
    }

    [Fact]
    public void A_non_manifold_edge_is_refused()
    {
        var points = new[] { new Vector3(0, 0, 0), new(1, 0, 0), new(0, 1, 0), new(0, -1, 0), new(0, 0, 1) };
        var fin = PolygonMesh.Create(points, new Face[] { new([0, 1, 2]), new([1, 0, 3]), new([0, 1, 4]) }).Mesh!;
        var result = MeshSolidify.Solidify(fin, 0.1f, 0);
        Assert.Equal("edges[0-1]", Assert.Single(result.Errors).Element);
    }

    [Fact]
    public void A_thickness_that_folds_a_shell_names_the_largest_that_fits()
    {
        var result = MeshSolidify.Solidify(Cube(), 0.6f, -1);
        Assert.False(result.Succeeded);
        Assert.Equal(["faces[0]", "faces[1]", "faces[2]", "faces[3]", "faces[4]", "faces[5]"], result.Errors.Select(e => e.Element));
        Assert.Contains("the largest thickness that fits is 0.4999", result.Errors[0].Message);
        Assert.True(MeshSolidify.Solidify(Cube(), 0.4999f, -1).Succeeded);
    }

    /// <summary>Two unit quads about the edge 1-2 (x = 1), the second turned up by <paramref name="degrees"/> from flat.</summary>
    private static PolygonMesh Hinge(float degrees)
    {
        var (sin, cos) = MathF.SinCos(degrees * MathF.PI / 180);
        var tip = new Vector3(1 + cos, 0, sin);
        return PolygonMesh.Create([new(0, 0, 0), new(1, 0, 0), new(1, 1, 0), new(0, 1, 0), tip, tip + new Vector3(0, 1, 0)],
            new Face[] { new([0, 1, 2, 3]), new([2, 1, 4, 5]) }).Mesh!;
    }

    [Theory]
    [InlineData(0.01f)]
    [InlineData(0.09f)]
    [InlineData(0.1f)]
    [InlineData(0.5f)]
    [InlineData(0.8f)]
    [InlineData(2f)]
    public void Two_faces_that_turn_a_little_get_an_even_wall(float degrees)
    {
        var m = Solid(Hinge(degrees), 0.1f, -1);
        // The crease's copy stands 0.1 / cos(half the turn) from it.
        Assert.Equal(0.1 / Math.Cos(degrees * Math.PI / 360), Vector3.Distance(m.Vertices[1], m.Vertices[7]), 5);
    }

    [Fact]
    public void Gently_curved_meshes_get_an_even_wall()
    {
        // The dome: 2 m, 20 x 20 quads, 1, 5 and 20 cm high; and a fine sphere.
        foreach (var rise in new[] { 0.01f, 0.05f, 0.2f })
        {
            var points = from j in Enumerable.Range(0, 21) from i in Enumerable.Range(0, 21)
                let x = i / 10f - 1 let y = j / 10f - 1 select new Vector3(x, y, rise * (1 - (x * x + y * y) / 2));
            var faces = from j in Enumerable.Range(0, 20) from i in Enumerable.Range(0, 20)
                let v = j * 21 + i select new Face([v, v + 1, v + 22, v + 21]);
            Even(PolygonMesh.Create(points.ToArray(), faces.ToArray()).Mesh!);
        }
        Even(Primitives.Build(Primitives.Sphere(1, 64, 64, Vector3.Zero)).Mesh!);

        static void Even(PolygonMesh mesh)
        {
            var result = MeshSolidify.Solidify(mesh, 0.02f, -1);
            Assert.True(result.Succeeded, $"{result.Errors.Count} errors, first {result.Errors.FirstOrDefault()}");
            var used = mesh.LiveFaces.SelectMany(f => mesh.Faces[f].Loop).Distinct().Order().ToArray();
            for (var i = 0; i < used.Length; i++)
                Assert.InRange(Vector3.Distance(mesh.Vertices[used[i]], result.Mesh!.Vertices[result.NewVertices[i]]), 0.0199f, 0.0205f);
        }
    }

    [Fact]
    public void A_blade_whose_corner_runs_far_off_is_refused_at_its_shared_vertices()
    {
        // Folded back to 0.5 degrees, the crease would run 1 / sin(0.25 degrees) = 229 times its share.
        var result = MeshSolidify.Solidify(Hinge(179.5f), 0.0001f, 0);
        Assert.False(result.Succeeded);
        Assert.Equal(["vertices[1]", "vertices[2]"], result.Errors.Select(e => e.Element));
        Assert.True(MeshSolidify.Solidify(Hinge(178), 0.0001f, 0).Succeeded);
    }

    /// <summary>A sheet in z = 0 with a wall up from x = 0: the crease moves along +x, over a triangle's third corner at x = 0.3.</summary>
    [Fact]
    public void A_face_that_would_turn_over_is_refused()
    {
        var mesh = PolygonMesh.Create([new(0, 0, 0), new(0.3f, 1, 0), new(0, 2, 0), new(2, 0, 0), new(2, 2, 0), new(0, 0, 2), new(0, 2, 2)],
            new Face[] { new([0, 1, 2]), new([0, 3, 4, 2, 1]), new([0, 2, 6, 5]) }).Mesh!;
        var error = Assert.Single(MeshSolidify.Solidify(mesh, 0.4f, 1).Errors);
        Assert.Equal("faces[0]", error.Element);
        Assert.Contains("the largest thickness that fits is 0.2999", error.Message);
        Assert.Equal(1, Solid(mesh, 0.2999f, 1).FaceNormal(0).Z, 5);
    }

    /// <summary>
    /// RV-179: an M-shaped prism (outline (0,0) (4,0) (4,2) (2,1) (0,2), 3 deep) walled inward. Its caps' notch corner meets
    /// the far side at 1 / (1 + sqrt 1.25) = 0.47214, before any edge turns back or the area reaches 0; the old code named
    /// 0.6334 and then refused it on the wall's copy of a cap, faces[7], a face the input does not have. With the notch at
    /// (2, 0.3) the limit is 0.3 / (1 + sqrt 1.7225) = 0.12973 (the old code named 0.4201).
    /// </summary>
    [Theory]
    [InlineData(1f, 0.4721f)]
    [InlineData(0.3f, 0.1297f)]
    public void The_named_largest_thickness_fits_where_a_corner_would_cross_a_far_side(float notch, float limit)
    {
        Vector3[] outline = [new(0, 0, 0), new(4, 0, 0), new(4, 2, 0), new(2, notch, 0), new(0, 2, 0)];
        Face[] faces = [new([4, 3, 2, 1, 0]), new([5, 6, 7, 8, 9]), .. Enumerable.Range(0, 5).Select(i => new Face([i, (i + 1) % 5, (i + 1) % 5 + 5, i + 5]))];
        var mesh = PolygonMesh.Create([.. outline, .. outline.Select(p => p + new Vector3(0, 0, 3))], faces).Mesh!;
        var error = MeshSolidify.Solidify(mesh, 0.7f, -1).Errors.First();
        Assert.Contains("a corner of it would cross a side not next to it", error.Message);
        var named = float.Parse(error.Message[(error.Message.LastIndexOf(' ') + 1)..], System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal(limit, named);
        Assert.True(MeshSolidify.Solidify(mesh, named, -1).Succeeded);
        var refused = MeshSolidify.Solidify(mesh, named * 1.001f, -1);
        Assert.False(refused.Succeeded);
        Assert.All(refused.Errors, e => Assert.InRange(int.Parse(e.Element[6..^1], System.Globalization.CultureInfo.InvariantCulture), 0, 6));
    }

    /// <summary>
    /// RV-181's steep 4 x 4 sheet at offset 0: success is not monotone in the thickness there, so B-45's halving named 0.2034,
    /// 1.136E-07 or 0 (never built) by the thickness asked. Whatever is asked, a thickness named is one that builds.
    /// </summary>
    [Theory]
    [InlineData(5f)]
    [InlineData(0.2f)]
    [InlineData(0.19f)]
    [InlineData(0.1f)]
    [InlineData(0.05f)]
    [InlineData(0.01f)]
    [InlineData(0.001f)]
    public void A_steep_sheet_never_names_a_thickness_that_does_not_build(float thickness)
    {
        float[] h = [-0.100402474f, -0.3173388f, 0.113323905f, -0.19670539f, 0.3438097f, -0.2998695f, 0.17081821f, -0.0822592f, -0.3289518f,
            0.0914677f, -0.25723547f, -0.2532018f, -0.27918765f, 0.39063543f, -0.29516938f, -0.35064682f, -0.23335019f, -0.27710232f,
            0.3118812f, 0.3215538f, 0.0030899728f, 0.39872035f, 0.34530732f, -0.19040605f, 0.3154193f];
        var mesh = PolygonMesh.Create([.. Enumerable.Range(0, 25).Select(k => new Vector3(k % 5 / 4f, k / 5 / 4f, h[k]))],
            [.. Enumerable.Range(0, 16).Select(q => (q % 4) + 5 * (q / 4)).Select(c => new Face([c, c + 1, c + 6, c + 5]))]).Mesh!;
        var result = MeshSolidify.Solidify(mesh, thickness, 0);
        if (result.Succeeded) return;
        const string Named = "the largest thickness that fits is ";
        foreach (var e in result.Errors.Where(e => e.Message.Contains(Named, StringComparison.Ordinal)))
        {
            var named = float.Parse(e.Message[(e.Message.IndexOf(Named, StringComparison.Ordinal) + Named.Length)..], System.Globalization.CultureInfo.InvariantCulture);
            Assert.True(named > 0 && MeshSolidify.Solidify(mesh, named, 0).Succeeded, $"{e.Element}: {e.Message}");
        }
        Assert.All(result.Errors, e => Assert.True(e.Message.Contains(Named, StringComparison.Ordinal) || e.Message.Contains("a thinner wall may fit", StringComparison.Ordinal), e.Message));
    }

    /// <summary>
    /// Walls up from x = 0 and y = 2 push the corners a and c of the triangle b, c, a each its own way, so twice its area is
    /// (1 - t)^2 - 0.25: it turns over at 0.5, before any edge turns back (1.25), and would turn face up again at 1.5.
    /// </summary>
    [Theory]
    [InlineData(0.6f)]
    [InlineData(1.2f)]
    [InlineData(1.9f)]
    public void The_largest_thickness_is_right_where_the_area_is_not_linear(float thickness)
    {
        var mesh = PolygonMesh.Create([new(0, 0.5f, 0), new(1, 1, 0), new(1.5f, 2, 0), new(0, 2, 0), new(0, 0, 0), new(4, 0, 0), new(4, 2, 0),
                new(0, 0, 4), new(0, 2, 4), new(4, 2, 4)],
            new Face[] { new([1, 2, 0]), new([0, 2, 3]), new([0, 4, 5, 6, 2, 1]), new([4, 0, 3, 8, 7]), new([3, 2, 6, 9, 8]) }).Mesh!;
        var error = MeshSolidify.Solidify(mesh, thickness, 1).Errors.First();
        Assert.Equal("faces[0]", error.Element);
        Assert.Contains("the largest thickness that fits is 0.4999", error.Message);
        Assert.Equal(1, Solid(mesh, 0.4999f, 1).FaceNormal(0).Z, 5);
    }

    [Fact]
    public void Two_parts_that_touch_at_one_vertex_are_refused_there()
    {
        // Two unit cubes sharing the corner (0.5, 0.5, 0.5), the first's vertex 2.
        int[] second = [8, 9, 10, 11, 2, 12, 13, 14];
        var points = CubePoints.Concat(new[] { 0, 1, 2, 3, 5, 6, 7 }.Select(i => CubePoints[i] + Vector3.One)).ToArray();
        var mesh = PolygonMesh.Create(points, [.. CubeFaces, .. CubeFaces.Select(f => new Face(f.Loop.Select(v => second[v])))]).Mesh!;
        var error = Assert.Single(MeshSolidify.Solidify(mesh, 0.1f, -1).Errors);
        Assert.Equal("vertices[2]", error.Element);
        Assert.Contains("its 6 faces form more than one fan round it", error.Message);
    }

    [Fact]
    public void The_edit_is_written_on_the_atoms_alone()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(dir.FullName, "src", "Carve.Core", "MeshSolidify.cs"))) dir = dir.Parent!;
        var text = File.ReadAllText(Path.Combine(dir.FullName, "src", "Carve.Core", "MeshSolidify.cs"));
        foreach (var name in new[] { ".Edit(", "PolygonMesh.Create", "EditProvenance", "EditResult.From" })
            Assert.DoesNotContain(name, text, StringComparison.Ordinal);
    }
}
