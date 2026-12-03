using System.Numerics;
using Xunit;

namespace Carve.Core.Tests;

/// <summary>T-306: <see cref="Align"/> placing a mesh by its bounds, and <see cref="PlaneCut.Section"/> measuring a cut.</summary>
[Trait("Tier", "unit")]
public class AlignSectionTests
{
    private static PolygonMesh Box(Vector3 min, Vector3 size, bool inward = false) => TestMeshes.Make(
        TestMeshes.Cube().Vertices.Select(v => min + v * size),
        TestMeshes.Cube().Faces.Select(f => inward ? f.Loop.Reverse().ToArray() : f.Loop.ToArray()));

    private static (float Min, float Max) Extent(PolygonMesh m, int axis) =>
        (m.LiveVertices.Min(v => m.Vertices[v][axis]), m.LiveVertices.Max(v => m.Vertices[v][axis]));

    [Fact]
    public void A_box_rests_on_another_to_the_float()
    {
        var table = Box(new Vector3(-0.3f, 0.1f, 0.2f), new Vector3(1.7f, 0.6f, 0.9f));
        var lamp = Box(new Vector3(0.13f, 3.37f, -0.4f), new Vector3(0.2f, 0.45f, 0.2f));
        var top = Align.Bound(table, 1, AlignSide.Max)!.Value;

        var moved = TestMeshes.Ok(Align.Place(lamp, 1, AlignSide.Min, top, out var offset));

        Assert.Equal((float)top, Extent(moved, 1).Min);
        Assert.Equal(0, offset.X);
        Assert.Equal(0, offset.Z);
        Assert.All(moved.LiveVertices, v => Assert.Equal(lamp.Vertices[v].Y + offset.Y, moved.Vertices[v].Y, 5));
    }

    [Fact]
    public void A_far_move_still_lands_to_the_float()
    {
        // RV-140: a float offset nudged by a few steps could not reach 0.7 from y = 100.
        var box = Box(new Vector3(0, 100, 0), Vector3.One);
        var moved = TestMeshes.Ok(Align.Place(box, 1, AlignSide.Min, 0.7f, out _));
        Assert.Equal(0.7f, Extent(moved, 1).Min);
        var up = TestMeshes.Ok(Align.Place(Box(Vector3.Zero, Vector3.One), 1, AlignSide.Max, 12345.678f, out _));
        Assert.Equal(12345.678f, Extent(up, 1).Max);
    }

    [Fact]
    public void Centres_on_a_value_and_honours_a_gap()
    {
        var box = Box(new Vector3(2, 0, 0), new Vector3(1, 1, 1));
        var centred = TestMeshes.Ok(Align.Place(box, 0, AlignSide.Centre, 0, out var offset));
        Assert.Equal(new Vector3(-2.5f, 0, 0), offset);
        Assert.Equal((-0.5f, 0.5f), Extent(centred, 0));

        var hung = TestMeshes.Ok(Align.Place(box, 2, AlignSide.Max, 2 + -0.25, out _));
        Assert.Equal(1.75f, Extent(hung, 2).Max);
    }

    [Fact]
    public void Already_in_place_is_no_move()
    {
        var box = Box(Vector3.Zero, Vector3.One);
        var same = Align.Place(box, 1, AlignSide.Min, 0, out var offset);
        Assert.True(same.Succeeded);
        Assert.Equal(Vector3.Zero, offset);
        Assert.Same(box, same.Mesh);
    }

    [Fact]
    public void A_unit_cube_at_half_height_is_one_closed_loop_of_area_1_and_length_4()
    {
        var r = PlaneCut.Section(TestMeshes.Cube(), new Vector3(0, 0.5f, 0), Vector3.UnitY);

        Assert.Empty(r.Errors);
        var loop = Assert.Single(r.Loops);
        Assert.True(loop.Closed);
        Assert.Equal(4, loop.Points);
        Assert.Equal(1, loop.Area!.Value, 9);
        Assert.Equal(4, loop.Length, 9);
        Assert.Equal(1, r.Area, 9);
        // Bounds along the plane's own axes, from the point given: the cube spans 0..1 on each.
        var (min, max) = r.Bounds!.Value;
        Assert.Equal(1, max.U - min.U, 9);
        Assert.Equal(1, max.V - min.V, 9);
    }

    [Fact]
    public void A_flipped_normal_gives_the_same_area()
    {
        var r = PlaneCut.Section(TestMeshes.Cube(), new Vector3(0, 0.5f, 0), -Vector3.UnitY);
        Assert.Equal(1, Assert.Single(r.Loops).Area!.Value, 9);
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(-1f)]
    public void A_plane_through_a_ledge_gives_the_solids_outline_either_way_round(float sign)
    {
        // RV-140: the L-block cut at its step (y = 1), where a face lies in the plane with walls below and above it.
        var r = PlaneCut.Section(TestMeshes.LBlock(), new Vector3(0, 1, 0), Vector3.UnitY * sign);
        var loop = Assert.Single(r.Loops);
        Assert.True(loop.Closed);
        Assert.Equal(2, loop.Area!.Value, 9);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(1f)]
    public void A_plane_through_a_face_gives_its_outline(float y)
    {
        var r = PlaneCut.Section(TestMeshes.Cube(), new Vector3(0, y, 0), Vector3.UnitY);
        var loop = Assert.Single(r.Loops);
        Assert.True(loop.Closed);
        Assert.Equal(1, loop.Area!.Value, 9);
    }

    [Fact]
    public void A_hollow_box_gives_two_loops_summing_to_the_wall_area()
    {
        var outer = Box(Vector3.Zero, new Vector3(2, 2, 2));
        var inner = Box(new Vector3(0.5f, 0.5f, 0.5f), Vector3.One, inward: true);
        var hollow = TestMeshes.Make(outer.Vertices.Concat(inner.Vertices),
            outer.Faces.Select(f => f.Loop.ToArray()).Concat(inner.Faces.Select(f => f.Loop.Select(c => c + 8).ToArray())));

        var r = PlaneCut.Section(hollow, new Vector3(0, 1, 0), Vector3.UnitY);

        Assert.Equal(2, r.Loops.Count);
        Assert.All(r.Loops, l => Assert.True(l.Closed));
        Assert.Equal([-1.0, 4.0], r.Loops.Select(l => Math.Round(l.Area!.Value, 9)).Order());
        Assert.Equal(3, r.Area, 9);
        Assert.Equal(12, r.Length, 9);
    }

    [Fact]
    public void An_open_mesh_gives_an_open_polyline_with_no_area()
    {
        // The barrel's sides without its caps, cut down its axis: two open polylines, one each side.
        var r = PlaneCut.Section(TestMeshes.Tube(), Vector3.Zero, Vector3.UnitX);

        Assert.Equal(2, r.Loops.Count);
        Assert.All(r.Loops, l => { Assert.False(l.Closed); Assert.Null(l.Area); Assert.Equal(5, l.Points); });
        Assert.Equal(0, r.Area);
    }

    [Fact]
    public void A_plane_that_misses_is_empty_and_a_zero_normal_is_refused()
    {
        var miss = PlaneCut.Section(TestMeshes.Cube(), new Vector3(0, 5, 0), Vector3.UnitY);
        Assert.Empty(miss.Errors);
        Assert.Empty(miss.Loops);
        Assert.Null(miss.Bounds);

        var bad = PlaneCut.Section(TestMeshes.Cube(), Vector3.Zero, Vector3.Zero);
        Assert.Equal("normal", Assert.Single(bad.Errors).Element);
    }
}
