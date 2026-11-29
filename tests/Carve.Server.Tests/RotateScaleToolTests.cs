using System.Text.Json;
using static Carve.Server.Tests.CarveProcess;

namespace Carve.Server.Tests;

/// <summary>T-210 (Opus 5.5): the rotate and scale tools on the in-process harness.</summary>
[Trait("Tier", "unit")]
public class RotateScaleToolTests
{
    private const string Bulge = """{"name":"Bulge","positions":{"2":[1.1,1.3,-0.1],"3":[-0.1,1.3,-0.1],"6":[1.1,1.3,1.1],"7":[-0.1,1.3,1.1]}}""";

    private static async Task<(ToolHarness Carve, JsonElement Tools)> StartAsync(string? mesh = null)
    {
        var carve = new ToolHarness();
        await carve.InitializeAsync();
        var tools = await carve.ListToolsAsync();
        Ok(await carve.CallToolAsync("define_mesh", mesh ?? ToolList.Cube(tools)));
        return (carve, tools);
    }

    private static JsonElement Ok(JsonElement result)
    {
        Assert.False(IsError(result), TextOf(result));
        return JsonDocument.Parse(TextOf(result)).RootElement;
    }

    private static string Refused(JsonElement result)
    {
        Assert.True(IsError(result), TextOf(result));
        return TextOf(result);
    }

    private static float[] At(JsonElement mesh, int vertex) =>
        mesh.GetProperty("vertices")[vertex].GetProperty("at").EnumerateArray().Select(x => x.GetSingle()).ToArray();

    private static void Near(float[] expected, float[] actual)
    {
        Assert.Equal(3, actual.Length);
        for (var k = 0; k < 3; k++) Assert.Equal(expected[k], actual[k], 1e-5f);
    }

    [Fact]
    public async Task Rotate_runs_its_worked_example_turning_the_top_45_degrees()
    {
        var (carve, tools) = await StartAsync();
        await using var _ = carve;

        var body = Ok(await carve.CallToolAsync("rotate", ToolList.Examples(tools, "rotate").Single()));
        Assert.Equal(8, body.GetProperty("vertices").GetInt32());
        Assert.Equal([2, 3, 6, 7], body.GetProperty("moved").GetProperty("first").EnumerateArray().Select(x => x.GetInt32()));
        Assert.Empty(body.GetProperty("created").GetProperty("vertices").EnumerateArray());
        var h = MathF.Sqrt(0.5f);
        Near([0.5f - h, 1, 0.5f], At(Ok(await carve.CallToolAsync("get_mesh", "{}")), 3));
    }

    [Fact]
    public async Task Scale_runs_its_worked_example_stretching_the_cube_along_x()
    {
        var (carve, tools) = await StartAsync();
        await using var _ = carve;

        var body = Ok(await carve.CallToolAsync("scale", ToolList.Examples(tools, "scale").Single()));
        Assert.Equal([2f, 1f, 1f], body.GetProperty("bounds").GetProperty("max").EnumerateArray().Select(x => x.GetSingle()));
        Assert.Equal([0f, 0f, 0f], body.GetProperty("bounds").GetProperty("min").EnumerateArray().Select(x => x.GetSingle()));
        Assert.Equal(8, body.GetProperty("moved").GetProperty("count").GetInt32());
    }

    [Fact]
    public async Task An_axis_letter_and_its_vector_turn_alike_and_a_quarter_turn_is_exact()
    {
        var (carve, _) = await StartAsync();
        await using var __ = carve;
        Ok(await carve.CallToolAsync("rotate", """{"faces":[0,1,2,3,4,5],"axis":"z","angle":90,"pivot":[0,0,0]}"""));
        var letter = Ok(await carve.CallToolAsync("get_mesh", "{}"));
        Assert.Equal([0f, 1f, 0f], At(letter, 1));
        Ok(await carve.CallToolAsync("undo", "{}"));
        Ok(await carve.CallToolAsync("rotate", """{"faces":[0,1,2,3,4,5],"axis":[0,0,7],"angle":90,"pivot":[0,0,0]}"""));
        Assert.Equal(letter.GetRawText(), Ok(await carve.CallToolAsync("get_mesh", "{}")).GetRawText());
    }

    [Fact]
    public async Task Scale_takes_one_number_for_every_axis()
    {
        var (carve, _) = await StartAsync();
        await using var _c = carve;
        var body = Ok(await carve.CallToolAsync("scale", """{"vertices":[0,1,2,3,4,5,6,7],"by":3,"pivot":[0,0,0]}"""));
        Assert.Equal([3f, 3f, 3f], body.GetProperty("bounds").GetProperty("max").EnumerateArray().Select(x => x.GetSingle()));
    }

