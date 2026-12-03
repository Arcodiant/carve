extern alias carve;
using System.Text.Json;
using static Carve.Server.Tests.CarveProcess;
using static Carve.Server.Tests.ToolList;

namespace Carve.Server.Tests;

/// <summary>T-286: sweep through the tools, on the in-process harness.</summary>
[Trait("Tier", "unit")]
public sealed class SweepToolTests() : TempFolderTests("carve-sweep")
{
    private const string Tri = "\"outline\":[[0,0],[0.1,0],[0,0.1]]";
    private const string Run = "\"path\":[[0,0,0],[1,0,0]]";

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
    public async Task The_worked_example_runs_as_written_closed_and_check_is_silent()
    {
        var (carve, tools) = await StartAsync();
        using var _ = carve;
        Assert.True(Description(tools, "sweep").Length <= 3686);
        Assert.Contains("ids and UVs", TextOf(await carve.CallToolAsync("help", """{"tool":"sweep"}""")));
        var body = Ok(await carve.CallToolAsync("sweep", Assert.Single(Examples(tools, "sweep"))));
        Assert.True(body.GetProperty("closed").GetBoolean());
        Assert.Equal(24, body.GetProperty("vertices").GetInt32());
        Assert.Equal(24, body.GetProperty("faces").GetInt32());
        var warnings = Ok(await carve.CallToolAsync("check", """{"mesh":"frame"}""")).GetProperty("warnings").EnumerateArray().Select(w => w.ToString()).ToArray();
        Assert.Empty(warnings); // marked tiling (T-298)
    }

    [Fact]
    public async Task Inward_marks_the_mesh_interior_and_check_accepts_it_while_outward_does_not()
    {
        var (carve, _) = await StartAsync();
        using var _c = carve;
        Ok(await carve.CallToolAsync("sweep", $$"""{"name":"s",{{Tri}},{{Run}},"inward":true}"""));
        Assert.True(Ok(await carve.CallToolAsync("get_mesh", """{"mesh":"s"}""")).GetProperty("interior").GetBoolean());
        Assert.Empty(Ok(await carve.CallToolAsync("check", """{"mesh":"s"}""")).GetProperty("problems").EnumerateArray());
        // Replacing it outward clears the flag, and check is again silent about winding.
        Ok(await carve.CallToolAsync("sweep", $$"""{"name":"s",{{Tri}},{{Run}}}"""));
        Assert.False(Ok(await carve.CallToolAsync("get_mesh", """{"mesh":"s"}""")).TryGetProperty("interior", out _));
        Assert.Empty(Ok(await carve.CallToolAsync("check", """{"mesh":"s"}""")).GetProperty("problems").EnumerateArray());
    }

    [Theory]
    [InlineData("""{"outline":[[0,0],[1,0]],"path":[[0,0,0],[1,0,0]]}""", "outline: 2 points")]
    [InlineData("""{"outline":[[0,0],[1,0],[0,1]],"path":[[0,0,0]]}""", "path: 1 points; at least 2")]
    [InlineData("""{"outline":[[0,0],[1,0],[0,1]],"path":[[0,0,0],[0,1,0]]}""", "path[0]: the segment to path[1] is parallel to up")]
    [InlineData("""{"outline":[[0,0],[1,0],[0,1]],"path":[[0,0,0],[1,0,0]],"up":[0,0]}""", "up: expected 3 numbers")]
    [InlineData("""{"outline":[[0,0],[1,0,5],[0,1]],"path":[[0,0,0],[1,0,0]]}""", "outline[1]: expected 2 numbers")]
    [InlineData("""{"path":[[0,0,0],[1,0,0]]}""", "outline: required")]
    [InlineData("""{"outline":[[0,0],[1,0],[0,1]],"path":[[0,0,0],[1,0,0]],"closed":"yes"}""", "closed")]
    [InlineData("""{"outline":[[0,0],[1,0],[0,1]],"path":[[0,0,0],[1,0,0]],"radius":1}""", "radius")]
    public async Task A_refusal_names_the_argument_and_changes_nothing(string call, string text)
    {
        var (carve, _) = await StartAsync();
        using var _c = carve;
        var result = await carve.CallToolAsync("sweep", call);
        Assert.True(IsError(result));
        Assert.Contains(text, TextOf(result));
        Assert.True(IsError(await carve.CallToolAsync("get_mesh", """{"mesh":"mesh"}""")));
    }

    [Fact]
    public async Task A_sweep_named_for_a_mesh_replaces_it()
    {
        var (carve, _) = await StartAsync();
        using var _c = carve;
        Ok(await carve.CallToolAsync("sweep", $$"""{"name":"s",{{Tri}},{{Run}}}"""));
        var again = Ok(await carve.CallToolAsync("sweep", $$"""{"name":"s",{{Tri}},"path":[[0,0,0],[1,0,0],[1,0,1]]}"""));
        Assert.Equal(9, again.GetProperty("vertices").GetInt32());
    }

    [Fact]
    public void A_Build_that_throws_on_accepted_input_is_a_refusal_not_an_exception()
    {
        // The backstop behind Sweep.Problems, which tests each segment's side faces as Build places them: no input reached it in the 40,000-path randomized check run after RV-137's fix, so it is tested directly.
        var mesh = carve::Carve.Server.MeshToolSupport.TryBuild("sweep", () => throw new InvalidOperationException("face is self-intersecting"), out var refusal);
        Assert.Null(mesh);
        Assert.True(refusal!.IsError);
        Assert.Contains("face is self-intersecting", TextOf(JsonSerializer.SerializeToElement(refusal)));
    }
}
