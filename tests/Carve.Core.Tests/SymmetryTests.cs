using System.Numerics;
using Xunit;
using static Carve.Core.Tests.TestMeshes;

namespace Carve.Core.Tests;

/// <summary>T-212 (Sonnet): symmetric editing, MeshEdits.Move, Rotate and Scale with a MirrorPlane, and Symmetry's pairing.</summary>
[Trait("Tier", "unit")]
public class SymmetryTests
{
    private static readonly MirrorPlane X = new(0, 0);
    private static readonly MirrorPlane Y = new(1, 0);

    /// <summary>A 4-band cylinder of 8 sides: ring i (y = -0.5, -0.25, 0, 0.25, 0.5) holds vertices 8i..8i+7.</summary>
    private static PolygonMesh Barrel4()
    {
        var shape = Primitives.Cylinder(0.5f, 1, 8, 4, Vector3.Zero);
        return Make(shape.Vertices, shape.Faces).WithUvs(MeshUvs.None.WithSeams([(0, 8)], true));
    }

    private static int[] Ring(int i) => Enumerable.Range(8 * i, 8).ToArray();

    private static float Radius(PolygonMesh m, int v) => MathF.Sqrt(m.Vertices[v].X * m.Vertices[v].X + m.Vertices[v].Z * m.Vertices[v].Z);

    private static PolygonMesh Box() { var s = Primitives.Box(new Vector3(1, 1, 1), Vector3.Zero); return Make(s.Vertices, s.Faces); }

    [Fact]
    public void The_barrel_ring_1_scaled_with_y_symmetry_makes_ring_3_follow_and_ring_2_stay()
    {
        var before = Barrel4();
        var after = Ok(MeshEdits.Scale(before, Ring(1), null, null, new Vector3(1.5f, 1, 1.5f), null, false, Y));
        foreach (var v in Ring(1).Concat(Ring(3)))
        {
            Assert.Equal(0.75f, Radius(after, v), 1e-5f);
            Assert.Equal(before.Vertices[v].Y, after.Vertices[v].Y);
        }
        foreach (var v in Ring(2)) Assert.Equal(before.Vertices[v], after.Vertices[v]);
        foreach (var v in Ring(0).Concat(Ring(4))) Assert.Equal(before.Vertices[v], after.Vertices[v]);
    }

    [Fact]
    public void A_vertex_on_the_plane_keeps_its_axis_coordinate()
    {
        var before = Barrel4();
        // Move ring 2 (on the plane y = 0) up and sideways: y stays 0.
        var after = Ok(MeshEdits.Move(before, Ring(2), null, null, new Vector3(0.1f, 0.3f, 0), Y));
        foreach (var v in Ring(2))
            Assert.Equal(before.Vertices[v] + new Vector3(0.1f, 0, 0), after.Vertices[v]);
    }

    [Fact]
    public void A_tilted_rotate_on_a_symmetric_L_pair_keeps_the_pair_mirrored()
    {
        var l = LBlock();
        var offset = new Vector3(0.5f, 0, 0);
        var right = l.Vertices.Select(v => v + offset).ToArray();
        var pair = Make([.. right, .. right.Select(X.Reflect)],
            [.. l.Faces.Select(f => f.Corners.ToArray()), .. l.Faces.Select(f => f.Corners.Select(c => c + right.Length).Reverse().ToArray())]);
        var plus = Enumerable.Range(0, pair.Vertices.Count).Where(v => pair.Vertices[v].X > 0).ToArray();
        var after = Ok(MeshEdits.Rotate(pair, plus, null, null, new Vector3(1, 0.5f, 0.2f), 25, Vector3.Zero, false, X));

        for (var v = 0; v < pair.Vertices.Count; v++)
        {
            var w = Enumerable.Range(0, pair.Vertices.Count).Single(w => Vector3.Distance(pair.Vertices[w], X.Reflect(pair.Vertices[v])) < 1e-5f);
            Assert.True(Vector3.Distance(X.Reflect(after.Vertices[v]), after.Vertices[w]) < 1e-5f, $"vertex {v} and partner {w}");
        }
        // The + side took the plain rotation, so something moved.
        Assert.NotEqual(pair.Vertices[plus[0]], after.Vertices[plus[0]]);
    }

    [Fact]
    public void Listing_one_side_and_listing_both_give_equal_meshes()
    {
        var m = Barrel4();
        var one = Ok(MeshEdits.Scale(m, Ring(1), null, null, new Vector3(1.5f, 1, 1.5f), null, false, Y));
        var plus = Ok(MeshEdits.Scale(m, Ring(3), null, null, new Vector3(1.5f, 1, 1.5f), null, false, Y));
        var both = Ok(MeshEdits.Scale(m, Ring(1).Concat(Ring(3)), null, null, new Vector3(1.5f, 1, 1.5f), null, false, Y));
        Assert.Equal(one.Vertices, plus.Vertices);
        Assert.Equal(one.Vertices, both.Vertices);
    }

    [Fact]
    public void Move_with_x_symmetry_moves_the_partner_the_mirrored_way_and_reports_both()
    {
        var box = Box();
        var plusX = box.Faces[5].Corners.ToArray();
        var result = MeshEdits.Move(box, null, null, [5], new Vector3(0.2f, 0, 0), X);
        var after = Ok(result);
        Assert.Equal(8, result.MovedVertices.Count);
        foreach (var v in Enumerable.Range(0, 8))
            Assert.Equal(box.Vertices[v].X + (plusX.Contains(v) ? 0.2f : box.Vertices[v].X < 0 ? -0.2f : 0), after.Vertices[v].X, 1e-6f);
    }

