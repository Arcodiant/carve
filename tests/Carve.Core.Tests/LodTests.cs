using System.Numerics;
using Carve.Rover;
using Xunit;

namespace Carve.Core.Tests;

/// <summary>
/// T-327's LODs and collision level in the Core (D-2, M-12): the rule that draws an LOD worked by hand on a small tree, the
/// rover's triangles, every refusal by its field, the numbers' order, a cut whose part is gone, and the collision parts.
/// </summary>
[Trait("Tier", "unit")]
public class LodTests
{
    /// <summary>
    /// Body {0, 1} &gt; Arm {0, 1} &gt; Tip {1}; Arm_R, an instance of Arm, under Body; Post {0}, top-level; Arm_X, an instance of
    /// Arm under Post. The numbers are the levels kept; every mesh, live or kept, is its own object.
    /// </summary>
    private static readonly Model Tree = MakeTree();

    private static Model MakeTree()
    {
        var model = Model.Empty;
        Model Kept(Model m, string name, params int[] levels) =>
            levels.Aggregate(m, (now, level) => now.With(name, TestMeshes.Cube()).WithLevel(name, level)).With(name, TestMeshes.Cube());
        model = Kept(model, "Body", 0, 1);
        model = Kept(model, "Arm", 0, 1);
        model = Kept(model, "Tip", 1);
        model = Kept(model, "Post", 0);
        return model
            .WithPart(model.FindPart("Arm")! with { Parent = "Body", Translation = new(0, 2, 0) })
            .WithPart(model.FindPart("Tip")! with { Parent = "Arm", Translation = new(0, 2, 0) })
            .WithPart(new Part("Arm_R") { Parent = "Body", InstanceOf = "Arm", Translation = new(5, 0, 0) })
            .WithPart(new Part("Arm_X") { Parent = "Post", InstanceOf = "Arm" });
    }

    private static LodCut At(string part, int level) => new() { Part = part, Level = level };
    private static LodCut At(int depth, int level) => new() { Depth = depth, Level = level };
    private static LodCut Dropped(string part) => new() { Part = part, Drop = true };
    private static LodCut Dropped(int depth) => new() { Depth = depth, Drop = true };
    private static Lod One(params LodCut[] cuts) => new(1) { Cuts = cuts };

    /// <summary>What each part draws at LOD 1 under the cuts: "live", its level's number, or "-" for nothing.</summary>
    private static string Drawn(params LodCut[] cuts)
    {
        var model = Tree.WithLod(One(cuts));
        return string.Join(" ", model.Parts.Select(p =>
        {
            var mesh = model.LodMesh(p.Name, 1);
            var source = model.FindPart(p.InstanceOf ?? p.Name)!;
            return p.Name + ":" + (mesh is null ? "-" : ReferenceEquals(mesh, model.Shown(p)) ? "live" : $"{source.Levels.Single(l => ReferenceEquals(l.Mesh, mesh)).Number}");
        }));
    }

    // ---- The rule ---------------------------------------------------------------------------------------------------

    [Fact]
    public void A_part_no_cut_covers_draws_live() =>
        Assert.Equal("Body:live Arm:live Tip:live Arm_R:live Post:live Arm_X:live", Drawn());

    [Fact]
    public void A_part_cut_covers_its_subtree_and_leaves_an_instance_outside_it_live()
    {
        Assert.Equal("Body:live Arm:1 Tip:1 Arm_R:live Post:live Arm_X:live", Drawn(At("Arm", 1)));
        // Tip kept no level 0, so it is not drawn; a level past the newest kept draws the newest.
        Assert.Equal("Body:live Arm:0 Tip:- Arm_R:live Post:live Arm_X:live", Drawn(At("Arm", 0)));
        Assert.Equal("Body:1 Arm:1 Tip:1 Arm_R:1 Post:live Arm_X:live", Drawn(At("Body", 9)));
        // An instance under a cut shows its source's level, and its source outside the cut stays live.
        Assert.Equal("Body:live Arm:live Tip:live Arm_R:live Post:0 Arm_X:1", Drawn(At("Post", 1)));
        Assert.Equal("Body:live Arm:live Tip:live Arm_R:0 Post:live Arm_X:live", Drawn(At("Arm_R", 0)));
    }

    [Fact]
    public void A_depth_cut_covers_that_depth_and_deeper()
    {
        Assert.Equal("Body:0 Arm:0 Tip:- Arm_R:0 Post:0 Arm_X:0", Drawn(At(0, 0)));
        Assert.Equal("Body:live Arm:0 Tip:- Arm_R:0 Post:live Arm_X:0", Drawn(At(1, 0)));
        Assert.Equal("Body:live Arm:live Tip:1 Arm_R:live Post:live Arm_X:live", Drawn(At(2, 1)));
        Assert.Equal("Body:live Arm:live Tip:live Arm_R:live Post:live Arm_X:live", Drawn(At(3, 0)));
    }

