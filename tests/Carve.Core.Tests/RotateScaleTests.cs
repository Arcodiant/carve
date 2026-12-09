using System.Numerics;
using Xunit;
using static Carve.Core.Tests.TestMeshes;

namespace Carve.Core.Tests;

/// <summary>T-210 (Opus 5.5): MeshEdits.Rotate and MeshEdits.Scale, by hand on the cube and the L-block.</summary>
[Trait("Tier", "unit")]
public class RotateScaleTests
{
    private static readonly Vector3 Y = Vector3.UnitY;
    private static readonly Vector3 Z = Vector3.UnitZ;

    private static MeshError Refused(EditResult result) => Assert.Single(Problems(result));

    private static IReadOnlyList<MeshError> Problems(EditResult result)
    {
        Assert.False(result.Succeeded);
        return result.Errors;
    }

    private static void Near(Vector3 expected, Vector3 actual, float tolerance = 1e-6f) =>
        Assert.True(Vector3.Distance(expected, actual) <= tolerance, $"expected {expected}, got {actual}");

    [Fact]
    public void A_quarter_turn_about_z_is_exact_bit_for_bit()
    {
        var after = Ok(MeshEdits.Rotate(Cube(), null, null, AllCubeFaces, Z, 90, Vector3.Zero));
        // (1, 0, 0) lands on (0, 1, 0); every corner lands on (-y, x, z) with no rounding at all.
        Assert.Equal(BitConverter.SingleToInt32Bits(0f), BitConverter.SingleToInt32Bits(after.Vertices[1].X));
        Assert.Equal(BitConverter.SingleToInt32Bits(1f), BitConverter.SingleToInt32Bits(after.Vertices[1].Y));
        for (var v = 0; v < 8; v++)
            Assert.Equal(new Vector3(-CubeVertices[v].Y, CubeVertices[v].X, CubeVertices[v].Z), after.Vertices[v]);
    }

    [Theory]
    [InlineData(180)]
    [InlineData(-90)]
    [InlineData(450)]
    [InlineData(-270)]
    public void Every_multiple_of_90_about_an_axis_letter_is_exact(double angle)
    {
        var after = Ok(MeshEdits.Rotate(Cube(), null, null, AllCubeFaces, Vector3.UnitX, angle, Vector3.Zero));
        var (c, s) = (((int)(angle % 360 / 90) + 4) % 4) switch { 0 => (1, 0), 1 => (0, 1), 2 => (-1, 0), _ => (0, -1) };
        for (var v = 0; v < 8; v++)
        {
            var p = CubeVertices[v];
            Assert.Equal(new Vector3(p.X, c * p.Y - s * p.Z, s * p.Y + c * p.Z), after.Vertices[v]);
        }
    }

    [Fact]
    public void The_default_pivot_is_the_centre_of_the_bounds_of_what_moves()
    {
        // The top face's centre is (0.5, 1, 0.5): a quarter turn about y carries each corner to the next, exactly.
        var result = MeshEdits.Rotate(Cube(), null, null, [3], Y, 90);
        var after = Ok(result);
        Assert.Equal([2, 3, 6, 7], result.MovedVertices);
        Assert.Equal(CubeVertices[7], after.Vertices[3]);
        Assert.Equal(CubeVertices[6], after.Vertices[7]);
        Assert.Equal(CubeVertices[2], after.Vertices[6]);
        Assert.Equal(CubeVertices[3], after.Vertices[2]);
        for (var v = 0; v < 8; v++)
            if (v is not (2 or 3 or 6 or 7)) Assert.Equal(CubeVertices[v], after.Vertices[v]);
    }

