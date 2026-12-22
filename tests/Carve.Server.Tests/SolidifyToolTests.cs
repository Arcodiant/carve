extern alias carve;
using System.Text.Json;
using Carve.Core.Tests;
using static Carve.Server.Tests.CarveProcess;
using static Carve.Server.Tests.ToolList;

namespace Carve.Server.Tests;

/// <summary>T-314: solidify through the tools, on the in-process harness.</summary>
[Trait("Tier", "unit")]
public sealed class SolidifyToolTests() : TempFolderTests("carve-solidify")
{
    private static string Strip => carve::Carve.Server.SolidifyTool.Strip.Replace("{\"vertices\"", "{\"name\":\"Mudguard\",\"vertices\"");

    private static string SamplePath()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(dir.FullName, "samples", "gatehouse.carve"))) dir = dir.Parent!;
        return Path.Combine(dir.FullName, "samples", "mudguard.carve");
    }

    private static JsonElement Ok(JsonElement result)
    {
        Assert.False(IsError(result), TextOf(result));
        return JsonDocument.Parse(TextOf(result)).RootElement;
    }

    private static int[] Ints(JsonElement list) => list.EnumerateArray().Select(i => i.GetInt32()).ToArray();

    private async Task<(ToolHarness Carve, JsonElement Tools)> StartAsync(string define)
    {
        var carve = new ToolHarness(workingDirectory: Root);
        try
        {
            await carve.InitializeAsync();
            var tools = await carve.ListToolsAsync();
            Ok(await carve.CallToolAsync("define_mesh", define));
            return (carve, tools);
        }
        catch
        {
            await carve.DisposeAsync();
            throw;
        }
    }

    [Fact]
    public async Task The_description_fits_and_its_example_is_the_one_the_tool_holds()
    {
        var (carve, tools) = await StartAsync(Strip);
        using var _ = carve;
        var text = Description(tools, "solidify");
        Assert.True(text.Length <= 3686, $"{text.Length} characters");
        Assert.Equal([carve::Carve.Server.SolidifyTool.Example], Examples(text));
        Assert.Contains(carve::Carve.Server.SolidifyTool.Strip, text);
        Assert.Contains("""More: help {"tool":"solidify"}""", text);
        Assert.Equal([carve::Carve.Server.SolidifyTool.Example], Examples(carve::Carve.Server.HelpTool.Entry("solidify")!));
        Assert.Contains("inside-out", text);
    }

    /// <summary>The worked example, coloured on every face, is samples/mudguard.carve, as the Core builds it; one undo restores the mesh.</summary>
    [Fact]
    public async Task The_example_makes_the_sample_reports_its_ids_and_one_undo_restores_the_mesh_byte_for_byte()
    {
        var (carve, tools) = await StartAsync(Strip);
        using var _ = carve;
        var before = TextOf(await carve.CallToolAsync("get_mesh", "{}"));

        var body = Ok(await carve.CallToolAsync("solidify", Examples(tools, "solidify").Single()));

        Assert.True(body.GetProperty("closed").GetBoolean());
        Assert.Empty(body.GetProperty("warnings").EnumerateArray());
        Assert.Equal(36, body.GetProperty("vertices").GetInt32());
        Assert.Equal(34, body.GetProperty("faces").GetInt32());
        var created = body.GetProperty("created");
        Assert.Equal(Enumerable.Range(18, 18), Ints(created.GetProperty("vertices")));
        Assert.Equal(Enumerable.Range(8, 26), Ints(created.GetProperty("faces")));
        Assert.Empty(body.GetProperty("deleted").GetProperty("vertices").EnumerateArray());
        Assert.Empty(body.GetProperty("deleted").GetProperty("faces").EnumerateArray());
        var rims = body.GetProperty("rims");
        Assert.Equal(18, rims.GetProperty("count").GetInt32());
        Assert.Equal(Enumerable.Range(16, 10), Ints(rims.GetProperty("first")));
        Assert.Equal(18, body.GetProperty("moved").GetProperty("count").GetInt32());

        Assert.False(IsError(await carve.CallToolAsync("set_colour", $$"""{"colour":"#4B5320","faces":[{{string.Join(",", Enumerable.Range(0, 34))}}]}""")));
        Assert.False(IsError(await carve.CallToolAsync("save", """{"path":"mudguard.carve"}""")));
        var made = File.ReadAllText(Path.Combine(Root, "mudguard.carve")).ReplaceLineEndings("\n");
        Assert.Equal(File.ReadAllText(SamplePath()).ReplaceLineEndings("\n"), made);

        Ok(await carve.CallToolAsync("undo", "{}"));
        var undone = Ok(await carve.CallToolAsync("undo", "{}"));
        Assert.Equal("solidify", undone.GetProperty("undone").GetString());
        Assert.Equal(before, TextOf(await carve.CallToolAsync("get_mesh", "{}")));
    }

    [Fact]
    public async Task Verbosity_silent_says_only_ok_and_full_lists_every_rim_and_moves_nothing_at_offset_minus_1()
    {
        var (carve, _) = await StartAsync(Strip);
        using var _c = carve;
        Assert.Equal("""{"ok":true}""", TextOf(await carve.CallToolAsync("solidify", """{"thickness":0.03,"verbosity":"silent"}""")));
        Ok(await carve.CallToolAsync("undo", "{}"));
        var body = Ok(await carve.CallToolAsync("solidify", """{"thickness":0.03,"verbosity":"full"}"""));
        Assert.Equal(Enumerable.Range(16, 18), Ints(body.GetProperty("rims")));
        Assert.Empty(body.GetProperty("moved").EnumerateArray());
    }

    [Theory]
    [InlineData("""{}""", "thickness: required but missing")]
    [InlineData("""{"thickness":"x"}""", "thickness: expected a number")]
    [InlineData("""{"thickness":0}""", "0 is not a thickness")]
    [InlineData("""{"thickness":-1}""", "-1 is not a thickness")]
    [InlineData("""{"thickness":0.1,"offset":2}""", "2 is not an offset")]
    [InlineData("""{"thickness":0.1,"offset":"x"}""", "offset: expected a number")]
    [InlineData("""{"thickness":0.1,"extra":1}""", "extra")]
    [InlineData("""{"thickness":0.1,"mesh":"nope"}""", "nope")]
    [InlineData("""{"thickness":5}""", "folds the wall here")]
    public async Task A_bad_call_is_a_tool_error_and_changes_nothing(string arguments, string expected)
    {
        var (carve, _) = await StartAsync(Strip);
        using var _c = carve;
        var before = TextOf(await carve.CallToolAsync("get_mesh", "{}"));
        var result = await carve.CallToolAsync("solidify", arguments);
        Assert.True(IsError(result));
        Assert.Contains(expected, TextOf(result));
        Assert.Equal(before, TextOf(await carve.CallToolAsync("get_mesh", "{}")));
    }

    [Theory]
    [InlineData("""{"name":"m","vertices":[[0,0,0],[1,0,0],[1,0,1]],"faces":[[0,1,2],[0,1,2]]}""", "is on 2 faces that wind the same way along it")]
    [InlineData("""{"name":"m","vertices":[[0,0,0],[3,0,0],[3,3,0],[0,3,0],[1,1,0],[2,1,0],[2,2,0],[1,2,0]],"faces":[{"loop":[0,1,2,3],"holes":[[7,6,5,4]]}]}""", "faces[0]: has holes")]
    public async Task The_cores_structural_refusals_come_through_the_tool(string mesh, string expected)
    {
        var (carve, _) = await StartAsync(mesh);
        using var _c = carve;
        var before = TextOf(await carve.CallToolAsync("get_mesh", "{}"));
        var result = await carve.CallToolAsync("solidify", """{"thickness":0.05}""");
        Assert.True(IsError(result));
        Assert.Contains(expected, TextOf(result));
        Assert.Equal(before, TextOf(await carve.CallToolAsync("get_mesh", "{}")));
    }

    /// <summary>The filter's ruling on T-313's departure (2): a hollow closed mesh is what check calls inside-out today. This pins what the description says; update it when check understands nested shells.</summary>
    [Fact]
    public async Task A_solidified_closed_mesh_is_hollow_and_check_reports_only_its_inner_shell_as_inside_out()
    {
        var (carve, _) = await StartAsync("""{"name":"cube","vertices":[[-0.5,-0.5,0.5],[0.5,-0.5,0.5],[0.5,0.5,0.5],[-0.5,0.5,0.5],[-0.5,-0.5,-0.5],[0.5,-0.5,-0.5],[0.5,0.5,-0.5],[-0.5,0.5,-0.5]],"faces":[[0,1,2,3],[5,4,7,6],[1,5,6,2],[4,0,3,7],[3,2,6,7],[4,5,1,0]]}""");
        using var _c = carve;
        var body = Ok(await carve.CallToolAsync("solidify", """{"thickness":0.1,"offset":-1}"""));
        Assert.Equal(16, body.GetProperty("vertices").GetInt32());
        Assert.Equal(12, body.GetProperty("faces").GetInt32());
        Assert.Equal(0, body.GetProperty("rims").GetProperty("count").GetInt32());
        var check = TextOf(await carve.CallToolAsync("check", "{}"));
        var doc = JsonDocument.Parse(check).RootElement;
        var problems = doc.GetProperty("problems").EnumerateArray().ToArray();
        var problem = Assert.Single(problems);
        Assert.Equal("inside-out", problem.GetProperty("check").GetString());
        Assert.Equal("shells[1]", problem.GetProperty("element").GetString());
    }

    /// <summary>RV-175 (B-36): a quad's rims are hard along both shells only; the 4 short edges where two rims meet (0-4, 1-5, 2-6, 3-7) stay soft and the rims bend 45 degrees at them under smooth shading.</summary>
    [Fact]
    public async Task The_short_edges_between_two_rims_stay_soft_and_only_the_edges_along_the_shells_are_hard()
    {
        var (carve, _) = await StartAsync("""{"name":"quad","vertices":[[0,0,0],[1,0,0],[1,1,0],[0,1,0]],"faces":[[0,1,2,3]]}""");
        using var _c = carve;
        Ok(await carve.CallToolAsync("solidify", """{"thickness":0.1}"""));
        var hard = Ok(await carve.CallToolAsync("set_shading", """{"shading":"smooth"}""")).GetProperty("hard_edges").EnumerateArray().Select(e => (e[0].GetInt32(), e[1].GetInt32())).ToHashSet();
        Assert.All(new[] { (0, 1), (1, 2), (2, 3), (0, 3), (4, 5), (5, 6), (6, 7), (4, 7) }, e => Assert.Contains(e, hard));
        Assert.Equal(8, hard.Count);
        foreach (var short_ in new[] { (0, 4), (1, 5), (2, 6), (3, 7) }) Assert.DoesNotContain(short_, hard);
    }
}
