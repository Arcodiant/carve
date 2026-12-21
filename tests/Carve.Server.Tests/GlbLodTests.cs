using System.Numerics;
using System.Security.Cryptography;
using Carve.Core;
using Carve.Core.Tests;
using Carve.Rover;
using Model = Carve.Core.Model;

namespace Carve.Server.Tests;

/// <summary>T-330: the LOD chain as planned and written: the nodes, their names, truncation, and a model with no LODs written as before.</summary>
[Trait("Tier", "unit")]
public class GlbLodTests
{
    private static GlbParts.Layout Plan(Model model, string name, bool scene = false)
    {
        var layout = GlbParts.Plan(model, name, out var refusal, scene);
        Assert.True(layout is not null, refusal);
        return layout!;
    }

    private static string Hash(Model model, bool scene) => Convert.ToHexString(SHA256.HashData(GlbParts.Write(model, Plan(model, "rover", scene))));

    // Taken on 78c71bf8, before T-330's export change; the offset wheel gets a glTF mesh of its own.
    [Theory]
    [InlineData(false, "01FAB70CEE2F87CEA850D62951C42B7103B8CB36FDC70EF286")]
    [InlineData(true, "4C16C0E871BC7C3BD6DB2CAC50802B3E887854BDC8525E353D")]
    public void A_tree_with_no_LOD_1_is_written_byte_for_byte_as_before(bool scene, string hash)
    {
        var rover = RoverSpec.Build();
        rover = rover.WithPart(rover.FindPart("Wheel_RL")! with { UvOffset = new Vector2(0.5f, 0) });
        Assert.StartsWith(hash, Hash(rover, scene));
        Assert.StartsWith(hash, Hash(rover.WithLod(new Lod(0) { Budget = 10 }), scene)); // a budget on the live model is no chain
    }

    /// <summary>The rover with M-12's sketch of LODs on its two levels: LOD1 the wheels coarse, LOD2 everything coarse and the Lamp dropped.</summary>
    internal static Model Rover() => RoverSpec.Build()
        .WithLod(new Lod(0) { Budget = 576 })
        .WithLod(new Lod(1) { Budget = 100, Cuts = [new() { Part = "Axle_F", Level = 0 }, new() { Part = "Axle_R", Level = 0 }] })
        .WithLod(new Lod(2) { Cuts = [new() { Depth = 0, Level = 0 }, new() { Part = "Lamp", Drop = true }] });

    /// <summary>A Body with a Lid that moves, both cubes with level 0 kept, and the LODs given.</summary>
    internal static Model Lidded(params Lod[] lods)
    {
        var (model, errors) = Model.Create([new("Body", TestMeshes.Cube()), new("Lid", TestMeshes.Cube())], null, [], [],
            [new Part("Body"), new Part("Lid") { Moves = true, Translation = new Vector3(0, 2, 0) }]);
        Assert.True(model is not null, string.Join("; ", errors));
        return model!.WithLevel("Body", 0).WithLevel("Lid", 0).WithLods(lods);
    }

    internal static Lod Dropping(int number, params string[] parts) => new(number) { Cuts = [.. parts.Select(p => new LodCut { Part = p, Drop = true })] };

    [Fact]
    public void Each_kept_node_loses_its_mesh_to_its_levels_which_come_before_its_child_nodes()
    {
        var root = Plan(Rover(), "rover").Root;
        Assert.Equal(["rover_LOD0", "rover_LOD1", "rover_LOD2", "Mast", "Wheel_FL", "Wheel_FR", "Wheel_RL", "Wheel_RR"], root.Children.Select(c => c.Name));
        foreach (var node in root.Children.Skip(3).Prepend(root))
        {
            Assert.Null(node.Mesh);
            var levels = node.Children.Take(3).ToList();
            Assert.Equal([$"{node.Name}_LOD0", $"{node.Name}_LOD1", $"{node.Name}_LOD2"], levels.Select(c => c.Name));
            Assert.All(levels, l => { Assert.Null(l.Transform); Assert.NotNull(l.Mesh); Assert.Empty(l.Children); });
        }
    }