    [Theory]
    [InlineData("scale", """{"faces":[0,1,2,3,4,5],"by":2,"pivot":[0,0,0]}""", new[] { 2.1f, 2.3f, -0.1f })]
    [InlineData("scale", """{"faces":[0,1,2,3,4,5],"by":2,"pivot":[0,0,0],"transform_targets":true}""", new[] { 2.2f, 2.6f, -0.2f })]
    [InlineData("rotate", """{"faces":[0,1,2,3,4,5],"axis":"z","angle":90,"pivot":[0,0,0],"transform_targets":false}""", new[] { -0.9f, 1.3f, -0.1f })]
    [InlineData("rotate", """{"faces":[0,1,2,3,4,5],"axis":"z","angle":90,"pivot":[0,0,0],"transform_targets":true}""", new[] { -1.3f, 1.1f, -0.1f })]
    public async Task Target_deltas_are_kept_by_default_and_follow_with_transform_targets(string tool, string arguments, float[] expected)
    {
        var (carve, __) = await StartAsync();
        await using var c = carve;
        Ok(await carve.CallToolAsync("define_target", Bulge));
        Ok(await carve.CallToolAsync(tool, arguments));
        // Vertex 2 is (1, 1, 0) with the delta (0.1, 0.3, -0.1).
        var positions = Ok(await carve.CallToolAsync("get_mesh", """{"target":"Bulge"}""")).GetProperty("target").GetProperty("positions");
        Near(expected, positions.GetProperty("2").EnumerateArray().Select(x => x.GetSingle()).ToArray());
    }

    [Fact]
    public async Task The_non_planar_warning_is_folded_as_move_folds_it()
    {
        var (carve, _) = await StartAsync(VerbosityCalls.Row(12));
        await using var __ = carve;
        var moved = Ok(await carve.CallToolAsync("move", """{"vertices":[0],"by":[0,0,0.01]}"""));
        Ok(await carve.CallToolAsync("undo", "{}"));
        foreach (var (tool, arguments) in new[] { ("rotate", """{"vertices":[0],"axis":"y","angle":1,"pivot":[1,0,0]}"""), ("scale", """{"vertices":[0],"by":1.01,"pivot":[1,0,-1]}""") })
        {
            var body = Ok(await carve.CallToolAsync(tool, arguments));
            var line = Assert.Single(body.GetProperty("warnings").EnumerateArray().Select(w => w.GetString()!), w => w.Contains("planar"));
            Assert.StartsWith("12 faces are not planar: worst faces[", line);
            Assert.EndsWith("; e.g. faces[0], faces[1], faces[2]; select faces where non_planar names them", line);
            Assert.Equal(moved.GetProperty("warnings").GetArrayLength(), body.GetProperty("warnings").GetArrayLength());
            Ok(await carve.CallToolAsync("undo", "{}"));
        }
    }

    [Theory]
    [InlineData("rotate", """{"faces":[3],"axis":"w","angle":30}""", "axis: expected \"x\", \"y\", \"z\" or 3 numbers [x, y, z], got")]
    [InlineData("rotate", """{"faces":[3],"axis":[0,0],"angle":30}""", "axis: expected 3 numbers")]
    [InlineData("rotate", """{"faces":[3],"axis":[0,0,0],"angle":30}""", "axis: the axis is zero")]
    [InlineData("rotate", """{"faces":[3],"axis":"y"}""", "angle: required but missing")]
    [InlineData("rotate", """{"faces":[3],"axis":"y","angle":720}""", "angle: the angle 720 is a whole number of turns")]
    [InlineData("rotate", """{"faces":[3],"axis":"y","angle":30,"pivot":[0,0]}""", "pivot: expected 3 numbers")]
    [InlineData("rotate", """{"faces":[9],"axis":"y","angle":30}""", "faces[9]")]
    [InlineData("rotate", """{"axis":"y","angle":30}""", "nothing to rotate")]
    [InlineData("rotate", """{"faces":[3],"axis":"y","angle":30,"by":[1,0,0]}""", "by")]
    [InlineData("rotate", """{"faces":[3],"axis":"y","angle":30,"transform_targets":"yes"}""", "transform_targets: expected true or false")]
    [InlineData("scale", """{"faces":[3],"by":-1}""", "use mirror")]
    [InlineData("scale", """{"faces":[3],"by":[1,1,1]}""", "every factor is 1")]
    [InlineData("scale", """{"faces":[3],"by":"big"}""", "by: expected 3 numbers")]
    [InlineData("scale", """{"faces":[3]}""", "by: required but missing")]
    [InlineData("scale", """{"edges":[[0,2]],"by":2}""", "is not an edge")]
    public async Task Bad_input_is_a_tool_error_and_leaves_the_mesh(string tool, string arguments, string mention)
    {
        var (carve, _) = await StartAsync();
        await using var __ = carve;
        var before = TextOf(await carve.CallToolAsync("get_mesh", "{}"));
        Assert.Contains(mention, Refused(await carve.CallToolAsync(tool, arguments)));
        Assert.Equal(before, TextOf(await carve.CallToolAsync("get_mesh", "{}")));
    }
}