    [Fact]
    public void A_drop_leaves_out_what_it_covers()
    {
        Assert.Equal("Body:live Arm:- Tip:- Arm_R:live Post:live Arm_X:live", Drawn(Dropped("Arm")));
        Assert.Equal("Body:live Arm:live Tip:- Arm_R:live Post:live Arm_X:live", Drawn(Dropped(2)));
    }

    [Fact]
    public void Where_cuts_overlap_the_coarsest_wins_in_either_order()
    {
        LodCut[] levels = [At("Body", 1), At("Arm", 0)];
        Assert.Equal("Body:1 Arm:0 Tip:- Arm_R:1 Post:live Arm_X:live", Drawn(levels));
        Assert.Equal(Drawn(levels), Drawn([.. levels.Reverse()]));
        // The coarser cut above wins over a finer one below it.
        Assert.Equal("Body:0 Arm:0 Tip:- Arm_R:0 Post:live Arm_X:live", Drawn(At("Body", 0), At("Arm", 1)));
        LodCut[] drop = [Dropped("Arm"), At(0, 1)];
        Assert.Equal("Body:1 Arm:- Tip:- Arm_R:1 Post:0 Arm_X:1", Drawn(drop));
        Assert.Equal(Drawn(drop), Drawn([.. drop.Reverse()]));
        Assert.Equal("Body:live Arm:- Tip:- Arm_R:live Post:live Arm_X:live", Drawn(Dropped("Arm"), At("Tip", 1)));
    }

    [Fact]
    public void CombinedAtLod_places_what_the_lod_draws()
    {
        var model = Tree.WithLod(One(Dropped("Arm"), At("Post", 0)));
        Assert.Equal(["Body", "Arm_R", "Post", "Arm_X"], model.LodOccurrences(1).Select(o => o.Part.Name));
        var all = model.CombinedAtLod(1)!;
        Assert.Equal(4 * 8, all.Vertices.Count);
        Assert.Equal(TestMeshes.Cube().Vertices[0] + new Vector3(5, 0, 0), all.Vertices[8]); // Arm_R's first vertex
        Assert.Equal(2 * 8, model.CombinedAtLod(1, "Body")!.Vertices.Count);
        Assert.Null(model.CombinedAtLod(1, "Arm"));
        Assert.Null(model.LodMesh("nobody", 1));
        Assert.Null(Tree.WithLod(One(Dropped(0))).CombinedAtLod(1));
        // LOD 0 is the live model, defined or not; no other undefined LOD is drawn.
        Assert.Same(model.Combined, model.CombinedAtLod(0));
        Assert.Same(model.Find("Arm"), model.LodMesh("Arm_R", 0));
        Assert.Equal(model.CombinedOf("Arm", null)!.Vertices, model.CombinedAtLod(0, "Arm")!.Vertices);
        Assert.Throws<ArgumentOutOfRangeException>(() => model.LodTriangles(2));
    }

    /// <summary>
    /// The rover by hand, from RoverGeometry's counts per part (Chassis, Cab, Mast, Lamp, a wheel): live 12 + 28 + 12 + 28 + 4 x 124;
    /// the wheels at level 0 are 28 each; at level 0 with the Lamp dropped, 12 + 12 + 12 + 4 x 28.
    /// </summary>
    [Fact]
    public void LodTriangles_counts_every_instance_of_the_rover()
    {
        var rover = RoverSpec.Build()
            .WithLod(new Lod(1) { Cuts = [At("Axle_F", 0), At("Axle_R", 0)] })
            .WithLod(new Lod(2) { Cuts = [At(0, 0), Dropped("Lamp")] });
        Assert.Equal(576, rover.LodTriangles(0));
        Assert.Equal(192, rover.LodTriangles(1));
        Assert.Equal(148, rover.LodTriangles(2));
        Assert.All([0, 1, 2], n => Assert.Equal(Shading.Triangles(rover.CombinedAtLod(n)!).Count, rover.LodTriangles(n)));
    }

    // ---- Refusals ---------------------------------------------------------------------------------------------------

    public static TheoryData<string, Lod> Refused => new()
    {
        { "lod", new Lod(-1) },
        { "lod", new Lod(2) }, // LOD 1 is not defined
        { "budget", new Lod(1) { Budget = 0 } },
        { "budget", new Lod(0) { Budget = -5 } },
        { "cuts", new Lod(0) { Cuts = [At("Arm", 0)] } },
        { "cuts[0]", One(new LodCut { Level = 0 }) },
        { "cuts[1]", One(At("Arm", 0), new LodCut { Part = "Arm" }) },
        { "cuts[0]", One([null!]) },
        { "cuts[0].depth", One(new LodCut { Part = "Arm", Depth = 1, Level = 0 }) },
        { "cuts[0].drop", One(new LodCut { Part = "Arm", Level = 0, Drop = true }) },
        { "cuts[0].part", One(At("", 0)) },
        { "cuts[1].part", One(At("Arm", 0), At("Leg", 0)) },
        { "cuts[0].part", One(Dropped("Leg")) },
        { "cuts[0].depth", One(At(-1, 0)) },
        { "cuts[0].level", One(At("Arm", -1)) },
    };

