using System.Text.Json;
using System.Text.Json.Nodes;
using static Carve.Server.Tests.CarveProcess;
using static Carve.Server.Tests.ToolList;

namespace Carve.Server.Tests;

/// <summary>T-209: primitive through the tools, on the in-process harness.</summary>
[Trait("Tier", "unit")]
public sealed class PrimitiveToolTests() : TempFolderTests("carve-primitive")
{
    private static JsonElement Ok(JsonElement result)
    {
        Assert.False(IsError(result), TextOf(result));
        return JsonDocument.Parse(TextOf(result)).RootElement;
    }

    private async Task<(ToolHarness Carve, JsonElement Tools)> StartAsync()
    {
        var carve = new ToolHarness(workingDirectory: Root);
        try
        {
            await carve.InitializeAsync();
            return (carve, await carve.ListToolsAsync());
        }
        catch
        {
            await carve.DisposeAsync();
            throw;
        }
    }

    [Fact]
    public async Task Every_worked_example_runs_as_written_closed_and_without_warnings()
    {
        var (carve, tools) = await StartAsync();
        using var _ = carve;
        var examples = Examples(tools, "primitive");
        Assert.Equal(4, examples.Length);
        foreach (var example in examples)
        {
            var body = Ok(await carve.CallToolAsync("primitive", example));
            Assert.True(body.GetProperty("closed").GetBoolean(), example);
            Assert.Empty(body.GetProperty("warnings").EnumerateArray());
            Assert.Empty(body.GetProperty("deleted").GetProperty("faces").EnumerateArray());
        }
        var crate = Ok(await carve.CallToolAsync("get_mesh", """{"mesh":"crate"}"""));
        Assert.Equal(8, crate.GetProperty("vertices").GetArrayLength());
    }

    [Theory]
    [InlineData("""{"kind":"box","size":[1,2,3],"centre":[1,0,0]}""")]
    [InlineData("""{"kind":"cylinder","segments":8,"rings":4}""")]
    [InlineData("""{"kind":"cone","segments":7,"rings":2,"radius":2}""")]
    [InlineData("""{"kind":"sphere","segments":9,"rings":5}""")]
    public async Task A_primitive_equals_define_mesh_then_the_seams_then_unwrap(string call)
    {
        var (carve, _) = await StartAsync();
        using var _c = carve;
        Ok(await carve.CallToolAsync("primitive", call.Replace("{", "{\"name\":\"a\",")));
        var a = Ok(await carve.CallToolAsync("get_mesh", """{"mesh":"a"}"""));
        var define = new JsonObject
        {
            ["name"] = "b",
            ["vertices"] = new JsonArray(a.GetProperty("vertices").EnumerateArray().Select(v => JsonNode.Parse(v.GetProperty("at").GetRawText())).ToArray()),
            ["faces"] = new JsonArray(a.GetProperty("faces").EnumerateArray().Select(f => JsonNode.Parse(f.GetProperty("vertices").GetRawText())).ToArray()),
        };
        Ok(await carve.CallToolAsync("define_mesh", define.ToJsonString()));
        Ok(await carve.CallToolAsync("mark_edges", $$"""{"mesh":"b","seam":true,"edges":{{a.GetProperty("seams").GetRawText()}}}"""));
        Ok(await carve.CallToolAsync("unwrap", """{"mesh":"b"}"""));
        var b = Ok(await carve.CallToolAsync("get_mesh", """{"mesh":"b"}"""));
        Assert.Equal(a.GetProperty("uvs").GetRawText(), b.GetProperty("uvs").GetRawText());
        Assert.Equal(a.GetProperty("seams").GetRawText(), b.GetProperty("seams").GetRawText());
    }

    [Fact]
    public async Task One_undo_takes_the_primitive_back()
    {
        var (carve, tools) = await StartAsync();
        using var _ = carve;
        Ok(await carve.CallToolAsync("define_mesh", Cube(tools)));
        var before = TextOf(await carve.CallToolAsync("get_mesh", "{}"));
        Ok(await carve.CallToolAsync("primitive", """{"kind":"sphere","name":"mesh"}"""));
        Ok(await carve.CallToolAsync("undo", "{}"));
        Assert.Equal(before, TextOf(await carve.CallToolAsync("get_mesh", "{}")));
    }

