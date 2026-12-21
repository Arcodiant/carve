using System.Numerics;
using Carve.Core;
using Xunit;

namespace Carve.Core.Tests;

/// <summary>
/// The one-segment bevel (T-255): the agreed block worked by hand, each corner case alone, each layer ruling, every
/// refusal, determinism, and that <c>MeshBevel.cs</c> is written on the atoms alone.
/// </summary>
[Trait("Tier", "unit")]
public class BevelTests
{
    // The agreed block: x -0.5..0.5, y 0..0.6, z -0.3..0.3, front at +z.
    // 0 BFL, 1 BFR, 2 TFR, 3 TFL, 4 BBL, 5 BBR, 6 TBR, 7 TBL.
    private static readonly Vector3[] Corners =
    [
        new(-0.5f, 0, 0.3f), new(0.5f, 0, 0.3f), new(0.5f, 0.6f, 0.3f), new(-0.5f, 0.6f, 0.3f),
        new(-0.5f, 0, -0.3f), new(0.5f, 0, -0.3f), new(0.5f, 0.6f, -0.3f), new(-0.5f, 0.6f, -0.3f),
    ];

    private const int Front = 0, Back = 1, Right = 2, Left = 3, Top = 4, Bottom = 5;

    private static readonly Face[] BoxFaces =
    [
        new([0, 1, 2, 3]), new([5, 4, 7, 6]), new([1, 5, 6, 2]), new([4, 0, 3, 7]), new([3, 2, 6, 7]), new([4, 5, 1, 0]),
    ];

    // Top-front, top-right, top-back, front-right vertical.
    private static readonly (int, int)[] Agreed = [(3, 2), (2, 6), (6, 7), (1, 2)];

    private static readonly Quaternion Tilt = Quaternion.CreateFromAxisAngle(Vector3.Normalize(new Vector3(1, 2, 3)), 37 * MathF.PI / 180);

    private static PolygonMesh Box(Quaternion? turn = null) =>
        PolygonMesh.Create(Corners.Select(p => turn is { } q ? Vector3.Transform(p, q) : p).ToArray(), BoxFaces).Mesh!;

    /// <summary>The block with every layer set, for the layer rulings.</summary>
    private static PolygonMesh Layered()
    {
        var mesh = Box();
        var uvs = MeshUvs.None;
        foreach (var f in mesh.LiveFaces)
            uvs = uvs.WithFace(f, mesh.Faces[f].Corners.Select(v => new Vector2(Corners[v].X + Corners[v].Z, Corners[v].Y)).ToArray());
        return mesh
            .WithStyle(FaceStyle.None.WithColour([Front, Top], "#C8503C").WithColour([Right], "#3366AA").WithMaterial([Back], "oak").WithGroup("lid", [Top, Front]).WithGroup("side", [Top, Right, Front]))
            .WithWeights(VertexWeights.Of(Enumerable.Range(0, 8).Select(v => KeyValuePair.Create(v, new[] { new Influence(0, v / 8.0 + 0.05), new Influence(1, 0.95 - v / 8.0) }))))
            .WithShade(MeshShade.Of(ShadingMode.Smooth, [(2, 3), (2, 6)]))
            .WithUvs(uvs.WithSeams([(6, 7)], true))
            .WithTargets(MorphTargets.Of([MorphTarget.Of("Bulge", Enumerable.Range(0, 8).Select(v => KeyValuePair.Create(v, new Vector3(0, 0.01f * (v + 1), 0))))]));
    }

    private static PolygonMesh Bevel(PolygonMesh mesh, (int, int)[] edges, float width = 0.1f)
    {
        var result = MeshBevel.Bevel(mesh, edges, width);
        Assert.True(result.Succeeded, string.Join("; ", result.Errors));
        return result.Mesh!;
    }

    private static int Id(PolygonMesh mesh, Vector3 at) =>
        mesh.LiveVertices.Single(v => Vector3.Distance(mesh.Vertices[v], at) < 1e-5f);

    private static int Id(PolygonMesh mesh, float x, float y, float z) => Id(mesh, new Vector3(x, y, z));

    private static (int, int) Edge(PolygonMesh mesh, Vector3 a, Vector3 b)
    {
        var (p, q) = (Id(mesh, a), Id(mesh, b));
        return (Math.Min(p, q), Math.Max(p, q));
    }

    private static int FaceOf(PolygonMesh mesh, params Vector3[] at)
    {
        var ids = at.Select(p => Id(mesh, p)).Order().ToArray();
        return mesh.LiveFaces.Single(f => mesh.Faces[f].Corners.Order().SequenceEqual(ids));
    }

    private static void Healthy(PolygonMesh before, PolygonMesh after)
    {
        var had = MeshHealth.Create(before).Problems.Select(p => p.Check).ToHashSet();
        Assert.DoesNotContain(MeshHealth.Create(after).Problems, p => !had.Contains(p.Check));
    }

    private static readonly Vector3 TopIn = new(0.4f, 0.6f, 0.2f), FrontIn = new(0.4f, 0.5f, 0.3f), RightIn = new(0.5f, 0.5f, 0.2f);

    [Fact]
    public void The_agreed_block_is_worked_by_hand()
    {
        var box = Box();
        var result = MeshBevel.Bevel(box, Agreed, 0.1f);
        Assert.True(result.Succeeded, string.Join("; ", result.Errors));
        var m = result.Mesh!;
        Assert.Equal(14, m.LiveVertices.Count());
        Assert.Equal(11, m.LiveFaces.Count());
        Assert.Equal([1, 2, 3, 6, 7], result.Deleted.Vertices);
        Assert.Equal(Enumerable.Range(8, 11), result.NewVertices);
        Assert.Equal(Enumerable.Range(6, 5), result.NewFaces);
        Healthy(box, m);

        Vector3[] made =
        [
            TopIn, FrontIn, RightIn,                                    // TFR: 3 edges, inner points
            new(0.4f, 0.6f, -0.2f), new(0.5f, 0.5f, -0.3f),             // TBR: mitre point, split on the back-right vertical
            new(-0.5f, 0.5f, 0.3f), new(-0.5f, 0.6f, 0.2f),            // TFL: split on the front-left vertical, the top-left edge
            new(-0.5f, 0.5f, -0.3f), new(-0.5f, 0.6f, -0.2f),          // TBL
            new(0.4f, 0, 0.3f), new(0.5f, 0, 0.2f),                     // BFR: split on bottom-front, bottom-right
        ];
        Assert.Equal(made.Select(p => Id(m, p)).Order(), result.NewVertices);

        // TFR: a triangle patch.
        FaceOf(m, TopIn, FrontIn, RightIn);
        // TBR: the top-back and top-right chamfers share the mitre edge.
        var mitre = Edge(m, new(0.4f, 0.6f, -0.2f), new(0.5f, 0.5f, -0.3f));
        Assert.True(m.Topology.TryGetEdge(mitre.Item1, mitre.Item2, out var me));
        Assert.All(me.Faces, u => Assert.True(u.Face >= 6));
        // TFL, TBL: the left face runs through the chamfer's ends; BFR: so does the bottom face.
        Assert.Equal(6, m.Faces[Left].Corners.Count);
        Assert.Contains(Id(m, -0.5f, 0.5f, 0.3f), m.Faces[Left].Corners);
        Assert.Contains(Id(m, -0.5f, 0.6f, -0.2f), m.Faces[Left].Corners);
        Assert.Equal(5, m.Faces[Bottom].Corners.Count);
        Assert.Contains(Id(m, 0.4f, 0, 0.3f), m.Faces[Bottom].Corners);
        // The chamfers, in ascending edge order: (1,2), (2,3), (2,6), (6,7).
        FaceOf(m, new(0.4f, 0, 0.3f), new(0.5f, 0, 0.2f), RightIn, FrontIn);
        FaceOf(m, TopIn, FrontIn, new(-0.5f, 0.5f, 0.3f), new(-0.5f, 0.6f, 0.2f));
        FaceOf(m, TopIn, RightIn, new(0.5f, 0.5f, -0.3f), new(0.4f, 0.6f, -0.2f));
        FaceOf(m, new(0.4f, 0.6f, -0.2f), new(0.5f, 0.5f, -0.3f), new(-0.5f, 0.5f, -0.3f), new(-0.5f, 0.6f, -0.2f));
        Assert.Equal(6, FaceOf(m, new(0.4f, 0, 0.3f), new(0.5f, 0, 0.2f), RightIn, FrontIn));
        Assert.Equal(9, FaceOf(m, new(0.4f, 0.6f, -0.2f), new(0.5f, 0.5f, -0.3f), new(-0.5f, 0.5f, -0.3f), new(-0.5f, 0.6f, -0.2f)));
        Assert.Equal(10, FaceOf(m, TopIn, FrontIn, RightIn));
    }

