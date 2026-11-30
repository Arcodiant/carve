using System.Text.Json;
using static Carve.Server.Tests.CarveProcess;

namespace Carve.Server.Tests;

/// <summary>T-212 (Sonnet): <c>symmetric</c> on move, rotate and scale through the in-process harness, the worked examples run as written.</summary>
[Trait("Tier", "unit")]
public sealed class SymmetricEditTests
{
    private const string Box = """{"kind":"box","name":"box"}""";

    private static JsonElement Ok(JsonElement result)
    {
        Assert.False(IsError(result), TextOf(result));
        return JsonDocument.Parse(TextOf(result)).RootElement;
    }

    private static async Task<(ToolHarness Carve, JsonElement Tools)> StartAsync()
    {
        var carve = new ToolHarness();
        await carve.InitializeAsync();
        var tools = await carve.ListToolsAsync();
        Ok(await carve.CallToolAsync("primitive", Box));
        return (carve, tools);
    }

    private static float[] At(JsonElement mesh, int vertex) =>
        mesh.GetProperty("vertices")[vertex].GetProperty("at").EnumerateArray().Select(x => x.GetSingle()).ToArray();

    [Fact]
    public async Task Descriptions_fit_and_the_symmetric_examples_run_as_written()
    {
        var (carve, tools) = await StartAsync();
        await using var _ = carve;
        foreach (var tool in new[] { "move", "rotate", "scale", "extrude", "get_mesh", "check" })
            Assert.True(ToolList.Description(tools, tool).Length <= 3686, tool);

        var move = Ok(await carve.CallToolAsync("move", ToolList.Examples(tools, "move")[1]));
        Assert.Equal(8, move.GetProperty("moved").GetProperty("count").GetInt32());
        var mesh = Ok(await carve.CallToolAsync("get_mesh", "{}"));
        // Face 5 is +x: its four vertices went out to 0.7, the -x face's to -0.7.
        for (var v = 0; v < 8; v++) Assert.Equal(0.7f, Math.Abs(At(mesh, v)[0]), 1e-5f);

        Ok(await carve.CallToolAsync("primitive", Box));
        Ok(await carve.CallToolAsync("rotate", ToolList.Examples(tools, "rotate")[1]));
        var turned = Ok(await carve.CallToolAsync("get_mesh", "{}"));
        // Each vertex has a partner at its reflection in x, so the tilts are mirrored.
        foreach (var v in Enumerable.Range(0, 8))
        {
            var p = At(turned, v);
            Assert.Single(Enumerable.Range(0, 8), w => Math.Abs(At(turned, w)[0] + p[0]) < 1e-5f && Math.Abs(At(turned, w)[1] - p[1]) < 1e-5f && Math.Abs(At(turned, w)[2] - p[2]) < 1e-5f);
        }

        Ok(await carve.CallToolAsync("primitive", Box));
        var scaled = Ok(await carve.CallToolAsync("scale", ToolList.Examples(tools, "scale")[1]));
        Assert.Equal(8, scaled.GetProperty("moved").GetProperty("count").GetInt32());
        var halved = Ok(await carve.CallToolAsync("get_mesh", "{}"));
        foreach (var v in Enumerable.Range(0, 8)) Assert.Equal(0.25f, Math.Abs(At(halved, v)[0]), 1e-5f);

        // T-216: with a pivot, the - side is scaled about the pivot's mirror image, so top and bottom both reach 0.75.
        Ok(await carve.CallToolAsync("primitive", Box));
        Ok(await carve.CallToolAsync("scale", ToolList.Examples(tools, "scale")[2]));
        var pivoted = Ok(await carve.CallToolAsync("get_mesh", "{}"));
        foreach (var v in Enumerable.Range(0, 8)) Assert.Equal(0.75f, Math.Abs(At(pivoted, v)[1]), 1e-5f);
    }

    [Fact]
    public async Task An_unpaired_vertex_is_refused_by_id_and_a_bad_axis_is_refused()
    {
        var (carve, _) = await StartAsync();
        await using var _ = carve;
        Ok(await carve.CallToolAsync("move", """{"vertices":[0],"by":[0.1,0,0]}"""));
        var refused = await carve.CallToolAsync("move", """{"vertices":[0],"by":[0,0.1,0],"symmetric":"x"}""");
        Assert.True(IsError(refused));
        Assert.Contains("vertices[0]", TextOf(refused));
        Assert.True(IsError(await carve.CallToolAsync("scale", """{"vertices":[0],"by":2,"symmetric":"w"}""")));
    }

    [Fact]
    public async Task Without_symmetric_only_the_listed_vertices_move()
    {
        var (carve, _) = await StartAsync();
        await using var _ = carve;
        var body = Ok(await carve.CallToolAsync("move", """{"faces":[5],"by":[0.2,0,0]}"""));
        Assert.Equal(4, body.GetProperty("moved").GetProperty("count").GetInt32());
    }
}
