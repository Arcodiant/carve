extern alias carve;
using System.Text.Json;
using static Carve.Server.Tests.CarveProcess;

namespace Carve.Server.Tests;

/// <summary>T-337 through the tools: relate and unrelate, their help examples on the rover, undo, the file and the script.</summary>
[Trait("Tier", "unit")]
public sealed class RelateToolTests() : TempFolderTests("carve-relate")
{
    private static JsonElement Json(JsonElement result)
    {
        Assert.False(IsError(result), TextOf(result));
        return JsonDocument.Parse(TextOf(result)).RootElement;
    }

    private static async Task<ToolHarness> StartAsync()
    {
        var carve = new ToolHarness(workingDirectory: Paths.RepoRoot);
        await carve.InitializeAsync();
        return carve;
    }

    /// <summary>Each numbered line of a help entry's worked example, as (tool, arguments).</summary>
    private static IEnumerable<(string Tool, string Args)> Steps(string tool) =>
        carve::Carve.Server.HelpTool.Entry(tool)!.Split('\n').Where(l => l.Length > 3 && char.IsDigit(l[0]) && l.Contains(". "))
            .Select(l => l[(l.IndexOf(". ", StringComparison.Ordinal) + 2)..]).Select(l => (l[..l.IndexOf(' ')], l[(l.IndexOf(' ') + 1)..]));

    private static void Done(JsonElement result) => Assert.False(IsError(result), TextOf(result));

    private static string[] Names(ToolHarness carve) => [.. carve.Store.Current.Model.Relationships.Select(r => r.Name)];

    [Fact]
    public async Task The_relate_example_runs_as_written_and_the_six_are_saved_and_read_back()
    {
        await using var carve = await StartAsync();
        var answers = new List<JsonElement>();
        foreach (var (tool, args) in Steps("relate")) answers.Add(Json(await carve.CallToolAsync(tool, args)));
        Assert.Equal(["cab-seat", "mast-seat", "wheel-down", "cab-centre", "wheel-clear", "front-pair"], Names(carve));
        var down = answers[3].GetProperty("relationship");
        Assert.Equal("-y", down.GetProperty("axis").GetString());
        Assert.Equal(0.001, down.GetProperty("tolerance").GetDouble());
        Assert.False(down.TryGetProperty("on", out _));
        Assert.Equal(0.01, answers[5].GetProperty("relationship").GetProperty("min").GetDouble());

        var path = Path.Combine(Root, "related.carve");
        Done(await carve.CallToolAsync("save", JsonSerializer.Serialize(new { path })));
        Assert.Contains("\"carve\": 14,", File.ReadAllText(path));
        Done(await carve.CallToolAsync("clear", "{}"));
        Done(await carve.CallToolAsync("open", JsonSerializer.Serialize(new { path })));
        Assert.Equal(6, carve.Store.Current.Model.Relationships.Count);
        var again = Path.Combine(Root, "again.carve");
        Done(await carve.CallToolAsync("save", JsonSerializer.Serialize(new { path = again })));
        Assert.Equal(File.ReadAllBytes(path), File.ReadAllBytes(again));
    }

    [Fact]
    public async Task The_unrelate_example_runs_as_written_and_undo_steps_each_back()
    {
        await using var carve = await StartAsync();
        var steps = Steps("unrelate").ToList();
        foreach (var (tool, args) in steps) Json(await carve.CallToolAsync(tool, args));
        Assert.Empty(Names(carve));
        Json(await carve.CallToolAsync("undo", "{}"));
        Assert.Equal(["cab-seat"], Names(carve));
        // A relate of the same name replaces it in place, as one step.
        var replaced = Json(await carve.CallToolAsync("relate", """{"name":"cab-seat","kind":"centred_on","a":"Cab","on":"Chassis","axes":"xz"}"""));
        Assert.True(replaced.GetProperty("replaced").GetBoolean());
        Assert.Equal("CentredOn", carve.Store.Current.Model.Relationships.Single().Kind.ToString());
        Json(await carve.CallToolAsync("undo", "{}"));
        Assert.Equal("RestsOn", carve.Store.Current.Model.Relationships.Single().Kind.ToString());
    }

