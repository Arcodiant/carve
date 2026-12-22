using System.Text.Json;
using static Carve.Server.Tests.CarveProcess;

namespace Carve.Server.Tests;

/// <summary>pack_uvs on the in-process harness (T-352): the example, each refusal, undo, parts and tiling.</summary>
[Trait("Tier", "unit")]
public sealed class PackUvsToolTests
{
    private const string Cube =
        """{"vertices":[[0,0,0],[1,0,0],[1,1,0],[0,1,0],[0,0,1],[1,0,1],[1,1,1],[0,1,1]],"faces":[[0,3,2,1],[4,5,6,7],[0,1,5,4],[3,7,6,2],[0,4,7,3],[1,2,6,5]]}""";

    private static JsonElement Ok(JsonElement r)
    {
        Assert.False(IsError(r), TextOf(r));
        return JsonDocument.Parse(TextOf(r)).RootElement;
    }

    private static string Refusal(JsonElement r)
    {
        Assert.True(IsError(r), TextOf(r));
        return TextOf(r);
    }

    private static async Task<ToolHarness> Start(params string[] more)
    {
        var carve = new ToolHarness();
        await carve.InitializeAsync();
        foreach (var name in new[] { "a", "b" })
        {
            Ok(await carve.CallToolAsync("define_mesh", Cube.Replace("{\"vertices\"", $"{{\"name\":\"{name}\",\"vertices\"")));
            Ok(await carve.CallToolAsync("project_uvs", $$"""{"mesh":"{{name}}","method":"box"}"""));
        }
        foreach (var step in more) { var at = step.IndexOf(' '); Ok(await carve.CallToolAsync(step[..at], step[(at + 1)..])); }
        return carve;
    }

    private static async Task<string> Mesh(ToolHarness carve, string name) => TextOf(await carve.CallToolAsync("get_mesh", $$"""{"mesh":"{{name}}"}"""));

    [Fact]
    public async Task The_worked_example_packs_both_meshes_and_shares_the_group()
    {
        using var carve = await Start();
        var example = ToolList.Examples(await carve.ListToolsAsync(), "pack_uvs").Single();
        var r = Ok(await carve.CallToolAsync("pack_uvs", example));
        Assert.Equal(["a", "b"], r.GetProperty("meshes").EnumerateArray().Select(x => x.GetString()));
        Assert.Equal(12, r.GetProperty("islands").GetInt32());
        Assert.Equal(512, r.GetProperty("size").GetInt32());
        Assert.Equal(2, r.GetProperty("shared")[0].GetArrayLength());
        Assert.Equal(5, r.GetProperty("largest").GetArrayLength());
        Assert.Equal(5, r.GetProperty("input_overlaps").GetArrayLength()); // both boxes lay out in the same unit square; a and b face 0 are shared
        Assert.False(r.TryGetProperty("all", out _));
        var full = Ok(await carve.CallToolAsync("pack_uvs", """{"meshes":["a","b"],"verbosity":"full"}"""));
        Assert.Equal(12, full.GetProperty("all").GetArrayLength());
    }

    [Fact]
    public async Task Undo_restores_every_mesh_in_one_step()
    {
        using var carve = await Start();
        var (a, b) = (await Mesh(carve, "a"), await Mesh(carve, "b"));
        Ok(await carve.CallToolAsync("pack_uvs", """{"meshes":["a","b"]}"""));
        Assert.NotEqual(a, await Mesh(carve, "a"));
        Ok(await carve.CallToolAsync("undo", "{}"));
        Assert.Equal(a, await Mesh(carve, "a"));
        Assert.Equal(b, await Mesh(carve, "b"));
    }

    [Fact]
    public async Task A_part_and_an_instance_resolve_to_the_one_mesh_it_shows()
    {
        using var carve = await Start("""define_part {"part":"twin","instance_of":"a","translation":[0,0,3]}""");
        var r = Ok(await carve.CallToolAsync("pack_uvs", """{"meshes":["a","twin","a"]}"""));
        Assert.Equal(["a"], r.GetProperty("meshes").EnumerateArray().Select(x => x.GetString()));
        Assert.Equal(6, r.GetProperty("islands").GetInt32());
    }

