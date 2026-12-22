using System.Numerics;
using System.Text.Json;
using Carve.Core;
using Carve.Core.Tests;
using Carve.Rover;
using static Carve.Server.Tests.ToolList;

namespace Carve.Server.Tests;

/// <summary>T-330: export's answer and warnings for a model with LODs, through the in-process harness.</summary>
[Trait("Tier", "unit")]
public sealed class ExportLodToolTests() : FileToolTests("carve-export-lods")
{
    private async Task<(string Line, byte[] Bytes)> Export(Model model, string mode = "model")
    {
        var (carve, _) = await StartAsync(mesh: null);
        using var _carve = carve;
        carve.Store.OpenModel(model, "open");
        var line = Ok(await carve.CallToolAsync("export", JsonSerializer.Serialize(new { path = "m.glb", mode, overwrite = true })));
        return (line, File.ReadAllBytes(Path.Combine(Root, "m.glb")));
    }

    [Theory]
    [InlineData("model", 24, 18)]
    [InlineData("scene", 34, 23)]
    public async Task The_answer_names_the_LODs_their_budgets_the_groups_and_the_two_warnings(string mode, int nodes, int levels)
    {
        var (line, _) = await Export(GlbLodTests.Rover(), mode);
        Assert.Contains($", {nodes} nodes, {levels} of them LOD levels: 'm' and ", line);
        Assert.Contains("; 3 LODs: LOD0 576 triangles (budget 576), LOD1 192 triangles (budget 100), LOD2 148 triangles (no budget); ", line);
        if (mode == "model") Assert.Contains("; 6 LOD group(s) 'm', 'Mast', 'Wheel_FL', 'Wheel_FR', 'Wheel_RL', 'Wheel_RR'; no game limits", line);
        else Assert.Contains("; group 'Lamp' ends at LOD1, since it draws nothing at LOD2", line);
        Assert.Contains("; 2 warning(s): lods[1]: 192 triangles against a budget of 100, 92 over; cut more with define_lod or raise the budget", line);
        // B-52: in scene mode every part is split out, so every part is named.
        var named = mode == "model" ? "moving part(s) 'Mast', 'Wheel_FL', 'Wheel_FR', 'Wheel_RL', 'Wheel_RR'" : $"kept part(s) {NameList.Quoted(GlbLodTests.Rover().Parts.Select(p => p.Name))}";
        Assert.Contains($"they draw the {named} at rest: a ModelParts load draws all their levels at once, overlapped, whether or not a game moves the part (the root's own levels too)", line);
    }

    [Theory]
    [InlineData("model", true)]
    [InlineData("scene", false)]
    public async Task A_kept_part_or_any_part_in_scene_mode_is_warned_of_overlapping_levels(string mode, bool keep)
    {
        // B-52: nothing moves; Lid is kept in one, nothing is kept in the other, and a split load overlaps the levels all the same.
        var (model, errors) = Model.Create([new("Base", TestMeshes.Cube()), new("Lid", TestMeshes.Cube())], null, [], [],
            [new Part("Base"), new Part("Lid") { Parent = "Base", Keep = keep, Translation = new Vector3(0, 2, 0) }]);
        Assert.True(model is not null, string.Join("; ", errors));
        var (line, _) = await Export(model!.WithLevel("Base", 0).WithLevel("Lid", 0).WithLod(new Lod(1) { Cuts = [new() { Depth = 0, Level = 0 }] }), mode);
        var named = keep ? "'Lid'" : "'Base', 'Lid'";
        Assert.Contains($"1 warning(s): the LOD groups are in the model's root space, so they draw the kept part(s) {named} at rest: a ModelParts load draws all their levels at once, overlapped, whether or not a game moves the part (the root's own levels too)", line);
    }

    [Fact]
    public async Task A_model_with_nothing_kept_is_one_group_with_no_warning()
    {
        var (model, _) = Model.Create([new("Box", TestMeshes.Cube())], null, [], []);
        var (line, _) = await Export(model!.WithLevel("Box", 0).WithLod(new Lod(1) { Budget = 12, Cuts = [new() { Depth = 0, Level = 0 }] }));
        Assert.Contains(", 3 nodes, 2 of them LOD levels: 'm'; 2 LODs: ", line);
        Assert.Contains("; 1 LOD group(s) 'm'", line);
        Assert.DoesNotContain("warning", line);
    }

    [Fact]
    public async Task A_budget_on_LOD_0_alone_changes_no_byte_and_warns_when_it_is_passed()
    {
        var (before, bytes) = await Export(RoverSpec.Build());
        var (at, _) = await Export(RoverSpec.Build().WithLod(new Lod(0) { Budget = 576 }));
        Assert.Equal(before.Replace(" (replaced)", ""), at.Replace(" (replaced)", ""));
        var (past, same) = await Export(RoverSpec.Build().WithLod(new Lod(0) { Budget = 575 }));
        Assert.Contains("1 warning(s): lods[0]: 576 triangles against a budget of 575, 1 over", past);
        Assert.Equal(bytes, same);
    }

