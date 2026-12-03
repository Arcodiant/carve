using System.Text.Json;

namespace Carve.Server.Tests;

[Trait("Tier", "unit")]
public class DefineMeshTests
{
    private const string Marker = "Worked example (a unit cube): ";

    private static Task<JsonElement> CallAsync(ToolHarness carve, string arguments) =>
        carve.CallToolAsync("define_mesh", arguments);

    private static async Task<JsonElement> ToolAsync(ToolHarness carve) =>
        (await carve.ListToolsAsync()).EnumerateArray().Single(t => t.GetProperty("name").GetString() == "define_mesh");

    private static async Task<(ToolHarness, string Cube)> StartAsync()
    {
        var carve = new ToolHarness();
        try
        {
            await carve.InitializeAsync();
            var description = (await ToolAsync(carve)).GetProperty("description").GetString()!;
            return (carve, description[(description.IndexOf(Marker, StringComparison.Ordinal) + Marker.Length)..].Split('\n')[0]);
        }
        catch
        {
            await carve.DisposeAsync();
            throw;
        }
    }

    [Fact]
    public async Task A_bad_index_is_a_tool_error_naming_the_element_and_all_problems_are_listed()
    {
        var (carve, _) = await StartAsync();
        using var _ = carve;

        var result = await CallAsync(carve,
            """{"vertices":[[0,0,0],[1,0,0],[1,1,0]],"faces":[[0,1,2],[0,1,2],[0,1,9],[0,1]]}""");

        Assert.True(IsError(result));
        var text = TextOf(result);
        Assert.Contains("faces[2][2]", text);
        Assert.Contains("faces[3]", text);
    }

    [Fact]
    public async Task A_vertex_without_three_numbers_is_a_tool_error()
    {
        var (carve, _) = await StartAsync();
        using var _ = carve;

        var result = await CallAsync(carve, """{"vertices":[[0,0,0],[1,0],[1,1,0]],"faces":[[0,1,2]]}""");

        Assert.True(IsError(result));
        Assert.Contains("vertices[1]", TextOf(result));
    }

    private const string Tri = """[[0,0,0],[1,0,0],[0,1,0]]""";

    public static TheoryData<string, string[], int> BadArguments => new()
    {
        { $$"""{"vertices":{{Tri}},"faces":[[0,1.5,2]]}""", ["faces[0][1]"], 1 },
        { $$"""{"vertices":{{Tri}},"faces":[[0,99999999999,2]]}""", ["faces[0][1]"], 1 },
        { $$"""{"vertices":{{Tri}},"faces":[[0,null,2]]}""", ["faces[0][1]"], 1 },
        { $$"""{"vertices":{{Tri}},"faces":[[0,"1",2]]}""", ["faces[0][1]"], 1 },
        { $$"""{"vertices":{{Tri}},"faces":[[0,1.00000000000000001,2]]}""", ["faces[0][1]", "1.00000000000000001"], 1 },
        { $$"""{"vertices":{{Tri}},"faces":[[1e-400,1,2]]}""", ["faces[0][0]"], 1 },
        { $$"""{"vertices":{{Tri}},"faces":[[0,1.5e-400,2]]}""", ["faces[0][1]"], 1 },
        { """{"vertices":[[0,0,0],[1,null,0],[0,1,0]],"faces":[[0,1,2]]}""", ["vertices[1][1]"], 1 },
        { """{"vertices":[[0,0,0],[1,"x",0],[0,1,0]],"faces":[[0,1,2]]}""", ["vertices[1][1]"], 1 },
        { $$"""{"vertices":null,"faces":[[0,1,2]]}""", ["vertices"], 1 },
        { $$"""{"vertices":{{Tri}},"faces":null}""", ["faces"], 1 },
        { $$"""{"vertices":{{Tri}},"faces":{"a":1} }""", ["faces"], 1 },
        { $$"""{"vertices":{{Tri}}}""", ["faces"], 1 },
        { """{"faces":[[0,1,2]]}""", ["vertices"], 1 },
        { "{}", ["vertices", "faces"], 2 },
        { """{"vertices":[],"faces":[[0,1,2]]}""", ["faces[0][0]", "no vertices"], 3 },
        { """{"vertices":[[0,0,0],[1,0,0],[0,1,0],[1,1,0]],"faces":[[0,1.0,2],[0,1,2.5,3]]}""", ["faces[1][2]"], 1 },
        { $$"""{"vertices":{{Tri}},"faces":[[0,9]]}""", ["faces[0]:", "faces[0][1]"], 2 },
        { $$"""{"vertices":{{Tri}},"faces":[[0,0,9]]}""", ["faces[0][1]", "faces[0][2]"], 2 },
        { $$"""{"vertices":{{Tri}},"faces":[[0,0,1.5]]}""", ["faces[0][1]", "faces[0][2]"], 2 },
    };