    [Theory]
    [MemberData(nameof(Refused))]
    public void A_bad_lod_is_refused_by_its_field(string field, Lod lod)
    {
        Assert.Equal(field, Assert.Single(Tree.LodProblems(lod)).Field);
        Assert.Null(Tree.WithLod(lod, out var problem));
        Assert.StartsWith(field + ": ", problem);
        Assert.Throws<ArgumentException>(() => Tree.WithLod(lod));
    }

    [Fact]
    public void Lods_are_contiguous_and_only_the_highest_is_removed()
    {
        var model = Tree.WithLod(One(At(0, 1))).WithLod(new Lod(2) { Cuts = [At(0, 0)] }).WithLod(new Lod(0) { Budget = 100 });
        Assert.Equal([0, 1, 2], model.Lods.Select(l => l.Number));
        // Defining one again replaces it in its place.
        var again = model.WithLod(new Lod(1) { Budget = 7 });
        Assert.Equal([0, 1, 2], again.Lods.Select(l => l.Number));
        Assert.Equal(7, again.FindLod(1)!.Budget);

        foreach (var kept in new[] { 0, 1 })
        {
            Assert.Null(model.WithoutLod(kept, out var middle));
            Assert.Equal("lod: only the highest LOD can be removed, and that is LOD 2", middle);
        }
        Assert.Null(model.WithoutLod(3, out var missing));
        Assert.Equal("lod: there is no LOD 3; the highest is LOD 2", missing);
        Assert.Null(Tree.WithoutLod(1, out var none));
        Assert.Equal("lod: the model has no LODs", none);
        for (var n = 2; n >= 0; n--) model = model.WithoutLod(n, out _)!;
        Assert.Empty(model.Lods);
    }

    [Fact]
    public void A_list_of_lods_is_held_to_the_same_rules_by_where_each_is()
    {
        static string[] Fields(params Lod[] lods) => [.. Lod.ListProblems(lods).Select(p => p.Field)];
        Assert.Empty(Fields());
        Assert.Empty(Fields(new Lod(0)));
        Assert.Empty(Fields(new Lod(1), new Lod(2)));
        Assert.Empty(Fields(new Lod(0), new Lod(1), new Lod(2)));
        Assert.Equal(["lods[0].lod"], Fields(new Lod(2)));
        Assert.Equal(["lods[1].lod"], Fields(new Lod(0), new Lod(2)));
        Assert.Equal(["lods[1].lod"], Fields(new Lod(1), new Lod(3)));
        Assert.Equal(["lods[1].lod"], Fields(new Lod(1), new Lod(1)));
        Assert.Equal(["lods[1].lod"], Fields(new Lod(1), new Lod(0)));
        Assert.Equal(["lods[1]"], Fields(new Lod(1), null!, new Lod(3)));
        Assert.Equal(["lods[1].cuts[0].level"], Fields(new Lod(1), new Lod(2) { Cuts = [At(0, -1)] }));
        Assert.StartsWith("lods[0].lod: ", Assert.Throws<ArgumentException>(() => Tree.WithLods([new Lod(2)])).Message);
        // A part that is gone is not looked up: a file may hold a cut whose part was removed after it was defined.
        Assert.Single(Tree.WithLods([One(At("Leg", 0))]).Lods);
    }

    [Fact]
    public void A_cut_keeps_the_name_of_a_part_removed_after_it_was_defined()
    {
        var gone = Tree.WithLod(One(At("Tip", 1), At("Post", 0))).WithoutMeshes(["Tip"]);
        Assert.Equal("Tip", gone.FindLod(1)!.Cuts[0].Part);
        Assert.Same(gone.LevelMesh("Post", 0), gone.LodMesh("Post", 1)); // the other cut still holds
        // Defining it again with the missing part is refused.
        Assert.Null(gone.WithLod(gone.FindLod(1)!, out var problem));
        Assert.StartsWith("cuts[0].part: no part named 'Tip'", problem);
    }

    // ---- The collision mesh -----------------------------------------------------------------------------------------

