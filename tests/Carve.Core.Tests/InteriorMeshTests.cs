using System.Numerics;
using Xunit;
using static Carve.Core.Tests.TestMeshes;

namespace Carve.Core.Tests;

/// <summary>T-283: a mesh's interior flag, which check reads and Carve file version 12 keeps.</summary>
[Trait("Tier", "unit")]
public class InteriorMeshTests
{
    private static PolygonMesh Inward()
    {
        var cube = Cube();
        var faces = cube.Faces.Select(f => new Face([.. f.Loop.Reverse()])).ToArray();
        return PolygonMesh.Create(cube.Vertices, faces).Mesh!;
    }

    [Fact]
    public void The_flag_is_kept_when_an_edit_replaces_the_mesh_and_set_as_given_by_WithInterior()
    {
        var model = Model.Of("room", Cube()).WithInterior("room", true);
        Assert.True(model.With("room", Inward()).Meshes[0].Interior);
        Assert.False(model.WithInterior("room", false).Meshes[0].Interior);
        Assert.False(Model.Of("room", Cube()).With("other", Cube()).Meshes[1].Interior);
    }

    [Fact]
    public void An_interior_model_is_written_as_version_12_and_read_back_with_its_flag()
    {
        var model = Model.Of("room", Inward()).With("hall", Cube()).WithInterior("room", true);
        var text = CarveFile.Write(model);
        Assert.Contains("\"carve\": 12,", text);
        Assert.Contains("  \"meshes\": [\n    {\n      \"name\": \"room\",\n      \"interior\": true,\n", text);
        var read = CarveFile.Read(text);
        Assert.True(read.Succeeded, string.Join("; ", read.Errors));
        Assert.Equal(12, read.Version);
        Assert.Equal([true, false], read.Model!.Meshes.Select(m => m.Interior));
        Assert.Equal(text, CarveFile.Write(read.Model));
    }

    [Fact]
    public void A_model_with_no_interior_mesh_is_written_as_before_with_no_flag()
    {
        var text = CarveFile.Write(Model.Of("room", Cube()));
        Assert.Contains("\"carve\": 2,", text);
        Assert.DoesNotContain("interior", text);
    }

    [Fact]
    public void An_interior_flag_that_is_not_a_boolean_is_refused_by_where_it_is()
    {
        var text = CarveFile.Write(Model.Of("room", Inward()).WithInterior("room", true)).Replace("\"interior\": true", "\"interior\": 1");
        Assert.Contains("meshes[0].interior: interior is 1, not a boolean", string.Join("; ", CarveFile.Read(text).Errors));
    }

    [Fact]
    public void An_interior_key_in_a_version_11_file_is_an_unknown_key()
    {
        var text = CarveFile.Write(Model.Of("room", Inward()).WithInterior("room", true)).Replace("\"carve\": 12", "\"carve\": 11");
        Assert.False(CarveFile.Read(text).Succeeded);
    }

    [Fact]
    public void An_inward_shell_is_clean_on_an_interior_mesh_and_inside_out_on_another()
    {
        var inward = Inward();
        Assert.True(MeshHealth.Create(inward, [], inward, true).Ok);
        Assert.Equal(["inside-out"], MeshHealth.Create(inward).Problems.Select(p => p.Check));
        Assert.True(MeshHealth.Create(inward, [], inward, true).Stats.Volume < 0);
    }

    [Fact]
    public void An_outward_shell_on_an_interior_mesh_is_interior_outward()
    {
        var cube = Cube();
        var problems = MeshHealth.Create(cube, [], cube, true).Problems;
        var problem = Assert.Single(problems);
        Assert.Equal("interior-outward", problem.Check);
        Assert.Contains("of an interior mesh is wound outward, so from inside a game culls it and sees nothing: reverse every face loop of that shell and call define_mesh again", problem.Message);
        Assert.True(MeshHealth.Create(cube).Ok);
    }

    [Fact]
    public void An_instance_answers_with_its_sources_flag()
    {
        var model = Model.Of("room", Inward()).WithInterior("room", true).WithPart(new Part("copy") { InstanceOf = "room" });
        Assert.True(model.IsInterior("copy"));
        Assert.False(Model.Of("room", Cube()).WithPart(new Part("copy") { InstanceOf = "room" }).IsInterior("copy"));
    }
}
