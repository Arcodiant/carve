extern alias carve;
using System.Text.Json;
using static Carve.Server.Tests.CarveProcess;

namespace Carve.Server.Tests;

/// <summary>T-339 through the tools: the relations block after every model change, check's warnings and get_parts' list.</summary>
[Trait("Tier", "unit")]
public sealed class RelationsReportTests
{
    private static JsonElement Json(JsonElement result)
    {
        Assert.False(IsError(result), TextOf(result));
        return JsonDocument.Parse(TextOf(result)).RootElement;
    }

    private static async Task<ToolHarness> StartAsync(string sample = "samples/rover-related.carve")
    {
        var carve = new ToolHarness(workingDirectory: Paths.RepoRoot);
        await carve.InitializeAsync();
        var opened = Json(await carve.CallToolAsync("open", JsonSerializer.Serialize(new { path = sample })));
        // open reports the relationships it brings, all held; none was declared before, so none is new or fixed.
        if (sample == "samples/rover-related.carve")
            Assert.Equal("""{"held":6,"broken":[],"fixed":[]}""", opened.GetProperty("relations").GetRawText());
        return carve;
    }

    private static string[] Names(JsonElement list) => [.. list.EnumerateArray().Select(e => e.ValueKind == JsonValueKind.String ? e.GetString()! : e.GetProperty("name").GetString()!)];

    private const string Lift = """{"part":"Cab","translation":[0.5,0.85,0]}""";

    [Fact]
    public async Task The_relate_example_runs_as_written_and_step_8_breaks_cab_seat_as_new()
    {
        await using var carve = new ToolHarness(workingDirectory: Paths.RepoRoot);
        await carve.InitializeAsync();
        var steps = carve::Carve.Server.HelpTool.Entry("relate")!.Split('\n').Where(l => l.Length > 3 && char.IsDigit(l[0]) && l.Contains(". "))
            .Select(l => l[(l.IndexOf(". ", StringComparison.Ordinal) + 2)..]).Select(l => (Tool: l[..l.IndexOf(' ')], Args: l[(l.IndexOf(' ') + 1)..])).ToList();
        Assert.Equal(8, steps.Count);
        string last = "";
        foreach (var (tool, args) in steps)
        {
            var result = await carve.CallToolAsync(tool, args);
            Assert.False(IsError(result), TextOf(result));
            last = TextOf(result);
        }
        Assert.EndsWith("," + carve::Carve.Server.RelateTool.Step8Relations + "}", last);
    }

    [Fact]
    public async Task A_break_is_new_and_its_undo_fixes_it()
    {
        await using var carve = await StartAsync();
        var broke = Json(await carve.CallToolAsync("define_part", Lift)).GetProperty("relations");
        Assert.Equal(5, broke.GetProperty("held").GetInt32());
        var cab = broke.GetProperty("broken").EnumerateArray().Single();
        Assert.True(cab.GetProperty("new").GetBoolean());
        Assert.Empty(broke.GetProperty("fixed").EnumerateArray());

        // A second edit leaves it broken, no longer new.
        var still = Json(await carve.CallToolAsync("define_part", """{"part":"Cab","translation":[0.5,0.9,0]}""")).GetProperty("relations");
        Assert.False(still.GetProperty("broken").EnumerateArray().Single().GetProperty("new").GetBoolean());
        Assert.Equal("Cab is 0.1 m above Chassis along -y", still.GetProperty("broken")[0].GetProperty("message").GetString());

        Json(await carve.CallToolAsync("undo", "{}"));
        var undone = Json(await carve.CallToolAsync("undo", "{}")).GetProperty("relations");
        Assert.Equal(6, undone.GetProperty("held").GetInt32());
        Assert.Empty(undone.GetProperty("broken").EnumerateArray());
        Assert.Equal(["cab-seat"], Names(undone.GetProperty("fixed")));
    }

