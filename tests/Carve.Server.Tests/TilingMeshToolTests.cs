using System.Text.Json;
using static Carve.Server.Tests.CarveProcess;

namespace Carve.Server.Tests;

/// <summary>T-298 through the tools: wall marks the mesh tiling; check is silent, bake refuses until unwrap clears it.</summary>
[Trait("Tier", "unit")]
public sealed class TilingMeshToolTests() : TempFolderTests("carve-tiling")
{
    private static JsonElement Json(JsonElement result)
    {
        Assert.False(IsError(result), TextOf(result));
        return JsonDocument.Parse(TextOf(result)).RootElement;
    }

    [Fact]
    public async Task A_wall_is_tiling_check_is_silent_bake_refuses_unwrap_clears_and_save_open_keep_the_flag()
    {
        await using var carve = new ToolHarness(workingDirectory: Root);
        await carve.InitializeAsync();
        Json(await carve.CallToolAsync("wall", """{"name":"wall","length":2,"height":2,"thickness":0.2}"""));
        Assert.True(Json(await carve.CallToolAsync("get_mesh", "{}")).GetProperty("tiling").GetBoolean());
        Assert.Empty(Json(await carve.CallToolAsync("check", "{}")).GetProperty("warnings").EnumerateArray());

        var refused = await carve.CallToolAsync("bake", """{"size":256}""");
        Assert.True(IsError(refused));
        Assert.Contains("mesh 'wall' has tiling UVs (metres that repeat a texture), so no texel is one point of it: unwrap its faces first, which replaces those UVs", TextOf(refused));

        Assert.False(IsError(await carve.CallToolAsync("save", """{"path":"wall.carve","mesh":"wall"}""")));
        Assert.Contains("\"tiling\": true", File.ReadAllText(Path.Combine(Root, "wall.carve")));
        Json(await carve.CallToolAsync("clear", "{}"));
        Json(await carve.CallToolAsync("open", """{"path":"wall.carve","mesh":"wall"}"""));
        Assert.True(Json(await carve.CallToolAsync("get_mesh", """{"mesh":"wall"}""")).GetProperty("tiling").GetBoolean());

        Json(await carve.CallToolAsync("unwrap", """{"mesh":"wall"}"""));
        Assert.False(Json(await carve.CallToolAsync("get_mesh", """{"mesh":"wall"}""")).TryGetProperty("tiling", out _));
        Assert.False(IsError(await carve.CallToolAsync("bake", """{"size":256,"folder":"out"}""")));
    }

    [Fact]
    public async Task Redefining_the_name_by_hand_clears_the_flag_and_set_uvs_keeps_it()
    {
        await using var carve = new ToolHarness(workingDirectory: Root);
        await carve.InitializeAsync();
        Json(await carve.CallToolAsync("prism", """{"name":"p","outline":[[0,0],[1,0],[1,1],[0,1]],"depth":1}"""));
        Json(await carve.CallToolAsync("project_uvs", """{"mesh":"p","method":"box"}"""));
        Assert.True(Json(await carve.CallToolAsync("get_mesh", """{"mesh":"p"}""")).GetProperty("tiling").GetBoolean());
        Json(await carve.CallToolAsync("define_mesh", """{"name":"p","vertices":[[0,0,0],[1,0,0],[0,1,0]],"faces":[[0,1,2]]}"""));
        Assert.False(Json(await carve.CallToolAsync("get_mesh", """{"mesh":"p"}""")).TryGetProperty("tiling", out _));
    }

    [Fact]
    public async Task Bakes_tiling_refusal_keeps_the_other_argument_errors()
    {
        await using var carve = new ToolHarness(workingDirectory: Root);
        await carve.InitializeAsync();
        Json(await carve.CallToolAsync("wall", """{"name":"wall","length":2,"height":2,"thickness":0.2}"""));
        var refused = TextOf(await carve.CallToolAsync("bake", """{"size":256,"padding":-1,"surface":[{"name":"nope"}]}"""));
        Assert.Contains("has tiling UVs", refused);
        Assert.Contains("padding", refused);
        Assert.Contains("surface: expected an object", refused);
        Assert.Contains("3 problem(s)", refused);
    }
}