    [Fact]
    public void A_turned_block_gives_the_turned_result()
    {
        var plain = Bevel(Box(), Agreed);
        var turned = Bevel(Box(Tilt), Agreed);
        Assert.Equal(plain.Vertices.Count, turned.Vertices.Count);
        foreach (var v in plain.LiveVertices)
            Assert.True(Vector3.Distance(Vector3.Transform(plain.Vertices[v], Tilt), turned.Vertices[v]) < 1e-5f, $"vertex {v}");
        Assert.Equal(plain.Faces.Select(f => string.Join(",", f.Corners)), turned.Faces.Select(f => string.Join(",", f.Corners)));
    }

    [Fact]
    public void One_bevelled_edge_ends_on_split_points_at_both_ends()
    {
        var m = Bevel(Box(), [(2, 3)]);
        Assert.Equal(10, m.LiveVertices.Count());
        Assert.Equal(7, m.LiveFaces.Count());
        Healthy(Box(), m);
        Assert.Equal(5, m.Faces[Right].Corners.Count);
        Assert.Contains(Id(m, 0.5f, 0.5f, 0.3f), m.Faces[Right].Corners);
        Assert.Contains(Id(m, 0.5f, 0.6f, 0.2f), m.Faces[Right].Corners);
    }

    [Fact]
    public void Two_bevelled_edges_meet_in_a_mitre()
    {
        var m = Bevel(Box(), [(2, 3), (2, 6)]);
        Healthy(Box(), m);
        Assert.Equal(8 - 3 + 2 + 2 + 2, m.LiveVertices.Count());
        Assert.Equal(8, m.LiveFaces.Count());
        var mitre = Edge(m, TopIn, new Vector3(0.5f, 0.5f, 0.3f));
        Assert.True(m.Topology.TryGetEdge(mitre.Item1, mitre.Item2, out var e));
        Assert.Equal(2, e.Faces.Count);
        Assert.All(e.Faces, u => Assert.True(u.Face >= 6));
    }

    [Fact]
    public void Three_bevelled_edges_meet_in_a_triangle()
    {
        var m = Bevel(Box(), [(2, 3), (2, 6), (1, 2)]);
        Healthy(Box(), m);
        Assert.Equal(10, m.LiveFaces.Count());
        Assert.Equal(9, FaceOf(m, TopIn, FrontIn, RightIn));
    }

    [Fact]
    public void Face_values_are_kept_where_the_faces_agree()
    {
        var m = Bevel(Layered(), Agreed);
        var style = m.Style!;
        int topFront = 7, topRight = 8, topBack = 9, tri = 10, frontRight = 6;
        Assert.Equal("#C8503C", style.Colours[topFront]);
        Assert.False(style.Colours.ContainsKey(topRight));
        Assert.False(style.Colours.ContainsKey(tri));
        Assert.False(style.Materials.ContainsKey(topBack));
        Assert.False(style.Colours.ContainsKey(topBack));
        string[] Groups(int f) => [.. style.Groups.Where(g => g.Faces.Contains(f)).Select(g => g.Name)];
        Assert.Equal(["lid", "side"], Groups(topFront));
        Assert.Equal(["side"], Groups(topRight));
        Assert.Equal(["side"], Groups(tri));
        Assert.Equal(["side"], Groups(frontRight));
        Assert.Empty(Groups(topBack));
        Assert.Equal("#3366AA", style.Colours[Right]);
    }

    // B-34: a face mask follows the rule groups do: the chamfer is in it only where every face it was cut from is.
    private static int[] Masked(PolygonMesh mesh, params int[] faces) =>
        [.. (mesh.WithStyle(FaceStyle.None.WithFaceMask("m", "l", faces)) is var masked ? MeshBevel.Bevel(masked, [(2, 3)], 0.1f).Mesh!.Style?.FacesOfMask("m", "l") : null) ?? []];

    [Theory]
    [InlineData(new[] { Front }, new[] { Front })]
    [InlineData(new[] { Top }, new[] { Top })]
    [InlineData(new[] { Front, Top }, new[] { Front, Top, 6 })]
    public void A_chamfer_is_masked_only_where_both_its_faces_are(int[] mask, int[] expected) =>
        Assert.Equal(expected.Order(), Masked(Box(), mask).Order());

    [Fact]
    public void A_corner_patch_is_masked_only_where_all_its_faces_are()
    {
        int[] Patch(params int[] faces)
        {
            var mask = Box().WithStyle(FaceStyle.None.WithFaceMask("m", "l", faces));
            return [.. Bevel(mask, [(2, 3), (2, 6), (1, 2)]).Style?.FacesOfMask("m", "l") ?? []];
        }
        Assert.DoesNotContain(9, Patch(Front, Top));
        Assert.DoesNotContain(9, Patch(Right, Top));
        Assert.Contains(9, Patch(Front, Top, Right));
    }

    [Fact]
    public void A_material_all_the_faces_share_is_kept()
    {
        var m = Bevel(Box().WithStyle(FaceStyle.None.WithMaterial(Enumerable.Range(0, 6), "oak")), Agreed);
        Assert.All(Enumerable.Range(6, 5), f => Assert.Equal("oak", m.Style!.Materials[f]));
    }

    [Fact]
    public void Chamfers_are_unmapped_and_the_neighbours_uvs_lerp()
    {
        var m = Bevel(Layered(), Agreed);
        foreach (var f in Enumerable.Range(6, 5)) Assert.Null(m.Uvs!.Of(f));
        var front = m.Faces[Front];
        var uv = m.Uvs!.Of(Front)!;
        // The front face's UV is x + z, y: each corner, old and new, is where its position puts it.
        for (var c = 0; c < front.Corners.Count; c++)
        {
            var p = m.Vertices[front.Corners[c]];
            Assert.True(Vector2.Distance(new Vector2(p.X + p.Z, p.Y), uv[c]) < 1e-6f, $"corner {c}");
        }
    }

    [Fact]
    public void Rims_take_the_bevelled_edges_hard_mark_and_seam()
    {
        var m = Bevel(Layered(), Agreed);
        var hard = m.HardEdges.ToHashSet();
        // Top-front, hard: both rims hard.
        Assert.Contains(Edge(m, TopIn, new(-0.5f, 0.6f, 0.2f)), hard);
        Assert.Contains(Edge(m, FrontIn, new(-0.5f, 0.5f, 0.3f)), hard);
        // Front-right vertical, soft: both rims soft.
        Assert.DoesNotContain(Edge(m, FrontIn, new(0.4f, 0, 0.3f)), hard);
        Assert.DoesNotContain(Edge(m, RightIn, new(0.5f, 0, 0.2f)), hard);
        // Top-back, seamed: both rims seamed; nothing else is.
        Assert.Equal([Edge(m, new(-0.5f, 0.5f, -0.3f), new(0.5f, 0.5f, -0.3f)), Edge(m, new(-0.5f, 0.6f, -0.2f), new(0.4f, 0.6f, -0.2f))],
            m.Seams.Order());
        // The triangle: hard only between rims that are both hard (top-front and top-right meet at front-in to right-in).
        Assert.Contains(Edge(m, FrontIn, RightIn), hard);
        Assert.DoesNotContain(Edge(m, TopIn, FrontIn), hard);
        Assert.DoesNotContain(Edge(m, TopIn, RightIn), hard);
        // The old edges' marks go with their pairs, and every mark is an edge.
        Assert.All(hard, e => Assert.True(m.Topology.TryGetEdge(e.Lo, e.Hi, out _)));
        Assert.Equal(4 + 1, hard.Count);
    }

    [Fact]
    public void Weights_and_targets_blend()
    {
        var before = Layered();
        var m = Bevel(before, Agreed);
        // The split on bottom-front, 0.1 from BFR (1) toward BFL (0): the lerp at t = 0.1.
        var v = Id(m, 0.4f, 0, 0.3f);
        var w = m.Weights!.Of(v).ToArray();
        var b0 = 0.9 * (1 / 8.0 + 0.05) + 0.1 * (0 / 8.0 + 0.05);
        Assert.Equal(b0, w.Single(i => i.Bone == 0).Weight, 5);
        Assert.Equal(0.9 * 0.02f + 0.1 * 0.01f, m.Targets!.All[0].DeltaOf(v).Y, 5);
        // The inner point on the front at TFR (2): 2 + (1 - 2) / 6 + (3 - 2) / 10.
        var f = Id(m, FrontIn);
        Assert.Equal((1 - 1 / 6.0 - 0.1) * 0.03 + 0.02 / 6 + 0.1 * 0.04, m.Targets.All[0].DeltaOf(f).Y, 5);
    }

