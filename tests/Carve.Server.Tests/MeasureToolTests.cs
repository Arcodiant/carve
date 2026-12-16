extern alias carve;
using System.Text.Json;
using static Carve.Server.Tests.CarveProcess;

namespace Carve.Server.Tests;

/// <summary>T-338 through the tools: measure and cast_ray on the rover, their help examples and every error.</summary>
[Trait("Tier", "unit")]
public sealed class MeasureToolTests
{
    private static async Task<ToolHarness> StartAsync()
    {
        var carve = new ToolHarness(workingDirectory: Paths.RepoRoot);
        await carve.InitializeAsync();
        Assert.False(IsError(await carve.CallToolAsync("open", """{"path":"samples/rover.carve"}""")));
        return carve;
    }

    private static JsonElement Json(JsonElement result)
    {
        Assert.False(IsError(result), TextOf(result));
        return JsonDocument.Parse(TextOf(result)).RootElement;
    }

    private static async Task<JsonElement> Call(ToolHarness carve, string tool, string args) => Json(await carve.CallToolAsync(tool, args));

    private static IEnumerable<(string Tool, string Args)> Steps(string tool) =>
        carve::Carve.Server.HelpTool.Entry(tool)!.Split('\n').Where(l => l.Length > 3 && char.IsDigit(l[0]) && l.Contains(". "))
            .Select(l => l[(l.IndexOf(". ", StringComparison.Ordinal) + 2)..]).Select(l => (l[..l.IndexOf(' ')], l[(l.IndexOf(' ') + 1)..]));

    private static double[] Point(JsonElement e, string name) => [.. e.GetProperty(name).EnumerateArray().Select(x => x.GetDouble())];

    [Fact]
    public async Task The_help_examples_run_as_written_and_the_descriptions_examples_answer_as_they_say()
    {
        await using var carve = await StartAsync();
        foreach (var tool in new[] { "measure", "cast_ray" })
            foreach (var (t, args) in Steps(tool).Where(s => s.Tool != "open")) Assert.False(IsError(await carve.CallToolAsync(t, args)), $"{t} {args}");
        Assert.Equal(0.02, (await Call(carve, "measure", """{"kind":"distance","a":"Wheel_FL","b":"Chassis"}""")).GetProperty("distance").GetDouble(), 1e-5);
        var hits = (await Call(carve, "cast_ray", """{"origin":[0.5,2,0],"direction":[0,-1,0]}""")).GetProperty("hits").EnumerateArray().ToArray();
        Assert.Equal("Cab", hits[0].GetProperty("part").GetString());
        Assert.Equal(0.6, hits[0].GetProperty("distance").GetDouble(), 1e-5);
        Assert.Equal("Chassis", hits[1].GetProperty("part").GetString());
        Assert.True(hits[0].GetProperty("front").GetBoolean());
        Assert.Equal(0.6, hits[0].GetProperty("point").EnumerateArray().Select(x => x.GetDouble()).ElementAt(1) - 0.8 - 0, 1e-5); // the cab's top, y = 1.4
        Assert.Equal(hits.Select(h => h.GetProperty("distance").GetDouble()).Order(), hits.Select(h => h.GetProperty("distance").GetDouble()));
    }

