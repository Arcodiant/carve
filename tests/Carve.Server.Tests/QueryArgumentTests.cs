extern alias carve;
using System.Text.Json;
using static Carve.Server.Tests.CarveProcess;
using static Carve.Server.Tests.VerbosityCalls;

namespace Carve.Server.Tests;

/// <summary>T-299: a faces, vertices or edges argument may be a select query, resolved on the target mesh when the call runs.</summary>
[Trait("Tier", "unit")]
public sealed class QueryArgumentTests() : TempFolderTests("carve-query-arguments")
{
    private const string Cube =
        """{"vertices":[[0,0,0],[1,0,0],[1,1,0],[0,1,0],[0,0,1],[1,0,1],[1,1,1],[0,1,1]],"faces":[[0,3,2,1],[4,5,6,7],[0,1,5,4],[3,7,6,2],[0,4,7,3],[1,2,6,5]]}""";

    private Task<ToolHarness> Start(params string[] setup) => VerbosityToolTests.Start(Root, setup);

    private static async Task<JsonElement> Ok(ToolHarness carve, string tool, string arguments)
    {
        var result = await carve.CallToolAsync(tool, arguments);
        Assert.False(IsError(result), Text(result));
        return JsonDocument.Parse(Text(result)).RootElement.Clone();
    }

    private static async Task<string> Refused(ToolHarness carve, string tool, string arguments)
    {
        var result = await carve.CallToolAsync(tool, arguments);
        Assert.True(IsError(result), Text(result));
        return Text(result);
    }

    private static float MaxY(JsonElement report) => report.GetProperty("bounds").GetProperty("max")[1].GetSingle();

    [Fact]
    public async Task Move_takes_a_faces_query_as_the_ids_it_matches()
    {
        await using var carve = await Start("define_mesh " + Cube);
        var moved = await Ok(carve, "move", """{"faces":{"where":"normal.y > 0.9"},"by":[0,0.5,0],"verbosity":"full"}""");
        Assert.Equal([2, 3, 6, 7], moved.GetProperty("moved").EnumerateArray().Select(e => e.GetInt32()));
        Assert.Equal(1.5f, MaxY(moved));
    }

    [Fact]
    public async Task Move_takes_vertices_and_edges_queries()
    {
        await using var carve = await Start("define_mesh " + Cube);
        var byVertex = await Ok(carve, "move", """{"vertices":{"where":"x == 1 and y == 1"},"by":[0.25,0,0],"verbosity":"full"}""");
        Assert.Equal([2, 6], byVertex.GetProperty("moved").EnumerateArray().Select(e => e.GetInt32()));
        var byEdge = await Ok(carve, "move", """{"edges":{"where":"y == 0 and z == 0"},"by":[0,-1,0],"verbosity":"full"}""");
        Assert.Equal([0, 1], byEdge.GetProperty("moved").EnumerateArray().Select(e => e.GetInt32()));
    }

    [Fact]
    public async Task B22_a_whole_named_mesh_moves_turns_and_scales_by_the_all_query()
    {
        // Mesh b, a prism with a hole (16 vertices), beside mesh a, which must not move.
        await using var carve = await Start(
            """prism {"name":"a","outline":[[0,0],[2,0],[2,1],[0,1]],"depth":0.1}""",
            """prism {"name":"b","outline":[[0,0],[1,0],[1,1],[0,1]],"holes":[[[0.25,0.25],[0.75,0.25],[0.75,0.75],[0.25,0.75]]],"depth":0.2}""");
        var moved = await Ok(carve, "move", """{"mesh":"b","vertices":{"where":"all"},"by":[5,0,3]}""");
        Assert.Equal(16, moved.GetProperty("moved").GetProperty("count").GetInt32());
        Assert.Equal([5f, 0f, 3f], moved.GetProperty("bounds").GetProperty("min").EnumerateArray().Select(e => e.GetSingle()));
        Assert.Equal(16, (await Ok(carve, "rotate", """{"mesh":"b","vertices":{"where":"all"},"axis":"y","angle":90}""")).GetProperty("moved").GetProperty("count").GetInt32());
        Assert.Equal(16, (await Ok(carve, "scale", """{"mesh":"b","vertices":{"where":"all"},"by":2}""")).GetProperty("moved").GetProperty("count").GetInt32());
        var a = await Ok(carve, "get_mesh", """{"mesh":"a"}""");
        Assert.Equal([0f, 2f], [a.GetProperty("bounds").GetProperty("min")[0].GetSingle(), a.GetProperty("bounds").GetProperty("max")[0].GetSingle()]);

        // Nothing listed is still refused, and the refusal names the way to take the whole mesh.
        Assert.Contains("give vertices {\"where\": \"all\"} for the whole mesh", await Refused(carve, "move", """{"mesh":"b","by":[1,0,0]}"""));
    }

