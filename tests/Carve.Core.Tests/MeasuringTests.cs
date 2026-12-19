using System.Numerics;
using Carve.Core.Measuring;
using Xunit;

namespace Carve.Core.Tests;

/// <summary>
/// Measuring between placed parts (T-335): distance, clearance and the ray, each case worked by hand in its comment first.
/// </summary>
[Trait("Tier", "unit")]
public class MeasuringTests
{
    private const float Tol = 1e-5f;
    private static readonly float HalfDiagonal = MathF.Sqrt(0.5f); // a unit cube's centre to an edge, across a face

    private static PolygonMesh Cube(Vector3 centre) => Primitives.Build(Primitives.Box(Vector3.One, centre)).Mesh!;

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

    // ---- Distance -----------------------------------------------------------------------------------------------------

    [Fact]
    public void Two_unit_cubes_half_a_metre_apart_are_0_5_apart_between_their_facing_faces()
    {
        // A spans x -0.5..0.5, B (centred at x 1.5) spans 1..2: the facing faces are x = 0.5 and x = 1, 0.5 apart.
        var d = Measure.Distance(Two(new Vector3(1.5f, 0, 0)), "A", "B");
        Assert.Equal(0.5f, d.Distance, Tol);
        Assert.Equal(0.5f, d.A.Point.X, Tol);
        Assert.Equal(1f, d.B.Point.X, Tol);
        Assert.Equal(("A", "B"), (d.A.Part, d.B.Part));
        Assert.Equal(0.5f, Vector3.Distance(d.A.Point, d.B.Point), Tol);
    }

