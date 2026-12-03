extern alias carve;
using System.Text.Json;
using static Carve.Server.Tests.CarveProcess;
using static Carve.Server.Tests.NamedMeshTests;

namespace Carve.Server.Tests;

/// <summary>T-283 through the tools: define_mesh's interior argument, check, get_mesh, save and open.</summary>
[Trait("Tier", "unit")]
public sealed class InteriorMeshToolTests() : TempFolderTests("carve-interior")
{
    private static JsonElement Json(JsonElement result)
    {
        Assert.False(IsError(result), TextOf(result));
        return JsonDocument.Parse(TextOf(result)).RootElement;
    }

    private async Task<ToolHarness> StartAsync()
    {
        var carve = new ToolHarness(workingDirectory: Root);
        await carve.InitializeAsync();
        return carve;
    }

    private static string Call(string reference, int n) =>
        reference.Split('\n').Single(l => l.StartsWith($"{n}. ", StringComparison.Ordinal))[(n.ToString().Length + 2)..];

    [Fact]
    public async Task The_helps_worked_example_runs_as_written_clean_with_the_flag_and_inside_out_without()
    {
        await using var carve = await StartAsync();
        var reference = carve::Carve.Server.HelpTool.Entry("define_mesh")!;

        Json(await carve.CallToolAsync("define_mesh", Call(reference, 1)["define_mesh ".Length..]));
        var clean = Json(await carve.CallToolAsync("check", "{}"));
        Assert.True(clean.GetProperty("ok").GetBoolean());
        Assert.Empty(clean.GetProperty("problems").EnumerateArray());
        Assert.True(clean.GetProperty("stats").GetProperty("volume").GetDouble() < 0);

        Json(await carve.CallToolAsync("define_mesh", Call(reference, 3)["define_mesh ".Length..]));
        var bad = Json(await carve.CallToolAsync("check", "{}"));
        Assert.Equal("inside-out", bad.GetProperty("problems")[0].GetProperty("check").GetString());
    }

    [Fact]
    public async Task An_outward_cube_marked_interior_is_reported_and_the_flag_survives_edits_get_mesh_save_and_open()
    {
        await using var carve = await StartAsync();
        const string cube = """{"name":"room","interior":true,"vertices":[[0,0,0],[1,0,0],[1,1,0],[0,1,0],[0,0,1],[1,0,1],[1,1,1],[0,1,1]],"faces":[[0,3,2,1],[4,5,6,7],[0,1,5,4],[3,7,6,2],[0,4,7,3],[1,2,6,5]]}""";
        Json(await carve.CallToolAsync("define_mesh", cube));
        Assert.Equal("interior-outward", Json(await carve.CallToolAsync("check", "{}")).GetProperty("problems")[0].GetProperty("check").GetString());

        Json(await carve.CallToolAsync("move", """{"faces":[0],"by":[0,0,0.1]}"""));
        Assert.True(Json(await carve.CallToolAsync("get_mesh", "{}")).GetProperty("interior").GetBoolean());

        Assert.False(IsError(await carve.CallToolAsync("save", """{"path":"room.carve","mesh":"room"}""")));
        Assert.Contains("\"interior\": true", File.ReadAllText(Path.Combine(Root, "room.carve")));
        Json(await carve.CallToolAsync("define_mesh", cube.Replace("\"interior\":true,", "")));
        Assert.False(Json(await carve.CallToolAsync("get_mesh", "{}")).TryGetProperty("interior", out _));
        Json(await carve.CallToolAsync("open", """{"path":"room.carve","mesh":"room"}"""));
        Assert.True(Json(await carve.CallToolAsync("get_mesh", "{}")).GetProperty("interior").GetBoolean());
    }

    [Fact]
    public async Task A_non_boolean_interior_is_refused()
    {
        await using var carve = await StartAsync();
        Assert.Contains("interior: expected true or false", Refused(await carve.CallToolAsync("define_mesh",
            """{"interior":"yes","vertices":[[0,0,0],[1,0,0],[0,1,0]],"faces":[[0,1,2]]}""")));
    }

    [Theory]
    [InlineData("primitive", """{"kind":"box","name":"n","size":[1,1,1]}""")]
    [InlineData("wall", """{"name":"n","length":2,"height":2,"thickness":0.2}""")]
    public async Task A_generator_replacing_an_interior_mesh_clears_the_flag_and_check_is_silent(string tool, string call)
    {
        await using var carve = await StartAsync();
        Json(await carve.CallToolAsync("prism", """{"name":"n","outline":[[0,0],[1,0],[1,1],[0,1]],"depth":1,"inward":true}"""));
        Assert.True(Json(await carve.CallToolAsync("get_mesh", """{"mesh":"n"}""")).GetProperty("interior").GetBoolean());
        Json(await carve.CallToolAsync(tool, call));
        Assert.False(Json(await carve.CallToolAsync("get_mesh", """{"mesh":"n"}""")).TryGetProperty("interior", out _));
        var check = Json(await carve.CallToolAsync("check", """{"mesh":"n"}"""));
        Assert.Empty(check.GetProperty("problems").EnumerateArray());
        Assert.Empty(check.GetProperty("warnings").EnumerateArray());
    }
}