    private static Model Cube(bool skinned, bool morphed)
    {
        var skeleton = skinned ? Skeleton.Create([new BoneSpec("Root", null, Vector3.Zero, Quaternion.Identity)]).Skeleton! : null;
        var cube = TestMeshes.Cube();
        if (skinned) cube = cube.WithWeights(VertexWeights.None.With([.. Enumerable.Range(0, cube.Vertices.Count)], [new Influence(0, 1)]));
        if (morphed) cube = cube.WithTargets(MorphTargets.Of([MorphTarget.Of("Bulge", [KeyValuePair.Create(0, new Vector3(0, 1, 0))])]));
        var (model, errors) = Model.Create([new("Box", cube)], skeleton, [], []);
        Assert.True(model is not null, string.Join("; ", errors));
        return model!.WithLevel("Box", 0);
    }

    [Theory]
    [InlineData(true, false, "a skeleton")]
    [InlineData(false, true, "morph targets")]
    public async Task A_skinned_or_morphed_model_writes_todays_bytes_with_a_warning(bool skinned, bool morphed, string cause)
    {
        var plain = Cube(skinned, morphed);
        var (_, bytes) = await Export(plain);
        var (line, same) = await Export(plain.WithLod(new Lod(1) { Budget = 1, Cuts = [new() { Depth = 0, Level = 0 }] }));
        Assert.Equal(bytes, same);
        Assert.Contains($"1 warning(s): the model has LODs, and only LOD0 is written: the engine cannot load LOD groups from a file with {cause}", line);
        Assert.DoesNotContain("LOD1", line);
    }

    [Theory]
    [InlineData(8)]
    [InlineData(9)]
    public async Task More_levels_than_an_engine_group_takes_are_written_with_a_warning(int levels)
    {
        var (model, _) = Model.Create([new("Box", TestMeshes.Cube())], null, [], []);
        for (var n = 1; n < levels; n++) model = model!.WithLod(new Lod(n));
        var (line, _) = await Export(model!);
        Assert.Contains($", {levels + 1} nodes, {levels} of them LOD levels: 'm'", line);
        if (levels == 8) Assert.DoesNotContain("warning", line);
        else Assert.Contains("1 warning(s): the LOD group(s) 'm' have more than 8 levels, the most Empyrean takes, so it will not load them as LOD groups; delete_lod the highest until LOD7 is the last", line);
    }

    private static Model Colliding() => RoverSpec.Build().WithCollisionLevel(0, out _)!;

    private string Beside => Path.Combine(Root, "m_collision.glb");

    [Theory]
    [InlineData("model")]
    [InlineData("scene")]
    public async Task A_collision_level_is_written_beside_the_model_file_which_keeps_its_bytes(string mode)
    {
        var (_, bytes) = await Export(RoverSpec.Build(), mode);
        Assert.False(File.Exists(Beside));
        var (line, same) = await Export(Colliding(), mode);
        Assert.Equal(bytes, same);
        Assert.EndsWith($"; collision m_collision.glb to {Beside}: level 0, 8 part(s) 'Chassis', 'Cab', 'Mast', 'Lamp', 'Wheel_FL', 'Wheel_FR', 'Wheel_RL', 'Wheel_RR'", line);
        var gltf = SharpGLTF.Schema2.ModelRoot.Load(Beside);
        var root = Assert.Single(gltf.DefaultScene.VisualChildren);
        Assert.Equal(("m_collision", null), (root.Name, root.Mesh));
        Assert.Equal(["Chassis", "Cab", "Mast", "Lamp", "Wheel_FL", "Wheel_FR", "Wheel_RL", "Wheel_RR"], root.VisualChildren.Select(n => n.Name));
        Assert.Empty(gltf.LogicalMaterials);
        Assert.All(root.VisualChildren, n =>
        {
            Assert.Equal(Matrix4x4.Identity, n.LocalMatrix);
            Assert.Equal(["POSITION"], Assert.Single(n.Mesh.Primitives).VertexAccessors.Keys);
        });
        (line, _) = await Export(Colliding(), mode);
        Assert.Contains($"; collision m_collision.glb to {Beside} (replaced): ", line);
    }

