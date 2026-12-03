using Xunit;
using static Carve.Core.Tests.TestMeshes;

namespace Carve.Core.Tests;

/// <summary>T-298: a mesh's tiling flag, which check reads and Carve file version 12 keeps.</summary>
[Trait("Tier", "unit")]
public class TilingMeshTests
{
    private static PolygonMesh Wall() => Carve.Core.Wall.Build(4, 2.5f, 0.3f, []);

    [Fact]
    public void The_flag_is_kept_when_an_edit_replaces_the_mesh_and_cleared_by_WithTiling_as_unwrap_does()
    {
        var model = Model.Of("wall", Wall()).WithTiling("wall", true);
        Assert.True(model.IsTiling("wall"));
        Assert.True(model.With("wall", Wall()).Meshes[0].Tiling);
        Assert.False(model.WithTiling("wall", false).IsTiling("wall"));
        Assert.False(model.IsTiling("other"));
    }

    [Fact]
    public void A_tiling_model_is_version_12_with_the_key_after_name_or_interior_and_round_trips()
    {
        var model = Model.Of("wall", Wall()).With("hall", Cube()).WithTiling("wall", true);
        var text = CarveFile.Write(model);
        Assert.Contains("\"carve\": 12,", text);
        Assert.Contains("      \"name\": \"wall\",\n      \"tiling\": true,\n      \"vertices\"", text);
        var read = CarveFile.Read(text);
        Assert.True(read.Succeeded, string.Join("; ", read.Errors));
        Assert.Equal([true, false], read.Model!.Meshes.Select(m => m.Tiling));
        Assert.Equal(text, CarveFile.Write(read.Model));

        var both = CarveFile.Write(Model.Of("w", Wall()).WithInterior("w", true).WithTiling("w", true));
        Assert.Contains("\"name\": \"w\",\n      \"interior\": true,\n      \"tiling\": true,\n", both);
    }

    [Fact]
    public void Without_either_flag_the_file_is_version_11_or_earlier_and_a_non_boolean_is_refused()
    {
        Assert.DoesNotContain("tiling", CarveFile.Write(Model.Of("wall", Wall())));
        Assert.DoesNotContain("\"carve\": 12", CarveFile.Write(Model.Of("wall", Wall())));
        var text = CarveFile.Write(Model.Of("wall", Wall()).WithTiling("wall", true)).Replace("\"tiling\": true", "\"tiling\": 1");
        Assert.Contains("meshes[0].tiling: tiling is 1, not a boolean", string.Join("; ", CarveFile.Read(text).Errors));
    }

    [Fact]
    public void Check_is_silent_on_a_tiling_wall_and_warns_of_overlap_on_the_same_mesh_untagged()
    {
        var mesh = Wall();
        Assert.Empty(MeshHealth.Create(mesh, [], mesh, false, true).Warnings);
        Assert.Contains(MeshHealth.Create(mesh, [], mesh, false, false).Warnings, w => w.Kind == MeshWarningKind.UvOverlap);
    }

    [Fact]
    public void An_instance_answers_with_its_sources_flag()
    {
        var model = Model.Of("wall", Wall()).WithTiling("wall", true).WithPart(new Part("copy") { InstanceOf = "wall" });
        Assert.True(model.IsTiling("copy"));
        Assert.False(Model.Of("wall", Wall()).WithPart(new Part("copy") { InstanceOf = "wall" }).IsTiling("copy"));
    }
}