    [Fact]
    public void The_worked_example_turns_the_top_45_degrees_about_its_centre()
    {
        var after = Ok(MeshEdits.Rotate(Cube(), null, null, [3], Y, 45));
        var h = MathF.Sqrt(0.5f);
        // Seen from +y the corner (0, 0) of the top goes counter-clockwise, to -x of the centre.
        Near(new Vector3(0.5f - h, 1, 0.5f), after.Vertices[3]);
        Near(new Vector3(0.5f, 1, 0.5f - h), after.Vertices[2]);
        Near(new Vector3(0.5f + h, 1, 0.5f), after.Vertices[6]);
        Near(new Vector3(0.5f, 1, 0.5f + h), after.Vertices[7]);
    }

    [Fact]
    public void The_L_block_turned_30_degrees_about_a_slanted_axis_matches_the_matrix_and_keeps_its_shape()
    {
        var block = LBlock();
        var all = Enumerable.Range(0, block.Faces.Count).ToArray();
        var axis = new Vector3(1, 1, 0);
        var after = Ok(MeshEdits.Rotate(block, null, null, all, axis, 30));
        // The bounds of the L-block are (0,0,0)..(2,2,1).
        var pivot = new Vector3(1, 1, 0.5f);
        var turn = Matrix4x4.CreateFromAxisAngle(Vector3.Normalize(axis), MathF.PI / 6);
        for (var v = 0; v < block.Vertices.Count; v++)
            Near(pivot + Vector3.Transform(block.Vertices[v] - pivot, turn), after.Vertices[v], 1e-5f);
        // Concave: the reflex corner 3 keeps its distance to every other corner.
        for (var v = 0; v < block.Vertices.Count; v++)
            Assert.Equal(Vector3.Distance(block.Vertices[3], block.Vertices[v]), Vector3.Distance(after.Vertices[3], after.Vertices[v]), 1e-5f);
        Assert.Equal(block.Faces, after.Faces);
    }

    [Fact]
    public void Turning_by_theta_then_minus_theta_comes_back()
    {
        var block = LBlock();
        var pivot = new Vector3(0.3f, -0.2f, 0.7f);
        var there = Ok(MeshEdits.Rotate(block, Enumerable.Range(0, 12), null, null, new Vector3(1, 1, 0), 30, pivot));
        var back = Ok(MeshEdits.Rotate(there, Enumerable.Range(0, 12), null, null, new Vector3(1, 1, 0), -30, pivot));
        for (var v = 0; v < 12; v++) Near(block.Vertices[v], back.Vertices[v]);
    }

    [Fact]
    public void Scaling_the_cube_by_2_1_1_about_the_origin_doubles_x()
    {
        var after = Ok(MeshEdits.Scale(Cube(), null, null, AllCubeFaces, new Vector3(2, 1, 1), Vector3.Zero));
        for (var v = 0; v < 8; v++)
            Assert.Equal(CubeVertices[v] with { X = 2 * CubeVertices[v].X }, after.Vertices[v]);
    }

    [Fact]
    public void Scale_takes_the_default_pivot_and_the_union_once()
    {
        // The top face and its edge [3, 2] again: the centre (0.5, 1, 0.5), so the top grows in x and z, not y.
        var result = MeshEdits.Scale(Cube(), [6], [(3, 2)], [3], new Vector3(2));
        var after = Ok(result);
        Assert.Equal([2, 3, 6, 7], result.MovedVertices);
        Assert.Equal(new Vector3(-0.5f, 1, -0.5f), after.Vertices[3]);
        Assert.Equal(new Vector3(1.5f, 1, 1.5f), after.Vertices[6]);
    }

    [Fact]
    public void Scaling_then_scaling_back_comes_back()
    {
        var block = LBlock();
        var by = new Vector3(3, 0.7f, 1.3f);
        var there = Ok(MeshEdits.Scale(block, Enumerable.Range(0, 12), null, null, by, new Vector3(0.4f, 0.1f, -2)));
        var back = Ok(MeshEdits.Scale(there, Enumerable.Range(0, 12), null, null, Vector3.One / by, new Vector3(0.4f, 0.1f, -2)));
        for (var v = 0; v < 12; v++) Near(block.Vertices[v], back.Vertices[v]);
    }

