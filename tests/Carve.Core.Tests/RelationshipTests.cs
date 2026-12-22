using System.Numerics;
using System.Reflection;
using Carve.Core;
using Xunit;

namespace Carve.Core.Tests;

/// <summary>T-337: relationships stored on the model, kept by every change and by the Carve file (version 14).</summary>
[Trait("Tier", "unit")]
public sealed class RelationshipTests
{
    private static Model TwoParts() => Model.Empty.With("A", TestMeshes.Cube()).With("B", TestMeshes.Cube());

    private static Relationship Rel(string name, RelationshipKind kind, string a = "A", string? b = "B", string? axis = null, string? axes = null,
        double? at = null, double? min = null, double? tolerance = null) => Relationship.Declared(name, kind, a, b, axis, axes, at, min, tolerance);

    private static readonly Relationship[] Four =
    [
        Rel("seat", RelationshipKind.RestsOn),
        Rel("ground", RelationshipKind.RestsOn, b: null, tolerance: 0.0025),
        Rel("centre", RelationshipKind.CentredOn, axes: "xz"),
        Rel("gap", RelationshipKind.ClearOf, min: 0.01),
        Rel("pair", RelationshipKind.Symmetric, axis: "z", at: 0.1),
        Rel("self", RelationshipKind.Symmetric, b: null, axis: "x"),
    ];

    [Fact]
    public void Declared_fills_in_each_kinds_defaults()
    {
        Assert.Equal(new Relationship("s", RelationshipKind.RestsOn, "A", null, "-y", null, null, null, 0.001), Rel("s", RelationshipKind.RestsOn, b: null));
        Assert.Equal(0, Rel("c", RelationshipKind.ClearOf).Min);
        Assert.Equal(0, Rel("m", RelationshipKind.Symmetric, axis: "y").At);
        Assert.All(Four, r => Assert.Empty(Relationship.Problems(r, TwoParts())));
    }

    [Theory]
    [InlineData("rests_on on +y with no on", "axis")]
    [InlineData("rests_on axis y", "axis")]
    [InlineData("rests_on with axes", "axes")]
    [InlineData("centred_on with no on", "on")]
    [InlineData("centred_on axes xx", "axes")]
    [InlineData("centred_on axes empty", "axes")]
    [InlineData("clear_of min -1", "min")]
    [InlineData("clear_of with no b", "b")]
    [InlineData("symmetric axis -z", "axis")]
    [InlineData("tolerance 0", "tolerance")]
    [InlineData("a and b the same", "b")]
    [InlineData("unknown a", "a")]
    [InlineData("unknown on", "on")]
    public void Each_problem_names_its_argument(string what, string field)
    {
        var r = what switch
        {
            "rests_on on +y with no on" => Rel("r", RelationshipKind.RestsOn, b: null, axis: "+y"),
            "rests_on axis y" => Rel("r", RelationshipKind.RestsOn, axis: "y"),
            "rests_on with axes" => Rel("r", RelationshipKind.RestsOn, axes: "x"),
            "centred_on with no on" => Rel("r", RelationshipKind.CentredOn, b: null, axes: "x"),
            "centred_on axes xx" => Rel("r", RelationshipKind.CentredOn, axes: "xx"),
            "centred_on axes empty" => Rel("r", RelationshipKind.CentredOn, axes: ""),
            "clear_of min -1" => Rel("r", RelationshipKind.ClearOf, min: -1),
            "clear_of with no b" => Rel("r", RelationshipKind.ClearOf, b: null),
            "symmetric axis -z" => Rel("r", RelationshipKind.Symmetric, axis: "-z"),
            "tolerance 0" => Rel("r", RelationshipKind.ClearOf, tolerance: 0),
            "a and b the same" => Rel("r", RelationshipKind.ClearOf, b: "A"),
            "unknown a" => Rel("r", RelationshipKind.ClearOf, a: "Z"),
            _ => Rel("r", RelationshipKind.RestsOn, b: "Z"),
        };
        Assert.Equal([field], Relationship.Problems(r, TwoParts()).Select(p => p.Field));
    }