    [Fact]
    public void Edges_in_any_order_give_the_same_bytes()
    {
        static string Bytes(PolygonMesh mesh) => CarveFile.Write(Model.Empty.WithMaterial(new Material("oak")).WithSkeleton(Bones).With("m", mesh));
        var a = Bevel(Layered(), Agreed);
        var b = Bevel(Layered(), [(2, 1), (7, 6), (2, 3), (6, 2)]);
        Assert.Equal(Bytes(a), Bytes(b));
    }

    private static readonly Skeleton Bones = Skeleton.Create([new BoneSpec("root", null, Vector3.Zero, Quaternion.Identity), new BoneSpec("tip", "root", Vector3.UnitY, Quaternion.Identity)]).Skeleton!;

    // Refusals.

    private static IReadOnlyList<MeshError> Refused(PolygonMesh mesh, (int, int)[] edges, float width = 0.1f)
    {
        var result = MeshBevel.Bevel(mesh, edges, width);
        Assert.False(result.Succeeded);
        return result.Errors;
    }

    private static void Has(IReadOnlyList<MeshError> errors, string element, string text) =>
        Assert.Contains(errors, e => e.Element == element && e.Message.Contains(text, StringComparison.Ordinal));

    [Fact]
    public void An_unknown_edge_is_refused()
    {
        Has(Refused(Box(), [(0, 2)]), "edges[0]", "[0, 2] is not an edge of the mesh");
        Has(Refused(Box(), [(2, 3), (0, 99)]), "edges[1]", "[0, 99] is not an edge");
    }

    [Fact]
    public void A_deleted_edge_is_refused()
    {
        var mesh = PolygonMesh.Create([.. Corners, new Vector3(9, 9, 9)], BoxFaces, [8]).Mesh!;
        Has(Refused(mesh, [(0, 8)]), "edges[0]", "is not an edge");
    }

    [Fact]
    public void An_edge_listed_twice_is_refused() =>
        Has(Refused(Box(), [(2, 3), (3, 2)]), "edges[1]", "[3, 2] is listed already, at edges[0]");

    [Fact]
    public void An_edge_on_one_face_is_refused()
    {
        var quad = PolygonMesh.Create([new(0, 0, 0), new(1, 0, 0), new(1, 1, 0), new(0, 1, 0)], [new Face([0, 1, 2, 3])]).Mesh!;
        Has(Refused(quad, [(0, 1)]), "edges[0]", "is on 1 face: bevel chamfers an edge between two faces");
    }

    [Fact]
    public void An_edge_on_three_faces_is_refused()
    {
        var fin = PolygonMesh.Create([new(0, 0, 0), new(0, 1, 0), new(1, 0, 0), new(1, 1, 0), new(-1, 0, 0), new(-1, 1, 0), new(0, 0, 1), new(0, 1, 1)],
            [new Face([0, 2, 3, 1]), new Face([1, 5, 4, 0]), new Face([0, 6, 7, 1])]).Mesh!;
        Has(Refused(fin, [(0, 1)]), "edges[0]", "is on 3 faces");
    }

    [Fact]
    public void An_edge_on_a_holes_loop_is_refused()
    {
        Vector3[] at = [new(0, 0, 0), new(3, 0, 0), new(3, 3, 0), new(0, 3, 0), new(1, 1, 0), new(2, 1, 0), new(2, 2, 0), new(1, 2, 0)];
        var mesh = PolygonMesh.Create(at, [new Face([0, 1, 2, 3], [[7, 6, 5, 4]]), new Face([4, 5, 6, 7])]).Mesh!;
        Has(Refused(mesh, [(4, 5)]), "edges[0]", "is on a hole's loop of faces[0]");
    }

    [Fact]
    public void A_vertex_on_an_open_fan_is_refused()
    {
        Vector3[] at = [new(0, 0, 0), new(1, 0, 0), new(1, 1, 0), new(0, 1, 0), new(0, 0, 1), new(1, 0, 1)];
        var fold = PolygonMesh.Create(at, [new Face([0, 1, 2, 3]), new Face([1, 0, 4, 5])]).Mesh!;
        var errors = Refused(fold, [(0, 1)]);
        Has(errors, "vertices[0]", "is on 1 face, so its faces do not close round it: bevel makes a corner only where the faces round a vertex close in one disc");
        Has(errors, "vertices[1]", "is on 1 face");
    }

    [Fact]
    public void A_vertex_two_shells_share_is_refused()
    {
        // Two tetrahedra touching at vertex 0.
        Vector3[] at = [new(0, 0, 0), new(1, 0, 0), new(0, 1, 0), new(0, 0, 1), new(-1, 0, 0), new(0, -1, 0), new(0, 0, -1)];
        var bowtie = PolygonMesh.Create(at, [new Face([0, 2, 1]), new Face([0, 1, 3]), new Face([0, 3, 2]), new Face([1, 2, 3]),
            new Face([0, 5, 4]), new Face([0, 4, 6]), new Face([0, 6, 5]), new Face([4, 5, 6])]).Mesh!;
        Has(Refused(bowtie, [(0, 1)]), "vertices[0]", "its 6 faces form more than one fan round it");
    }

    [Fact]
    public void A_corner_polygon_that_crosses_itself_is_refused()
    {
        // A double cone whose ring winds twice round the axis (125 degrees a step), so the apex's corner polygon does too.
        var at = new List<Vector3> { new(0, 1, 0), new(0, -1, 0) };
        for (var i = 0; i < 6; i++)
        {
            var a = i * 125 * MathF.PI / 180;
            at.Add(new Vector3(MathF.Cos(a), i % 2 == 0 ? 0.3f : -0.3f, MathF.Sin(a)));
        }
        var faces = Enumerable.Range(0, 6).SelectMany(i => new[] { new Face([0, 2 + (i + 1) % 6, 2 + i]), new Face([1, 2 + i, 2 + (i + 1) % 6]) }).ToArray();
        var cone = PolygonMesh.Create(at, faces).Mesh!;
        Has(Refused(cone, [.. Enumerable.Range(0, 6).Select(i => (0, 2 + i))], 0.01f), "vertices[0]", "its corner polygon of 6 points crosses itself, at any width");
    }

    [Fact]
    public void A_split_point_past_its_edges_far_end_is_refused_with_the_largest_width()
    {
        // The inset diagonal is 0.12 * sqrt 2 long and its point lies sqrt 2 times the width along it.
        var errors = Refused(Inset(), OuterEdges(Inset()), 0.13f);
        Has(errors, "width", "0.13 is too large for edge [");
        Has(errors, "width", "widths below 0.12 fit");
    }

    // Any vertex (T-311). The crate: a unit cube inset 0.12 on every face, as CrateBuild step 3; its corners have 6 edges.

    private static PolygonMesh Inset(Quaternion? turn = null) =>
        MeshEdits.Extrude(TestMeshes.Make(TestMeshes.CubeVertices.Select(p => turn is { } q ? Vector3.Transform(p, q) : p), TestMeshes.CubeFaces), TestMeshes.AllCubeFaces, 0, 0.12f).Mesh!;

    private static PolygonMesh Recessed(Quaternion? turn = null) => MeshEdits.Extrude(Inset(turn), TestMeshes.AllCubeFaces, -0.08f).Mesh!;

    private static (int, int)[] OuterEdges(PolygonMesh mesh) => [.. mesh.Topology.Edges.Where(e => e.Hi < 8).Select(e => (e.Lo, e.Hi))];

    /// <summary>Vertex ids are the same with and without the turn, so edges found on the plain mesh serve the turned one.</summary>
    private static void TurnedAlike(Func<Quaternion?, PolygonMesh> make, (int, int)[] edges, float width, int segments = 1)
    {
        var plain = Round(make(null), edges, width, segments).Mesh!;
        var turned = Round(make(Tilt), edges, width, segments).Mesh!;
        Assert.Equal(plain.Vertices.Count, turned.Vertices.Count);
        foreach (var v in plain.LiveVertices)
            Assert.True(Vector3.Distance(Vector3.Transform(plain.Vertices[v], Tilt), turned.Vertices[v]) < 1e-5f, $"vertex {v}");
        Assert.Equal(plain.Faces.Select(f => string.Join(",", f.Corners)), turned.Faces.Select(f => string.Join(",", f.Corners)));
    }