    [Fact]
    public async Task Every_kind_answers_on_the_rover_and_an_instance_is_measured_through_its_source_placed()
    {
        await using var carve = await StartAsync();
        var d = await Call(carve, "measure", """{"kind":"distance","a":"Wheel_FL","b":"Chassis"}""");
        Assert.Equal(0.62, Point(d, "a_point")[2], 1e-5);
        Assert.Equal(0.6, Point(d, "b_point")[2], 1e-5);
        // Wheel_RR is an instance of Wheel_FL, placed at z = -0.62.
        var rr = await Call(carve, "measure", """{"kind":"distance","a":"Wheel_RR","b":"Chassis"}""");
        Assert.Equal(0.02, rr.GetProperty("distance").GetDouble(), 1e-5);
        Assert.Equal(-0.62, Point(rr, "a_point")[2], 1e-5);

        var gap = await Call(carve, "measure", """{"kind":"gap","a":"Wheel_FL","b":"Chassis","axis":"-z"}""");
        Assert.Equal(0.02, gap.GetProperty("gap").GetDouble(), 1e-5);
        var never = await Call(carve, "measure", """{"kind":"gap","a":"Wheel_FL","b":"Chassis","axis":"+y"}""");
        Assert.Equal(JsonValueKind.Null, never.GetProperty("gap").ValueKind);
        Assert.Contains("never meet", never.GetProperty("note").GetString());
        Assert.Equal(0, (await Call(carve, "measure", """{"kind":"gap","a":"Cab","b":"Chassis","axis":"-y"}""")).GetProperty("gap").GetDouble(), 1e-5);

        var apart = await Call(carve, "measure", """{"kind":"overlap","a":"Cab","b":"Chassis"}""");
        Assert.False(apart.GetProperty("crossing").GetBoolean());
        Assert.Equal(0, apart.GetProperty("count").GetInt32());
        Assert.False(apart.GetProperty("a_inside_b").GetBoolean());

        var c = await Call(carve, "measure", """{"kind":"clearance","a":"Wheel_FL"}""");
        Assert.Equal("Chassis", c.GetProperty("nearest").GetString());
        Assert.Equal(0.02, c.GetProperty("distance").GetDouble(), 1e-5);
    }

    [Fact]
    public async Task A_part_sunk_into_another_crosses_and_its_gap_is_negative()
    {
        await using var carve = await StartAsync();
        Json(await carve.CallToolAsync("move", """{"mesh":"Cab","vertices":{"where":"all"},"by":[0,-0.1,0]}"""));
        var o = await Call(carve, "measure", """{"kind":"overlap","a":"Cab","b":"Chassis"}""");
        Assert.True(o.GetProperty("crossing").GetBoolean());
        Assert.True(o.GetProperty("count").GetInt32() > 0);
        Assert.Equal(Math.Min(20, o.GetProperty("count").GetInt32()), o.GetProperty("pairs").GetArrayLength());
        Assert.True((await Call(carve, "measure", """{"kind":"gap","a":"Cab","b":"Chassis","axis":"-y"}""")).GetProperty("gap").GetDouble() < 0);
        Assert.Equal(0, (await Call(carve, "measure", """{"kind":"distance","a":"Cab","b":"Chassis"}""")).GetProperty("distance").GetDouble());
    }

    [Fact]
    public async Task An_open_container_says_containment_was_not_tested_and_a_lone_part_has_no_nearest()
    {
        await using var carve = new ToolHarness();
        await carve.InitializeAsync();
        Json(await carve.CallToolAsync("define_mesh", """{"name":"p","vertices":[[0,0,0],[1,0,0],[1,0,1],[0,0,1]],"faces":[[0,3,2,1]]}"""));
        var lone = await Call(carve, "measure", """{"kind":"clearance","a":"p"}""");
        Assert.Equal(JsonValueKind.Null, lone.GetProperty("nearest").ValueKind);
        Json(await carve.CallToolAsync("define_mesh", """{"name":"q","vertices":[[0,1,0],[1,1,0],[1,1,1],[0,1,1]],"faces":[[0,3,2,1]]}"""));
        var o = await Call(carve, "measure", """{"kind":"overlap","a":"p","b":"q"}""");
        Assert.Equal("not tested (open)", o.GetProperty("a_inside_b").GetString());
        Assert.Equal("not tested (open)", o.GetProperty("b_inside_a").GetString());
    }

    [Fact]
    public async Task Neither_tool_changes_the_model_or_journals()
    {
        await using var carve = await StartAsync();
        var (model, entries) = (carve.Store.Current, carve.Store.Journal.Count);
        await Call(carve, "measure", """{"kind":"clearance","a":"Cab"}""");
        await Call(carve, "cast_ray", """{"origin":[0.5,2,0],"direction":[0,-1,0]}""");
        Assert.Same(model.Model, carve.Store.Current.Model);
        Assert.Equal(entries, carve.Store.Journal.Count);
    }