    [Fact]
    public void The_wheels_share_one_mesh_per_level_and_an_LOD_that_cuts_one_wheel_gives_it_its_own()
    {
        static int?[] Wheels(GlbParts.Layout layout, int lod) => [.. layout.Root.Children.Where(c => c.Name.StartsWith("Wheel_", StringComparison.Ordinal)).Select(c => c.Children[lod].Mesh)];
        var layout = Plan(Rover(), "rover");
        Assert.All([0, 1, 2], n => Assert.Single(Wheels(layout, n).Distinct()));
        Assert.Equal(9, layout.Meshes.Count); // the root, the mast and a wheel, three levels each
        Assert.Equal(["rover_LOD0", "Mast_LOD0", "Wheel_FL_LOD0"], layout.Meshes.Take(3).Select(m => m.Name));

        var one = Plan(RoverSpec.Build().WithLod(new Lod(1) { Cuts = [new() { Part = "Wheel_RL", Level = 0 }] }), "rover");
        var wheels = Wheels(one, 1);
        Assert.Equal(2, wheels.Distinct().Count());
        Assert.Equal((wheels[0], wheels[0]), (wheels[1], wheels[3]));
        Assert.Equal("Wheel_RL_LOD1", one.Meshes[wheels[2]!.Value].Name);
    }

    [Fact]
    public void A_group_ends_at_its_last_level_that_draws_and_the_other_groups_keep_their_numbers()
    {
        var model = Lidded(Dropping(1), Dropping(2, "Lid"), Dropping(3, "Lid"));
        var layout = Plan(model, "box");
        Assert.Equal([("box", 4, 0), ("Lid", 2, 0)], layout.Groups!.Select(g => (g.Name, g.Levels, g.Lost.Count)));
        Assert.Equal(["Lid_LOD0", "Lid_LOD1"], layout.Root.Children.Single(c => c.Name == "Lid").Children.Select(c => c.Name));
        var text = GlbParts.DescribeChain(model, layout);
        Assert.Contains("; group 'Lid' ends at LOD1, since it draws nothing at LOD2, and shows LOD1 from then on unless the game sets CullBelow", text);
        Assert.DoesNotContain("group 'box' ends", text);
        Assert.DoesNotContain("not written", text);
    }

    [Fact]
    public void A_node_that_draws_again_after_an_empty_LOD_ends_before_it_and_the_answer_names_what_is_left_out()
    {
        var model = Lidded(Dropping(1, "Lid"), Dropping(2));
        var layout = Plan(model, "box");
        var lid = layout.Groups!.Single(g => g.Name == "Lid");
        Assert.Equal((1, 2), (lid.Levels, Assert.Single(lid.Lost)));
        Assert.Contains("what it draws at LOD2 is not written, because the engine refuses a group with a gap", GlbParts.DescribeChain(model, layout));
    }

    [Fact]
    public void Scene_mode_gives_every_part_with_geometry_a_group_and_an_empty_none()
    {
        var layout = Plan(Rover(), "rover", scene: true);
        Assert.Equal(["Chassis", "Cab", "Mast", "Lamp", "Wheel_FL", "Wheel_FR", "Wheel_RL", "Wheel_RR"], layout.Groups!.Select(g => g.Name));
        Assert.Equal(2, layout.Groups!.Single(g => g.Name == "Lamp").Levels);
        Assert.All(layout.Root.Children, c => Assert.DoesNotContain("_LOD", c.Name)); // the root holds nothing, so it has no levels
        Assert.Equal(layout.NodeCount, 1 + layout.Moving.Count + layout.Groups!.Sum(g => g.Levels));
    }

    [Fact]
    public void A_kept_part_named_like_a_level_of_a_group_is_refused_only_when_there_is_a_chain()
    {
        var (model, _) = Model.Create([new("Body", TestMeshes.Cube()), new("box_LOD7", TestMeshes.Cube())], null, [], [],
            [new Part("Body"), new Part("box_LOD7") { Moves = true }]);
        Plan(model!, "box");
        Assert.Null(GlbParts.Plan(model!.WithLod(new Lod(1)), "box", out var refusal));
        Assert.StartsWith("part 'box_LOD7' gets its own node and is named like a level of an LOD group", refusal);
        Plan(model.WithLod(new Lod(1)), "crate");
    }
}