    /// <summary>No problem and no warning, but that <paramref name="bent"/> (a corner polygon) may be non-planar: the person's ruling, 2026-12-20.</summary>
    private static void Clean(PolygonMesh mesh, int? bent = null)
    {
        var health = MeshHealth.Create(mesh);
        var warnings = health.Warnings.Where(w => !(w.Kind == MeshWarningKind.NonPlanarFace && w.Element == $"faces[{bent}]"));
        Assert.True(health.Problems.Count == 0 && !warnings.Any(), string.Join("; ", health.Problems.Select(p => p.ToString()).Concat(warnings.Select(w => w.ToString()))));
    }

    private static int[] Loop(PolygonMesh mesh, params Vector3[] at)
    {
        var f = FaceOf(mesh, at);
        return [.. mesh.Faces[f].Loop];
    }

    [Fact]
    public void The_crate_corner_is_worked_by_hand()
    {
        var inset = Inset();
        Assert.Equal(12, OuterEdges(inset).Length);
        var m = Bevel(inset, OuterEdges(inset), 0.02f);
        // Each corner's 3 diagonals get a point sqrt 2 * 0.02 along them (at 45 degrees to both outer edges); no other point.
        Assert.Equal(32 - 8 + 24, m.LiveVertices.Count());
        Assert.Equal(30 + 12 + 8, m.LiveFaces.Count());
        Clean(m);
        Vector3 x = new(1, 0.98f, 0.98f), y = new(0.98f, 1, 0.98f), z = new(0.98f, 0.98f, 1);
        foreach (var p in new[] { x, y, z }) Id(m, p);
        // The corner polygon is a triangle facing out of the corner.
        var tri = Loop(m, x, y, z);
        Assert.Equal(3, tri.Length);
        var n = Vector3.Cross(m.Vertices[tri[1]] - m.Vertices[tri[0]], m.Vertices[tri[2]] - m.Vertices[tri[0]]);
        Assert.True(Vector3.Dot(n, Vector3.One) > 0);
        // The +z top's corner ring quads now end on the diagonal's point.
        Assert.Contains(m.LiveFaces, f => m.Faces[f].Corners.Contains(Id(m, z)) && m.Faces[f].Corners.Contains(Id(m, 0.88f, 0.88f, 1)));
        TurnedAlike(Inset, OuterEdges(inset), 0.02f);
    }

    [Fact]
    public void A_panel_mouth_bevels_straight_through_its_4_edge_corners()
    {
        var recessed = Recessed();
        Vector3[] mouth = [new(0.12f, 0.12f, 1), new(0.88f, 0.12f, 1), new(0.88f, 0.88f, 1), new(0.12f, 0.88f, 1)];
        var edges = mouth.Select((p, i) => Edge(recessed, p, mouth[(i + 1) % 4])).ToArray();
        var m = Bevel(recessed, edges, 0.01f);
        // Each corner: a point on its diagonal (135 degrees from both loop edges) and one down its wall edge; no polygon.
        Assert.Equal(56 - 4 + 8, m.LiveVertices.Count());
        Assert.Equal(54 + 4, m.LiveFaces.Count());
        Clean(m);
        var (diagonal, wall) = (Id(m, 0.89f, 0.89f, 1), Id(m, 0.88f, 0.88f, 0.99f));
        Assert.True(m.Topology.TryGetEdge(diagonal, wall, out var mitre));
        Assert.All(mitre.Faces, u => Assert.True(u.Face >= 54));
        TurnedAlike(Recessed, edges, 0.01f);
    }

    [Fact]
    public void Two_bevelled_edges_at_an_angle_close_a_4_edge_corner_with_a_triangle()
    {
        var recessed = Recessed();
        (int, int)[] edges = [Edge(recessed, new(0.88f, 0.88f, 1), new(0.12f, 0.88f, 1)), Edge(recessed, new(0.88f, 0.88f, 1), new(0.88f, 0.88f, 0.92f))];
        var m = Bevel(recessed, edges, 0.01f);
        Clean(m);
        // The wall face holding both: an inner point. The ring quad beside the loop edge: its diagonal's point. The far loop
        // edge: a point 0.01 along (the wall face meets it at right angles).
        Assert.Equal(3, Loop(m, new(0.87f, 0.88f, 0.99f), new(0.89f, 0.89f, 1), new(0.88f, 0.87f, 1)).Length);
        // The loop edge's far end (4 edges, 1 bevelled): its other loop edge has no chamfer ending on it, so its point is at
        // the width along it.
        Assert.Equal(3, Loop(m, new(0.11f, 0.89f, 1), new(0.12f, 0.88f, 0.99f), new(0.12f, 0.87f, 1)).Length);
        TurnedAlike(Recessed, edges, 0.01f);
    }

    // A pentagonal pyramid: base 0..4 round y = 0, apex 5 with 5 edges.

    private static PolygonMesh Pyramid(Quaternion? turn = null)
    {
        var at = Enumerable.Range(0, 5).Select(i => new Vector3(MathF.Cos(i * 72 * MathF.PI / 180), 0, MathF.Sin(i * 72 * MathF.PI / 180))).Append(Vector3.UnitY);
        Face[] faces = [new([0, 1, 2, 3, 4]), .. Enumerable.Range(0, 5).Select(i => new Face([(i + 1) % 5, i, 5]))];
        return PolygonMesh.Create(at.Select(p => turn is { } q ? Vector3.Transform(p, q) : p).ToArray(), faces).Mesh!;
    }

    private static float Along(PolygonMesh before, PolygonMesh after, int c)
    {
        var dir = Vector3.Normalize(before.Vertices[c] - before.Vertices[5]);
        var point = after.LiveVertices.Single(v => v >= before.Vertices.Count && Vector3.Cross(after.Vertices[v] - before.Vertices[5], dir).Length() < 1e-5f);
        return Vector3.Distance(after.Vertices[point], before.Vertices[5]);
    }

    [Theory]
    [InlineData(1, new[] { 2, 3 }, 4)]
    [InlineData(2, new[] { 3 }, 4)]
    [InlineData(3, new int[0], 4)]
    public void A_5_edge_vertex_bevels_with_1_2_or_3_edges(int k, int[] free, int sides)
    {
        var edges = Enumerable.Range(0, k).Select(i => (5, i)).ToArray();
        var m = Bevel(Pyramid(), edges, 0.05f);
        // With 2 adjacent edges the apex's 4-point polygon is 0.0002 off its plane: kept as one n-gon (the person, round 2).
        Clean(m, k == 2 ? m.LiveFaces.Last() : null);
        if (k == 2) Assert.Contains(MeshHealth.Create(m).Warnings, w => w.Kind == MeshWarningKind.NonPlanarFace);
        // An edge whose faces at the apex touch no bevelled edge: its point at exactly the width along it (the filter's ruling).
        foreach (var c in free) Assert.Equal(0.05f, Along(Pyramid(), m, c), 1e-6f);
        var polygon = m.LiveFaces.Last();
        Assert.Equal(sides, m.Faces[polygon].Loop.Count);
        Assert.All(m.Faces[polygon].Loop, v => Assert.True(Vector3.Distance(m.Vertices[v], Vector3.UnitY) < 0.2f));
        TurnedAlike(Pyramid, edges, 0.05f);
    }

