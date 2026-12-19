using System.Numerics;
using Carve.Core.Measuring;
using Xunit;

namespace Carve.Core.Tests;

/// <summary>
/// M-11, T-339: every relationship kind held and broken on hand-made parts, a lost part, the six on the rover, and
/// samples/rover-related.carve kept by content. Set CARVE_WRITE_RELATED_SAMPLE=1 to rewrite the sample from what this builds.
/// </summary>
[Trait("Tier", "unit")]
public sealed class RelationsTests
{
    private static PolygonMesh Box(Vector3 size, Vector3 centre) => Primitives.Build(Primitives.Box(size, centre)).Mesh!;

    private static PolygonMesh Cube(Vector3 centre) => Box(Vector3.One, centre);

    private static Relationship R(RelationshipKind kind, string a, string? b, string? axis = null, string? axes = null, double? at = null, double? min = null) =>
        Relationship.Declared("r", kind, a, b, axis, axes, at, min, null);

    private static RelationState One(Model model, Relationship r) => Relations.Evaluate(model.WithRelationships([r])).Single();

    private static Model Two(Vector3 a) => Model.Of("A", Cube(a)).With("B", Cube(Vector3.Zero));

    internal static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(dir.FullName, "samples", "rover.carve"))) dir = dir.Parent!;
        return dir.FullName;
    }

    internal static Model Sample(string file)
    {
        var path = Path.Combine(RepoRoot(), "samples", file);
        var read = CarveFile.Read(File.ReadAllText(path), Path.GetDirectoryName(path)!);
        Assert.True(read.Succeeded, string.Join("\n", read.Errors));
        return read.Model!;
    }

    /// <summary>The rover's six relationships, as T-339's spec names them.</summary>
    public static IReadOnlyList<Relationship> RoverSix =>
    [
        Relationship.Declared("cab-seat", RelationshipKind.RestsOn, "Cab", "Chassis", null, null, null, null, null),
        Relationship.Declared("mast-seat", RelationshipKind.RestsOn, "Mast", "Chassis", null, null, null, null, null),
        Relationship.Declared("wheel-down", RelationshipKind.RestsOn, "Wheel_FL", null, null, null, null, null, null),
        Relationship.Declared("cab-centre", RelationshipKind.CentredOn, "Cab", "Chassis", null, "z", null, null, null),
        Relationship.Declared("wheel-clear", RelationshipKind.ClearOf, "Wheel_FL", "Chassis", null, null, null, 0.01, null),
        Relationship.Declared("front-pair", RelationshipKind.Symmetric, "Wheel_FL", "Wheel_FR", "z", null, null, null, null),
    ];

    [Fact]
    public void Rests_on_holds_touching_and_breaks_above_into_and_not_over()
    {
        var on = One(Two(new Vector3(0, 1, 0)), R(RelationshipKind.RestsOn, "A", "B"));
        Assert.True(on.Holds, on.Message);
        Assert.Equal(0.0, on.Measured["gap"]);

        var above = One(Two(new Vector3(0, 1.05f, 0)), R(RelationshipKind.RestsOn, "A", "B"));
        Assert.False(above.Holds);
        Assert.Equal(0.05, (double)above.Measured["gap"]!, 5);
        Assert.Equal("A is 0.05 m above B along -y", above.Message);

        var into = One(Two(new Vector3(0, 0.99f, 0)), R(RelationshipKind.RestsOn, "A", "B"));
        Assert.False(into.Holds);
        Assert.Equal("A is 0.01 m into B along -y", into.Message);

        var beside = One(Two(new Vector3(3, 1, 0)), R(RelationshipKind.RestsOn, "A", "B"));
        Assert.False(beside.Holds);
        Assert.Null(beside.Measured["gap"]);
        Assert.Equal("A is not over B along -y", beside.Message);

        // Within the tolerance (1 mm) either way holds.
        Assert.True(One(Two(new Vector3(0, 1.0009f, 0)), R(RelationshipKind.RestsOn, "A", "B")).Holds);
    }

    [Fact]
    public void Rests_on_breaks_beside_and_under_though_they_touch()
    {
        // RV-162 (the filter's ruling): resting is meeting a face of B that faces against the axis, never side contact or hanging.
        var chassis = Box(new Vector3(2, 1, 2), Vector3.Zero);
        var beside = One(Model.Of("Cab", Cube(new Vector3(1.5f, 0.25f, 0))).With("Chassis", chassis), R(RelationshipKind.RestsOn, "Cab", "Chassis", "-y"));
        Assert.False(beside.Holds, beside.Message);
        var under = One(Model.Of("Cab", Cube(new Vector3(0, -1, 0))).With("Chassis", chassis), R(RelationshipKind.RestsOn, "Cab", "Chassis", "-y"));
        Assert.False(under.Holds, under.Message);
        Assert.Equal("Cab is not over Chassis along -y", under.Message);
        // Gap keeps its rule: touching now is 0.
        Assert.Equal(0f, Measure.Gap(Model.Of("Cab", Cube(new Vector3(1.5f, 0.25f, 0))).With("Chassis", chassis), "Cab", "Chassis", "-y")!.Gap, 1e-6f);
    }

    [Fact]
    public void Rests_on_the_ground_measures_the_lowest_vertex()
    {
        Assert.True(One(Model.Of("A", Cube(new Vector3(0, 0.5f, 0))), R(RelationshipKind.RestsOn, "A", null)).Holds);
        var up = One(Model.Of("A", Cube(new Vector3(0, 0.6f, 0))), R(RelationshipKind.RestsOn, "A", null));
        Assert.False(up.Holds);
        Assert.Equal("A is 0.1 m above the ground", up.Message);
    }

    [Fact]
    public void Centred_on_compares_bounds_centres_on_each_listed_axis()
    {
        var model = Model.Of("A", Box(new Vector3(0.5f), new Vector3(0.3f, 1, 0))).With("B", Cube(Vector3.Zero));
        var z = One(model, R(RelationshipKind.CentredOn, "A", "B", axes: "z"));
        Assert.True(z.Holds, z.Message);
        var xz = One(model, R(RelationshipKind.CentredOn, "A", "B", axes: "xz"));
        Assert.False(xz.Holds);
        var offset = (IReadOnlyDictionary<string, object?>)xz.Measured["offset"]!;
        Assert.Equal(0.3, (double)offset["x"]!, 5);
        Assert.Equal(0.0, offset["z"]);
        Assert.Equal("A's centre is 0.3 m along +x from B's", xz.Message);
    }

    [Fact]
    public void Clear_of_breaks_on_crossing_inside_and_under_min_and_notes_an_open_container()
    {
        var clear = One(Two(new Vector3(1.02f, 0, 0)), R(RelationshipKind.ClearOf, "A", "B", min: 0.01));
        Assert.True(clear.Holds, clear.Message);
        Assert.Equal(0.02, (double)clear.Measured["distance"]!, 5);
        Assert.Null(clear.Note);

        var close = One(Two(new Vector3(1.005f, 0, 0)), R(RelationshipKind.ClearOf, "A", "B", min: 0.01));
        Assert.False(close.Holds);
        Assert.StartsWith("A is 0.005 m from B, under min 0.01", close.Message);

        // Sunk 0.01 into a cube of the same footprint: no face pierces another, but A's bottom is inside B (the person's ruling).
        var sunk = One(Two(new Vector3(0, 0.99f, 0)), R(RelationshipKind.ClearOf, "A", "B"));
        Assert.False(sunk.Holds);
        Assert.Equal("A crosses B", sunk.Message);

        var inside = One(Model.Of("A", Box(new Vector3(0.2f), Vector3.Zero)).With("B", Box(new Vector3(2), Vector3.Zero)), R(RelationshipKind.ClearOf, "A", "B"));
        Assert.False(inside.Holds);
        Assert.Equal("A is inside B", inside.Message);

        // B open (a face deleted): containment is not tested, a note and not a break.
        var open = MeshDelete.Delete(Box(new Vector3(2), Vector3.Zero), null, [0]).Mesh!;
        var untested = One(Model.Of("A", Box(new Vector3(0.2f), Vector3.Zero)).With("B", open), R(RelationshipKind.ClearOf, "A", "B"));
        Assert.True(untested.Holds, untested.Message);
        Assert.Equal("containment not tested: B is open", untested.Note);
    }

    [Fact]
    public void Symmetric_measures_the_worst_mirrored_vertex_both_ways_and_against_itself()
    {
        var pair = Model.Of("A", Cube(new Vector3(-1, 0, 0))).With("B", Cube(new Vector3(1, 0, 0)));
        Assert.True(One(pair, R(RelationshipKind.Symmetric, "A", "B", axis: "x", at: 0)).Holds);
        var off = One(pair.With("B", Cube(new Vector3(1.01f, 0, 0))), R(RelationshipKind.Symmetric, "A", "B", axis: "x", at: 0));
        Assert.False(off.Holds);
        Assert.Equal(0.01, (double)off.Measured["worst"]!, 5);
        // Against the plane x = 0.005 the moved pair mirrors again.
        Assert.True(One(pair.With("B", Cube(new Vector3(1.01f, 0, 0))), R(RelationshipKind.Symmetric, "A", "B", axis: "x", at: 0.005)).Holds);

        // A taller B: its top and bottom corners meet none of A's mirror.
        var bigger = One(pair.With("B", Box(new Vector3(1, 1.2f, 1), new Vector3(1, 0, 0))), R(RelationshipKind.Symmetric, "A", "B", axis: "x", at: 0));
        Assert.False(bigger.Holds);
        // And the other way: A with one face extruded keeps every corner, so B's corners all meet A's mirror, but A's extruded ones meet none of B's.
        var extruded = MeshEdits.Extrude(Cube(new Vector3(-1, 0, 0)), [0], 0.1f).Mesh!;
        var more = One(pair.With("A", extruded), R(RelationshipKind.Symmetric, "A", "B", axis: "x", at: 0));
        Assert.False(more.Holds);
        Assert.Equal(0.1, (double)more.Measured["worst"]!, 5);

        Assert.True(One(Model.Of("A", Cube(Vector3.Zero)), R(RelationshipKind.Symmetric, "A", null, axis: "x", at: 0)).Holds);
        var self = One(Model.Of("A", Cube(new Vector3(0.1f, 0, 0))), R(RelationshipKind.Symmetric, "A", null, axis: "x", at: 0));
        Assert.False(self.Holds);
        Assert.Equal(0.2, (double)self.Measured["worst"]!, 5);
    }

    [Fact]
    public void A_lost_part_breaks_its_relationship()
    {
        var gone = One(Two(new Vector3(0, 1, 0)).WithoutMeshes(["B"]), R(RelationshipKind.RestsOn, "A", "B"));
        Assert.False(gone.Holds);
        Assert.Equal("part B does not exist", gone.Message);

        var empty = One(Sample("rover.carve"), R(RelationshipKind.RestsOn, "Axle_F", null));
        Assert.False(empty.Holds);
        Assert.Equal("part Axle_F has no geometry", empty.Message);
    }

    [Fact]
    public void A_name_used_twice_or_a_null_entry_is_refused_as_the_reader_refuses_it()
    {
        var model = Two(new Vector3(3, 0, 0));
        Assert.StartsWith("relationships[1].name: a relationship named 'r' comes earlier; relationship names must be unique",
            Assert.Throws<ArgumentException>(() => model.WithRelationships([R(RelationshipKind.ClearOf, "A", "B"), R(RelationshipKind.RestsOn, "A", "B")])).Message);
        Assert.StartsWith("relationships[0]: is null", Assert.Throws<ArgumentException>(() => model.WithRelationships([null!])).Message);
    }

    [Fact]
    public void States_are_kept_against_the_model_instance()
    {
        var model = Two(new Vector3(0, 1, 0)).WithRelationships([R(RelationshipKind.RestsOn, "A", "B")]);
        Assert.Same(Relations.Evaluate(model), Relations.Evaluate(model));
        Assert.Empty(Relations.Evaluate(Two(Vector3.Zero)));
    }

    [Fact]
    public void The_rovers_six_hold_and_the_sample_is_kept_by_content()
    {
        var related = Sample("rover.carve").WithRelationships(RoverSix);
        var states = Relations.Evaluate(related);
        Assert.All(states, s => Assert.True(s.Holds, $"{s.Name}: {s.Message}"));
        Assert.Equal(RoverSix.Select(r => r.Name), states.Select(s => s.Name));

        var text = CarveFile.Write(related, Path.Combine(RepoRoot(), "samples"));
        var path = Path.Combine(RepoRoot(), "samples", "rover-related.carve");
        if (Environment.GetEnvironmentVariable("CARVE_WRITE_RELATED_SAMPLE") == "1") File.WriteAllText(path, text);
        var read = CarveFile.Read(File.ReadAllText(path), Path.GetDirectoryName(path)!);
        Assert.True(read.Succeeded, string.Join("; ", read.Errors));
        Assert.Equal(text, CarveFile.Write(read.Model!, Path.GetDirectoryName(path)!));
    }
}

