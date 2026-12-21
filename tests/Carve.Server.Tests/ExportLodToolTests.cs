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
        Assert.Contains("; 2 warning(s): LOD1: 192 triangles against a budget of 100, 92 over", line);
        Assert.Contains("they draw the moving part(s) 'Mast', 'Wheel_FL', 'Wheel_FR', 'Wheel_RL', 'Wheel_RR' at rest: a game that moves a part under ModelParts draws all its levels at once", line);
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
        Assert.Contains("1 warning(s): LOD0: 576 triangles against a budget of 575, 1 over", past);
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
