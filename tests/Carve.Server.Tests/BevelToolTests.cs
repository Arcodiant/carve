extern alias carve;
using System.Text.Json;
using Carve.Core.Tests;
using static Carve.Server.Tests.CarveProcess;
using static Carve.Server.Tests.ToolList;

namespace Carve.Server.Tests;

/// <summary>T-256: bevel through the tools, on the in-process harness.</summary>
[Trait("Tier", "unit")]
public sealed class BevelToolTests() : TempFolderTests("carve-bevel")
{
    private static readonly string[] Colours = ["#D94C3D", "#3D7FD9", "#4CC94C", "#E0C03C", "#A04CD9", "#3CC9C9"];

    private static string SamplePath()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(dir.FullName, "samples", "gatehouse.carve"))) dir = dir.Parent!;
        return Path.Combine(dir.FullName, "samples", "bevelled-block.carve");
    }

    private static JsonElement Ok(JsonElement result)
    {
        Assert.False(IsError(result), TextOf(result));
        return JsonDocument.Parse(TextOf(result)).RootElement;
    }

    private async Task<(ToolHarness Carve, JsonElement Tools)> StartAsync()
    {
        var carve = new ToolHarness(workingDirectory: Root);
        try
        {
            await carve.InitializeAsync();
            var tools = await carve.ListToolsAsync();
            Ok(await carve.CallToolAsync("define_mesh", carve::Carve.Server.BevelTool.Block));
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
        var (carve, tools) = await StartAsync();
        using var _ = carve;
        var text = Description(tools, "bevel");
        Assert.True(text.Length <= 3686, $"{text.Length} characters");
        Assert.Equal([carve::Carve.Server.BevelTool.Example, carve::Carve.Server.BevelTool.Example3], Examples(text));
        Assert.Contains(carve::Carve.Server.BevelTool.Block, text);
        Assert.Contains("bevel " + carve::Carve.Server.BevelTool.Example, File.ReadAllText(Path.Combine(Path.GetDirectoryName(SamplePath())!, "..", "guide", "cutting.md")));
        Assert.Contains("""More: help {"tool":"bevel"}""", text);
        Assert.Equal([carve::Carve.Server.BevelTool.Example, carve::Carve.Server.BevelTool.Example3], Examples(carve::Carve.Server.HelpTool.Entry("bevel")!));
    }

    /// <summary>The worked example on the coloured, hard-edged block is samples/bevelled-block.carve, as the Core builds it.</summary>
    [Fact]
    public async Task The_example_makes_the_sample_and_one_undo_restores_the_mesh_byte_for_byte()
    {
        var (carve, tools) = await StartAsync();
        using var _ = carve;
        for (var f = 0; f < 6; f++)
            Ok(await carve.CallToolAsync("set_colour", $$"""{"colour":"{{Colours[f]}}","faces":[{{f}}]}"""));
        Ok(await carve.CallToolAsync("set_shading", """{"shading":"smooth"}"""));
        Ok(await carve.CallToolAsync("mark_edges", """{"edges":[[3,2]],"hard":true}"""));
        var before = TextOf(await carve.CallToolAsync("get_mesh", "{}"));

        var body = Ok(await carve.CallToolAsync("bevel", Examples(tools, "bevel").First()));

        Assert.True(body.GetProperty("closed").GetBoolean());
        Assert.Empty(body.GetProperty("warnings").EnumerateArray());
        Assert.Equal(11, body.GetProperty("faces").GetInt32());
        var created = body.GetProperty("created");
        Assert.Equal(Enumerable.Range(8, 11), created.GetProperty("vertices").EnumerateArray().Select(i => i.GetInt32()));
        Assert.Equal(Enumerable.Range(6, 5), created.GetProperty("faces").EnumerateArray().Select(i => i.GetInt32()));
        Assert.Equal([1, 2, 3, 6, 7], body.GetProperty("deleted").GetProperty("vertices").EnumerateArray().Select(i => i.GetInt32()));
        var chamfers = body.GetProperty("chamfers").GetProperty("first").EnumerateArray().ToArray();
        Assert.Equal([[1, 2], [2, 3], [2, 6], [6, 7]], chamfers.Select(c => c.GetProperty("edge").EnumerateArray().Select(i => i.GetInt32()).ToArray()));
        Assert.Equal([6, 7, 8, 9], chamfers.Select(c => c.GetProperty("faces").EnumerateArray().Single().GetInt32()));
        var corner = body.GetProperty("corners").GetProperty("first").EnumerateArray().Single();
        Assert.Equal((2, 10), (corner.GetProperty("vertex").GetInt32(), corner.GetProperty("faces").EnumerateArray().Single().GetInt32()));

        var after = TextOf(await carve.CallToolAsync("get_mesh", "{}"));
        Assert.NotEqual(before, after);
        Assert.False(IsError(await carve.CallToolAsync("save", """{"path":"bevelled-block.carve"}""")));
        var made = File.ReadAllText(Path.Combine(Root, "bevelled-block.carve")).ReplaceLineEndings("\n");
        Assert.Equal(File.ReadAllText(SamplePath()).ReplaceLineEndings("\n"), made);

        var undone = Ok(await carve.CallToolAsync("undo", "{}"));
        Assert.Equal("bevel", undone.GetProperty("undone").GetString());
        Assert.Equal(before, TextOf(await carve.CallToolAsync("get_mesh", "{}")));
    }

    [Fact]
    public async Task Segments_3_on_the_example_lists_each_strip_and_the_patch_faces_by_vertex()
    {
        var (carve, tools) = await StartAsync();
        using var _ = carve;
        var body = Ok(await carve.CallToolAsync("bevel", Examples(tools, "bevel")[1]));
        Assert.True(body.GetProperty("closed").GetBoolean());
        var strips = body.GetProperty("chamfers").GetProperty("first").EnumerateArray().Select(c => c.GetProperty("faces").EnumerateArray().Select(i => i.GetInt32()).ToArray()).ToArray();
        Assert.Equal([[6, 7, 8], [9, 10, 11], [12, 13, 14], [15, 16, 17]], strips);
        var corners = body.GetProperty("corners").GetProperty("first").EnumerateArray().ToArray();
        Assert.Equal([2], corners.Select(c => c.GetProperty("vertex").GetInt32()));
        Assert.Equal(7, corners[0].GetProperty("faces").GetArrayLength());
        Assert.Equal(Enumerable.Range(18, 7), corners[0].GetProperty("faces").EnumerateArray().Select(i => i.GetInt32()));
    }

    [Theory]
    [InlineData("0", "segments: 0 is not a segment count")]
    [InlineData("9", "segments: 9 is not a segment count")]
    [InlineData("2.5", "segments: expected a whole number from 1 to 8")]
    [InlineData("\"2\"", "segments: expected a whole number from 1 to 8")]
    public async Task Segments_outside_1_to_8_or_not_whole_is_refused_and_the_mesh_is_unchanged(string segments, string message)
    {
        var (carve, _) = await StartAsync();
        using var _c = carve;
        var before = TextOf(await carve.CallToolAsync("get_mesh", "{}"));
        var result = await carve.CallToolAsync("bevel", $$"""{"edges":[[3,2]],"width":0.1,"segments":{{segments}}}""");
        Assert.True(IsError(result));
        Assert.Contains(message, TextOf(result));
        Assert.Equal(before, TextOf(await carve.CallToolAsync("get_mesh", "{}")));
    }

    [Fact]
    public async Task A_corner_made_where_fewer_than_3_listed_edges_meet_is_named_by_its_own_vertex()
    {
        var (carve, _) = await StartAsync();
        using var _c = carve;
        // A square pyramid: the apex (4) has 4 edges, two adjacent ones bevelled, so the corner is made there though only 2 are listed.
        Ok(await carve.CallToolAsync("define_mesh", """{"vertices":[[-1,0,-1],[1,0,-1],[1,0,1],[-1,0,1],[0,1,0]],"faces":[[0,1,2,3],[0,4,1],[1,4,2],[2,4,3],[3,4,0]]}"""));
        var body = Ok(await carve.CallToolAsync("bevel", """{"edges":[[4,1],[4,2]],"width":0.05,"verbosity":"full"}"""));
        var corner = body.GetProperty("corners").EnumerateArray().Single();
        Assert.Equal(4, corner.GetProperty("vertex").GetInt32());
        Assert.Equal([7], corner.GetProperty("faces").EnumerateArray().Select(i => i.GetInt32()).ToArray());
    }

    [Fact]
    public async Task The_angle_recipe_as_written_marks_the_sharp_edges_hard()
    {
        var (carve, _) = await StartAsync();
        using var _c = carve;
        var sel = Ok(await carve.CallToolAsync("select", """{"kind":"edges","where":"angle > 30"}"""));
        var edges = sel.GetProperty("edges");
        Assert.Equal(12, edges.GetArrayLength());
        var marked = Ok(await carve.CallToolAsync("mark_edges", $$"""{"edges":{{edges.GetRawText()}},"hard":true}"""));
        Assert.Equal(12, marked.GetProperty("hard_edges").GetArrayLength());
    }

    private static async Task<HashSet<string>> Edges(ToolHarness carve, string where) =>
        Ok(await carve.CallToolAsync("select", $$"""{"kind":"edges","where":"{{where}}"}""")).GetProperty("edges").EnumerateArray().Select(e => $"{e[0]}-{e[1]}").ToHashSet();

    private static async Task<HashSet<string>> HardEdges(ToolHarness carve) =>
        Ok(await carve.CallToolAsync("set_shading", """{"shading":"smooth"}""")).GetProperty("hard_edges").EnumerateArray().Select(e => $"{e[0]}-{e[1]}").ToHashSet();

    /// <summary>RV-175 (B-36): with all 12 edges hard, the new edges where a round's strip ends meet the end faces stay soft (2 at 1 segment, 6 at 3), and an edge not listed keeps its mark.</summary>
    [Theory]
    [InlineData(1, 2)]
    [InlineData(3, 6)]
    public async Task The_end_edges_of_a_round_come_out_soft_over_60_degrees_and_unlisted_edges_keep_their_mark(int segments, int softSharp)
    {
        var (carve, _) = await StartAsync();
        using var _c = carve;
        var all = await Edges(carve, "angle > 30");
        Assert.Equal(12, all.Count);
        Ok(await carve.CallToolAsync("mark_edges", $$"""{"edges":[{{string.Join(",", all.Select(e => $"[{e.Replace('-', ',')}]"))}}],"hard":true}"""));
        Ok(await carve.CallToolAsync("bevel", $$"""{"edges":[[1,2]],"width":0.1,"segments":{{segments}}}"""));
        var hard = await HardEdges(carve);
        var sharp = await Edges(carve, "angle > 60");
        Assert.Equal(softSharp, sharp.Count(e => !hard.Contains(e)));
        Assert.Contains("4-5", hard); // an edge not listed keeps its mark
    }

    private const string EndEdges = "where a strip ends on an unbevelled face or meets another strip in a mitre come out soft at every segment count";

    /// <summary>
    /// RV-179 (B-45): each sentence on a round's end edges, in the description, help and guide, held to the tool on the block
    /// with all 12 edges hard. Hard edges are the unlisted edges' and the rims (12 + the listed count) plus, at 1 segment only,
    /// a corner triangle's 3 sides; soft-over-60 counts the end and mitre edges left soft (the mitre line is 60 degrees at 1 segment, so not counted, and 82 to 90 at 2 and 3).
    /// </summary>
    [Theory]
    [InlineData("[[1,2]]", 1, 13, 2)]
    [InlineData("[[1,2]]", 2, 13, 4)]
    [InlineData("[[1,2]]", 3, 13, 6)]
    [InlineData("[[3,2],[1,2]]", 1, 14, 2)]
    [InlineData("[[3,2],[1,2]]", 2, 14, 5)]
    [InlineData("[[3,2],[1,2]]", 3, 14, 8)]
    [InlineData("[[3,2],[2,6],[1,2]]", 1, 18, 3)]
    [InlineData("[[3,2],[2,6],[1,2]]", 2, 15, 6)]
    [InlineData("[[3,2],[2,6],[1,2]]", 3, 15, 9)]
    [InlineData("all", 1, 48, 0)]
    [InlineData("all", 3, 24, 0)]
    public async Task The_text_on_a_rounds_end_edges_holds_on_a_block_with_every_edge_hard(string edges, int segments, int hardCount, int softOver60)
    {
        var guide = File.ReadAllText(Path.Combine(Path.GetDirectoryName(SamplePath())!, "..", "guide", "cutting.md"));
        var help = carve::Carve.Server.BevelTool.Reference;
        foreach (var text in new[] { carve::Carve.Server.BevelTool.Text, help, guide }) Assert.Contains(EndEdges, text);
        Assert.Contains("at 2 or more segments the lines between a round's strips and its corner faces", carve::Carve.Server.BevelTool.Text);
        Assert.Contains("at 2 or more segments the lines between a round's strips and its corner faces", guide);
        Assert.Contains("at 2 or more segments, between a strip and its corner faces are soft whatever the marks", help);
        Assert.Contains("a hard cube rounded at 3 segments has 24 hard edges", help);
        Assert.Contains("one edge rounded leaves 2 of them over 60 degrees soft at 1 segment, 4 at 2, 6 at 3", help);
        Assert.Contains("at 1 segment the sides of a corner polygon take what their faces' other sides agree on", help);

        var (carve, _) = await StartAsync();
        using var _c = carve;
        var all = await Edges(carve, "angle > 30");
        var list = $"[{string.Join(",", all.Select(e => $"[{e.Replace('-', ',')}]"))}]";
        Ok(await carve.CallToolAsync("mark_edges", $$"""{"edges":{{list}},"hard":true}"""));
        Ok(await carve.CallToolAsync("bevel", $$"""{"edges":{{(edges == "all" ? list : edges)}},"width":0.1,"segments":{{segments}}}"""));
        var hard = await HardEdges(carve);
        var sharp = await Edges(carve, "angle > 60");
        Assert.Equal((hardCount, softOver60), (hard.Count, sharp.Count(e => !hard.Contains(e))));
    }

    /// <summary>RV-175 (B-36): after a round of n segments the segment edges sit at 90 / n degrees, so angle > 30 reads them as sharp and angle > 60 does not.</summary>
    [Fact]
    public async Task After_a_3_segment_round_angle_over_60_marks_the_sharp_edges_and_leaves_the_round_smooth()
    {
        var (carve, _) = await StartAsync();
        using var _c = carve;
        Ok(await carve.CallToolAsync("bevel", """{"edges":[[1,2]],"width":0.1,"segments":3}"""));
        var over30 = await Edges(carve, "angle > 30");
        var over60 = await Edges(carve, "angle > 60");
        Assert.True(over60.IsProperSubsetOf(over30), $"{over60.Count} over 60, {over30.Count} over 30");
        Ok(await carve.CallToolAsync("mark_edges", $$"""{"edges":[{{string.Join(",", over60.Select(e => $"[{e.Replace('-', ',')}]"))}}],"hard":true}"""));
        var hard = await HardEdges(carve);
        var faceted = over30.Except(over60).Where(hard.Contains).ToList();
        Assert.Empty(faceted);
        Assert.Equal(over60.OrderBy(e => e), hard.OrderBy(e => e));
    }

    [Fact]
    public async Task Verbosity_silent_says_only_ok_and_full_lists_every_chamfer()
    {
        var (carve, _) = await StartAsync();
        using var _c = carve;
        Assert.Equal("""{"ok":true}""", TextOf(await carve.CallToolAsync("bevel", """{"edges":[[3,2]],"width":0.1,"verbosity":"silent"}""")));
        Ok(await carve.CallToolAsync("undo", "{}"));
        var body = Ok(await carve.CallToolAsync("bevel", """{"edges":[[3,2],[2,6],[6,7],[1,2]],"width":0.1,"verbosity":"full"}"""));
        Assert.Equal(4, body.GetProperty("chamfers").GetArrayLength());
    }

    [Theory]
    [InlineData("""{"width":0.1}""", "edges: required but missing")]
    [InlineData("""{"edges":[[3,2]]}""", "width: required but missing")]
    [InlineData("""{"edges":[[3,2]],"width":"x"}""", "width: expected a number")]
    [InlineData("""{"edges":[[3]],"width":0.1}""", "edges[0]: expected a pair")]
    [InlineData("""{"edges":[[3,2]],"width":0}""", "0 is not a width")]
    [InlineData("""{"edges":[[3,2]],"width":-1}""", "-1 is not a width")]
    [InlineData("""{"edges":[[0,2]],"width":0.1}""", "edges[0]: [0, 2] is not an edge of the mesh")]
    [InlineData("""{"edges":[[3,2],[2,3]],"width":0.1}""", "[2, 3] is listed already, at edges[0]")]
    [InlineData("""{"edges":[[3,2]],"width":0.1,"extra":1}""", "extra")]
    [InlineData("""{"edges":[[3,2]],"width":0.1,"mesh":"nope"}""", "nope")]
    [InlineData("""{"edges":[[3,2]],"width":0.7}""", "too large")]
    public async Task A_bad_call_is_a_tool_error_and_changes_nothing(string arguments, string expected)
    {
        var (carve, _) = await StartAsync();
        using var _c = carve;
        var before = TextOf(await carve.CallToolAsync("get_mesh", "{}"));
        var result = await carve.CallToolAsync("bevel", arguments);
        Assert.True(IsError(result));
        Assert.Contains(expected, TextOf(result));
        Assert.Equal(before, TextOf(await carve.CallToolAsync("get_mesh", "{}")));
    }

    [Fact]
    public async Task A_4_edge_vertex_bevels_and_an_open_edge_is_refused_naming_its_element()
    {
        var (carve, _) = await StartAsync();
        using var _c = carve;
        Ok(await carve.CallToolAsync("define_mesh", """{"name":"pyramid","vertices":[[0,0,0],[1,0,0],[1,0,1],[0,0,1],[0.5,1,0.5]],"faces":[[0,1,2,3],[0,4,1],[1,4,2],[2,4,3],[3,4,0]]}"""));
        Ok(await carve.CallToolAsync("bevel", """{"mesh":"pyramid","edges":[[0,4]],"width":0.1}""")); // any vertex since T-311
        Ok(await carve.CallToolAsync("define_mesh", """{"vertices":[[0,0,0],[1,0,0],[1,1,0],[0,1,0]],"faces":[[0,1,2,3]],"name":"quad"}"""));
        Assert.Contains("is on 1 face", TextOf(await carve.CallToolAsync("bevel", """{"mesh":"quad","edges":[[0,1]],"width":0.1}""")));
    }

    private const string Skew = """{"vertices":[[0,0,0],[1,0,0],[0,0,1],[0.5,1,0],[1.5,1,0],[0.5,1,1]],"faces":[[0,1,2],[3,5,4],[0,3,4,1],[1,4,5,2],[2,5,3,0]]}""";

    private const string LPrism = """{"vertices":[[0,0,0],[2,0,0],[2,0,1],[1,0,1],[1,0,2],[0,0,2],[0,1,0],[2,1,0],[2,1,1],[1,1,1],[1,1,2],[0,1,2]],"faces":[[0,1,2,3,4,5],[11,10,9,8,7,6],[1,0,6,7],[2,1,7,8],[3,2,8,9],[4,3,9,10],[5,4,10,11],[0,5,11,6]]}""";

    [Theory]
    [InlineData("""{"vertices":[[0,0,0],[0,1,0],[1,0,0],[1,1,0],[-1,0,0],[-1,1,0],[0,0,1],[0,1,1]],"faces":[[0,2,3,1],[1,5,4,0],[0,6,7,1]]}""", "[[0,1]]", "is on 3 faces")]
    [InlineData("""{"vertices":[[0,0,0],[3,0,0],[3,3,0],[0,3,0],[1,1,0],[2,1,0],[2,2,0],[1,2,0]],"faces":[{"loop":[0,1,2,3],"holes":[[7,6,5,4]]},[4,5,6,7]]}""", "[[4,5]]", "is on a hole's loop of faces[0]")]
    [InlineData(LPrism, "[[8,9],[9,10]]", "faces[1]: its corner at vertices[9] is 180 degrees or more")]
    [InlineData(LPrism, "[[3,9]]", "faces[1]: its corner at vertices[9] is 180 degrees or more")]
    [InlineData(Skew, "[[3,4],[3,5]]", "a mitre needs one point there")]
    public async Task The_filter_and_edge_refusals_come_through_the_tool(string mesh, string edges, string expected)
    {
        var (carve, _) = await StartAsync();
        using var _c = carve;
        Ok(await carve.CallToolAsync("define_mesh", mesh.Replace("{\"vertices\"", "{\"name\":\"m\",\"vertices\"")));
        var before = TextOf(await carve.CallToolAsync("get_mesh", """{"mesh":"m"}"""));
        var result = await carve.CallToolAsync("bevel", $$"""{"mesh":"m","edges":{{edges}},"width":0.05}""");
        Assert.True(IsError(result));
        Assert.Contains(expected, TextOf(result));
        Assert.Equal(before, TextOf(await carve.CallToolAsync("get_mesh", """{"mesh":"m"}""")));
    }
}