/// <summary>
/// T-339's budget, ruled 100 ms: re-checking 20 relationships on the stone room after an edit. Run in Release by suite core-timing
/// (RV-162, as T-159's timing figures are), on its own, and left out of core-regression's Debug run.
/// </summary>
[Trait("Tier", "regression")]
public sealed class RelationsTimingTests(ITestOutputHelper output)
{
    [Fact]
    public void Twenty_relationships_on_the_stone_room_re_check_within_100_ms()
    {
        var room = RelationsTests.Sample("stone-room.carve");
        var drawn = room.Occurrences().Select(o => o.Part.Name).Distinct().ToList();
        // Five of each kind, over neighbouring drawn parts, spread through the tree.
        var relationships = new List<Relationship>();
        for (var i = 0; i < 20; i++)
        {
            var (a, b) = (drawn[i * 5 % drawn.Count], drawn[(i * 5 + 1) % drawn.Count]);
            relationships.Add((i % 4) switch
            {
                0 => Relationship.Declared($"r{i}", RelationshipKind.RestsOn, a, b, null, null, null, null, null),
                1 => Relationship.Declared($"r{i}", RelationshipKind.CentredOn, a, b, null, "xz", null, null, null),
                2 => Relationship.Declared($"r{i}", RelationshipKind.ClearOf, a, b, null, null, null, 0.01, null),
                _ => Relationship.Declared($"r{i}", RelationshipKind.Symmetric, a, b, "x", null, null, null, null),
            });
        }
        Relations.Evaluate(room.WithRelationships(relationships)); // warm the JIT
        var times = new List<double>();
        for (var run = 0; run < 5; run++)
        {
            var edited = room.WithRelationships(relationships); // a new instance, as an edit makes: nothing kept
            var clock = System.Diagnostics.Stopwatch.StartNew();
            Assert.Equal(20, Relations.Evaluate(edited).Count);
            times.Add(clock.Elapsed.TotalMilliseconds);
        }
        times.Sort();
        output.WriteLine($"T-339 re-check, 20 relationships on the stone room: median {times[2]:F1} ms, all {string.Join(", ", times.Select(t => t.ToString("F1")))}");
        Assert.True(times[2] < 100, $"median {times[2]:F1} ms over the ruled 100 ms; ask the person before caching or narrowing");
    }

