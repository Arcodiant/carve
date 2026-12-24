using System.Text.Json;
using Carve.Core;

namespace Carve.Server.Tests;

/// <summary>
/// M-49, T-402: use_entry points the unit cube's top (face 3) and front (face 2) at entries of a 4-entry atlas at 512
/// (cell 128, padding 8, keycap-legend.texgraph per entry): the answer, every refusal leaving the model unchanged, undo,
/// save and open in version 18, the warning after the atlas drops an entry, the drawn model's UVs (render's and export's
/// path) and the exported .glb's TEXCOORD_0, the description's length and help's entry.
/// </summary>
[Trait("Tier", "unit")]
public class UseEntryToolTests : FileToolTests
{
    private const string Atlas = """
        {
          "version": 2,
          "size": 512,
          "seed": 0,
          "nodes": {
            "base_out": { "type": "output", "inputs": { "in": "keys.base_colour" }, "params": { "role": "base_colour" } },
            "keys": { "type": "atlas", "params": { "cell": 128, "entries": [
              { "name": "A", "parameters": { "label": "A" } },
              { "name": "B", "parameters": { "label": "B" } },
              { "name": "PGU", "parameters": { "label": "PGU" } },
              { "name": "ESC", "parameters": { "label": "ESC" } }
            ], "graph": "keycap-legend.texgraph", "padding": 8, "size": 512 } }
          }
        }
        """;

    // Entry i of 4 at 512: stride 144, 3 across; A is (8, 8), B (152, 8), PGU (296, 8), ESC (8, 152), each 128 wide.
    private static readonly float[] CellA = [8f / 512, 8f / 512, 136f / 512, 136f / 512];
    private static readonly float[] CellB = [152f / 512, 8f / 512, 280f / 512, 136f / 512];

    public UseEntryToolTests() : base("useentry")
    {
        Directory.CreateDirectory(Path.Combine(Root, "graphs"));
        Directory.CreateDirectory(Path.Combine(Root, "fonts"));
        var samples = Path.Combine(Paths.RepoRoot, "samples");
        File.Copy(Path.Combine(samples, "graphs", "keycap-legend.texgraph"), Path.Combine(Root, "graphs", "keycap-legend.texgraph"));
        File.Copy(Path.Combine(samples, "fonts", "IBMPlexSans-Bold.ttf"), Path.Combine(Root, "fonts", "IBMPlexSans-Bold.ttf"));
        File.WriteAllText(Path.Combine(Root, "graphs", "four.texgraph"), Atlas);
        File.WriteAllText(Path.Combine(Root, "graphs", "other.texgraph"), Atlas);
    }

    private async Task<(ToolHarness Carve, JsonElement Tools)> KeyAsync()
    {
        var (carve, tools) = await StartAsync();
        Ok(await carve.CallToolAsync("project_uvs", """{"method":"box","faces":[0,1,2,3,4]}"""));
        Ok(await carve.CallToolAsync("define_material", """{"name":"keys","base_colour_texture":{"graph":"graphs/four.texgraph","output":"base_colour","size":512}}"""));
        Ok(await carve.CallToolAsync("define_material", """{"name":"plastic","roughness":0.5}"""));
        Ok(await carve.CallToolAsync("set_material", """{"material":"keys","faces":[2,3,5]}"""));
        Ok(await carve.CallToolAsync("set_material", """{"material":"plastic","faces":[0,1,4]}"""));
        return (carve, tools);
    }

    private static float[][] Stored(Model model, int face) =>
        [.. model.Meshes[0].Mesh.Uvs!.Of(face)!.Select(p => new[] { p.X, p.Y })];

    private static float[][] Remapped(float[][] uvs, float[] cell)
    {
        float u0 = uvs.Min(p => p[0]), v0 = uvs.Min(p => p[1]), u1 = uvs.Max(p => p[0]), v1 = uvs.Max(p => p[1]);
        return [.. uvs.Select(p => new[] {
            (float)(cell[0] + (p[0] - (double)u0) * (cell[2] - cell[0]) / (u1 - (double)u0)),
            (float)(cell[1] + (p[1] - (double)v0) * (cell[3] - cell[1]) / (v1 - (double)v0)) })];
    }