    [Fact]
    public void A_cube_turned_45_degrees_about_y_meets_an_upright_one_edge_to_face()
    {
        // B centred at x 2, turned 45 degrees about y: its vertical edges sit sqrt(0.5) from its centre, one at x 2 - 0.70711
        // = 1.29289, z 0. A's face x = 0.5 is 0.79289 away; the nearest point on A is (0.5, y, 0), between the two y's.
        var model = Turned(Two(Vector3.Zero), "B", Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 4), new Vector3(2, 0, 0));
        var d = Measure.Distance(model, "A", "B");
        Assert.Equal(1.5f - HalfDiagonal, d.Distance, Tol);
        Assert.Equal(0.5f, d.A.Point.X, Tol);
        Assert.Equal(0f, d.A.Point.Z, Tol);
        Assert.Equal(2 - HalfDiagonal, d.B.Point.X, Tol);
        Assert.Equal(0f, d.B.Point.Z, Tol);
    }

    [Fact]
    public void A_cube_standing_on_a_corner_meets_a_face_inside_it()
    {
        // B is turned so its corner (0.5, 0.5, 0.5), sqrt(0.75) = 0.86603 from its centre, points along -x, and centred at
        // (2, 0.1, 0.2): the corner is at (1.13397, 0.1, 0.2), over the inside of A's face x = 0.5, off its diagonals, so only the
        // corner-to-triangle case finds it: 0.63397 away, at (0.5, 0.1, 0.2) on A.
        var from = Vector3.Normalize(Vector3.One);
        var turn = Quaternion.CreateFromAxisAngle(Vector3.Normalize(Vector3.Cross(from, -Vector3.UnitX)), MathF.Acos(Vector3.Dot(from, -Vector3.UnitX)));
        var model = Turned(Two(Vector3.Zero), "B", turn, new Vector3(2, 0.1f, 0.2f));
        var d = Measure.Distance(model, "A", "B");
        Assert.Equal(1.5f - MathF.Sqrt(0.75f), d.Distance, Tol);
        Assert.True(Vector3.Distance(new Vector3(0.5f, 0.1f, 0.2f), d.A.Point) < Tol, $"{d.A.Point}");
        Assert.True(Vector3.Distance(new Vector3(2 - MathF.Sqrt(0.75f), 0.1f, 0.2f), d.B.Point) < Tol, $"{d.B.Point}");
    }

    [Fact]
    public void Two_turned_cubes_meet_edge_to_edge_across_a_skew_pair()
    {
        // A turned 45 degrees about x: its top edge runs along x at y 0.70711, z 0. B turned 45 degrees about z, centred at y 2:
        // its bottom edge runs along z at y 2 - 0.70711, x 0. The edges are skew and cross over (0, y, 0): 2 - 1.41421 apart.
        var model = Turned(Two(Vector3.Zero), "A", Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI / 4), Vector3.Zero);
        model = Turned(model, "B", Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 4), new Vector3(0, 2, 0));
        var d = Measure.Distance(model, "A", "B");
        Assert.Equal(2 - 2 * HalfDiagonal, d.Distance, Tol);
        Assert.True(Vector3.Distance(new Vector3(0, HalfDiagonal, 0), d.A.Point) < Tol, $"{d.A.Point}");
        Assert.True(Vector3.Distance(new Vector3(0, 2 - HalfDiagonal, 0), d.B.Point) < Tol, $"{d.B.Point}");
    }

    [Theory]
    [InlineData(0.5f)] // crossing: B spans x 0..1, through A's face x = 0.5
    [InlineData(1f)] // touching: B's face x = 0.5 lies on A's
    [InlineData(0.25f)] // crossing deeper
    public void Crossing_and_touching_cubes_are_0_apart(float x)
    {
        var d = Measure.Distance(Two(new Vector3(x, 0, 0)), "A", "B");
        Assert.Equal(0f, d.Distance);
        Assert.Equal(d.A.Point, d.B.Point);
    }

    [Fact]
    public void A_rod_through_a_cube_crosses_it_where_no_corner_or_edge_meets()
    {
        // B, 0.2 by 0.2 by 3 along z, runs through A's middle: its long edges pierce A's faces z = +-0.5 inside them. No corner
        // meets a face (B's ends are 1 beyond), and the nearest edge pair (B's at x, y 0.1 against A's at y 0.5) is 0.4 apart.
        var model = Model.Of("A", Cube(Vector3.Zero)).With("B", Primitives.Build(Primitives.Box(new Vector3(0.2f, 0.2f, 3), Vector3.Zero)).Mesh!);
        var d = Measure.Distance(model, "A", "B");
        Assert.Equal(0f, d.Distance);
        Assert.Equal(0.5f, MathF.Abs(d.A.Point.Z), Tol);
    }

    [Fact]
    public void A_part_under_a_turned_and_scaled_parent_is_measured_where_it_is_placed()
    {
        // P, an empty, turns 90 degrees about y and scales by 2. C, a unit cube at (1, 0, 0) in P's space, lands at
        // (1, 0, 0) * 2 = (2, 0, 0), turned to (0, 0, -2), 2 m across: z -3..-1. D, a unit cube at z -5, spans -5.5..-4.5.
        // So the gap is 4.5 - 3 = 1.5 (placed at rest, C would span z -0.5..0.5, 4 away).
        var model = Model.Of("D", Cube(new Vector3(0, 0, -5))).With("C", Cube(Vector3.Zero));
        model = model.WithPart(new Part("P") { Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2), Scale = new Vector3(2) });
        model = model.WithPart(model.FindPart("C")! with { Parent = "P", Translation = new Vector3(1, 0, 0) });
        var d = Measure.Distance(model, "C", "D");
        Assert.Equal(1.5f, d.Distance, Tol);
        Assert.Equal(-3f, d.A.Point.Z, Tol);
        Assert.Equal(-4.5f, d.B.Point.Z, Tol);
    }

    // ---- The rover ----------------------------------------------------------------------------------------------------

    [Fact]
    public void The_rover_s_front_left_wheel_clears_the_chassis_by_0_02()
    {
        // The wheel's inner face is at z 0.62, the chassis side at z 0.6.
        var rover = Rover();
        var d = Measure.Distance(rover, "Wheel_FL", "Chassis");
        Assert.Equal(0.02f, d.Distance, Tol);
        Assert.Equal(0.62f, d.A.Point.Z, Tol);
        Assert.Equal(0.6f, d.B.Point.Z, Tol);

        var c = Measure.Clearance(rover, "Wheel_FL");
        Assert.NotNull(c);
        Assert.Equal("Chassis", c.B.Part);
        Assert.Equal(0.02f, c.Distance, Tol);
    }

    [Fact]
    public void A_ray_down_through_the_rover_meets_the_cab_top_then_the_chassis()
    {
        // From (0.5, 2, 0) along -y: the Cab's top is at y 1.4 (0.6 away); the Chassis's top at y 0.8 (1.2 away).
        var rover = Rover();
        var hits = Measure.Ray(rover, new Vector3(0.5f, 2, 0), new Vector3(0, -3, 0), 10);
        Assert.Equal("Cab", hits[0].Part);
        Assert.Equal(0.6f, hits[0].Distance, Tol);
        Assert.True(hits[0].Front);
        Assert.Equal(1.4f, hits[0].Point.Y, Tol);
        Assert.Contains(hits, h => h.Part == "Chassis");
        Assert.True(hits.Select(h => h.Distance).SequenceEqual(hits.Select(h => h.Distance).Order()));

        var past = Measure.Ray(rover, new Vector3(0.5f, 2, 0), -Vector3.UnitY, 10, ["Cab"]);
        Assert.Equal("Chassis", past[0].Part);
        Assert.Equal(1.2f, past[0].Distance, Tol);
        Assert.DoesNotContain(past, h => h.Part == "Cab");
    }

    // ---- Ray ----------------------------------------------------------------------------------------------------------

    [Fact]
    public void A_ray_through_a_cube_meets_the_front_of_its_top_and_the_back_of_its_bottom_once_each()
    {
        // From (0, 5, 0) down: the top y 0.5 at 4.5, front side, normal +y; the bottom y -0.5 at 5.5, its back, normal -y. The
        // ray passes the centre, on each quad's diagonal, so each face would be met by both its triangles.
        var hits = Measure.Ray(Model.Of("A", Cube(Vector3.Zero)), new Vector3(0, 5, 0), -Vector3.UnitY, 100);
        Assert.Equal(2, hits.Count);
        Assert.Equal((4.5f, true), (hits[0].Distance, hits[0].Front));
        Assert.True(Vector3.Distance(Vector3.UnitY, hits[0].Normal) < Tol);
        Assert.Equal((5.5f, false), (hits[1].Distance, hits[1].Front));
        Assert.True(Vector3.Distance(-Vector3.UnitY, hits[1].Normal) < Tol);
        Assert.Equal("A", hits[0].Mesh);

        Assert.Single(Measure.Ray(Model.Of("A", Cube(Vector3.Zero)), new Vector3(0, 5, 0), -Vector3.UnitY, 5));
    }

    [Fact]
    public void An_instance_is_its_source_placed_where_it_is()
    {
        // The rover's Wheel_FR is an instance of Wheel_FL at z -0.72: a ray along +z from z -5 meets it, naming the source mesh.
        var hits = Measure.Ray(Rover(), new Vector3(0.7f, 0.4f, -5), Vector3.UnitZ, 10);
        Assert.Equal(("Wheel_FR", "Wheel_FL"), (hits[0].Part, hits[0].Mesh));
    }

    // ---- Clearance ----------------------------------------------------------------------------------------------------

    [Fact]
    public void Clearance_names_the_nearest_part_first_in_part_order_on_a_tie()
    {
        // B and C are both 0.5 from A, on either side; B comes first. D, 3 away, is not the nearest.
        var model = Two(new Vector3(1.5f, 0, 0)).With("C", Cube(new Vector3(-1.5f, 0, 0))).With("D", Cube(new Vector3(0, 4, 0)));
        var c = Measure.Clearance(model, "A")!;
        Assert.Equal(("B", 0.5f), (c.B.Part, c.Distance));
        Assert.Equal("A", c.A.Part);
        Assert.Equal(("A", 0.5f), (Measure.Clearance(model, "B")!.B.Part, Measure.Clearance(model, "B")!.Distance));
    }

    [Fact]
    public void A_model_with_one_part_has_no_clearance()
    {
        Assert.Null(Measure.Clearance(Model.Of("A", Cube(Vector3.Zero)), "A"));
        // An empty beside it is no neighbour either.
        Assert.Null(Measure.Clearance(Model.Of("A", Cube(Vector3.Zero)).WithPart(new Part("E")), "A"));
    }

    // ---- Errors -------------------------------------------------------------------------------------------------------

    [Fact]
    public void Every_refusal_names_its_argument()
    {
        var model = Two(new Vector3(3, 0, 0)).WithPart(new Part("Axle_F"));
        Assert.StartsWith("a: no part named 'Q'; the parts are", Refusal(() => Measure.Distance(model, "Q", "B")));
        Assert.StartsWith("b: no part named 'Q'", Refusal(() => Measure.Distance(model, "A", "Q")));
        Assert.Equal("b: 'A' is a as well; a distance is between two different parts", Refusal(() => Measure.Distance(model, "A", "A")));
        Assert.Equal("a: part Axle_F has no geometry", Refusal(() => Measure.Distance(model, "Axle_F", "A")));
        Assert.Equal("b: part Axle_F has no geometry", Refusal(() => Measure.Distance(model, "A", "Axle_F")));
        Assert.Equal("a: part Axle_F has no geometry", Refusal(() => Measure.Clearance(model, "Axle_F")));
        Assert.StartsWith("a: no part named 'Q'", Refusal(() => Measure.Clearance(model, "Q")));
        Assert.StartsWith("ignore: no part named 'Q'", Refusal(() => Measure.Ray(model, Vector3.Zero, Vector3.UnitX, 1, ["Q"])));
        Assert.Equal("direction: [0, 0, 0] has no direction; give a vector that is not zero", Refusal(() => Measure.Ray(model, Vector3.Zero, Vector3.Zero, 1)));
        Assert.Equal("reach: 0 is not above 0", Refusal(() => Measure.Ray(model, Vector3.Zero, Vector3.UnitX, 0)));
        Assert.StartsWith("origin: ", Refusal(() => Measure.Ray(model, new Vector3(float.NaN), Vector3.UnitX, 1)));
    }

    private static string Refusal(Action call) => Assert.Throws<ArgumentException>(call).Message.Split(" (Parameter")[0];
}