    /// <summary>B-52 (RV-189): when the limits file cannot be written after the .glb and the collision file were, the error names both written files.</summary>
    [Fact]
    public async Task A_failed_limits_write_names_the_collision_file_that_was_written()
    {
        var (carve, _) = await StartAsync(mesh: null);
        using var _carve = carve;
        carve.Store.OpenModel(Colliding(), "open");
        // A read-only limits file with no numbers: write_limits must fill it, and the write fails after the .glb and collision file.
        var limits = Path.Combine(Root, "shared", "carve-limits.json");
        Directory.CreateDirectory(Path.GetDirectoryName(limits)!);
        File.WriteAllText(limits, "{}");
        File.SetAttributes(limits, FileAttributes.ReadOnly);
        string error;
        try { error = Refused(await carve.CallToolAsync("export", JsonSerializer.Serialize(new { path = "m.glb", limits, write_limits = true }))); }
        finally { File.SetAttributes(limits, FileAttributes.Normal); }
        Assert.Contains("The .glb was written: ", error);
        Assert.EndsWith($"; collision m_collision.glb to {Beside}: level 0, 8 part(s) 'Chassis', 'Cab', 'Mast', 'Lamp', 'Wheel_FL', 'Wheel_FR', 'Wheel_RL', 'Wheel_RR'", error);
        Assert.True(File.Exists(Beside));
    }

    [Theory]
    [InlineData("m.glb")]
    [InlineData("m_collision.glb")]
    public async Task Without_overwrite_either_file_there_refuses_both(string there)
    {
        var (carve, _) = await StartAsync(mesh: null);
        using var _carve = carve;
        carve.Store.OpenModel(Colliding(), "open");
        File.WriteAllText(Path.Combine(Root, there), "mine");
        var error = Refused(await carve.CallToolAsync("export", """{"path":"m.glb"}"""));
        Assert.Contains(Path.Combine(Root, there) + " already exists; pass overwrite: true", error);
        Assert.Contains("Nothing was written.", error);
        Assert.Equal("mine", File.ReadAllText(Path.Combine(Root, there)));
        Assert.Single(Directory.GetFiles(Root, "m*.glb"));
    }

    [Fact]
    public async Task A_skinned_model_gets_its_collision_file_and_piece_and_clips_write_none()
    {
        var skinned = Cube(skinned: true, morphed: false).WithCollisionLevel(0, out _)!;
        var (carve, _) = await StartAsync(mesh: null);
        using var _carve = carve;
        carve.Store.OpenModel(skinned.WithClip(RigTestHelpers.MakeClip("Still", 1, skinned.Skeleton!, new BoneChannelsSpec("Root", new ChannelSpec<Quaternion>(null, [new ClipKey<Quaternion>(0, Quaternion.Identity)]), null))), "open");
        Ok(await carve.CallToolAsync("export", """{"path":"m.glb","mode":"piece","meshes":["Box"]}"""));
        Ok(await carve.CallToolAsync("export", """{"path":"m.glb","mode":"clips","overwrite":true}"""));
        Assert.False(File.Exists(Beside));
        Assert.Contains("level 0, 1 part(s) 'Box'", Ok(await carve.CallToolAsync("export", """{"path":"m.glb","overwrite":true}""")));
        Assert.True(File.Exists(Beside));
    }

    [Fact]
    public async Task A_collision_level_with_no_mesh_writes_no_file_and_warns()
    {
        var (model, _) = Model.Create([new("Box", TestMeshes.Cube())], null, [], []);
        var (line, _) = await Export(model!.WithCollisionLevel(0, out _)!);
        Assert.Contains("1 warning(s): collision: no part has a kept level at or below 0, so there is no collision mesh", line);
        Assert.False(File.Exists(Beside));
    }

    [Fact]
    public async Task A_part_named_like_the_collision_files_root_is_refused()
    {
        var (model, _) = Model.Create([new("m_collision", TestMeshes.Cube())], null, [], []);
        var (carve, _) = await StartAsync(mesh: null);
        using var _carve = carve;
        carve.Store.OpenModel(model!.WithLevel("m_collision", 0).WithCollisionLevel(0, out _)!, "open");
        Assert.Contains("root node 'm_collision' is also the name of part", Refused(await carve.CallToolAsync("export", """{"path":"m.glb"}""")));
        Assert.Empty(Directory.GetFiles(Root, "m*.glb"));
    }

    [Fact]
    public async Task A_material_only_a_coarse_level_uses_is_written_and_named()
    {
        var mesh = TestMeshes.Cube();
        var (model, _) = Model.Create([new("Box", mesh.WithStyle(FaceStyle.None.WithColour([0], "#FF0000")))], null, [], []);
        model = model!.WithLevel("Box", 0).With("Box", mesh).WithLod(new Lod(1) { Cuts = [new() { Depth = 0, Level = 0 }] });
        var (line, _) = await Export(model);
        Assert.Contains("2 materials 'carve', 'carve #FF0000'", line);
    }
}
