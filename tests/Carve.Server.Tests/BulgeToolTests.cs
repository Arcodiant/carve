extern alias carve;
using System.Text.Json;
using static Carve.Server.Tests.CarveProcess;
using static Carve.Server.Tests.ToolList;

namespace Carve.Server.Tests;

/// <summary>T-357's bulge through the tools: the worked example as written, undo, the result fields, verbosity and every refusal.</summary>
[Trait("Tier", "unit")]
public sealed class BulgeToolTests() : FileToolTests("carve-bulge")
{
    private static new JsonElement Ok(JsonElement result) => JsonDocument.Parse(FileToolTests.Ok(result)).RootElement;

    private static string Positions(JsonElement mesh) => mesh.GetProperty("vertices").GetRawText();

    private static async Task<JsonElement> Read(ToolHarness carve) => Ok(await carve.CallToolAsync("get_mesh", """{"include":["vertices"]}"""));

    /// <summary>The cube with its top (face 3) in group top and cut into triangles, as the description's example says.</summary>
    private async Task<(ToolHarness Carve, JsonElement Tools)> Tessellated()
    {
        var (carve, tools) = await StartAsync();
        FileToolTests.Ok(await carve.CallToolAsync("define_group", """{"name":"top","faces":[3]}"""));
        FileToolTests.Ok(await carve.CallToolAsync("tessellate", """{"max_edge":0.25,"faces":[3]}"""));
        return (carve, tools);
    }

    [Fact]
    public async Task The_example_domes_the_top_by_its_depth_and_one_undo_restores_every_position()
    {
        var (carve, tools) = await Tessellated();
        using var _ = carve;
        var flat = Positions(await Read(carve));

        var body = Ok(await carve.CallToolAsync("bulge", Examples(tools, "bulge").Single()));
        Assert.Equal(0, body.GetProperty("created").GetProperty("vertices").GetProperty("count").GetInt32());
        var moved = body.GetProperty("moved");
        Assert.True(moved.GetProperty("count").GetInt32() > 0);
        Assert.Equal(Math.Min(10, moved.GetProperty("count").GetInt32()), moved.GetProperty("first").GetArrayLength());
        var patch = body.GetProperty("patches").EnumerateArray().Single();
        Assert.Equal(0.1, patch.GetProperty("depth").GetDouble(), 1e-6);
        Assert.InRange(patch.GetProperty("rim_angle").GetDouble(), 1, 89);
        Assert.Equal(1, patch.GetProperty("axis")[1].GetDouble(), 1e-6);
        Assert.True(patch.GetProperty("vertices").GetInt32() > moved.GetProperty("count").GetInt32());
        var domed = Positions(await Read(carve));
        Assert.NotEqual(flat, domed);
        var y = JsonDocument.Parse(domed).RootElement.EnumerateArray().Select(v => v.GetProperty("at")[1].GetDouble()).Max();
        Assert.Equal(1.1, y, 1e-5);

        Assert.Equal("bulge", Ok(await carve.CallToolAsync("undo", "{}")).GetProperty("undone").GetString());
        Assert.Equal(flat, Positions(await Read(carve)));
        Ok(await carve.CallToolAsync("bulge", Examples(tools, "bulge").Single()));
        Assert.Equal(domed, Positions(await Read(carve)));
    }

    [Fact]
    public async Task A_negative_depth_dishes_and_rim_angle_is_the_other_way_to_say_how_far()
    {
        var (carve, _) = await Tessellated();
        using var _c = carve;
        var dished = Ok(await carve.CallToolAsync("bulge", """{"group":"top","depth":-0.05,"profile":"smooth"}"""));
        Assert.Equal(-0.05, dished.GetProperty("patches")[0].GetProperty("depth").GetDouble(), 1e-6);
        Assert.Equal(0, dished.GetProperty("patches")[0].GetProperty("rim_angle").GetDouble(), 1e-9);
        Ok(await carve.CallToolAsync("undo", "{}"));
        var angled = Ok(await carve.CallToolAsync("bulge", """{"group":"top","rim_angle":20}"""));
        var patch = angled.GetProperty("patches")[0];
        Assert.Equal(20, patch.GetProperty("rim_angle").GetDouble(), 0.01);
        Assert.True(patch.GetProperty("depth").GetDouble() > 0);
    }

