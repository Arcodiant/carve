using System.Text.Json;
using static Carve.Server.Tests.CarveProcess;
using static Carve.Server.Tests.ToolList;

namespace Carve.Server.Tests;

/// <summary>T-285: prism through the tools, on the in-process harness.</summary>
[Trait("Tier", "unit")]
public sealed class PrismToolTests() : TempFolderTests("carve-prism")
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

    // Metre UVs share ranges between caps and sides, so UV overlap is the one thing check says (as T-284 ruled for wall).
    private static void OnlyOverlap(JsonElement check) =>
        Assert.All(check.GetProperty("warnings").EnumerateArray().Select(w => w.ToString()), w => Assert.Contains("overlap", w));

    [Fact]
    public async Task The_worked_example_runs_as_written_closed_and_check_is_silent_and_inward_is_interior()
    {
        var (carve, tools) = await StartAsync();
        using var _ = carve;
        Assert.True(Description(tools, "prism").Length <= 3686);
        Assert.Contains("ids and UVs", TextOf(await carve.CallToolAsync("help", """{"tool":"prism"}""")));
        var example = Assert.Single(Examples(tools, "prism"));
        var body = Ok(await carve.CallToolAsync("prism", example));
        Assert.True(body.GetProperty("closed").GetBoolean());
        Assert.Equal(16, body.GetProperty("vertices").GetInt32());
        OnlyOverlap(Ok(await carve.CallToolAsync("check", """{"mesh":"slab"}""")));

        Ok(await carve.CallToolAsync("prism", """{"name":"niche","outline":[[0,0],[0.8,0],[0.8,1],[0,1]],"depth":0.4,"inward":true}"""));
        Assert.True(Ok(await carve.CallToolAsync("get_mesh", """{"mesh":"niche"}""")).GetProperty("interior").GetBoolean());
        OnlyOverlap(Ok(await carve.CallToolAsync("check", """{"mesh":"niche"}""")));
        // Replaced outward, the flag goes (set as given).
        Ok(await carve.CallToolAsync("prism", """{"name":"niche","outline":[[0,0],[0.8,0],[0.8,1],[0,1]],"depth":0.4}"""));
        Assert.False(Ok(await carve.CallToolAsync("get_mesh", """{"mesh":"niche"}""")).TryGetProperty("interior", out var _flag));
    }

    [Theory]
    [InlineData("""{"outline":[[0,0],[1,0]],"depth":1}""", "outline: 2 points")]
    [InlineData("""{"outline":[[0,0],[1,0],[1,1]],"depth":0}""", "depth: 0 is not above 0")]
    [InlineData("""{"depth":1}""", "outline: required")]
    [InlineData("""{"outline":[[0,0],[4,0],[4,4],[0,4]],"holes":[[[1,1],[5,1],[5,2]]],"depth":1}""", "holes[0]")]
    [InlineData("""{"outline":[[0,0],[1,"a"],[1,1]],"depth":1}""", "outline[1][1]")]
    public async Task A_refusal_names_the_argument_and_changes_nothing(string call, string text)
    {
        var (carve, _) = await StartAsync();
        using var _c = carve;
        var result = await carve.CallToolAsync("prism", call);
        Assert.True(IsError(result));
        Assert.Contains(text, TextOf(result));
        Assert.True(IsError(await carve.CallToolAsync("get_mesh", """{"mesh":"mesh"}""")));
    }
}