    private static PolygonMesh Targeted() => SeamedBarrel().WithTargets(MorphTargets.Of(
        [MorphTarget.Of("Bulge", [KeyValuePair.Create(0, new Vector3(1, 0, 0)), KeyValuePair.Create(1, new Vector3(0, 0.5f, 0))])]));

    [Fact]
    public void Ids_and_every_layer_are_kept_and_target_deltas_are_kept_by_default()
    {
        var before = Targeted();
        var all = Enumerable.Range(0, before.Faces.Count).ToArray();
        foreach (var after in new[]
                 {
                     Ok(MeshEdits.Rotate(before, null, null, all, Z, 90, Vector3.Zero)),
                     Ok(MeshEdits.Scale(before, null, null, all, new Vector3(2, 3, 4), Vector3.Zero)),
                 })
        {
            Assert.Equal(before.Vertices.Count, after.Vertices.Count);
            Assert.Equal(before.Faces, after.Faces);
            Assert.Equal(before.Uvs!.Seams, after.Uvs!.Seams);
            Assert.Equal(before.Targets!.All.Single().Deltas, after.Targets!.All.Single().Deltas);
        }
    }

    [Fact]
    public void Transform_targets_turns_and_scales_the_moved_vertices_deltas()
    {
        var before = Cube().WithTargets(MorphTargets.Of(
            [MorphTarget.Of("Bulge", [KeyValuePair.Create(6, new Vector3(1, 0, 0)), KeyValuePair.Create(0, new Vector3(0, 0.5f, 0))])]));
        // The top face's corner 6 moves and vertex 0 does not.
        var turned = Ok(MeshEdits.Rotate(before, null, null, [3], Y, 90, transformTargets: true)).Targets!.All.Single();
        Assert.Equal(new Vector3(0, 0, -1), turned.DeltaOf(6));
        Assert.Equal(new Vector3(0, 0.5f, 0), turned.DeltaOf(0));

        var scaled = Ok(MeshEdits.Scale(before, null, null, [3], new Vector3(3, 2, 1), transformTargets: true)).Targets!.All.Single();
        Assert.Equal(new Vector3(3, 0, 0), scaled.DeltaOf(6));
        Assert.Equal(new Vector3(0, 0.5f, 0), scaled.DeltaOf(0));

        // Without the option, the same calls keep both.
        Assert.Equal(new Vector3(1, 0, 0), Ok(MeshEdits.Rotate(before, null, null, [3], Y, 90)).Targets!.All.Single().DeltaOf(6));
        Assert.Equal(new Vector3(1, 0, 0), Ok(MeshEdits.Scale(before, null, null, [3], new Vector3(3, 2, 1))).Targets!.All.Single().DeltaOf(6));
    }

    [Fact]
    public void A_fold_is_refused_as_move_refuses_it()
    {
        // Corner 6 alone carried to x = -1, past the far side, as move's [-2, 0, 0] carries it: a bow-tie.
        Assert.False(MeshEdits.Rotate(Cube(), [6], null, null, Z, 180, new Vector3(0, 1, 1)).Succeeded);
        Assert.False(MeshEdits.Scale(Cube(), [6], null, null, new Vector3(3, 1, 1), new Vector3(2, 1, 1)).Succeeded);
        // The whole +x face carried the same way is not.
        Ok(MeshEdits.Scale(Cube(), null, null, [5], new Vector3(3, 1, 1), new Vector3(2, 1, 1)));
    }

    [Fact]
    public void Refuses_nothing_listed_an_unknown_id_and_a_pair_that_is_not_an_edge()
    {
        Assert.Equal("nothing to rotate: list at least one vertex, edge or face, or give vertices {\"where\": \"all\"} for the whole mesh", Refused(MeshEdits.Rotate(Cube(), [], null, null, Z, 30)).Message);
        Assert.Equal("nothing to scale: list at least one vertex, edge or face, or give vertices {\"where\": \"all\"} for the whole mesh", Refused(MeshEdits.Scale(Cube(), null, null, [], new Vector3(2))).Message);
        Assert.Equal(["vertices[8]", "edges[0-2]", "faces[6]"],
            Problems(MeshEdits.Rotate(Cube(), [8], [(0, 2)], [1, 6], Z, 30)).Select(e => e.Element));
        Assert.Equal(["vertices[8]", "edges[0-2]", "faces[6]"],
            Problems(MeshEdits.Scale(Cube(), [8], [(0, 2)], [1, 6], new Vector3(2))).Select(e => e.Element));
    }