    [Fact]
    public async Task Summary_shortens_the_moved_list_and_past_ten_patches_the_patch_list_and_full_lists_every_one()
    {
        var (carve, _) = await StartAsync(mesh: null);
        using var _c = carve;
        var squares = Enumerable.Range(0, 11).Select(i => $"[{2 * i},0,0],[{2 * i + 1},0,0],[{2 * i + 1},0,1],[{2 * i},0,1]").ToList();
        var faces = Enumerable.Range(0, 11).Select(i => $"[{4 * i},{4 * i + 3},{4 * i + 2},{4 * i + 1}]");
        FileToolTests.Ok(await carve.CallToolAsync("define_mesh", "{\"vertices\":[" + string.Join(",", squares) + "],\"faces\":[" + string.Join(",", faces) + "]}"));
        var cut = Ok(await carve.CallToolAsync("tessellate", """{"max_edge":0.25}"""));
        var all = string.Join(",", Enumerable.Range(0, cut.GetProperty("faces").GetInt32()));

        var summary = Ok(await carve.CallToolAsync("bulge", "{\"faces\":[" + all + "],\"depth\":0.05}"));
        Assert.Equal(11, summary.GetProperty("patches").GetProperty("count").GetInt32());
        Assert.Equal(10, summary.GetProperty("patches").GetProperty("first").GetArrayLength());
        var count = summary.GetProperty("moved").GetProperty("count").GetInt32();
        Assert.True(count > 10);
        Ok(await carve.CallToolAsync("undo", "{}"));
        var full = Ok(await carve.CallToolAsync("bulge", "{\"faces\":[" + all + "],\"depth\":0.05,\"verbosity\":\"full\"}"));
        Assert.Equal(11, full.GetProperty("patches").GetArrayLength());
        Assert.Equal(count, full.GetProperty("moved").GetArrayLength());
    }

    [Theory]
    [InlineData("""{"depth":0.1}""", "faces: give faces or group")]
    [InlineData("""{"group":"top","faces":[3],"depth":0.1}""", "group: give group or faces, not both")]
    [InlineData("""{"group":"nope","depth":0.1}""", "group: no group named 'nope'")]
    [InlineData("""{"group":"top"}""", "depth: or rim_angle is needed")]
    [InlineData("""{"group":"top","depth":0.1,"rim_angle":5}""", "depth: and rim_angle are both given")]
    [InlineData("""{"group":"top","depth":0}""", "depth: is zero")]
    [InlineData("""{"group":"top","depth":"deep"}""", "depth: expected a number")]
    [InlineData("""{"group":"top","rim_angle":90}""", "rim_angle: 90")]
    [InlineData("""{"group":"top","rim_angle":10,"profile":"smooth"}""", "rim_angle: is not for profile smooth")]
    [InlineData("""{"group":"top","depth":0.1,"profile":"cone"}""", "profile: \"cone\" is not dome or smooth")]
    [InlineData("""{"group":"top","depth":0.1,"axis":[0,0,0]}""", "axis: is zero")]
    [InlineData("""{"group":"top","depth":0.1,"axis":[1,2]}""", "axis")]
    [InlineData("""{"group":"top","depth":9}""", "depth: 9 is past a hemisphere")]
    [InlineData("""{"faces":[99],"depth":0.1}""", "99")]
    [InlineData("""{"faces":[],"depth":0.1}""", "faces: is empty: nothing to bulge")]
    [InlineData("""{"group":"top","depth":0.1,"height":3}""", "height")]
    public async Task Every_refusal_names_its_argument_and_changes_nothing(string arguments, string expected)
    {
        var (carve, _) = await Tessellated();
        using var _c = carve;
        var before = Positions(await Read(carve));
        Assert.Contains(expected, Refused(await carve.CallToolAsync("bulge", arguments)), StringComparison.Ordinal);
        Assert.Equal(before, Positions(await Read(carve)));
    }

