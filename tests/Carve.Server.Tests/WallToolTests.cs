using System.Text.Json;
using static Carve.Server.Tests.CarveProcess;
using static Carve.Server.Tests.ToolList;

namespace Carve.Server.Tests;

/// <summary>T-284: wall through the tools, on the in-process harness.</summary>
[Trait("Tier", "unit")]
public sealed class WallToolTests() : TempFolderTests("carve-wall")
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
    public async Task The_worked_example_runs_as_written_closed_and_check_reports_only_UV_overlap()
    {
        var (carve, tools) = await StartAsync();
        using var _ = carve;
        Assert.True(Description(tools, "wall").Length <= 3686);
        Assert.Contains("ids and UVs", TextOf(await carve.CallToolAsync("help", """{"tool":"wall"}""")));
        var example = Assert.Single(Examples(tools, "wall"));
        var body = Ok(await carve.CallToolAsync("wall", example));
        Assert.True(body.GetProperty("closed").GetBoolean());
        Assert.Equal(24, body.GetProperty("vertices").GetInt32());
        var check = Ok(await carve.CallToolAsync("check", """{"mesh":"wall"}"""));
        var warnings = check.GetProperty("warnings").EnumerateArray().Select(w => w.ToString()).ToArray();
        Assert.NotEmpty(warnings);
        Assert.All(warnings, w => Assert.Contains("faces have UVs that overlap another face", w));
        Assert.Equal(1, warnings.Length);
        Assert.StartsWith("14 faces", warnings[0]); // every face of the wall
    }

    [Theory]
    [InlineData("""{"length":4,"height":2,"thickness":0.3,"openings":[{"x":1,"y":1,"width":1,"height":0.5},{"x":1.5,"y":1,"width":1,"height":0.5}]}""", "openings[1]: overlaps or touches openings[0]")]
    [InlineData("""{"length":4,"height":2,"thickness":0.3,"openings":[{"x":3.5,"y":1,"width":1,"height":0.5}]}""", "openings[0]: leaves the wall")]
    [InlineData("""{"length":4,"height":2,"thickness":0.3,"openings":[{"x":1,"y":1,"width":1,"height":1}]}""", "openings[0]: reaches the top")]
    [InlineData("""{"length":0,"height":2,"thickness":0.3}""", "length: 0 is not above 0")]
    [InlineData("""{"height":2,"thickness":0.3}""", "length: required")]
    [InlineData("""{"length":4,"height":2,"thickness":0.3,"inward":true}""", "inward")]
    public async Task A_refusal_names_the_argument_and_changes_nothing(string call, string text)
    {
        var (carve, _) = await StartAsync();
        using var _c = carve;
        var result = await carve.CallToolAsync("wall", call);
        Assert.True(IsError(result));
        Assert.Contains(text, TextOf(result));
        Assert.True(IsError(await carve.CallToolAsync("get_mesh", """{"mesh":"mesh"}""")));
    }

    [Fact]
    public async Task A_wall_named_for_a_mesh_replaces_it()
    {
        var (carve, _) = await StartAsync();
        using var _c = carve;
        Ok(await carve.CallToolAsync("wall", """{"name":"w","length":2,"height":2,"thickness":0.2}"""));
        var again = Ok(await carve.CallToolAsync("wall", """{"name":"w","length":3,"height":2,"thickness":0.2}"""));
        Assert.Equal(8, again.GetProperty("vertices").GetInt32());
        Assert.Equal(3, Ok(await carve.CallToolAsync("get_mesh", """{"mesh":"w"}""")).GetProperty("bounds").GetProperty("max")[0].GetSingle(), 1e-5);
    }
}