    [Fact]
    public void A_relationship_of_an_existing_name_is_replaced_in_place_and_one_dropped_by_name()
    {
        var model = TwoParts().WithRelationships(Four);
        var moved = Rel("centre", RelationshipKind.CentredOn, axes: "y");
        Assert.Equal([.. Four.Select(r => r.Name == "centre" ? moved : r)], model.WithRelationship(moved).Relationships);
        Assert.Equal([.. Four, Rel("new", RelationshipKind.ClearOf)], model.WithRelationship(Rel("new", RelationshipKind.ClearOf)).Relationships);
        Assert.Equal([.. Four.Where(r => r.Name != "gap")], model.WithoutRelationship("gap").Relationships);
    }

    /// <summary>Every public method that gives a changed model, driven on a model with relationships, an LOD and a collision level (T-327): each keeps them.</summary>
    [Fact]
    public void Every_model_changing_method_keeps_the_relationships_the_lods_and_the_collision_level()
    {
        Lod[] lods = [new Lod(1) { Budget = 9, Cuts = [new LodCut { Part = "B", Drop = true }] }];
        var model = TwoParts().WithRelationships(Four).WithLods(lods).WithCollisionLevel(0, out _)!;
        var skeleton = Skeleton.Create([new BoneSpec("root", null, Vector3.Zero, Quaternion.Identity)]).Skeleton!;
        var rigged = model.WithSkeleton(skeleton);
        var clip = Clip.Create("c", 1, true, [], skeleton).Clip!;
        var file = TwoParts();
        var layered = model.WithMaterial(new Material("m")).WithLayer("m", new MaterialLayer("p", new LayerMask(Faces: true)), null, null, out _)!;
        var driven = new Dictionary<string, Model?>
        {
            ["WithoutMeshes"] = model.WithoutMeshes(["B"]),
            ["Reordered"] = model.Reordered(["B", "A"]),
            ["InSlotsOf"] = model.InSlotsOf(model.Reordered(["B", "A"]), "A"),
            ["WithGenerated"] = model.WithGenerated([]),
            ["WithoutRecorded"] = model.WithoutRecorded(_ => true),
            ["WithMaterial"] = model.WithMaterial(new Material("m")),
            ["WithSkeleton"] = rigged,
            ["WithClip"] = rigged.WithClip(clip),
            ["WithClips"] = rigged.WithClips([clip]),
            ["WithoutClip"] = rigged.WithClip(clip).WithoutClip("c"),
            ["With"] = model.With("C", TestMeshes.Cube()),
            ["WithInterior"] = model.WithInterior("A", true),
            ["WithTiling"] = model.WithTiling("A", true),
            ["WithMeshFrom"] = model.WithMeshFrom(file, "B", out _),
            ["WithPart"] = model.WithPart(Part.Of("A") with { Translation = Vector3.UnitY }),
            ["WithLevel"] = model.WithLevel("A", 0),
            ["WithPartPieceFrom"] = model.WithPartPieceFrom(file, "B", out _),
            // M-30's layer edits (T-267) on a material "m" worn by nothing.
            ["WithLayer"] = layered,
            ["WithLayerMoved"] = layered.WithLayer("m", new MaterialLayer("q", new LayerMask(Faces: true)), null, null, out _)!.WithLayerMoved("m", "q", 0, out _),
            ["WithoutLayer"] = layered.WithoutLayer("m", "p", out _),
        };
        // The setters of the one keep the others.
        Assert.Equal(0, model.WithRelationships([]).WithLods([]).CollisionLevel);
        Assert.Equal(lods, model.WithRelationships([]).WithCollisionLevel(null, out _)!.Lods);
        Assert.Equal(Four, model.WithLod(new Lod(2)).WithoutLod(2, out _)!.WithLods([]).WithCollisionLevel(null, out _)!.Relationships);
        foreach (var (method, next) in driven)
        {
            Assert.True(next is not null, method);
            Assert.True(Four.SequenceEqual(next!.Relationships), method);
            Assert.True(lods.SequenceEqual(next.Lods), method);
            Assert.True(next.CollisionLevel == 0, method);
        }

        // The list covers every public method that gives a Model, but the ones that make a new model or set one of the three.
        string[] notChanges = ["PartPiece", "WithRelationship", "WithoutRelationship", "WithRelationships", "WithLod", "WithLods", "WithoutLod", "WithCollisionLevel"];
        var methods = typeof(Model).GetMethods(BindingFlags.Public | BindingFlags.Instance).Where(m => m.ReturnType == typeof(Model)).Select(m => m.Name).Distinct();
        Assert.Empty(methods.Except(driven.Keys).Except(notChanges));
    }