    [Fact]
    public void A_turned_and_scaled_part_s_collision_and_lod_vertices_are_placed_as_worked_by_hand()
    {
        // B-52: Arm scaled (2, 1, 1), turned a quarter about +Y and moved (0, 2, 0); the cube's corner (1, 1, 1) by hand:
        // scaled (2, 1, 1), turned (x, y, z) -> (z, y, -x) = (1, 1, -2), moved (1, 3, -2). Tip, at (0, 2, 0) in Arm's space:
        // (1, 3, 1) in Arm's space, scaled (2, 3, 1), turned (1, 3, -2), moved (1, 5, -2). Arm_R, unturned at (5, 0, 0): (6, 1, 1).
        var turned = Tree.WithPart(Tree.FindPart("Arm")! with { Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2), Scale = new(2, 1, 1) });
        static void Near(Vector3 expected, Vector3 actual) => Assert.True(Vector3.Distance(expected, actual) < 1e-5f, $"{expected} against {actual}");
        Assert.Equal(new Vector3(1, 1, 1), TestMeshes.Cube().Vertices[6]);

        var zero = turned.WithCollisionLevel(0, out _)!.CollisionParts();
        Near(new(1, 3, -2), zero.Single(p => p.Part.Name == "Arm").Mesh.Vertices[6]);
        Near(new(6, 1, 1), zero.Single(p => p.Part.Name == "Arm_R").Mesh.Vertices[6]);
        Near(new(1, 5, -2), turned.WithCollisionLevel(1, out _)!.CollisionParts().Single(p => p.Part.Name == "Tip").Mesh.Vertices[6]);

        // CombinedAtLod: every part at level 0 (Tip has none), in the order the occurrences are drawn.
        var lod = turned.WithLod(One(At(0, 0)));
        Assert.Equal(["Body", "Arm", "Arm_R", "Post", "Arm_X"], lod.LodOccurrences(1).Select(o => o.Part.Name));
        var all = lod.CombinedAtLod(1)!;
        Near(new(1, 3, -2), all.Vertices[8 + 6]);
        Near(new(6, 1, 1), all.Vertices[16 + 6]);
    }

    [Fact]
    public void CollisionParts_are_each_part_s_level_placed_in_the_model()
    {
        Assert.Null(Tree.CollisionLevel);
        Assert.Empty(Tree.CollisionParts());
        var blockout = Tree.WithCollisionLevel(0, out _)!;
        var parts = blockout.CollisionParts();
        Assert.Equal(["Body", "Arm", "Arm_R", "Post", "Arm_X"], parts.Select(p => p.Part.Name)); // Tip kept no level 0
        Assert.Same(Tree.LevelMesh("Body", 0), parts[0].Mesh);
        var corner = Tree.LevelMesh("Arm", 0)!.Vertices[0];
        Assert.Equal(corner + new Vector3(0, 2, 0), parts[1].Mesh.Vertices[0]);
        Assert.Equal(corner + new Vector3(5, 0, 0), parts[2].Mesh.Vertices[0]);
        // Arm > Tip: two moves up; at level 1 every part has one.
        var one = blockout.WithCollisionLevel(1, out _)!.CollisionParts();
        Assert.Equal(6, one.Count);
        Assert.Equal(Tree.LevelMesh("Tip", 1)!.Vertices[0] + new Vector3(0, 4, 0), one.Single(p => p.Part.Name == "Tip").Mesh.Vertices[0]);

        Assert.Null(blockout.WithCollisionLevel(null, out var problem)!.CollisionLevel);
        Assert.Null(problem);
        Assert.Null(blockout.WithCollisionLevel(-1, out problem));
        Assert.Equal("level: -1 is negative; a level number is 0 or more", problem);
    }

    [Fact]
    public void A_piece_takes_no_lods_and_no_collision_level()
    {
        var piece = Tree.WithLod(One(At("Arm", 0))).WithCollisionLevel(0, out _)!.PartPiece("Arm", out _)!;
        Assert.Empty(piece.Lods);
        Assert.Null(piece.CollisionLevel);
    }

    /// <summary>B-52 (RV-189): a morphed model (a pose's targets) keeps its LODs, collision level and relationships, so a render with targets set draws the same model.</summary>
    [Fact]
    public void A_morphed_model_keeps_its_lods_collision_level_and_relationships()
    {
        var model = Model.Of("A", TestMeshes.Cube().WithTargets(MorphTargets.Of([MorphTarget.Of("Bulk", [])])))
            .With("B", TestMeshes.Cube())
            .WithRelationships([new Relationship("gap", RelationshipKind.ClearOf, "A", "B", null, null, null, 0.01, 0.001)])
            .WithLod(new Lod(1) { Cuts = [new() { Part = "B", Drop = true }] })
            .WithCollisionLevel(1, out _)!;
        var morphed = Skinning.Morphed(model, new Dictionary<string, float> { ["Bulk"] = 1 });
        Assert.NotSame(model, morphed);
        Assert.Equal([1], morphed.Lods.Select(l => l.Number));
        Assert.Equal(1, morphed.CollisionLevel);
        Assert.Equal(["gap"], morphed.Relationships.Select(r => r.Name));
    }
}