    [Fact]
    public async Task Reopening_the_file_and_replacing_by_relate_are_neither_new_nor_fixed()
    {
        // RV-161: with the Cab lifted (cab-seat broken), a whole-model open has no "before", so the file's held cab-seat is not fixed.
        await using var carve = await StartAsync();
        Json(await carve.CallToolAsync("define_part", Lift));
        var reopened = Json(await carve.CallToolAsync("open", """{"path":"samples/rover-related.carve"}""")).GetProperty("relations");
        Assert.Equal("""{"held":6,"broken":[],"fixed":[]}""", reopened.GetRawText());

        // Replaced by name with a definition that breaks at once: newly declared, so not new.
        var replaced = Json(await carve.CallToolAsync("relate", """{"name":"cab-seat","kind":"rests_on","a":"Cab","on":"Mast"}""")).GetProperty("relations");
        var cab = replaced.GetProperty("broken").EnumerateArray().Single();
        Assert.Equal("cab-seat", cab.GetProperty("name").GetString());
        Assert.False(cab.GetProperty("new").GetBoolean());
    }

    [Fact]
    public async Task A_run_script_of_three_breaking_statements_carries_one_block()
    {
        await using var carve = await StartAsync();
        var source = "define_part(part: \"Cab\", translation: [0.5, 0.85, 0])\n"
            + "define_part(part: \"Mast\", translation: [-0.6, 0.9, 0])\n"
            + "define_part(part: \"Cab\", translation: [0.5, 0.9, 0])\n";
        var text = TextOf(await carve.CallToolAsync("run_script", JsonSerializer.Serialize(new { source })));
        Assert.Equal(1, text.Split("\"relations\"").Length - 1);
        var block = JsonDocument.Parse(text).RootElement.GetProperty("relations");
        Assert.Equal(["cab-seat", "mast-seat"], Names(block.GetProperty("broken")));
        Assert.All(block.GetProperty("broken").EnumerateArray(), b => Assert.True(b.GetProperty("new").GetBoolean()));
    }

    [Fact]
    public async Task No_relationship_no_block_and_the_rest_of_the_result_is_byte_for_byte_the_same()
    {
        await using var plain = await StartAsync("samples/rover.carve");
        var without = TextOf(await plain.CallToolAsync("define_part", Lift));
        Assert.DoesNotContain("relations", without);
        await using var related = await StartAsync();
        var with = TextOf(await related.CallToolAsync("define_part", Lift));
        Assert.Equal(without[..^1] + "," + carve::Carve.Server.RelateTool.Step8Relations + "}", with);
        // At silent, no block either.
        Assert.Equal("""{"ok":true}""", TextOf(await related.CallToolAsync("define_part", """{"part":"Cab","translation":[0.5,0.8,0],"verbosity":"silent"}""")));
        // A reader carries none.
        Assert.DoesNotContain("\"relations\"", TextOf(await related.CallToolAsync("measure", """{"kind":"distance","a":"Cab","b":"Mast"}""")));
    }

    [Fact]
    public async Task Check_warns_of_each_broken_relationship_and_get_parts_lists_their_state()
    {
        await using var carve = await StartAsync();
        var held = Json(await carve.CallToolAsync("check", """{"mesh":"Chassis"}"""));
        Assert.DoesNotContain(held.GetProperty("warnings").EnumerateArray(), w => w.GetString()!.StartsWith("relation ", StringComparison.Ordinal));
        Json(await carve.CallToolAsync("define_part", Lift));
        var check = Json(await carve.CallToolAsync("check", """{"mesh":"Chassis"}"""));
        Assert.False(check.GetProperty("ok").GetBoolean());
        Assert.Contains("relation cab-seat: Cab is 0.05 m above Chassis along -y", check.GetProperty("warnings").EnumerateArray().Select(w => w.GetString()));

        var parts = Json(await carve.CallToolAsync("get_parts", "{}"));
        var list = parts.GetProperty("relationships");
        Assert.Equal(["cab-seat", "mast-seat", "wheel-down", "cab-centre", "wheel-clear", "front-pair"], Names(list));
        Assert.False(list[0].GetProperty("holds").GetBoolean());
        Assert.Equal(0.05, list[0].GetProperty("measured").GetProperty("gap").GetDouble());
        Assert.Equal("Chassis", list[0].GetProperty("on").GetString());
        Assert.True(list[4].GetProperty("holds").GetBoolean());
        Assert.Equal(0.02, list[4].GetProperty("measured").GetProperty("distance").GetDouble(), 5);

        await using var plain = await StartAsync("samples/rover.carve");
        Assert.False(Json(await plain.CallToolAsync("get_parts", "{}")).TryGetProperty("relationships", out _));
    }
}