    [Theory]
    [InlineData("""{"name":"r","kind":"touching","a":"Cab"}""", "kind: 'touching' is not a kind")]
    [InlineData("""{"name":"r","kind":"rests_on","a":"Cab","b":"Chassis"}""", "b: rests_on takes no b")]
    [InlineData("""{"name":"r","kind":"clear_of","a":"Cab","on":"Chassis"}""", "on: clear_of takes no on")]
    [InlineData("""{"name":"r","kind":"rests_on","a":"Cab","axis":"+x"}""", "axis: with no on")]
    [InlineData("""{"name":"r","kind":"centred_on","a":"Cab","on":"Chassis"}""", "axes: ")]
    [InlineData("""{"name":"r","kind":"clear_of","a":"Cab","b":"Cab"}""", "b: a and b are both 'Cab'")]
    [InlineData("""{"name":"r","kind":"clear_of","a":"Cab","b":"Nope"}""", "b: no part named 'Nope'")]
    [InlineData("""{"name":"r","kind":"symmetric","a":"Cab","axis":"z","tolerance":0}""", "tolerance: ")]
    [InlineData("""{"name":"r","kind":"symmetric","a":"Cab","axis":"z","at":"0"}""", "at: expected a number")]
    public async Task A_bad_relate_is_a_tool_error_naming_the_argument_and_changes_nothing(string args, string message)
    {
        await using var carve = await StartAsync();
        Done(await carve.CallToolAsync("open", """{"path":"samples/rover.carve"}"""));
        var result = await carve.CallToolAsync("relate", args);
        Assert.True(IsError(result));
        Assert.Contains(message, TextOf(result));
        Assert.Empty(Names(carve));
    }

    [Fact]
    public async Task Unrelate_of_an_unknown_name_lists_the_ones_there_are()
    {
        await using var carve = await StartAsync();
        foreach (var (tool, args) in Steps("unrelate").Take(2)) Json(await carve.CallToolAsync(tool, args));
        var result = await carve.CallToolAsync("unrelate", """{"name":"zz"}""");
        Assert.True(IsError(result));
        Assert.Contains("the relationships are 'cab-seat'", TextOf(result));
    }

    [Fact]
    public async Task A_deleted_part_keeps_its_relationship_and_a_script_replays_relate_and_unrelate()
    {
        await using var carve = await StartAsync();
        Json(await carve.CallToolAsync("define_mesh", """{"name":"a","vertices":[[0,0,0],[1,0,0],[1,0,1]],"faces":[[0,2,1]]}"""));
        Json(await carve.CallToolAsync("define_mesh", """{"name":"b","vertices":[[0,1,0],[1,1,0],[1,1,1]],"faces":[[0,2,1]]}"""));
        Json(await carve.CallToolAsync("relate", """{"name":"gap","kind":"clear_of","a":"a","b":"b","min":0.5}"""));
        Json(await carve.CallToolAsync("relate", """{"name":"tmp","kind":"rests_on","a":"a"}"""));
        Json(await carve.CallToolAsync("unrelate", """{"name":"tmp"}"""));
        Json(await carve.CallToolAsync("delete_mesh", """{"mesh":"b"}"""));
        Assert.Equal(["gap"], Names(carve));

        var script = Path.Combine(Root, "related.carvescript");
        Done(await carve.CallToolAsync("save_script", JsonSerializer.Serialize(new { path = script })));
        var text = File.ReadAllText(script);
        Assert.Contains("relate(", text);
        Assert.Contains("unrelate(", text);
        Done(await carve.CallToolAsync("clear", "{}"));
        Done(await carve.CallToolAsync("run_script", JsonSerializer.Serialize(new { path = script })));
        Assert.Equal(["gap"], Names(carve));
    }
}