    [Fact]
    public async Task The_answer_names_the_faces_the_atlas_and_the_cell_and_undo_reverses_it()
    {
        var (carve, _) = await KeyAsync();
        await using var _carve = carve;
        var before = Ok(await carve.CallToolAsync("get_mesh", "{}"));
        Assert.DoesNotContain("face_entries", before);
        var answer = JsonDocument.Parse(Ok(await carve.CallToolAsync("use_entry", """{"entry":"A","faces":[3]}"""))).RootElement;
        Assert.Equal("A", answer.GetProperty("entry").GetString());
        Assert.Equal([3], answer.GetProperty("faces").EnumerateArray().Select(x => x.GetInt32()));
        Assert.Equal("base_colour", answer.GetProperty("atlas").GetProperty("output").GetString());
        Assert.EndsWith("four.texgraph", answer.GetProperty("atlas").GetProperty("graph").GetString());
        Assert.Equal(CellA.Select(x => (double)x), answer.GetProperty("cell").EnumerateArray().Select(x => x.GetDouble()));
        Assert.Contains("\"face_entries\":{\"A\":[3]}", Ok(await carve.CallToolAsync("get_mesh", "{}")));

        Ok(await carve.CallToolAsync("undo", "{}"));
        Assert.Equal(before, Ok(await carve.CallToolAsync("get_mesh", "{}")));

        Ok(await carve.CallToolAsync("use_entry", """{"entry":"A","faces":[3]}"""));
        var cleared = JsonDocument.Parse(Ok(await carve.CallToolAsync("use_entry", """{"entry":null,"faces":[3]}"""))).RootElement;
        Assert.Equal(JsonValueKind.Null, cleared.GetProperty("entry").ValueKind);
        Assert.Equal(before, Ok(await carve.CallToolAsync("get_mesh", "{}")));
    }

    [Theory]
    [InlineData("""{"entry":"PGD","faces":[3]}""", "'PGD' is not an entry of four.texgraph's atlas 'keys'; the nearest are 'PGU', 'A', 'B', 'ESC'")]
    [InlineData("""{"entry":"A","faces":[5]}""", "faces[5]: no UVs; unwrap or project_uvs first")]
    [InlineData("""{"entry":"A","faces":[3,4]}""", "material 'plastic' has no graph slot fed by an atlas node")]
    [InlineData("""{"entry":"A","faces":[3,9]}""", "face")]
    [InlineData("""{"entry":"A"}""", "faces, group: give one of faces or group")]
    public async Task Each_refusal_leaves_the_model_unchanged(string call, string words)
    {
        var (carve, _) = await KeyAsync();
        await using var _carve = carve;
        var before = carve.Store.Current.Model;
        var refused = await carve.CallToolAsync("use_entry", call);
        Assert.True(IsError(refused));
        Assert.Contains(words, TextOf(refused));
        Assert.Same(before, carve.Store.Current.Model);
    }

    [Fact]
    public async Task Faces_of_two_atlases_and_faces_with_no_box_are_refused()
    {
        var (carve, _) = await KeyAsync();
        await using var _carve = carve;
        Ok(await carve.CallToolAsync("define_material", """{"name":"keys2","base_colour_texture":{"graph":"graphs/other.texgraph","output":"base_colour","size":512}}"""));
        Ok(await carve.CallToolAsync("set_material", """{"material":"keys2","faces":[2]}"""));
        var before = carve.Store.Current.Model;
        var two = await carve.CallToolAsync("use_entry", """{"entry":"A","faces":[2,3]}""");
        Assert.Contains("their materials' atlases differ", TextOf(two));
        Ok(await carve.CallToolAsync("set_uvs", """{"faces":[{"face":3,"uv":[[0.5,0.1],[0.5,0.2],[0.5,0.3],[0.5,0.4]]}]}"""));
        before = carve.Store.Current.Model;
        var flat = await carve.CallToolAsync("use_entry", """{"entry":"A","faces":[3]}""");
        Assert.Contains("their UVs have no width", TextOf(flat));
        Assert.Same(before, carve.Store.Current.Model);
    }

