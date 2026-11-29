using System.Text.Json;
using static Carve.Server.Tests.CarveProcess;

namespace Carve.Server.Tests;

/// <summary>T-211: <c>mirror</c> through the in-process harness: its worked example run as written, and its refusals.</summary>
[Trait("Tier", "unit")]
public sealed class MirrorToolTests() : TempFolderTests("carve-mirror")
{
    private static JsonElement Ok(JsonElement result)
    {
        Assert.False(IsError(result), TextOf(result));
        return JsonDocument.Parse(TextOf(result)).RootElement;
    }

    private static void Refused(JsonElement result, params string[] mentions)
    {
        Assert.True(IsError(result), TextOf(result));
        foreach (var m in mentions) Assert.Contains(m, TextOf(result), StringComparison.Ordinal);
    }

    private static int[] Ints(JsonElement e) => e.EnumerateArray().Select(x => x.GetInt32()).ToArray();

    private async Task<(ToolHarness Carve, JsonElement Tools)> StartAsync()
    {
        var carve = new ToolHarness(workingDirectory: Root);
        try
        {
            await carve.InitializeAsync();
            var tools = await carve.ListToolsAsync();
            Ok(await carve.CallToolAsync("define_mesh", ToolList.Cube(tools)));
            return (carve, tools);
        }
        catch
        {
            await carve.DisposeAsync();
            throw;
        }
    }

    [Fact]
    public async Task The_worked_example_makes_a_closed_box_of_twelve_vertices_and_ten_faces()
    {
        var (carve, tools) = await StartAsync();
        using var _ = carve;
        Assert.True(ToolList.Description(tools, "mirror").Length <= 3686);

        Ok(await carve.CallToolAsync("delete", """{"faces":[4]}"""));
        var body = Ok(await carve.CallToolAsync("mirror", ToolList.Examples(tools, "mirror").Single()));
        Assert.Equal(12, body.GetProperty("vertices").GetInt32());
        Assert.Equal(10, body.GetProperty("faces").GetInt32());
        Assert.True(body.GetProperty("closed").GetBoolean());
        Assert.Equal([8, 9, 10, 11], Ints(body.GetProperty("created").GetProperty("vertices")));
        Assert.Equal([6, 7, 8, 9, 10], Ints(body.GetProperty("created").GetProperty("faces")));
        Assert.Equal([0, 3, 4, 7], Ints(body.GetProperty("welded")));
        Assert.Equal(0, body.GetProperty("deleted").GetProperty("faces").GetArrayLength());
        Assert.Equal(0, body.GetProperty("split").GetArrayLength());
        Assert.Equal(-1, body.GetProperty("bounds").GetProperty("min")[0].GetDouble());

        // One undo step.
        Ok(await carve.CallToolAsync("undo", "{}"));
        Assert.Equal(8, Ok(await carve.CallToolAsync("get_mesh", "{}")).GetProperty("vertices").EnumerateArray().Count(v => v.ValueKind != JsonValueKind.Null));
    }

    [Fact]
    public async Task Faces_and_at_choose_the_copy_and_the_plane()
    {
        var (carve, _) = await StartAsync();
        using var _ = carve;
        var body = Ok(await carve.CallToolAsync("mirror", """{"axis":"y","at":2,"faces":[1]}"""));
        Assert.Equal(12, body.GetProperty("vertices").GetInt32());
        Assert.Equal(7, body.GetProperty("faces").GetInt32());
        Assert.Equal(4, body.GetProperty("bounds").GetProperty("max")[1].GetDouble(), 1e-6);
    }

    [Fact]
    public async Task Every_refusal_is_named_and_leaves_the_mesh_alone()
    {
        var (carve, _) = await StartAsync();
        using var _ = carve;
        Refused(await carve.CallToolAsync("mirror", "{}"), "axis: required");
        Refused(await carve.CallToolAsync("mirror", """{"axis":"w"}"""), "axis", "\"w\"");
        Refused(await carve.CallToolAsync("mirror", """{"axis":"x","at":"left"}"""), "at: expected a number");
        Refused(await carve.CallToolAsync("mirror", """{"axis":"x","faces":[99]}"""), "99");
        Refused(await carve.CallToolAsync("mirror", """{"axis":"x","plane":1}"""), "plane");
        // The x = 0 face lies wholly in the plane.
        Refused(await carve.CallToolAsync("mirror", """{"axis":"x"}"""), "faces[4]", "delete it first");
        Assert.Equal(6, Ok(await carve.CallToolAsync("get_mesh", "{}")).GetProperty("faces").GetArrayLength());
    }
}