    [Theory]
    [InlineData(0f, 0f, 0f, "the axis is zero: it has no direction")]
    [InlineData(float.NaN, 0f, 1f, "the axis is not finite")]
    [InlineData(0f, float.PositiveInfinity, 0f, "the axis is not finite")]
    public void Refuses_a_zero_or_non_finite_axis(float x, float y, float z, string message)
    {
        var error = Refused(MeshEdits.Rotate(Cube(), [0], null, null, new Vector3(x, y, z), 30));
        Assert.Equal(("axis", message), (error.Element, error.Message));
    }

    [Theory]
    [InlineData(double.NaN, "the angle is not finite")]
    [InlineData(double.NegativeInfinity, "the angle is not finite")]
    [InlineData(0d, "the angle 0 is a whole number of turns: nothing would change")]
    [InlineData(360d, "the angle 360 is a whole number of turns: nothing would change")]
    [InlineData(-720d, "the angle -720 is a whole number of turns: nothing would change")]
    public void Refuses_an_angle_that_is_not_finite_or_a_whole_number_of_turns(double angle, string message)
    {
        var error = Refused(MeshEdits.Rotate(Cube(), [0], null, null, Z, angle));
        Assert.Equal(("angle", message), (error.Element, error.Message));
    }

    [Fact]
    public void Refuses_a_turn_or_a_scale_that_moves_no_vertex()
    {
        // One vertex about its own position, the default pivot.
        Assert.Equal("angle", Refused(MeshEdits.Rotate(Cube(), [6], null, null, Z, 30)).Element);
        Assert.Equal("by", Refused(MeshEdits.Scale(Cube(), [6], null, null, new Vector3(2))).Element);
    }

    [Fact]
    public void Refuses_every_factor_1_and_a_factor_of_0_or_less_naming_mirror()
    {
        Assert.Equal(("by", "every factor is 1: nothing would change"), Pair(Refused(MeshEdits.Scale(Cube(), [0], null, null, Vector3.One))));
        var errors = Problems(MeshEdits.Scale(Cube(), [0], null, null, new Vector3(-1, 0, float.NaN)));
        Assert.Equal(["by[0]", "by[1]", "by[2]"], errors.Select(e => e.Element));
        Assert.Equal("the x factor -1 is not above 0: scale takes factors above 0 only; to flip, use mirror", errors[0].Message);
        Assert.Contains("use mirror", errors[1].Message);
        Assert.Equal("the z factor is not finite", errors[2].Message);
    }

    [Fact]
    public void Refuses_a_non_finite_pivot()
    {
        var pivot = new Vector3(0, float.NaN, 0);
        Assert.Equal(("pivot", "the pivot is not finite"), Pair(Refused(MeshEdits.Rotate(Cube(), [0], null, null, Z, 30, pivot))));
        Assert.Equal(("pivot", "the pivot is not finite"), Pair(Refused(MeshEdits.Scale(Cube(), [0], null, null, new Vector3(2), pivot))));
    }

    [Fact]
    public void Leaves_the_given_mesh_as_it_was()
    {
        var cube = Cube();
        Ok(MeshEdits.Rotate(cube, null, null, [1], Z, 30));
        Ok(MeshEdits.Scale(cube, null, null, [1], new Vector3(2)));
        Assert.Equal(CubeVertices, cube.Vertices);
    }

    private static (string, string) Pair(MeshError e) => (e.Element, e.Message);
}