    [Fact]
    public void A_crate_in_any_edge_order_gives_the_same_bytes()
    {
        static string Bytes(PolygonMesh mesh) => CarveFile.Write(Model.Empty.With("m", mesh));
        var edges = OuterEdges(Inset());
        Assert.Equal(Bytes(Bevel(Inset(), edges, 0.02f)), Bytes(Bevel(Inset(), [.. edges.Reverse().Select(e => (e.Item2, e.Item1))], 0.02f)));
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-0.1f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void A_width_not_above_0_or_not_finite_is_refused(float width) =>
        Has(Refused(Box(), [(2, 3)], width), "width", "is not a width: give a finite distance above 0");

    [Fact]
    public void Offsets_that_cross_are_refused_with_the_overlap_and_the_largest_width()
    {
        var errors = Refused(Box(), [(2, 3), (6, 7)], 0.35f);
        Has(errors, "width", "0.35 is too large for edge [3, 7]: its offsets cross or pass its end by 0.1");
        Has(errors, "width", "widths below 0.3 fit");
    }

    [Fact]
    public void A_split_point_past_the_far_end_is_refused()
    {
        var errors = Refused(Box(), [(1, 2)], 0.7f);
        Has(errors, "width", "0.7 is too large for edge [1, 5]: its offsets cross or pass its end by 0.1");
        Has(errors, "width", "widths below 0.6 fit");
        Assert.True(MeshBevel.Bevel(Box(), [(1, 2)], 0.59f).Succeeded);
    }

    /// <summary>A prism on an outline in x and z (wound so its bottom faces -y), its top at the outline plus <paramref name="shift"/>.</summary>
    private static PolygonMesh Prism((float X, float Z)[] outline, Vector3 shift)
    {
        var n = outline.Length;
        var bottom = outline.Select(p => new Vector3(p.X, 0, p.Z)).ToArray();
        var faces = new List<Face> { new(Enumerable.Range(0, n)), new(Enumerable.Range(n, n).Reverse()) };
        for (var i = 0; i < n; i++) faces.Add(new Face([(i + 1) % n, i, n + i, n + (i + 1) % n]));
        return PolygonMesh.Create([.. bottom, .. bottom.Select(p => p + shift)], faces).Mesh!;
    }

    [Fact]
    public void A_mitre_whose_rims_reach_the_edge_at_two_points_is_refused()
    {
        var skewed = Prism([(0, 0), (1, 0), (0, 1)], new Vector3(0.5f, 1, 0));
        Has(Refused(skewed, [(3, 4), (3, 5)], 0.05f), "vertices[3]", "a mitre needs one point there");
        var right = MeshBevel.Bevel(Prism([(0, 0), (1, 0), (0, 1)], Vector3.UnitY), [(3, 4), (3, 5)], 0.05f);
        Assert.True(right.Succeeded);
        // The 45-degree corners at 4 and 5: the point on the hypotenuse is w / sin 45 along it, w from the chamfered side.
        var m = right.Mesh!;
        var t = 0.05f / MathF.Sin(MathF.PI / 4) / MathF.Sqrt(2);
        Assert.Equal(1, m.LiveVertices.Count(v => Vector3.Distance(m.Vertices[v], new Vector3(1 - t, 1, t)) < 1e-5f));
        Assert.Equal(1, m.LiveVertices.Count(v => Vector3.Distance(m.Vertices[v], new Vector3(t, 1, 1 - t)) < 1e-5f));
    }

    [Fact]
    public void A_reflex_corner_is_refused()
    {
        var l = Prism([(0, 0), (2, 0), (2, 1), (1, 1), (1, 2), (0, 2)], Vector3.UnitY);
        Has(Refused(l, [(8, 9), (9, 10)]), "faces[1]", "its corner at vertices[9] is 180 degrees or more");
    }

    [Fact]
    public void A_reflex_third_face_on_a_concave_edge_is_refused()
    {
        var l = Prism([(0, 0), (2, 0), (2, 1), (1, 1), (1, 2), (0, 2)], Vector3.UnitY);
        Has(Refused(l, [(3, 9)]), "faces[1]", "its corner at vertices[9] is 180 degrees or more");
    }

    [Fact]
    public void The_agree_rules_give_a_value_only_where_every_source_has_the_same()
    {
        var edges = new Dictionary<(int Lo, int Hi), int> { [(0, 1)] = 7, [(1, 2)] = 7, [(2, 3)] = 8 };
        Assert.True(LayerRules.AgreeAcrossEdges([(0, 1), (1, 2)], edges, out var same));
        Assert.Equal(7, same);
        Assert.False(LayerRules.AgreeAcrossEdges([(0, 1), (2, 3)], edges, out _));
        Assert.False(LayerRules.AgreeAcrossEdges([(0, 1), (3, 4)], edges, out _));
        var faces = new Dictionary<int, int> { [0] = 7, [1] = 7, [2] = 8 };
        Assert.True(LayerRules.AgreeAcrossFaces(new FaceOrigin(0, CornerOriginKind.None) { ValuesFrom = [0, 1] }, faces, out var face));
        Assert.Equal(7, face);
        Assert.False(LayerRules.AgreeAcrossFaces(new FaceOrigin(0, CornerOriginKind.None) { ValuesFrom = [0, 2] }, faces, out _));
        Assert.True(LayerRules.AgreeAcrossFaces(new FaceOrigin(2, CornerOriginKind.None), faces, out var own));
        Assert.Equal(8, own);
    }

    [Fact]
    public void EdgeFrom_refuses_a_source_that_is_no_edge_and_a_dead_vertex()
    {
        var editor = new MeshEditor(Box());
        var p = editor.Blend(Stencil.Lerp(2, 3, 0.5), new Vector3(0, 0.6f, 0.3f));
        Assert.Throws<ArgumentException>(() => editor.EdgeFrom(p, 0, [(0, 2)]));
        Assert.Throws<ArgumentException>(() => editor.EdgeFrom(p, 0, []));
        editor.RemoveVertex(0);
        Assert.Throws<ArgumentException>(() => editor.EdgeFrom(p, 0, [(0, 1)]));
    }

    [Fact]
    public void The_bevel_is_written_on_the_atoms_alone()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(dir.FullName, "src", "Carve.Core", "MeshBevel.cs"))) dir = dir.Parent!;
        var text = File.ReadAllText(Path.Combine(dir.FullName, "src", "Carve.Core", "MeshBevel.cs"));
        foreach (var name in new[] { ".Edit(", "PolygonMesh.Create", "EditProvenance", "EditResult.From" })
            Assert.DoesNotContain(name, text, StringComparison.Ordinal);
    }

    // ---- Rounds (T-312) -------------------------------------------------------------------------------------------------

    private static EditResult Round(PolygonMesh mesh, (int, int)[] edges, float width, int segments)
    {
        var result = MeshBevel.Bevel(mesh, edges, width, segments);
        Assert.True(result.Succeeded, string.Join("; ", result.Errors));
        return result;
    }

    /// <summary>Closed and no problem; the only warnings are non-planar corner faces (a patch on a sphere, rings).</summary>
    private static void Closed(EditResult result, int stripFaces)
    {
        var mesh = result.Mesh!;
        var health = MeshHealth.Create(mesh);
        Assert.Empty(health.Problems);
        var corner = result.NewFaces.Skip(stripFaces).Select(f => $"faces[{f}]").ToHashSet();
        Assert.All(health.Warnings, w => Assert.True(w.Kind == MeshWarningKind.NonPlanarFace && corner.Contains(w.Element), w.ToString()));
        Assert.All(mesh.Topology.Edges, e => Assert.Equal(2, e.Faces.Count));
    }

    /// <summary>The k - 1 points between <paramref name="from"/> and <paramref name="to"/> on the circle about <paramref name="centre"/>, at equal angles: each must be a vertex.</summary>
    private static int[] OnArc(PolygonMesh mesh, Vector3 from, Vector3 to, Vector3 centre, int k)
    {
        var (r1, r2) = (from - centre, to - centre);
        Assert.Equal(r1.Length(), r2.Length(), 5);
        var sweep = MathF.Acos(Vector3.Dot(r1, r2) / (r1.Length() * r2.Length()));
        return [.. Enumerable.Range(1, k - 1).Select(j => Id(mesh, centre + (MathF.Sin(sweep * (k - j) / k) * r1 + MathF.Sin(sweep * j / k) * r2) / MathF.Sin(sweep)))];
    }

    [Fact]
    public void One_segment_gives_the_chamfer_byte_for_byte()
    {
        static string Bytes(EditResult r) => CarveFile.Write(Model.Empty.WithMaterial(new Material("oak")).WithSkeleton(Bones).With("m", r.Mesh!));
        Assert.Equal(Bytes(MeshBevel.Bevel(Layered(), Agreed, 0.1f)), Bytes(MeshBevel.Bevel(Layered(), Agreed, 0.1f, 1)));
        Assert.Equal(Bytes(MeshBevel.Bevel(Inset(), OuterEdges(Inset()), 0.02f)), Bytes(MeshBevel.Bevel(Inset(), OuterEdges(Inset()), 0.02f, 1)));
    }

    [Fact]
    public void The_agreed_block_rounds_in_3_segments_by_hand()
    {
        var result = Round(Box(), Agreed, 0.1f, 3);
        var m = result.Mesh!;
        // 11 points as at one segment, 2 on each of 7 arcs (the TBR mitre is one arc for two strips), 3 inside the patch.
        Assert.Equal(3 + 11 + 14 + 3, m.LiveVertices.Count());
        Assert.Equal(Enumerable.Range(8, 28), result.NewVertices);
        // 4 strips of 3, then the TFR patch: 3 side quads, 3 corner quads, a centre triangle.
        Assert.Equal(6 + 12 + 7, m.LiveFaces.Count());
        Assert.Equal(Enumerable.Range(6, 19), result.NewFaces);
        Closed(result, 12);

        // TBL, a 1-edge end: top-back's arc runs through the left face, about (-0.5, 0.5, -0.2), 30 degrees apart.
        var tbl = OnArc(m, new(-0.5f, 0.6f, -0.2f), new(-0.5f, 0.5f, -0.3f), new(-0.5f, 0.5f, -0.2f), 3);
        Assert.Equal(10, m.Faces[Left].Corners.Count);
        Assert.All(tbl, v => Assert.Contains(v, m.Faces[Left].Corners));
        // BFR, likewise through the bottom face.
        Assert.All(OnArc(m, new(0.4f, 0, 0.3f), new(0.5f, 0, 0.2f), new(0.4f, 0, 0.2f), 3), v => Assert.Contains(v, m.Faces[Bottom].Corners));
        Assert.Equal(7, m.Faces[Bottom].Corners.Count);

        // TBR, the mitre: one curve in the plane x + z = 0.2, where both strips' cylinders meet it; its edges lie between strips.
        var mitre = new[] { 30, 60 }.Select(a => a * MathF.PI / 180).Select(a => Id(m, 0.4f + 0.1f * MathF.Sin(a), 0.5f + 0.1f * MathF.Cos(a), -0.2f - 0.1f * MathF.Sin(a))).ToArray();
        int[] curve = [Id(m, 0.4f, 0.6f, -0.2f), .. mitre, Id(m, 0.5f, 0.5f, -0.3f)];
        for (var j = 0; j < 3; j++)
        {
            Assert.True(m.Topology.TryGetEdge(curve[j], curve[j + 1], out var e));
            Assert.All(e.Faces, u => Assert.InRange(u.Face, 6, 17));
        }

        // TFR, the patch: three arcs and three inner points on the sphere of radius 0.1 about (0.4, 0.5, 0.2), each inner point
        // at normalize(sin 60, sin 30, sin 30) from its nearest of the three corners.
        var c = new Vector3(0.4f, 0.5f, 0.2f);
        OnArc(m, TopIn, FrontIn, c, 3);
        OnArc(m, FrontIn, RightIn, c, 3);
        OnArc(m, RightIn, TopIn, c, 3);
        var n = Vector3.Normalize(new Vector3(MathF.Sin(MathF.PI / 3), 0.5f, 0.5f)) * 0.1f;
        Vector3[] inner = [c + n, c + new Vector3(n.Y, n.X, n.Z), c + new Vector3(n.Z, n.Y, n.X)];
        var centre = Loop(m, inner);
        Assert.Equal(3, centre.Length);
        Assert.Equal(result.NewFaces[^1], FaceOf(m, inner));
        var normal = Vector3.Cross(m.Vertices[centre[1]] - m.Vertices[centre[0]], m.Vertices[centre[2]] - m.Vertices[centre[0]]);
        Assert.True(Vector3.Dot(normal, Vector3.One) > 0);
        TurnedAlike(Box, Agreed, 0.1f, 3);
    }

    [Theory]
    [InlineData(2, 3)]
    [InlineData(4, 12)]
    public void A_cube_with_every_edge_rounded_closes_8_patches(int k, int perCorner)
    {
        var cube = TestMeshes.Make(TestMeshes.CubeVertices, TestMeshes.CubeFaces);
        var result = Round(cube, [.. cube.Topology.Edges.Select(e => (e.Lo, e.Hi))], 0.2f, k);
        var m = result.Mesh!;
        Assert.Equal(6 + 12 * k + 8 * perCorner, m.LiveFaces.Count());
        Closed(result, 12 * k);
        // Every point is inside the cube and on the sphere of radius 0.2 about its corner pulled in by 0.2 on each axis.
        foreach (var v in m.LiveVertices)
        {
            var p = m.Vertices[v];
            Assert.All(new[] { p.X, p.Y, p.Z }, x => Assert.InRange(x, -1e-6f, 1 + 1e-6f));
            var centre = new Vector3(p.X < 0.5f ? 0.2f : 0.8f, p.Y < 0.5f ? 0.2f : 0.8f, p.Z < 0.5f ? 0.2f : 0.8f);
            Assert.Equal(0.2f, Vector3.Distance(p, centre), 5);
        }
    }

    [Fact]
    public void The_crate_corner_closes_with_rings_at_2_segments()
    {
        var inset = Inset();
        var result = Round(inset, OuterEdges(inset), 0.02f, 2);
        var m = result.Mesh!;
        Assert.Equal(48 + 24, m.LiveVertices.Count());
        // Each corner: a triangle at each diagonal's point between two arcs, and one through the three arc midpoints.
        Assert.Equal(50 + 12 + 8 * 3, m.LiveFaces.Count());
        Clean(m);
        Vector3 x = new(1, 0.98f, 0.98f), y = new(0.98f, 1, 0.98f), z = new(0.98f, 0.98f, 1);
        var c = new Vector3(0.98f);
        var (mz, mx, my) = (OnArc(m, x, y, c, 2)[0], OnArc(m, y, z, c, 2)[0], OnArc(m, z, x, c, 2)[0]);
        var mid = new[] { mx, my, mz }.Select(v => m.Vertices[v]).ToArray();
        var centre = Loop(m, mid);
        var n = Vector3.Cross(m.Vertices[centre[1]] - m.Vertices[centre[0]], m.Vertices[centre[2]] - m.Vertices[centre[0]]);
        Assert.True(Vector3.Dot(n, Vector3.One) > 0);
        Assert.Equal(3, Loop(m, z, m.Vertices[mx], m.Vertices[my]).Length);
        TurnedAlike(Inset, OuterEdges(inset), 0.02f, 2);
    }

    [Fact]
    public void A_panel_mouth_rounds_straight_through_its_4_edge_corners_at_3_segments()
    {
        var recessed = Recessed();
        Vector3[] mouth = [new(0.12f, 0.12f, 1), new(0.88f, 0.12f, 1), new(0.88f, 0.88f, 1), new(0.12f, 0.88f, 1)];
        var edges = mouth.Select((p, i) => Edge(recessed, p, mouth[(i + 1) % 4])).ToArray();
        var result = Round(recessed, edges, 0.01f, 3);
        var m = result.Mesh!;
        // Each corner's mitre is one arc of 2 points both strips share; no corner face.
        Assert.Equal(56 - 4 + 8 + 8, m.LiveVertices.Count());
        Assert.Equal(54 + 12, m.LiveFaces.Count());
        Clean(m);
        var (diagonal, wall) = (Id(m, 0.89f, 0.89f, 1), Id(m, 0.88f, 0.88f, 0.99f));
        Assert.False(m.Topology.TryGetEdge(diagonal, wall, out _));
        TurnedAlike(Recessed, edges, 0.01f, 3);
    }

    [Fact]
    public void Rounds_keep_the_layer_rulings_at_3_segments()
    {
        var result = Round(Layered(), Agreed, 0.1f, 3);
        var m = result.Mesh!;
        var hard = m.HardEdges.ToHashSet();
        // Top-front, hard: both rims hard. Front-right vertical, soft: both rims soft.
        Assert.Contains(Edge(m, TopIn, new(-0.5f, 0.6f, 0.2f)), hard);
        Assert.Contains(Edge(m, FrontIn, new(-0.5f, 0.5f, 0.3f)), hard);
        Assert.DoesNotContain(Edge(m, FrontIn, new(0.4f, 0, 0.3f)), hard);
        Assert.DoesNotContain(Edge(m, RightIn, new(0.5f, 0, 0.2f)), hard);
        // Only the 4 rims of the two hard edges: the lines between strips and patch are inside one surface, soft (B-38).
        Assert.Equal(4, hard.Count);
        Assert.All(hard, e => Assert.True(m.Topology.TryGetEdge(e.Lo, e.Hi, out _)));
        // Top-back, seamed: both rims, nothing else.
        Assert.Equal([Edge(m, new(-0.5f, 0.5f, -0.3f), new(0.5f, 0.5f, -0.3f)), Edge(m, new(-0.5f, 0.6f, -0.2f), new(0.4f, 0.6f, -0.2f))], m.Seams.Order());
        // Strips and patch unmapped; a strip takes its two faces' agreed values, the patch those all three agree on.
        Assert.All(result.NewFaces, f => Assert.Null(m.Uvs!.Of(f)));
        Assert.All(result.NewFaces.Skip(3).Take(3), f => Assert.Equal("#C8503C", m.Style!.Colours[f]));
        Assert.All(result.NewFaces.Skip(6).Take(3), f => Assert.False(m.Style!.Colours.ContainsKey(f)));
        Assert.All(result.NewFaces.Skip(12), f => Assert.False(m.Style!.Colours.ContainsKey(f)));
        Assert.All(result.NewFaces.Skip(12), f => Assert.Equal(["side"], m.Style!.Groups.Where(g => g.Faces.Contains(f)).Select(g => g.Name)));
        // Weights and targets lerp: a TBL arc point is a blend of TBL (7), TFL (3) and BBL (4), recovered from its position.
        foreach (var v in OnArc(m, new(-0.5f, 0.6f, -0.2f), new(-0.5f, 0.5f, -0.3f), new(-0.5f, 0.5f, -0.2f), 3))
        {
            var p = m.Vertices[v];
            double w3 = (1 + p.Z / 0.3) / 2, w4 = 1 - p.Y / 0.6, w7 = 1 - w3 - w4;
            Assert.Equal(0.01 * (8 * w7 + 4 * w3 + 5 * w4), m.Targets!.All[0].DeltaOf(v).Y, 5);
            Assert.Equal(w7 * (7 / 8.0 + 0.05) + w3 * (3 / 8.0 + 0.05) + w4 * (4 / 8.0 + 0.05), m.Weights!.Of(v).Single(i => i.Bone == 0).Weight, 5);
        }
    }

    // B-38: the lines between a round's strips and its corner faces are inside one surface, so never hard.
    [Fact]
    public void A_hard_cube_rounded_at_3_segments_is_outlined_by_its_rims_only()
    {
        var cube = TestMeshes.Make(TestMeshes.CubeVertices, TestMeshes.CubeFaces);
        (int, int)[] edges = [.. cube.Topology.Edges.Select(e => (e.Lo, e.Hi))];
        var result = Round(cube.WithShade(MeshShade.Of(ShadingMode.Smooth, edges)), edges, 0.2f, 3);
        Assert.Equal(24, result.Mesh!.HardEdges.Count); // 12 edges, 2 rims each
        NoHardLineInsideTheRound(result);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void A_corner_of_other_than_3_bevelled_edges_has_no_hard_line_inside_the_round(int k)
    {
        var inset = Inset();
        var hard = inset.WithShade(MeshShade.Of(ShadingMode.Smooth, inset.Topology.Edges.Select(e => (e.Lo, e.Hi))));
        var result = Round(hard, OuterEdges(inset), 0.02f, k);
        Assert.Contains(result.CornerVertices, _ => true);
        NoHardLineInsideTheRound(result);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void A_mitre_of_two_hard_strips_is_not_outlined_hard(int k)
    {
        var recessed = Recessed();
        Vector3[] mouth = [new(0.12f, 0.12f, 1), new(0.88f, 0.12f, 1), new(0.88f, 0.88f, 1), new(0.12f, 0.88f, 1)];
        var edges = mouth.Select((p, i) => Edge(recessed, p, mouth[(i + 1) % 4])).ToArray();
        var hard = recessed.WithShade(MeshShade.Of(ShadingMode.Smooth, recessed.Topology.Edges.Select(e => (e.Lo, e.Hi))));
        var result = Round(hard, edges, 0.01f, k);
        Assert.Equal(8, result.Mesh!.HardEdges.Count(e => result.Mesh.Topology.TryGetEdge(e.Lo, e.Hi, out var x) && x.Faces.Count(u => result.NewFaces.Contains(u.Face)) == 1)); // the rims
        NoHardLineInsideTheRound(result);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void A_mitre_at_a_3_face_corner_is_not_outlined_hard_either(int k)
    {
        var box = Box();
        var hard = box.WithShade(MeshShade.Of(ShadingMode.Smooth, box.Topology.Edges.Where(e => (e.Lo, e.Hi) != (1, 2)).Select(e => (e.Lo, e.Hi))));
        var result = Round(hard, [(2, 3), (2, 6)], 0.05f, k);
        NoHardLineInsideTheRound(result);
    }

    // B-38: a solidified strip's lips are hard, and bevelling them all leaves no hard line between two faces of the round.
    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void A_solidified_strips_rounded_lips_have_no_hard_line_inside_the_round(int k)
    {
        var faces = Enumerable.Range(0, 8).Select(i => new Face([2 * i, 2 * i + 2, 2 * i + 3, 2 * i + 1])).ToArray();
        var strip = PolygonMesh.Create(MudguardSampleTests.StripPoints(), faces).Mesh!;
        var shell = MeshSolidify.Solidify(strip, 0.03f, 1f).Mesh!.WithShade(MeshShade.Of(ShadingMode.Flat, MeshSolidify.Solidify(strip, 0.03f, 1f).Mesh!.HardEdges));
        var lips = shell.HardEdges.Select(e => (e.Lo, e.Hi)).ToArray();
        Assert.Equal(36, lips.Length);
        NoHardLineInsideTheRound(Round(shell, lips, 0.008f, k));
    }

    private static void NoHardLineInsideTheRound(EditResult result)
    {
        var m = result.Mesh!;
        var made = result.NewFaces.ToHashSet();
        Assert.All(m.HardEdges, e => Assert.Contains(m.Topology.Edges.First(x => (x.Lo, x.Hi) == e).Faces, u => !made.Contains(u.Face)));
    }

    // M-30's face masks: a strip or patch face is in a mask exactly where it would be in a group of the same faces.
    [Fact]
    public void Rounds_carry_a_face_mask_as_groups_are_carried()
    {
        var masked = Box().WithStyle(FaceStyle.None.WithGroup("g", [Front, Top]).WithFaceMask("m", "l", [Front, Top]));
        var style = Round(masked, [(2, 3), (2, 6), (1, 2)], 0.1f, 3).Mesh!.Style!;
        // Front, top and the top-front strip's 3 faces; not the patch, whose right face is unmasked.
        Assert.Equal(2 + 3, style.FacesOfMask("m", "l")!.Count);
        Assert.Equal(style.Groups.Single().Faces, style.FacesOfMask("m", "l"));

        var all = Round(Box().WithStyle(FaceStyle.None.WithFaceMask("m", "l", Enumerable.Range(0, 6))), [(2, 3), (2, 6), (1, 2)], 0.1f, 3).Mesh!;
        Assert.Equal(all.LiveFaces.Order(), all.Style!.FacesOfMask("m", "l")!);
    }

    [Fact]
    public void Rounds_are_deterministic_in_any_edge_order()
    {
        static string Bytes(EditResult r) => CarveFile.Write(Model.Empty.WithMaterial(new Material("oak")).WithSkeleton(Bones).With("m", r.Mesh!));
        Assert.Equal(Bytes(Round(Layered(), Agreed, 0.1f, 3)), Bytes(Round(Layered(), [.. Agreed.Reverse().Select(e => (e.Item2, e.Item1))], 0.1f, 3)));
        var inset = Inset();
        Assert.Equal(Bytes(Round(inset, OuterEdges(inset), 0.02f, 2)), Bytes(Round(inset, [.. OuterEdges(inset).Reverse()], 0.02f, 2)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(9)]
    [InlineData(-1)]
    public void Segments_outside_1_to_8_are_refused(int segments)
    {
        var result = MeshBevel.Bevel(Box(), Agreed, 0.1f, segments);
        Has(result.Errors, "segments", $"{segments} is not a segment count: give a whole number from 1 to 8");
    }

    [Fact]
    public void The_rovers_wheel_rounds_both_tread_rims_at_8_segments_in_under_a_second()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(dir.FullName, "samples", "rover.carve"))) dir = dir.Parent!;
        var path = Path.Combine(dir.FullName, "samples", "rover.carve");
        var wheel = CarveFile.Read(File.ReadAllText(path), dir.FullName + "/samples").Model!.Find("Wheel_FL")!;
        float Radius(int v) => new Vector2(wheel.Vertices[v].X, wheel.Vertices[v].Y).Length();
        var outer = wheel.LiveVertices.Max(Radius);
        (int, int)[] rims = [.. wheel.Topology.Edges.Where(e => Radius(e.Lo) > outer - 1e-4f && Radius(e.Hi) > outer - 1e-4f
            && wheel.Vertices[e.Lo].Z == wheel.Vertices[e.Hi].Z).Select(e => (e.Lo, e.Hi))];
        Assert.Equal(32, rims.Length);
        Round(wheel, rims, 0.03f, 8);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var result = Round(wheel, rims, 0.03f, 8);
        Assert.True(clock.Elapsed.TotalSeconds < 1, $"{clock.Elapsed.TotalSeconds:F3} s");
        Closed(result, 32 * 8);
    }

    [Fact]
    public void The_crate_corner_stacks_its_rings_at_4_segments()
    {
        var inset = Inset();
        var result = Round(inset, OuterEdges(inset), 0.02f, 4);
        // Each corner: per diagonal's point a triangle and a quad stacked in, and a centre triangle of the arc midpoints.
        Assert.Equal(48 + 24 * 3, result.Mesh!.LiveVertices.Count());
        Assert.Equal(50 + 12 * 3 + 8 * 6, result.Mesh!.LiveFaces.Count());
        Closed(result, 12 * 4);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void Rings_close_a_corner_with_face_sides_in_its_outline(int k)
    {
        // Two bevelled edges at an angle at a 4-edge mouth corner (two arcs and a face side); the pyramid's apex with one
        // bevelled edge (one arc and four face sides).
        var recessed = Recessed();
        (int, int)[] edges = [Edge(recessed, new(0.88f, 0.88f, 1), new(0.12f, 0.88f, 1)), Edge(recessed, new(0.88f, 0.88f, 1), new(0.88f, 0.88f, 0.92f))];
        Closed(Round(recessed, edges, 0.01f, k), 2 * k);
        TurnedAlike(Recessed, edges, 0.01f, k);
        Closed(Round(Pyramid(), [(0, 5)], 0.05f, k), k);
        TurnedAlike(Pyramid, [(0, 5)], 0.05f, k);
    }

    // ---- B-35 (RV-175) --------------------------------------------------------------------------------------------------

    private static float LargestAngle(PolygonMesh m) =>
        m.Topology.Edges.Max(e => MathF.Acos(Math.Clamp(Vector3.Dot(m.FaceNormal(e.Faces[0].Face), m.FaceNormal(e.Faces[1].Face)), -1, 1))) * 180 / MathF.PI;

    /// <summary>No crease beyond a round's own step of 90 / k degrees (and 5% of it), and no point outside the solid.</summary>
    [Theory]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(8)]
    public void A_corner_that_is_not_square_rounds_smoothly_inside_the_solid(int sides)
    {
        var prism = Prism([.. Enumerable.Range(0, sides).Select(i => (MathF.Cos(2 * MathF.PI * i / sides), MathF.Sin(2 * MathF.PI * i / sides)))], Vector3.UnitY);
        (int, int)[] edges = [.. prism.Topology.Edges.Select(e => (e.Lo, e.Hi))];
        var last = 90f;
        foreach (var k in new[] { 2, 3, 4, 8 })
        {
            var result = Round(prism, edges, 0.05f, k);
            var m = result.Mesh!;
            Closed(result, edges.Length * k);
            foreach (var f in prism.LiveFaces)
                Assert.True(m.LiveVertices.Max(v => Vector3.Dot(m.Vertices[v] - prism.Vertices[prism.Faces[f].Loop[0]], prism.FaceNormal(f))) < 1e-6f, $"outside faces[{f}] at {k} segments");
            var angle = LargestAngle(m);
            Assert.True(angle < last && angle <= 90f / k * 1.05f, $"{angle} degrees at {k} segments, {last} before");
            last = angle;
        }
    }

    /// <summary>The blend of a corner just off square stands by the sphere a square corner is given: no jump between the two.</summary>
    [Fact]
    public void A_corner_just_off_square_stands_by_the_square_ones_sphere()
    {
        var cube = TestMeshes.Make(TestMeshes.CubeVertices, TestMeshes.CubeFaces);
        var leant = TestMeshes.Make(TestMeshes.CubeVertices.Select(p => p + new Vector3(0.001f * p.Y, 0, 0)), TestMeshes.CubeFaces);
        (int, int)[] edges = [.. cube.Topology.Edges.Select(e => (e.Lo, e.Hi))];
        var (square, off) = (Round(cube, edges, 0.2f, 5).Mesh!, Round(leant, edges, 0.2f, 5).Mesh!);
        foreach (var v in square.LiveVertices) Assert.InRange(Vector3.Distance(square.Vertices[v], off.Vertices[v]), 0, 0.0015f);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(1e-6f)]
    [InlineData(1e-5f)]
    [InlineData(1e-4f)]
    [InlineData(1e-3f)]
    [InlineData(1e-2f)]
    public void A_flat_3_edge_vertex_rounds_flat(float raised)
    {
        var fan = PolygonMesh.Create([new(0, 0, 0), new(3, 0, 0), new(0, 3, 0), new(1, 0.8f, raised)],
            new Face[] { new([0, 1, 3]), new([1, 2, 3]), new([2, 0, 3]) }).Mesh!;
        // The outer corners are on open fans, so a base closes the triangle a unit below.
        var solid = PolygonMesh.Create([.. fan.Vertices, new(0, 0, -1), new(3, 0, -1), new(0, 3, -1)],
            [.. fan.Faces, new Face([0, 4, 5, 1]), new Face([1, 5, 6, 2]), new Face([2, 6, 4, 0]), new Face([4, 6, 5])]).Mesh!;
        foreach (var k in new[] { 2, 3, 8 })
        {
            var result = Round(solid, [(0, 3), (1, 3), (2, 3)], 0.1f, k);
            var m = result.Mesh!;
            Assert.Empty(MeshHealth.Create(m).Problems);
            // The strips and the patch at vertex 3 lie flat; the outer corners' polygons, away from it, reach down their walls.
            int[] patch = [.. result.NewFaces.Skip(3 * k).Where(f => m.Faces[f].Loop.All(v => Vector3.Distance(m.Vertices[v], solid.Vertices[3]) < 0.4f))];
            Assert.Equal(k == 2 ? 3 : k == 3 ? 7 : 48, patch.Length);
            int[] flat = [.. result.NewFaces.Take(3 * k), .. patch];
            Assert.All(flat, f => Assert.True(m.FaceNormal(f).Z > 0.99f, $"faces[{f}] {m.FaceNormal(f)}"));
            Assert.All(result.NewVertices, v => Assert.True(m.Vertices[v].Z <= raised + 1e-6f));
        }
    }

    /// <summary>The person's T-312 ruling: a concave edge takes the same arc, which adds material (a fillet).</summary>
    [Fact]
    public void A_hollow_cubes_inner_edges_fill_with_the_same_arc()
    {
        var hollow = MeshSolidify.Solidify(TestMeshes.Make(TestMeshes.CubeVertices, TestMeshes.CubeFaces), 0.1f, -1).Mesh!;
        (int, int)[] inner = [.. hollow.Topology.Edges.Where(e => e.Lo >= 8).Select(e => (e.Lo, e.Hi))];
        Assert.Equal(12, inner.Length);
        var result = Round(hollow, inner, 0.1f, 3);
        var m = result.Mesh!;
        Assert.All(m.Topology.Edges, e => Assert.Equal(2, e.Faces.Count));
        // The cavity is 0.1 to 0.9: an edge's arc is a quarter circle of radius 0.1 about the line 0.2 in from the outside.
        var c = new Vector3(0.2f, 0.2f, 0.2f);
        OnArc(m, new(0.1f, 0.2f, 0.2f), new(0.2f, 0.1f, 0.2f), c, 3);
        OnArc(m, new(0.1f, 0.2f, 0.2f), new(0.2f, 0.2f, 0.1f), c, 3);
        foreach (var v in result.NewVertices)
        {
            var p = m.Vertices[v];
            Assert.Equal(0.1f, Vector3.Distance(p, new(p.X < 0.5f ? 0.2f : 0.8f, p.Y < 0.5f ? 0.2f : 0.8f, p.Z < 0.5f ? 0.2f : 0.8f)), 5);
        }
        static double Volume(PolygonMesh m) => m.LiveFaces.Sum(f => Enumerable.Range(1, m.Faces[f].Loop.Count - 2).Sum(i =>
            Vector3.Dot(m.Vertices[m.Faces[f].Loop[0]], Vector3.Cross(m.Vertices[m.Faces[f].Loop[i]], m.Vertices[m.Faces[f].Loop[i + 1]])) / 6.0));
        Assert.Equal(1 - 0.512, Volume(hollow), 5);
        // Each edge's fillet fills 0.01 less a 3-chord quarter circle, 0.0025; its 0.6 of straight run alone is this much.
        Assert.InRange(Volume(m), Volume(hollow) + 12 * 0.6 * 0.0025, Volume(hollow) + 12 * 0.8 * 0.0025);
    }
}
