extern alias carve;
using System.Text.Json;
using static Carve.Server.Tests.CarveProcess;

namespace Carve.Server.Tests;

/// <summary>T-289 through the tools: define_part's keep and uv_offset, get_parts, the help's two-tile example and the file.</summary>
[Trait("Tier", "unit")]
public sealed class PartKeepUvOffsetToolTests() : TempFolderTests("carve-keep-uv")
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

    private static string Call(string reference, int n, string tool) =>
        reference.Split('\n').Single(l => l.StartsWith($"{n}. {tool} ", StringComparison.Ordinal))[($"{n}. {tool} ").Length..];

    [Fact]
    public async Task The_helps_two_tile_example_runs_as_written_and_get_parts_reports_keep_and_uv_offset()
    {
        await using var carve = await StartAsync();
        var reference = carve::Carve.Server.HelpTool.Entry("define_part")!;
        Json(await carve.CallToolAsync("define_mesh", Call(reference, 1, "define_mesh")));
        Json(await carve.CallToolAsync("set_uvs", Call(reference, 2, "set_uvs")));
        var made = Json(await carve.CallToolAsync("define_part", Call(reference, 3, "define_part")));
        Assert.Equal([1f, 0f], made.GetProperty("part").GetProperty("uv_offset").EnumerateArray().Select(x => x.GetSingle()));
        Assert.False(made.GetProperty("part").GetProperty("keep").GetBoolean());
        Assert.Contains("render {\"mode\":\"checker\"", Call(reference, 4, "render").Insert(0, "render ") );

        // Absent keeps the current value; given changes it.
        Json(await carve.CallToolAsync("define_part", """{"part":"tile_b","keep":true}"""));
        var parts = Json(await carve.CallToolAsync("get_parts", "{}"));
        var b = parts.GetProperty("parts").EnumerateArray().Single(p => p.GetProperty("name").GetString() == "tile_b");
        Assert.True(b.GetProperty("keep").GetBoolean());
        Assert.Equal([1f, 0f], b.GetProperty("uv_offset").EnumerateArray().Select(x => x.GetSingle()));
        Json(await carve.CallToolAsync("define_part", """{"part":"tile_b","uv_offset":[0.5,0]}"""));
        Assert.True(Json(await carve.CallToolAsync("get_parts", "{}")).GetProperty("parts").EnumerateArray().Single(p => p.GetProperty("name").GetString() == "tile_b").GetProperty("keep").GetBoolean());

        // Through save and open.
        Assert.False(IsError(await carve.CallToolAsync("save", """{"path":"tiles.carve"}""")));
        Assert.Contains("\"carve\": 13,", File.ReadAllText(Path.Combine(Root, "tiles.carve")));
        await carve.CallToolAsync("clear", "{}");
        Json(await carve.CallToolAsync("open", """{"path":"tiles.carve"}"""));
        var back = Json(await carve.CallToolAsync("get_parts", "{}")).GetProperty("parts").EnumerateArray().Single(p => p.GetProperty("name").GetString() == "tile_b");
        Assert.Equal([0.5f, 0f], back.GetProperty("uv_offset").EnumerateArray().Select(x => x.GetSingle()));
    }

    [Fact]
    public async Task A_bad_keep_or_uv_offset_and_an_offset_on_an_empty_part_are_refused_by_argument()
    {
        await using var carve = await StartAsync();
        Json(await carve.CallToolAsync("define_part", """{"part":"pivot"}"""));
        Assert.Contains("uv_offset", TextOf(await carve.CallToolAsync("define_part", """{"part":"pivot","uv_offset":[1,0]}""")));
        Assert.Contains("keep: expected true or false", TextOf(await carve.CallToolAsync("define_part", """{"part":"pivot","keep":1}""")));
        Assert.Contains("uv_offset", TextOf(await carve.CallToolAsync("define_part", """{"part":"pivot","uv_offset":[1]}""")));
    }
}