    [Fact]
    public void A_lost_part_keeps_its_relationship()
    {
        var model = TwoParts().WithRelationships(Four).WithoutMeshes(["A", "B"]);
        Assert.Equal(Four, model.Relationships);
        var back = CarveFile.Read(CarveFile.Write(model.With("C", TestMeshes.Cube())));
        Assert.Equal(Four, back.Model!.Relationships);
    }

    [Fact]
    public void The_file_round_trips_bit_exact_as_version_14_and_a_model_with_none_is_written_as_before()
    {
        var plain = TwoParts();
        var related = plain.WithRelationships(Four);
        var text = CarveFile.Write(related);
        Assert.Contains("\"carve\": 14,", text);
        Assert.Contains("""{"name": "ground", "kind": "rests_on", "a": "A", "axis": "-y", "tolerance": 0.0025}""", text);
        Assert.Contains("""{"name": "pair", "kind": "symmetric", "a": "A", "b": "B", "axis": "z", "at": 0.1, "tolerance": 0.001}""", text);
        var back = CarveFile.Read(text);
        Assert.Empty(back.Errors);
        Assert.Equal(14, back.Version);
        Assert.Equal(Four, back.Model!.Relationships);
        Assert.Equal(text, CarveFile.Write(back.Model));

        Assert.DoesNotContain("relationships", CarveFile.Write(plain));
        Assert.Equal(CarveFile.Write(plain), CarveFile.Write(related.WithRelationships([])));
    }

    [Theory]
    [InlineData("\"tolerance\": 0.001}", "\"tolerance\": -1}", "relationships[0].tolerance")]
    [InlineData("\"kind\": \"clear_of\"", "\"kind\": \"touching\"", "relationships[0].kind")]
    [InlineData("\"b\": \"B\"", "\"on\": \"B\"", "relationships[0].on")]
    [InlineData("\"min\": 0.01", "\"min\": \"far\"", "relationships[0].min")]
    [InlineData("\"min\": 0.01", "\"min\": 0.01, \"axes\": \"x\"", "relationships[0].axes")]
    [InlineData("\"min\": 0.01", "\"min\": 0.01, \"colour\": 1", "relationships[0].colour")]
    public void A_hand_written_file_with_a_bad_relationship_is_refused_naming_the_field(string from, string to, string field)
    {
        var text = CarveFile.Write(TwoParts().WithRelationships([Rel("gap", RelationshipKind.ClearOf, min: 0.01)]));
        Assert.Contains(from, text);
        var read = CarveFile.Read(text.Replace(from, to));
        Assert.Null(read.Model);
        Assert.Contains(field, read.Errors.Select(e => e.Element));
    }

    [Fact]
    public void Two_relationships_of_one_name_in_a_file_are_refused()
    {
        var text = CarveFile.Write(TwoParts().WithRelationships([Rel("gap", RelationshipKind.ClearOf), Rel("gap2", RelationshipKind.ClearOf)]));
        var read = CarveFile.Read(text.Replace("\"gap2\"", "\"gap\""));
        Assert.Contains("relationships[1].name", read.Errors.Select(e => e.Element));
    }
}