    [Fact]
    public async Task A_fractional_uv_offset_is_refused_by_name_and_a_whole_one_allowed()
    {
        using var carve = await Start("""define_part {"part":"door_b","instance_of":"a","translation":[0,0,3],"uv_offset":[0.5,0]}""");
        var before = await Mesh(carve, "a");
        var text = Refusal(await carve.CallToolAsync("pack_uvs", """{"meshes":["a","b"]}"""));
        Assert.Contains("parts['door_b'].uv_offset: [0.5, 0] would sample other islands of the shared tile; use whole units or none", text);
        Assert.Equal(before, await Mesh(carve, "a"));
        Ok(await carve.CallToolAsync("define_part", """{"part":"door_b","instance_of":"a","translation":[0,0,3],"uv_offset":[1,0]}"""));
        Ok(await carve.CallToolAsync("pack_uvs", """{"meshes":["a","b"]}"""));
    }

    [Fact]
    public async Task Refusals_change_nothing_and_say_what_they_found()
    {
        using var carve = await Start("""define_mesh {"name":"bare","vertices":[[0,0,0],[1,0,0],[1,1,0],[0,1,0]],"faces":[[0,3,2,1]]}""");
        var before = await Mesh(carve, "a");
        Assert.Contains("meshes['zz']: no mesh or part with geometry named 'zz'", Refusal(await carve.CallToolAsync("pack_uvs", """{"meshes":["a","zz"]}""")));
        Assert.Contains("meshes['bare'].faces[0]: no UVs; unwrap or project_uvs first", Refusal(await carve.CallToolAsync("pack_uvs", """{"meshes":["a","bare"]}""")));
        Assert.Contains("meshes: the list is empty", Refusal(await carve.CallToolAsync("pack_uvs", """{"meshes":[]}""")));
        Assert.Contains("size: 15 is out of range", Refusal(await carve.CallToolAsync("pack_uvs", """{"meshes":["a"],"size":15}""")));
        Assert.Contains("density: 0 is not a density", Refusal(await carve.CallToolAsync("pack_uvs", """{"meshes":["a"],"density":0}""")));
        Assert.Contains("is not a density", Refusal(await carve.CallToolAsync("pack_uvs", """{"meshes":["a"],"density":"dense"}""")));
        Assert.Contains("share[0][1].mesh: no mesh named 'x' in the pack", Refusal(await carve.CallToolAsync("pack_uvs", """{"meshes":["a"],"share":[[{"mesh":"a","face":0},{"mesh":"x","face":0}]]}""")));
        Assert.Equal(before, await Mesh(carve, "a"));
    }

    [Fact]
    public async Task A_fixed_density_that_does_not_fit_carries_the_density_error_and_not_fitted()
    {
        using var carve = await Start();
        var (a, b) = (await Mesh(carve, "a"), await Mesh(carve, "b"));
        var text = Refusal(await carve.CallToolAsync("pack_uvs", """{"meshes":["a","b"],"density":100000}"""));
        Assert.Contains("failed with 1 problem(s)", text);
        Assert.Equal(a, await Mesh(carve, "a"));
        Assert.Equal(b, await Mesh(carve, "b"));
        Assert.Contains("density: ", text);
        Assert.Contains("cannot be placed at 100000 texels per metre", text);
        Assert.Contains("not_fitted: [{\"mesh\":\"a\",\"lowest_face\":0}", text);
    }

    [Theory]
    [InlineData("""{"meshes":["a"],"size":"big"}""", "size: expected a whole number")]
    [InlineData("""{"meshes":["a"],"gutter":1.5}""", "gutter: expected a whole number")]
    [InlineData("""{"meshes":["a"],"rotate":"yes"}""", "rotate: expected true or false")]
    [InlineData("""{"meshes":["a"],"share":"x"}""", "share: expected an array of groups")]
    [InlineData("""{"meshes":["a"],"share":["x"]}""", "share[0]: expected an array")]
    [InlineData("""{"meshes":["a"],"share":[[{"mesh":"a"}]]}""", "share[0][0]: expected")]
    [InlineData("""{"meshes":["a",3]}""", "meshes: expected a name")]
    [InlineData("""{"meshes":"a"}""", "meshes: expected an array")]
    [InlineData("""{"size":64}""", "meshes: required but missing")]
    [InlineData("""{"meshes":["a"],"into":[0,0,1]}""", "into")]
    [InlineData("""{"meshes":["a"],"into":[0,0,0,1]}""", "into")]
    [InlineData("""{"meshes":["a"],"bogus":1}""", "bogus")]
    public async Task Arguments_only_the_tool_reads_are_refused_by_name(string arguments, string expected)
    {
        using var carve = await Start();
        var before = await Mesh(carve, "a");
        Assert.Contains(expected, Refusal(await carve.CallToolAsync("pack_uvs", arguments)));
        Assert.Equal(before, await Mesh(carve, "a"));
    }