    [Fact]
    public async Task A_face_not_tessellated_is_refused_naming_tessellate()
    {
        var (carve, _) = await StartAsync();
        using var _c = carve;
        Assert.Contains("tessellate it first", Refused(await carve.CallToolAsync("bulge", """{"faces":[3],"depth":0.1}""")), StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_reported_axis_of_a_flat_top_is_exactly_the_unit_axis_with_no_tiny_or_negative_zero_components()
    {
        var (carve, _) = await Tessellated();
        using var _ = carve;
        var body = Ok(await carve.CallToolAsync("bulge", """{"group":"top","depth":0.05}"""));
        var axis = body.GetProperty("patches").EnumerateArray().Single().GetProperty("axis").EnumerateArray().Select(a => a.GetDouble()).ToArray();
        Assert.Equal([0.0, 1.0, 0.0], axis);
        Assert.All(axis, c => Assert.False(double.IsNegative(c) && c == 0));
    }

    [Fact]
    public async Task A_given_axis_against_the_top_moves_it_along_the_axis_as_given()
    {
        var (carve, _) = await Tessellated();
        using var _c = carve;
        var body = Ok(await carve.CallToolAsync("bulge", """{"group":"top","axis":[0,-2,0],"depth":0.05}"""));
        var patch = body.GetProperty("patches").EnumerateArray().Single();
        Assert.Equal(0.05, patch.GetProperty("depth").GetDouble());
        Assert.Equal(-1, patch.GetProperty("axis")[1].GetDouble());
        Assert.True(patch.GetProperty("rim_angle").GetDouble() > 0);
        var against = Positions(await Read(carve));
        Ok(await carve.CallToolAsync("undo", "{}"));
        Ok(await carve.CallToolAsync("bulge", """{"group":"top","depth":-0.05}"""));
        var dished = Positions(await Read(carve));
        double[] Ys(string positions) => [.. JsonDocument.Parse(positions).RootElement.EnumerateArray().Select(v => v.GetProperty("at")[1].GetDouble())];
        Assert.Equal(0.95, Ys(against).Where(y => y > 0.5).Min(), 1e-5);
        Assert.Equal(Ys(dished), Ys(against), (a, b) => Math.Abs(a - b) <= 1e-6);
    }

    [Fact]
    public async Task A_patchs_depth_is_reported_to_six_significant_digits()
    {
        var (carve, _) = await Tessellated();
        using var _c = carve;
        var body = Ok(await carve.CallToolAsync("bulge", """{"group":"top","depth":0.000123456789}"""));
        Assert.Equal(0.000123457, body.GetProperty("patches")[0].GetProperty("depth").GetDouble());
        Ok(await carve.CallToolAsync("undo", "{}"));
        body = Ok(await carve.CallToolAsync("bulge", """{"group":"top","depth":-4.2e-7}"""));
        Assert.Equal(-4.2e-7, body.GetProperty("patches")[0].GetProperty("depth").GetDouble());
    }

    /// <summary>help's list of errors names each refusal the Core can make, the two RV-180 found missing among them.</summary>
    [Theory]
    [InlineData("faces empty (nothing to bulge)")]
    [InlineData("rim_angle on a patch whose rim has no edge to leave by")]
    [InlineData("rim_angle on a patch whose outline has a hole, touches itself or has a re-entrant corner (give depth)")]
    [InlineData("whose triangles face both ways across the axis")]
    [InlineData("a patch too thin to solve")]
    public void Help_names_every_error(string error) =>
        Assert.Contains(error, carve::Carve.Server.BulgeTool.Reference, StringComparison.Ordinal);
}