    [Fact]
    public async Task It_fills_an_empty_part_and_refuses_an_instance()
    {
        var (carve, tools) = await StartAsync();
        using var _ = carve;
        Ok(await carve.CallToolAsync("define_mesh", Cube(tools)));
        Ok(await carve.CallToolAsync("define_part", """{"part":"slot","translation":[0,5,0]}"""));
        Ok(await carve.CallToolAsync("primitive", """{"kind":"cone","name":"slot"}"""));
        var parts = TextOf(await carve.CallToolAsync("get_parts", "{}"));
        Assert.Contains("\"slot\"", parts);
        Ok(await carve.CallToolAsync("define_part", """{"part":"twin","instance_of":"mesh"}"""));
        var refused = await carve.CallToolAsync("primitive", """{"kind":"box","name":"twin"}""");
        Assert.True(IsError(refused));
        Assert.Contains("instance of 'mesh'", TextOf(refused));
    }

    [Fact]
    public async Task It_refuses_to_drop_morph_targets_unless_asked()
    {
        var (carve, tools) = await StartAsync();
        using var _ = carve;
        Ok(await carve.CallToolAsync("define_mesh", Cube(tools)));
        Ok(await carve.CallToolAsync("define_target", """{"name":"Lean","positions":{"3":[0,1.5,0]}}"""));
        var refused = await carve.CallToolAsync("primitive", """{"kind":"box","name":"mesh"}""");
        Assert.True(IsError(refused));
        Assert.Contains("Lean", TextOf(refused));
        Ok(await carve.CallToolAsync("primitive", """{"kind":"box","name":"mesh","drop_targets":true}"""));
    }

    [Theory]
    [InlineData("""{}""", "kind: required")]
    [InlineData("""{"kind":"torus"}""", "kind: 'torus' is not a kind; one of box, cylinder, cone, sphere")]
    [InlineData("""{"kind":"sphere","size":[1,1,1]}""", "size: a sphere does not take it")]
    [InlineData("""{"kind":"box","radius":1}""", "radius: a box does not take it")]
    [InlineData("""{"kind":"cone","size":[1,1,1]}""", "size: a cone does not take it")]
    [InlineData("""{"kind":"box","size":[1,0,1]}""", "size: the y extent 0 is not above 0")]
    [InlineData("""{"kind":"box","size":[1,1]}""", "size: expected 3 numbers")]
    [InlineData("""{"kind":"sphere","radius":0}""", "radius: 0 is not above 0")]
    [InlineData("""{"kind":"sphere","radius":-1}""", "radius: -1 is not above 0")]
    [InlineData("""{"kind":"sphere","radius":1e999}""", "radius:")]
    [InlineData("""{"kind":"cylinder","height":"tall"}""", "height: expected a number")]
    [InlineData("""{"kind":"cylinder","segments":2}""", "segments: 2 is out of range; it must be 3 to 256")]
    [InlineData("""{"kind":"cylinder","segments":257}""", "segments: 257 is out of range")]
    [InlineData("""{"kind":"cylinder","segments":8.5}""", "segments: expected an integer")]
    [InlineData("""{"kind":"cylinder","rings":0}""", "rings: 0 is out of range; it must be 1 to 256")]
    [InlineData("""{"kind":"sphere","rings":1}""", "rings: 1 is out of range; it must be 2 to 256")]
    [InlineData("""{"kind":"box","centre":[0,0]}""", "centre: expected 3 numbers")]
    [InlineData("""{"kind":"box","colour":"red"}""", "colour: not an argument of primitive")]
    [InlineData("""{"kind":"box","name":"a:b"}""", "name:")]
    public async Task Every_refusal_names_its_argument_and_leaves_the_model_unchanged(string call, string expected)
    {
        var (carve, tools) = await StartAsync();
        using var _ = carve;
        Ok(await carve.CallToolAsync("define_mesh", Cube(tools)));
        var before = TextOf(await carve.CallToolAsync("get_mesh", "{}"));
        var result = await carve.CallToolAsync("primitive", call);
        Assert.True(IsError(result), call);
        Assert.Contains(expected, TextOf(result));
        Assert.Equal(before, TextOf(await carve.CallToolAsync("get_mesh", "{}")));
    }
}
