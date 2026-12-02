using System.Text.Json;
using Carve.Core.Tests;
using static Carve.Server.Tests.CarveProcess;
using static Carve.Server.Tests.ToolList;

namespace Carve.Server.Tests;

/// <summary>T-277: decimate through the tools, on the in-process harness.</summary>
[Trait("Tier", "unit")]
public sealed class DecimateToolTests() : TempFolderTests("carve-decimate")
{
    private static JsonElement Ok(JsonElement result)
    {
        Assert.False(IsError(result), TextOf(result));
        return JsonDocument.Parse(TextOf(result)).RootElement;
    }

    [Fact]
    public async Task A_displaced_tessellated_cube_is_thinned_in_one_step_and_one_undo_takes_it_back()
    {
        await using var carve = new ToolHarness(workingDirectory: Root);
        await carve.InitializeAsync();
        var tools = await carve.ListToolsAsync();
        Ok(await carve.CallToolAsync("define_mesh", Cube(tools)));
        Ok(await carve.CallToolAsync("tessellate", """{"max_edge":0.1}"""));
        var dense = Ok(await carve.CallToolAsync("get_mesh", "{}")).GetRawText();

        var body = Ok(await carve.CallToolAsync("decimate", """{"tolerance":0.01,"verbosity":"full"}"""));

        var report = body.GetProperty("decimated");
        Assert.True(report.GetProperty("faces_after").GetInt32() < report.GetProperty("faces_before").GetInt32() / 2);
        Assert.Equal(report.GetProperty("faces_after").GetInt32(), body.GetProperty("faces").GetInt32());
        Assert.True(body.GetProperty("closed").GetBoolean());
        Assert.Empty(body.GetProperty("warnings").EnumerateArray());
        Assert.Equal((report.GetProperty("faces_before").GetInt32() - report.GetProperty("faces_after").GetInt32()),
            body.GetProperty("deleted").GetProperty("faces").GetArrayLength());

        Assert.Equal("decimate", Ok(await carve.CallToolAsync("undo", "{}")).GetProperty("undone").GetString());
        Assert.Equal(dense, Ok(await carve.CallToolAsync("get_mesh", "{}")).GetRawText());
    }

    [Fact]
    public async Task The_example_runs_a_group_and_a_face_budget_stops_at_the_budget()
    {
        await using var carve = new ToolHarness(workingDirectory: Root);
        await carve.InitializeAsync();
        var tools = await carve.ListToolsAsync();
        Ok(await carve.CallToolAsync("define_mesh", Cube(tools)));
        Ok(await carve.CallToolAsync("define_group", """{"name":"wear","faces":[3]}"""));
        Ok(await carve.CallToolAsync("tessellate", """{"max_edge":0.1,"group":"wear"}"""));
        var example = Examples(tools, "decimate").Single();
        Assert.Contains("\"group\":\"wear\"", example);
        Assert.True(Ok(await carve.CallToolAsync("decimate", example)).GetProperty("closed").GetBoolean());
        Assert.True(Description(tools, "decimate").Length <= 3686);
    }

    [Fact]
    public async Task A_budget_below_what_the_refusals_allow_is_warned_of_and_the_cube_stays_closed()
    {
        await using var carve = new ToolHarness(workingDirectory: Root);
        await carve.InitializeAsync();
        var tools = await carve.ListToolsAsync();
        Ok(await carve.CallToolAsync("define_mesh", Cube(tools)));
        Ok(await carve.CallToolAsync("tessellate", """{"max_edge":0.5}"""));

        var body = Ok(await carve.CallToolAsync("decimate", """{"max_faces":1}"""));

        Assert.True(body.GetProperty("decimated").GetProperty("faces_after").GetInt32() >= 4);
        Assert.True(body.GetProperty("closed").GetBoolean());
        Assert.Contains(body.GetProperty("warnings").EnumerateArray(), w => w.GetString()!.StartsWith("max_faces 1 not reached", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Each_refusal_names_what_is_wrong_and_changes_nothing()
    {
        await using var carve = new ToolHarness(workingDirectory: Root);
        await carve.InitializeAsync();
        var tools = await carve.ListToolsAsync();
        Ok(await carve.CallToolAsync("define_mesh", Cube(tools)));
        var before = TextOf(await carve.CallToolAsync("get_mesh", "{}"));
        foreach (var (args, expect) in new[]
        {
            ("""{}""", "give at least one"),
            ("""{"tolerance":0}""", "tolerance: 0 is not above 0"),
            ("""{"max_faces":0}""", "max_faces"),
            ("""{"tolerance":0.1}""", "faces[0]"),
            ("""{"tolerance":0.1,"group":"nope"}""", "nope"),
            ("""{"tolerance":0.1,"faces":[1],"group":"g"}""", "not both"),
            ("""{"tolerance":0.1,"bogus":1}""", "bogus"),
        })
        {
            var result = await carve.CallToolAsync("decimate", args);
            Assert.True(IsError(result), args);
            Assert.Contains(expect, TextOf(result));
        }
        Assert.Equal(before, TextOf(await carve.CallToolAsync("get_mesh", "{}")));
    }
}