    [Fact]
    public async Task Two_entries_draw_in_their_cells_the_plastic_keeps_its_uvs_and_the_glb_carries_them()
    {
        var (carve, _) = await KeyAsync();
        await using var _carve = carve;
        Ok(await carve.CallToolAsync("use_entry", """{"entry":"A","faces":[3]}"""));
        Ok(await carve.CallToolAsync("use_entry", """{"entry":"B","faces":[2]}"""));
        var model = carve.Store.Current.Model;
        Assert.Contains("\"face_entries\":{\"A\":[3],\"B\":[2]}", Ok(await carve.CallToolAsync("get_mesh", "{}")));

        // Render's and export's path: the drawn model GraphBakes gives.
        var drawn = new GraphBakes().Resolve(model, CancellationToken.None).Model;
        var top = Remapped(Stored(model, 3), CellA);
        var front = Remapped(Stored(model, 2), CellB);
        Assert.Equal(top, Stored(drawn, 3));
        Assert.Equal(front, Stored(drawn, 2));
        foreach (var plastic in new[] { 0, 1, 4 }) Assert.Equal(Stored(model, plastic), Stored(drawn, plastic));
        Assert.Equal(Stored(model, 3), Stored(carve.Store.Current.Model, 3)); // the stored UVs never change

        Ok(await carve.CallToolAsync("export", """{"path":"key.glb"}"""));
        var glb = SharpGLTF.Schema2.ModelRoot.Load(Path.Combine(Root, "key.glb"));
        var uvs = glb.LogicalMeshes.SelectMany(m => m.Primitives).SelectMany(p => p.GetVertexAccessor("TEXCOORD_0").AsVector2Array())
            .Select(v => (v.X, v.Y)).ToHashSet();
        foreach (var p in top.Concat(front)) Assert.Contains((p[0], p[1]), uvs);
        foreach (var p in new[] { 0, 1, 4 }.SelectMany(f => Stored(model, f))) Assert.Contains((p[0], p[1]), uvs);
        foreach (var p in Stored(model, 3).Where(p => !Stored(model, 0).Concat(Stored(model, 1)).Concat(Stored(model, 4)).Any(q => q[0] == p[0] && q[1] == p[1])))
            Assert.DoesNotContain((p[0], p[1]), uvs);
    }

    [Fact]
    public async Task Save_and_open_keep_the_entry_in_version_18_and_an_entry_gone_from_the_atlas_warns()
    {
        var (carve, _) = await KeyAsync();
        await using var _carve = carve;
        Ok(await carve.CallToolAsync("use_entry", """{"entry":"A","faces":[3]}"""));
        Ok(await carve.CallToolAsync("save", """{"path":"key.carve"}"""));
        var text = File.ReadAllText(Path.Combine(Root, "key.carve"));
        Assert.Contains("\"carve\": 18", text);
        Assert.Contains("\"face_entries\": {\n", text);

        File.WriteAllText(Path.Combine(Root, "graphs", "four.texgraph"), Atlas.Replace("""{ "name": "A", "parameters": { "label": "A" } },""", ""));
        Ok(await carve.CallToolAsync("clear", "{}"));
        var opened = Ok(await carve.CallToolAsync("open", """{"path":"key.carve"}"""));
        const string warning = "faces[3] show entry 'A', which their material's atlas no longer holds; they draw with their own UVs";
        Assert.Contains(warning, System.Text.RegularExpressions.Regex.Unescape(opened));
        Assert.Contains("\"face_entries\":{\"A\":[3]}", Ok(await carve.CallToolAsync("get_mesh", "{}")));
        Assert.Contains(warning, System.Text.RegularExpressions.Regex.Unescape(Ok(await carve.CallToolAsync("check", "{}"))));
        var model = carve.Store.Current.Model;
        Assert.Equal(Stored(model, 3), Stored(new GraphBakes().Resolve(model, CancellationToken.None).Model, 3));
    }

    [Fact]
    public async Task The_description_fits_and_help_has_the_reference()
    {
        var (carve, tools) = await StartAsync(null);
        await using var _carve = carve;
        Assert.True(Description(tools, "use_entry").Length <= 3686, Description(tools, "use_entry").Length.ToString());
        Assert.Contains("face_entries after face_masks", Ok(await carve.CallToolAsync("help", """{"tool":"use_entry"}""")));
    }
}