    [Theory]
    [MemberData(nameof(BadArguments))]
    public async Task Bad_arguments_are_a_tool_error_naming_the_element(string arguments, string[] mentions, int problems)
    {
        var (carve, _) = await StartAsync();
        using var _ = carve;

        var result = await CallAsync(carve, arguments);

        Assert.True(IsError(result), result.ToString());
        var text = TextOf(result);
        Assert.StartsWith($"define_mesh failed with {problems} problem(s)", text);
        Assert.All(mentions, m => Assert.Contains(m, text));
    }

    [Theory]
    [InlineData("1.0")]
    [InlineData("1e0")]
    [InlineData("10e-1")]
    [InlineData("0.1e1")]
    public async Task An_integral_index_written_any_way_is_accepted(string one)
    {
        var (carve, _) = await StartAsync();
        using var _ = carve;

        var result = await CallAsync(carve, $$"""{"vertices":{{Tri}},"faces":[[0,{{one}},2]]}""");

        Assert.False(IsError(result), TextOf(result));
    }

    [Fact]
    public async Task Every_problem_in_the_arguments_comes_back_together()
    {
        var (carve, _) = await StartAsync();
        using var _ = carve;

        var result = await CallAsync(carve,
            """{"vertices":[[0,0,0],[1,"x",0],[0,1],[0,1,0]],"faces":[[0,1.5,2],null,[0,1,9],[0,"1",2]]}""");

        var text = TextOf(result);
        Assert.True(IsError(result));
        foreach (var element in new[] { "vertices[1][1]", "vertices[2]", "faces[0][1]", "faces[1]", "faces[2][2]", "faces[3][1]" })
        {
            Assert.Contains(element, text);
        }
        Assert.StartsWith("define_mesh failed with 6 problem(s)", text);
    }

    [Fact]
    public async Task A_null_face_is_reported_once()
    {
        var (carve, _) = await StartAsync();
        using var _ = carve;

        var text = TextOf(await CallAsync(carve, $$"""{"vertices":{{Tri}},"faces":[null]}"""));

        Assert.StartsWith("define_mesh failed with 1 problem(s)", text);
    }

    [Fact]
    public async Task An_integral_index_written_with_a_fraction_is_index_1()
    {
        var (carve, _) = await StartAsync();
        using var _ = carve;

        var result = await CallAsync(carve, $$"""{"vertices":{{Tri}},"faces":[[0,1.0,2]]}""");

        Assert.False(IsError(result), TextOf(result));
    }
}

/// <summary>define_mesh's one check that reads the mesh back through a render caption: it needs the engine, so the real process.</summary>
[Trait("Tier", "regression")]
public class DefineMeshRenderTests
{
    private const string Marker = "Worked example (a unit cube): ";

    private static Task<JsonElement> CallAsync(CarveProcess carve, string arguments) =>
        carve.CallToolAsync("define_mesh", arguments);

    private static async Task<(CarveProcess, string Cube)> StartAsync()
    {
        var carve = new CarveProcess([]);
        await carve.InitializeAsync();
        var tool = (await carve.ListToolsAsync()).EnumerateArray().Single(t => t.GetProperty("name").GetString() == "define_mesh");
        var description = tool.GetProperty("description").GetString()!;
        return (carve, description[(description.IndexOf(Marker, StringComparison.Ordinal) + Marker.Length)..].Split('\n')[0]);
    }

    [Fact]
    public async Task A_failed_call_keeps_the_previous_mesh_and_an_open_quad_succeeds_with_a_warning()
    {
        var (carve, cube) = await StartAsync();
        using var _ = carve;

        await CallAsync(carve, cube);
        var failed = await CallAsync(carve, """{"vertices":[[0,0,0]],"faces":[[0,1,2]]}""");
        Assert.True(IsError(failed));
        Assert.Contains("unchanged", TextOf(failed));

        // The mesh itself, seen through the render caption: still the cube.
        var render = await carve.CallToolAsync("render", "{}");
        Assert.Equal("512x512, view front, 8 vertices, 6 faces", TextOf(render, 1));

        var quad = await CallAsync(carve, """{"vertices":[[0,0,0],[1,0,0],[1,1,0],[0,1,0]],"faces":[[0,1,2,3]]}""");
        Assert.False(IsError(quad), TextOf(quad));
        var body = JsonDocument.Parse(TextOf(quad)).RootElement;
        Assert.False(body.GetProperty("closed").GetBoolean());
        Assert.NotEqual(0, body.GetProperty("warnings").GetArrayLength());
    }
}
