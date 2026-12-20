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
    private static void TurnedAlike(Func<Quaternion?, PolygonMesh> make, (int, int)[] edges, float width)
    {
        var plain = Bevel(make(null), edges, width);
        var turned = Bevel(make(Tilt), edges, width);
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
}
