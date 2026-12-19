using System.Numerics;
using Carve.Core.Measuring;
using Xunit;

namespace Carve.Core.Tests;

/// <summary>
/// Gap along an axis, gap to the ground and overlap between placed parts (T-336), each case worked by hand in its comment first.
/// </summary>
[Trait("Tier", "unit")]
public class MeasuringGapOverlapTests
{
    private const float Tol = 1e-5f;
    private static readonly float HalfDiagonal = MathF.Sqrt(0.5f);

    private static PolygonMesh Box(Vector3 size, Vector3 centre) => Primitives.Build(Primitives.Box(size, centre)).Mesh!;

    private static PolygonMesh Cube(Vector3 centre) => Box(Vector3.One, centre);

    private static Model Two(Vector3 b) => Model.Of("A", Cube(Vector3.Zero)).With("B", Cube(b));

    private static Model Turned(Model model, string name, Quaternion rotation, Vector3 at) =>
        model.WithPart(model.FindPart(name)! with { Rotation = rotation, Translation = at });

    private static Model Rover()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(dir.FullName, "samples", "rover.carve"))) dir = dir.Parent!;
        var path = Path.Combine(dir.FullName, "samples", "rover.carve");
        var read = CarveFile.Read(File.ReadAllText(path), Path.GetDirectoryName(path)!);
        Assert.True(read.Succeeded, string.Join("\n", read.Errors));
        return read.Model!;
    }

    // ---- Gap ----------------------------------------------------------------------------------------------------------

    [Fact]
    public void Two_unit_cubes_half_a_metre_apart_on_x_are_0_5_apart_along_plus_x_and_never_meet_along_minus_x_or_plus_y()
    {
        // A spans x -0.5..0.5, B 1..2: A's face x = 0.5 reaches B's x = 1 after 0.5. Along -x A moves away; along +y its shadow
        // (x -0.5..0.5) never covers B's (1..2).
        var model = Two(new Vector3(1.5f, 0, 0));
        var gap = Measure.Gap(model, "A", "B", "+x")!;
        Assert.Equal(0.5f, gap.Gap, Tol);
        Assert.Equal(0.5f, gap.A.Point.X, Tol);
        Assert.Equal(1f, gap.B.Point.X, Tol);
        Assert.Equal(("A", "B"), (gap.A.Part, gap.B.Part));
        Assert.Null(Measure.Gap(model, "A", "B", "-x"));
        Assert.Null(Measure.Gap(model, "A", "B", "+y"));
        Assert.Equal(0.5f, Measure.Gap(model, "A", "B", new Vector3(3, 0, 0))!.Gap, Tol); // a vector is normalised
    }

    [Fact]
    public void A_cube_sunk_0_01_into_a_wider_box_must_back_off_0_01()
    {
        // B is 2 x 1 x 2 at the origin (top y = 0.5); A, a unit cube at y 0.99, has its bottom at 0.49, 0.01 into B. Along -y A
        // crosses already, and must move 0.01 up (against -y) to only touch: -0.01.
        var model = Model.Of("A", Cube(new Vector3(0, 0.99f, 0))).With("B", Box(new Vector3(2, 1, 2), Vector3.Zero));
        var gap = Measure.Gap(model, "A", "B", "-y")!;
        Assert.Equal(-0.01f, gap.Gap, Tol);
        Assert.Equal(0.49f, gap.A.Point.Y, Tol);
        Assert.Equal(0.5f, gap.B.Point.Y, Tol);
        // Along +y, backing off means down through B until A's top (1.49) clears B's bottom (-0.5): -1.99, not -0.01.
        Assert.Equal(-1.99f, Measure.Gap(model, "A", "B", "+y")!.Gap, Tol);
    }

    [Fact]
    public void A_cube_sunk_0_01_into_one_of_the_same_footprint_must_back_off_0_01_though_no_surfaces_pierce()
    {
        // Same as above with B a unit cube: A's sides lie in B's sides and its bottom edges on them, so no face pair pierces;
        // A's bottom face lies 0.01 inside B, which the winding number of its centre finds. -0.01 along -y.
        var model = Model.Of("A", Cube(new Vector3(0, 0.99f, 0))).With("B", Cube(Vector3.Zero));
        Assert.Equal(-0.01f, Measure.Gap(model, "A", "B", "-y")!.Gap, Tol);

        // Overlap agrees (the person's ruling, 2026-12-17): no face pair pierces, but A's bottom lies strictly inside closed B.
        var overlap = Measure.Overlap(model, "A", "B");
        Assert.Equal(0, overlap.Crossings);
        Assert.True(overlap.Crosses);
        Assert.False(overlap.AInsideB);
        Assert.False(overlap.BInsideA);
    }

    [Fact]
    public void Two_cubes_turned_45_degrees_meet_edge_to_edge_where_no_corner_does()
    {
        // A turned 45 degrees about z: its top edge runs along z at y = sqrt(0.5). B turned 45 degrees about x at y 2: its bottom
        // edge runs along x at y = 2 - sqrt(0.5). Moving up, the edges meet at (0, sqrt 0.5, 0) after 2 - 2 sqrt(0.5) = 0.58579.
        // A corner ray from A's top edge ends (z = +-0.5) meets B's sloping bottom 0.5 higher, so corners alone give 1.08579.
        var model = Turned(Two(Vector3.Zero), "A", Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 4), Vector3.Zero);
        model = Turned(model, "B", Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI / 4), new Vector3(0, 2, 0));
        var gap = Measure.Gap(model, "A", "B", "+y")!;
        Assert.Equal(2 - 2 * HalfDiagonal, gap.Gap, Tol);
        Assert.Equal(new Vector3(0, HalfDiagonal, 0), gap.A.Point, new Tolerant());
        Assert.Equal(new Vector3(0, 2 - HalfDiagonal, 0), gap.B.Point, new Tolerant());
    }

    [Fact]
    public void Gap_to_the_ground_is_the_lowest_placed_vertex_s_height()
    {
        // A unit cube at the origin reaches y = -0.5; raised to y 2 its bottom is at 1.5.
        Assert.Equal(-0.5f, Measure.GapToGround(Two(new Vector3(3, 0, 0)), "A"), Tol);
        Assert.Equal(1.5f, Measure.GapToGround(Turned(Two(new Vector3(3, 0, 0)), "A", Quaternion.Identity, new Vector3(0, 2, 0)), "A"), Tol);
    }

    [Fact]
    public void A_bad_axis_is_refused_naming_it()
    {
        var model = Two(new Vector3(3, 0, 0));
        Assert.StartsWith("axis: 'up' is not one of +x -x +y -y +z -z", Assert.Throws<ArgumentException>(() => Measure.Gap(model, "A", "B", "up")).Message);
        Assert.StartsWith("axis: [0, 0, 0] has no direction", Assert.Throws<ArgumentException>(() => Measure.Gap(model, "A", "B", Vector3.Zero)).Message);
        Assert.StartsWith("b: 'A' is a as well", Assert.Throws<ArgumentException>(() => Measure.Overlap(model, "A", "A")).Message);
    }

    // ---- The rover ----------------------------------------------------------------------------------------------------

    [Fact]
    public void On_the_rover_the_cab_and_mast_sit_on_the_chassis_and_the_wheel_on_the_ground_touching_only()
    {
        // Cab and Mast bottoms are at y 0.8, the Chassis top at 0.8: gap 0 along -y. Wheel_FL's bottom is at y 0. Cab on Chassis
        // is coplanar contact and Wheel_FL clears the Chassis by 0.02 in z: no crossing pair either way.
        var rover = Rover();
        Assert.Equal(0f, Measure.Gap(rover, "Cab", "Chassis", "-y")!.Gap, Tol);
        Assert.Equal(0f, Measure.Gap(rover, "Mast", "Chassis", "-y")!.Gap, Tol);
        Assert.Equal(0f, Measure.GapToGround(rover, "Wheel_FL"), Tol);
        var cab = Measure.Overlap(rover, "Cab", "Chassis");
        Assert.Equal(0, cab.Crossings);
        Assert.Empty(cab.Pairs);
        Assert.Null(cab.Deepest);
        Assert.Equal(0, Measure.Overlap(rover, "Wheel_FL", "Chassis").Crossings);
        // Touching now, the Cab touches at once in either direction: the gap is the least s >= 0 at which they touch.
        Assert.Equal(0f, Measure.Gap(rover, "Cab", "Chassis", "+y")!.Gap, Tol);
    }

    [Fact]
    public void A_box_resting_inside_or_over_the_edge_of_a_slab_touches_now_so_slides_with_gap_0()
    {
        // RV-161: a unit cube on a 2x1x2 slab, inside its footprint (0.4, 1, 0.2) or overhanging its +x edge (0.9, 1, 0.2). The
        // contact is coplanar; sliding along it, every ray and edge pair is parallel, but they touch now: 0 in any direction, and
        // never a crossing (the overhang once backed off -2.4 along +x).
        foreach (var at in new[] { new Vector3(0.4f, 1, 0.2f), new Vector3(0.9f, 1, 0.2f) })
        {
            var model = Model.Of("A", Cube(at)).With("B", Box(new Vector3(2, 1, 2), Vector3.Zero));
            Assert.False(Measure.Overlap(model, "A", "B").Crosses);
            foreach (var axis in new[] { "+x", "-x", "+z", "-y" })
                Assert.Equal(0f, Measure.Gap(model, "A", "B", axis)!.Gap, Tol);
        }
    }

    // ---- Overlap ------------------------------------------------------------------------------------------------------

    [Fact]
    public void Cubes_touching_face_to_face_or_along_an_edge_do_not_cross()
    {
        // B at x 1 shares A's face x = 0.5; at (1, 1, 0) they share only the edge x = 0.5, y = 0.5.
        foreach (var at in new[] { new Vector3(1, 0, 0), new Vector3(1, 1, 0) })
        {
            var overlap = Measure.Overlap(Two(at), "A", "B");
            Assert.Equal(0, overlap.Crossings);
            Assert.False(overlap.AInsideB);
            Assert.False(overlap.BInsideA);
        }
    }

    [Fact]
    public void Offset_stacked_cubes_touch_at_a_border_point_and_do_not_cross()
    {
        // RV-161: B at (0.3, 1, 0.2) rests on A and overhangs it. B's z = -0.3 face meets A's +x face only at (0.5, 0.5, -0.3),
        // on the border of both, though each reaches 0.2 past the other's plane: contact, not crossing.
        var overlap = Measure.Overlap(Two(new Vector3(0.3f, 1, 0.2f)), "B", "A");
        Assert.Equal(0, overlap.Crossings);
        Assert.False(overlap.Crosses);
        Assert.Equal(0f, Measure.Gap(Two(new Vector3(0.3f, 1, 0.2f)), "B", "A", "-y")!.Gap, Tol);
        var clear = Relations.Evaluate(Two(new Vector3(0.3f, 1, 0.2f)).WithRelationships(
            [Relationship.Declared("r", RelationshipKind.ClearOf, "B", "A", null, null, null, null, null)])).Single();
        Assert.True(clear.Holds, clear.Message);
    }

    [Fact]
    public void A_cube_tilted_a_micro_radian_on_a_slab_does_not_cross_and_a_rod_through_a_cube_does()
    {
        // RV-162: a unit cube on a 2x1x2 slab turned 1.2e-6 rad about z dips its corners 6e-7 m, under Contact, though the
        // intersection segments lie deep inside both faces: no face pierces another's plane past Contact, so no crossing.
        var slab = Model.Of("A", Cube(Vector3.Zero)).With("B", Box(new Vector3(2, 1, 2), Vector3.Zero));
        var tilted = Turned(slab, "A", Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 1.2e-6f), new Vector3(0, 1, 0));
        Assert.False(Measure.Overlap(tilted, "A", "B").Crosses);
        var clear = Relations.Evaluate(tilted.WithRelationships(
            [Relationship.Declared("r", RelationshipKind.ClearOf, "A", "B", null, null, null, null, null)])).Single();
        Assert.True(clear.Holds, clear.Message);

        // A 0.1 x 0.1 x 3 rod through a unit cube crosses it.
        var rod = Model.Of("A", Box(new Vector3(0.1f, 0.1f, 3), Vector3.Zero)).With("B", Cube(Vector3.Zero));
        Assert.True(Measure.Overlap(rod, "A", "B").Crosses);
    }

    [Fact]
    public void A_cube_sunk_into_a_wider_box_crosses_it_0_01_deep()
    {
        // A's four sides each pierce B's top face (y 0.5) by 0.01 at their bottom; B's top reaches 0.5 or more past each side's
        // plane. Each side is two triangles but one face: 4 pairs. Not inside either way.
        var model = Model.Of("A", Cube(new Vector3(0, 0.99f, 0))).With("B", Box(new Vector3(2, 1, 2), Vector3.Zero));
        var overlap = Measure.Overlap(model, "A", "B");
        Assert.Equal(4, overlap.Crossings);
        Assert.Equal(4, overlap.Pairs.Count);
        Assert.Equal(0.01f, overlap.Deepest!.Depth, 1e-4f);
        Assert.All(overlap.Pairs, p => Assert.Equal(0.5f, p.B.Point.Y, Tol));
        Assert.False(overlap.AInsideB);
        Assert.False(overlap.BInsideA);
    }

    [Fact]
    public void A_small_cube_inside_a_closed_box_is_inside_even_resting_on_its_floor_and_untested_in_an_open_one()
    {
        // The box spans -1..1; a 0.2 cube at the centre is inside, and so is one at y -0.9, whose bottom lies on the floor.
        var small = Box(new Vector3(0.2f), Vector3.Zero);
        var box = Box(new Vector3(2), Vector3.Zero);
        foreach (var at in new[] { Vector3.Zero, new Vector3(0, -0.9f, 0) })
        {
            var overlap = Measure.Overlap(Model.Of("A", Box(new Vector3(0.2f), at)).With("B", box), "A", "B");
            Assert.Equal(0, overlap.Crossings);
            Assert.True(overlap.AInsideB);
            Assert.False(overlap.BInsideA);
            Assert.True(overlap.Crosses); // wholly inside counts as crossing, as gap's negative gap does
        }

        // A 0.1 cube at (0.6, 0, 0.6) lies within the bounds of a unit cube turned 45 degrees about y (x and z up to 0.70711) but
        // outside the cube itself (|x| + |z| up to 0.70711 there; its corners have 1.1 or more): not inside.
        var turned = Turned(Model.Of("A", Box(new Vector3(0.1f), new Vector3(0.6f, 0, 0.6f))).With("B", Cube(Vector3.Zero)),
            "B", Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 4), Vector3.Zero);
        var beside = Measure.Overlap(turned, "A", "B");
        Assert.Equal(0, beside.Crossings);
        Assert.False(beside.Crosses);
        Assert.False(beside.AInsideB);

        // One face of the box deleted: it is open, so inside is not tested (null), never false.
        var open = MeshDelete.Delete(box, null, [0]).Mesh!;
        var untested = Measure.Overlap(Model.Of("A", small).With("B", open), "A", "B");
        Assert.Equal(0, untested.Crossings);
        Assert.False(untested.Crosses); // the inside-point test is not run against an open container
        Assert.Null(untested.AInsideB);
        Assert.False(untested.BInsideA);
    }

    private sealed class Tolerant : IEqualityComparer<Vector3>
    {
        public bool Equals(Vector3 x, Vector3 y) => Vector3.Distance(x, y) <= Tol;
        public int GetHashCode(Vector3 v) => 0;
    }
}