    [Fact]
    public async Task The_ray_takes_reach_and_ignore()
    {
        await using var carve = await StartAsync();
        Assert.Single((await Call(carve, "cast_ray", """{"origin":[0.5,2,0],"direction":[0,-1,0],"reach":1}""")).GetProperty("hits").EnumerateArray());
        var behind = (await Call(carve, "cast_ray", """{"origin":[0.5,2,0],"direction":[0,-1,0],"ignore":["Cab"]}""")).GetProperty("hits")[0];
        Assert.Equal("Chassis", behind.GetProperty("part").GetString());
        Assert.Equal(1.2, behind.GetProperty("distance").GetDouble(), 1e-5);
    }

    [Theory]
    [InlineData("measure", """{"a":"Cab"}""", "kind: required")]
    [InlineData("measure", """{"kind":"touch","a":"Cab"}""", "kind: 'touch' is not a kind")]
    [InlineData("measure", """{"kind":"distance","a":"Nope","b":"Cab"}""", "a: no part named 'Nope'")]
    [InlineData("measure", """{"kind":"distance","a":"Cab","b":"Nope"}""", "b: no part named 'Nope'")]
    [InlineData("measure", """{"kind":"distance","a":"Cab"}""", "b: distance needs b")]
    [InlineData("measure", """{"kind":"overlap","a":"Cab"}""", "b: overlap needs b")]
    [InlineData("measure", """{"kind":"gap","a":"Cab","b":"Chassis"}""", "axis: gap needs an axis")]
    [InlineData("measure", """{"kind":"gap","a":"Cab","b":"Chassis","axis":"up"}""", "axis: 'up' is not one of")]
    [InlineData("measure", """{"kind":"clearance","a":"Cab","b":"Chassis"}""", "b: clearance takes no b")]
    [InlineData("measure", """{"kind":"distance","a":"Cab","b":"Chassis","axis":"+y"}""", "axis: distance takes no axis")]
    [InlineData("measure", """{"kind":"distance","a":"Cab","b":"Cab"}""", "b: 'Cab' is a as well")]
    [InlineData("measure", """{"kind":"distance","a":"Cab","b":"Chassis","mode":1}""", "mode")]
    [InlineData("cast_ray", """{"direction":[0,-1,0]}""", "origin: required")]
    [InlineData("cast_ray", """{"origin":[0,0,0]}""", "direction: required")]
    [InlineData("cast_ray", """{"origin":[0,0,0],"direction":[0,0,0]}""", "direction: [0, 0, 0] has no direction")]
    [InlineData("cast_ray", """{"origin":[0,0,0],"direction":[0,1,0],"reach":0}""", "reach: 0 is not above 0")]
    [InlineData("cast_ray", """{"origin":[0,0,0],"direction":[0,1,0],"ignore":["Nope"]}""", "ignore: no part named 'Nope'")]
    [InlineData("cast_ray", """{"origin":[0,0,0],"direction":[0,1,0],"ignore":"Cab"}""", "ignore: expected an array")]
    public async Task Each_error_names_its_argument(string tool, string args, string message)
    {
        await using var carve = await StartAsync();
        var result = await carve.CallToolAsync(tool, args);
        Assert.True(IsError(result), TextOf(result));
        Assert.Contains(message, TextOf(result));
    }

    [Fact]
    public async Task An_empty_part_is_refused()
    {
        await using var carve = await StartAsync();
        Json(await carve.CallToolAsync("define_part", """{"part":"Hollow"}"""));
        var result = await carve.CallToolAsync("measure", """{"kind":"clearance","a":"Hollow"}""");
        Assert.True(IsError(result));
        Assert.Contains("a: ", TextOf(result));
    }
}