    [Fact]
    public async Task Extrude_takes_a_faces_query()
    {
        await using var carve = await Start("define_mesh " + Cube);
        var extruded = await Ok(carve, "extrude", """{"faces":{"where":"normal.y > 0.9"},"distance":0.5}""");
        Assert.Equal(1.5f, MaxY(extruded));
        Assert.Equal(10, extruded.GetProperty("faces").GetInt32());
    }

    [Fact]
    public async Task Delete_takes_a_faces_query()
    {
        await using var carve = await Start("define_mesh " + Cube);
        var deleted = await Ok(carve, "delete", """{"faces":{"where":"normal.y > 0.9 or normal.y < -0.9"}}""");
        Assert.Equal(4, deleted.GetProperty("faces").GetInt32());
        Assert.False(deleted.GetProperty("closed").GetBoolean());
    }

    [Fact]
    public async Task A_query_matching_nothing_is_refused_naming_the_argument_and_changes_nothing()
    {
        await using var carve = await Start("define_mesh " + Cube);
        var message = await Refused(carve, "extrude", """{"faces":{"where":"normal.y > 2"},"distance":0.5}""");
        Assert.Contains("faces: the query \"normal.y > 2\" matches no faces", message);
        Assert.Single(carve.Store.Journal);
    }

    [Fact]
    public async Task A_query_is_matched_on_the_named_mesh_and_a_bad_mesh_is_refused_as_without_one()
    {
        // Mesh b sits 5 m up, so only it has a face whose lowest corner is above y = 5.9: on the first mesh the query matches nothing.
        await using var carve = await Start("define_mesh " + Cube, "define_mesh " + Cube.Replace("{\"vertices\"", "{\"name\":\"b\",\"vertices\""),
            """move {"mesh":"b","faces":[0,1,2,3,4,5],"by":[0,5,0]}""");
        var moved = await Ok(carve, "move", """{"mesh":"b","faces":{"where":"min.y > 5.9"},"by":[0,0.5,0]}""");
        Assert.Equal(6.5f, MaxY(moved));
        Assert.Contains("matches no faces", await Refused(carve, "move", """{"mesh":"mesh","faces":{"where":"min.y > 5.9"},"by":[0,0.5,0]}"""));

        // A mesh problem is listed once, beside every query argument's own problems, whichever comes first.
        var both = await Refused(carve, "move", """{"faces":{"where":"all"},"vertices":{"bogus":1},"edges":{"where":"all"},"by":[0,1,0]}""");
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(both, "mesh: required, since the model has 2 meshes"));
        Assert.Contains("vertices: expected an array of integer ids or a query", both);
        var malformedFirst = await Refused(carve, "move", """{"faces":{"bogus":1},"vertices":{"where":"all"},"by":[0,1,0]}""");
        Assert.Contains("faces: expected an array of integer ids or a query", malformedFirst);
        Assert.Contains("mesh: required, since the model has 2 meshes", malformedFirst);
        var notName = await Refused(carve, "move", """{"mesh":3,"faces":{"where":"all"},"by":[0,1,0]}""");
        Assert.Contains("mesh: expected a string, got 3", notName);
        Assert.DoesNotContain("faces:", notName);
    }

    [Fact]
    public async Task A_query_on_an_empty_model_is_refused_as_an_id_list_is()
    {
        await using var carve = await Start();
        var ids = await Refused(carve, "move", """{"faces":[0],"by":[0,1,0]}""");
        Assert.Equal(ids, await Refused(carve, "move", """{"faces":{"where":"all"},"by":[0,1,0]}"""));
        // A problem with another argument comes first, as the tools list theirs before they look for a mesh.
        Assert.Contains("vertices: expected an array of integer ids or a query", await Refused(carve, "move", """{"faces":{"where":"all"},"vertices":{"bogus":1},"by":[0,1,0]}"""));
    }

    [Fact]
    public async Task A_bad_query_is_refused_with_its_fault_under_the_argument()
    {
        await using var carve = await Start("define_mesh " + Cube);
        Assert.Contains("faces.where: at character 1: 'length' is not a property of faces", await Refused(carve, "move", """{"faces":{"where":"length > 1"},"by":[0,1,0]}"""));
        Assert.Contains("vertices: expected an array of integer ids or a query {\"where\": \"...\"}",await Refused(carve, "move", """{"vertices":{"kind":"vertices","where":"all"},"by":[0,1,0]}"""));
    }

    [Fact]
    public async Task Save_script_writes_a_query_as_sent_and_ids_as_ids()
    {
        await using var carve = await Start("define_mesh " + Cube);
        await Ok(carve, "move", """{"faces":{"where":"normal.y > 0.9"},"by":[0,0.5,0]}""");
        await Ok(carve, "move", """{"faces":[3],"by":[0,0.5,0]}""");
        Assert.False(IsError(await carve.CallToolAsync("save_script", """{"path":"q.carvescript"}""")));
        var script = File.ReadAllText(Path.Combine(Root, "q.carvescript"));
        Assert.Contains("move(mesh: \"mesh\", faces: {\"where\": \"normal.y > 0.9\"}, by: [0, 0.5, 0])", script);
        Assert.Contains("move(mesh: \"mesh\", faces: [3], by: [0, 0.5, 0])", script);
    }

    [Fact]
    public async Task A_script_with_a_query_keeps_meaning_the_top_after_a_loop_cut_is_put_in_before_it()
    {
        const string define = "define_mesh(vertices: [[0,0,0],[1,0,0],[1,1,0],[0,1,0],[0,0,1],[1,0,1],[1,1,1],[0,1,1]], faces: [[0,3,2,1],[4,5,6,7],[0,1,5,4],[3,7,6,2],[0,4,7,3],[1,2,6,5]])\n";
        const string raise = "extrude(faces: {\"where\": \"normal.y > 0.9\"}, distance: 0.5)\nmove(vertices: {\"where\": \"y > 1.4\"}, by: [0, 0, 0.25])\n";
        File.WriteAllText(Path.Combine(Root, "plain.carvescript"), define + raise);
        File.WriteAllText(Path.Combine(Root, "cut.carvescript"), define + "loop_cut(edge: [0, 3], at: [0.5])\n" + raise);

        await using var carve = await Start();
        await Ok(carve, "run_script", """{"path":"plain.carvescript"}""");
        var plain = await Ok(carve, "get_mesh", "{}");
        await Ok(carve, "clear", "{}");
        await Ok(carve, "run_script", """{"path":"cut.carvescript"}""");
        var cut = await Ok(carve, "get_mesh", "{}");

        // The loop cut adds a ring at y = 0.5, but the top, and the top's four corners raised, are the same in both.
        Assert.True(cut.GetProperty("faces").GetArrayLength() > plain.GetProperty("faces").GetArrayLength());
        foreach (var mesh in new[] { plain, cut })
        {
            Assert.Equal([1.5f, 1.25f], [MaxY(mesh), mesh.GetProperty("bounds").GetProperty("max")[2].GetSingle()]);
            var top = mesh.GetProperty("vertices").EnumerateArray().Where(v => v.ValueKind == JsonValueKind.Object && v.GetProperty("at")[1].GetSingle() > 1.4).ToList();
            Assert.Equal(4, top.Count);
            Assert.All(top, v => Assert.True(v.GetProperty("at")[2].GetSingle() is 0.25f or 1.25f));
        }
    }

    [Fact]
    public async Task Only_id_arguments_take_a_query_in_the_schema()
    {
        await using var carve = await Start();
        var tools = (await carve.ListToolsAsync()).EnumerateArray().ToDictionary(t => t.GetProperty("name").GetString()!, t => t.GetProperty("inputSchema").GetProperty("properties"));
        bool Takes(string tool, string argument) => tools[tool].TryGetProperty(argument, out var p) && p.TryGetProperty("anyOf", out var any)
            && any.EnumerateArray().Any(s => s.GetProperty("type").GetString() == "object");
        Assert.True(Takes("move", "faces") && Takes("move", "vertices") && Takes("move", "edges"));
        Assert.True(Takes("extrude", "faces") && Takes("delete", "faces") && Takes("delete", "vertices") && Takes("set_colour", "faces"));
        Assert.False(Takes("define_mesh", "faces") || Takes("define_mesh", "vertices") || Takes("get_mesh", "faces"));
    }
}