    [Theory]
    [InlineData("touching")]
    [InlineData("contained")]
    public void Rests_on_and_clear_of_between_two_dense_spheres_re_check_within_100_ms(string layout)
    {
        // RV-161: two 2,048-face UV spheres, one resting on the other at the poles; the stone room's parts are too light to show
        // the inside test's cost. RV-162: and a 0.5 m sphere inside a 2 m one, where every sample is inside the other's box.
        static PolygonMesh Sphere(float radius, Vector3 centre) => Primitives.Build(Primitives.Sphere(radius, 64, 32, centre)).Mesh!;
        var touching = layout == "touching";
        var dense = Sphere(touching ? 1 : 2, Vector3.Zero);
        Assert.Equal(2048, dense.LiveFaceCount);
        var spheres = Model.Of("A", touching ? Sphere(1, new Vector3(0, 2, 0)) : Sphere(0.5f, Vector3.Zero)).With("B", dense);
        IReadOnlyList<Relationship> relationships =
        [
            Relationship.Declared("seat", RelationshipKind.RestsOn, "A", "B", null, null, null, null, null),
            Relationship.Declared("apart", RelationshipKind.ClearOf, "A", "B", null, null, null, null, null),
        ];
        Assert.All(Relations.Evaluate(spheres.WithRelationships(relationships)), s => Assert.Equal(touching, s.Holds)); // and warm the JIT
        var times = new List<double>();
        for (var run = 0; run < 5; run++)
        {
            var edited = spheres.WithRelationships(relationships);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            Assert.Equal(2, Relations.Evaluate(edited).Count);
            times.Add(clock.Elapsed.TotalMilliseconds);
        }
        times.Sort();
        output.WriteLine($"RV-161 re-check, two 2,048-face spheres {layout}: median {times[2]:F1} ms, all {string.Join(", ", times.Select(t => t.ToString("F1")))}");
        Assert.True(times[2] < 100, $"median {times[2]:F1} ms over the ruled 100 ms; ask the person before caching or narrowing");
    }
}