    [Fact]
    public async Task Rotate_false_and_into_are_used_and_share_names_a_part_or_instance()
    {
        using var carve = await Start("""define_part {"part":"twin","instance_of":"a","translation":[0,0,3]}""",
            """define_mesh {"name":"tall","vertices":[[0,0,0],[0.25,0,0],[0.25,1,0],[0,1,0]],"faces":[[0,1,2,3]]}""",
            """set_uvs {"mesh":"tall","faces":[{"face":0,"uv":[[0,0],[0.25,0],[0.25,1],[0,1]]}]}""");
        // An island taller than wide: rotate false leaves it, then the same call with rotate on turns it (so the first assertion could fail).
        Assert.False(Ok(await carve.CallToolAsync("pack_uvs", """{"meshes":["tall"],"rotate":false,"verbosity":"full"}""")).GetProperty("all")[0].GetProperty("turned").GetBoolean());
        Assert.True(Ok(await carve.CallToolAsync("pack_uvs", """{"meshes":["tall"],"verbosity":"full"}""")).GetProperty("all")[0].GetProperty("turned").GetBoolean());
        var r = Ok(await carve.CallToolAsync("pack_uvs", """{"meshes":["a","b"],"rotate":false,"into":[0,0,0.5,0.5],"size":512,"gutter":2,"verbosity":"full"}"""));
        foreach (var i in r.GetProperty("all").EnumerateArray())
        {
            Assert.False(i.GetProperty("turned").GetBoolean());
            var rect = i.GetProperty("rect").EnumerateArray().Select(x => x.GetDouble()).ToArray();
            Assert.All(rect, x => Assert.InRange(x, 0, 0.5 + 1e-6));
        }
        var shared = Ok(await carve.CallToolAsync("pack_uvs", """{"meshes":["a","b"],"share":[[{"mesh":"twin","face":0},{"mesh":"b","face":0}]]}"""));
        Assert.Equal(2, shared.GetProperty("shared")[0].GetArrayLength());
        Assert.Equal("a", shared.GetProperty("shared")[0][0].GetProperty("mesh").GetString());
    }

    [Fact]
    public async Task Many_unmapped_faces_are_listed_up_to_a_cap()
    {
        using var carve = new ToolHarness();
        await carve.InitializeAsync();
        Ok(await carve.CallToolAsync("define_mesh", Cube));
        Ok(await carve.CallToolAsync("subdivide", """{"levels":2}"""));
        var text = Refusal(await carve.CallToolAsync("pack_uvs", """{"meshes":["mesh"]}"""));
        Assert.Contains("pack_uvs failed with 96 problem(s)", text);
        Assert.Contains("and 76 more problem(s) not listed", text);
        Assert.True(text.Split('\n').Length < 30);
    }

    [Fact]
    public async Task Tiling_is_cleared_so_bake_accepts()
    {
        using var carve = new ToolHarness();
        await carve.InitializeAsync();
        Ok(await carve.CallToolAsync("wall", """{"name":"w","length":2,"height":2,"thickness":0.2}"""));
        Assert.Contains("tiling", TextOf(await carve.CallToolAsync("bake", """{"mesh":"w","size":64,"maps":["normal"],"bevel":{"width":0.1}}""")));
        Ok(await carve.CallToolAsync("pack_uvs", """{"meshes":["w"]}"""));
        Ok(await carve.CallToolAsync("bake", """{"mesh":"w","size":64,"padding":0,"maps":["normal"],"bevel":{"width":0.1}}"""));
    }
}
