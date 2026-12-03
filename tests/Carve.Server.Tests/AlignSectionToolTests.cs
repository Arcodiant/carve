using System.Text.Json;
using static Carve.Server.Tests.CarveProcess;

namespace Carve.Server.Tests;

/// <summary>T-306: <c>align</c> and <c>section</c> through the client, their worked examples as written and their refusals.</summary>
[Trait("Tier", "unit")]
public sealed class AlignSectionToolTests() : TempFolderTests("carve-align-section")
{
    private static JsonElement Ok(JsonElement result)
    {
        Assert.False(IsError(result), TextOf(result));
        return JsonDocument.Parse(TextOf(result)).RootElement;
    }

    private static string Box(string name, float x, float y, float z, float w, float h, float d) => JsonSerializer.Serialize(new
    {
        name,
        vertices = new[]
        {
            new[] { x, y, z }, new[] { x + w, y, z }, new[] { x + w, y + h, z }, new[] { x, y + h, z },
            new[] { x, y, z + d }, new[] { x + w, y, z + d }, new[] { x + w, y + h, z + d }, new[] { x, y + h, z + d },
        },
        faces = new[] { new[] { 0, 3, 2, 1 }, new[] { 4, 5, 6, 7 }, new[] { 0, 1, 5, 4 }, new[] { 3, 7, 6, 2 }, new[] { 0, 4, 7, 3 }, new[] { 1, 2, 6, 5 } },
    });

    [Fact]
    public async Task Align_worked_examples_rest_centre_and_hang_and_bad_input_is_refused()
    {
        using var carve = new ToolHarness(workingDirectory: Root);
        await carve.InitializeAsync();
        var tools = await carve.ListToolsAsync();
        Ok(await carve.CallToolAsync("define_mesh", Box("table", -0.6f, 0, -0.4f, 1.2f, 0.73f, 0.8f)));
        Ok(await carve.CallToolAsync("define_mesh", Box("lamp", 2.1f, 1.3f, 0.2f, 0.3f, 0.5f, 0.3f)));

        var examples = ToolList.Examples(tools, "align").ToArray();
        Assert.Equal(3, examples.Length);
        var rest = Ok(await carve.CallToolAsync("align", examples[0]));
        Assert.Equal(0.73f, rest.GetProperty("bounds").GetProperty("min")[1].GetSingle());
        Assert.Equal(0.73f - 1.3f, rest.GetProperty("offset")[1].GetSingle(), 5);
        Assert.Equal(0, rest.GetProperty("offset")[0].GetSingle());

        var centred = Ok(await carve.CallToolAsync("align", examples[1].Replace("{", """{"mesh":"lamp",""")));
        Assert.Equal(-0.15f, centred.GetProperty("bounds").GetProperty("min")[0].GetSingle(), 5);
        var hung = Ok(await carve.CallToolAsync("align", examples[2].Replace("{", """{"mesh":"lamp",""")));
        Assert.Equal(1.9f, hung.GetProperty("bounds").GetProperty("max")[1].GetSingle(), 5);

        var again = Ok(await carve.CallToolAsync("align", examples[2].Replace("{", """{"mesh":"lamp",""")));
        Assert.Equal([0f, 0f, 0f], again.GetProperty("offset").EnumerateArray().Select(x => x.GetSingle()));
        Assert.Contains("align", TextOf(await carve.CallToolAsync("undo", "{}")));

        foreach (var (args, mention) in new[]
        {
            ("""{"mesh":"lamp","axis":"y","side":"min","to":{"mesh":"lamp","side":"max"}}""", "to.mesh: 'lamp' is the mesh being moved"),
            ("""{"mesh":"lamp","axis":"y","side":"min","to":{"mesh":"chair","side":"max"}}""", "to.mesh: there is no mesh 'chair'"),
            ("""{"mesh":"chair","axis":"y","side":"min","to":0}""", "chair"),
            ("""{"mesh":"lamp","axis":"w","side":"top","to":"up"}""", "axis: expected x, y or z"),
            ("""{"mesh":"lamp","axis":"y","side":"top","to":0}""", "side: expected min, centre or max"),
            ("""{"mesh":"lamp","axis":"y","side":"min","to":"up"}""", "to: expected a number or {mesh, side}"),
            ("""{"mesh":"lamp","axis":"y","side":"min","to":{"mesh":"table"}}""", "to.side: required but missing"),
            ("""{"mesh":"lamp","axis":"y","side":"min"}""", "to: required but missing"),
        })
        {
            var r = await carve.CallToolAsync("align", args);
            Assert.True(IsError(r), args);
            Assert.Contains(mention, TextOf(r));
        }
    }

    [Fact]
    public async Task Section_worked_example_measures_the_cube_and_changes_nothing()
    {
        using var carve = new ToolHarness(workingDirectory: Root);
        await carve.InitializeAsync();
        var tools = await carve.ListToolsAsync();
        Ok(await carve.CallToolAsync("define_mesh", ToolList.Cube(tools)));
        var before = TextOf(await carve.CallToolAsync("get_mesh", "{}"));

        var body = Ok(await carve.CallToolAsync("section", ToolList.Examples(tools, "section").Single()));
        var loop = Assert.Single(body.GetProperty("loops").EnumerateArray());
        Assert.Equal(4, loop.GetProperty("points").GetInt32());
        Assert.True(loop.GetProperty("closed").GetBoolean());
        Assert.Equal(1f, loop.GetProperty("area").GetSingle());
        Assert.Equal(4f, body.GetProperty("length").GetSingle());
        Assert.Equal(1f, body.GetProperty("area").GetSingle());
        Assert.Equal(3, body.GetProperty("axes").GetProperty("u").GetArrayLength());

        Assert.Equal(before, TextOf(await carve.CallToolAsync("get_mesh", "{}")));
        var miss = Ok(await carve.CallToolAsync("section", """{"point":[0,5,0],"normal":[0,1,0]}"""));
        Assert.Empty(miss.GetProperty("loops").EnumerateArray());
        Assert.Equal(JsonValueKind.Null, miss.GetProperty("bounds").ValueKind);
        var bad = await carve.CallToolAsync("section", """{"point":[0,0.5,0],"normal":[0,0,0]}""");
        Assert.True(IsError(bad));
        Assert.Contains("normal: must be a finite, non-zero vector", TextOf(bad));
    }
}