    [Fact]
    public void An_unpaired_vertex_is_refused_by_id_with_every_one_named()
    {
        var result = MeshEdits.Move(Cube(), [1, 2, 0], null, null, new Vector3(0, 0.1f, 0), X);
        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, e => e.Element == "vertices[1]");
        Assert.Contains(result.Errors, e => e.Element == "vertices[2]");
        Assert.DoesNotContain(result.Errors, e => e.Element == "vertices[0]");
    }

    [Fact]
    public void An_ambiguous_pair_is_refused()
    {
        // A ninth vertex on top of vertex 1 (+x) leaves vertex 0's reflection with two candidates.
        var shape = Primitives.Box(Vector3.One, Vector3.Zero);
        var extra = Create(shape.Vertices.Append(shape.Vertices[1]), shape.Faces);
        var result = MeshEdits.Move(extra, [0], null, null, new Vector3(0, 0.1f, 0), X);
        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, e => e.Element == "vertices[0]" && e.Message.Contains("ambiguous"));

        static PolygonMesh Create(IEnumerable<Vector3> v, IEnumerable<int[]> f) => PolygonMesh.Create(v, f).Mesh ?? Make(v, f);
    }

    [Fact]
    public void No_symmetric_leaves_the_result_as_it_was()
    {
        var m = Barrel4();
        var plain = Ok(MeshEdits.Scale(m, Ring(1), null, null, new Vector3(1.5f, 1, 1.5f)));
        var named = Ok(MeshEdits.Scale(m, Ring(1), null, null, new Vector3(1.5f, 1, 1.5f), null, false, null));
        Assert.Equal(plain.Vertices, named.Vertices);
        foreach (var v in Ring(3)) Assert.Equal(m.Vertices[v], plain.Vertices[v]);
    }

    [Fact]
    public void Ids_and_layers_are_kept()
    {
        var before = Barrel4();
        var after = Ok(MeshEdits.Scale(before, Ring(1), null, null, new Vector3(1.5f, 1, 1.5f), null, false, Y));
        Assert.Equal(before.Vertices.Count, after.Vertices.Count);
        Assert.Equal(before.Faces.Count, after.Faces.Count);
        for (var f = 0; f < before.Faces.Count; f++) Assert.Equal(before.Faces[f].Corners, after.Faces[f].Corners);
        Assert.Equal(before.Uvs!.Seams, after.Uvs!.Seams);
    }

    [Fact]
    public void Transform_targets_with_symmetric_gives_the_minus_side_the_partners_delta_with_the_axis_negated()
    {
        // Ring 1 scaled with y symmetry: ring 3's deltas equal ring 1's, y negated, where ring 1 was set up so.
        var before = Barrel4().WithTargets(MorphTargets.Of([MorphTarget.Of("Bulge",
            [KeyValuePair.Create(8, new Vector3(0.1f, 0.2f, 0.3f)), KeyValuePair.Create(24, new Vector3(0.1f, -0.2f, 0.3f))])]));
        var target = Ok(MeshEdits.Scale(before, Ring(1), null, null, new Vector3(1.5f, 1, 1.5f), null, true, Y)).Targets!.All.Single();
        foreach (var (v, y) in new[] { (8, 0.2f), (24, -0.2f) })
        {
            var d = target.DeltaOf(v);
            Assert.Equal(0.15f, d.X, 1e-6f);
            Assert.Equal(y, d.Y, 1e-6f);
            Assert.Equal(0.45f, d.Z, 1e-6f);
        }
        // The same edit listing ring 3 instead gives the same result.
        Assert.Equal(target.Deltas, Ok(MeshEdits.Scale(before, Ring(3), null, null, new Vector3(1.5f, 1, 1.5f), null, true, Y)).Targets!.All.Single().Deltas);
    }

    [Fact]
    public void Transform_targets_with_symmetric_keeps_an_on_plane_vertexs_delta_axis_component()
    {
        // Vertex 18 (ring 2, k = 2) is on x = 0 at (0, 0, -0.5). Turned 30 degrees about z, its delta (0, 0.1, 0) would gain an x component
        // and leave the plane; the x component is kept (0) as the position's x is, the rest turns.
        var before = Barrel4().WithTargets(MorphTargets.Of([MorphTarget.Of("T", [KeyValuePair.Create(18, new Vector3(0, 0.1f, 0))])]));
        var after = Ok(MeshEdits.Rotate(before, Ring(2), null, null, Vector3.UnitZ, 30, Vector3.Zero, true, X));
        var delta = after.Targets!.All.Single().DeltaOf(18);
        Assert.Equal(0, after.Vertices[18].X, 1e-6f);
        Assert.Equal(0, delta.X);
        Assert.Equal(0.1f * MathF.Cos(MathF.PI / 6), delta.Y, 1e-6f);
    }

    [Fact]
    public void Transform_targets_with_symmetric_turns_the_minus_sides_delta_the_opposite_way()
    {
        // A rotation does not commute with the y reflection: ring 3 (the + side, the leader) turns +30 degrees about z, so ring 1's follower delta turns -30 degrees.
        var before = Barrel4().WithTargets(MorphTargets.Of([MorphTarget.Of("T", [KeyValuePair.Create(8, new Vector3(0.1f, 0, 0))])]));
        var d = Ok(MeshEdits.Rotate(before, Ring(1), null, null, Vector3.UnitZ, 30, Vector3.Zero, true, Y)).Targets!.All.Single().DeltaOf(8);
        Assert.Equal(0.1f * MathF.Cos(MathF.PI / 6), d.X, 1e-6f);
        Assert.Equal(-0.1f * MathF.Sin(MathF.PI / 6), d.Y, 1e-6f);
    }
}
