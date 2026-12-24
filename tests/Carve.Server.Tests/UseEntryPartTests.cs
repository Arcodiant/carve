using System.Text.Json;
using Carve.Core;

namespace Carve.Server.Tests;

/// <summary>
/// M-49, T-403: use_entry {part, entry} on instances of one keycap cube (top face 3 wears the atlas material 'keys', the rest
/// 'plastic'): three instances at A, B and A, every refusal, undo, get_parts, the warning, the override against a stored face
/// entry, and the export's mesh count and per-node UVs.
/// </summary>
[Trait("Tier", "unit")]
public class UseEntryPartTests : FileToolTests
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
              { "name": "B", "parameters": { "label": "B" } }
            ], "graph": "keycap-legend.texgraph", "padding": 8, "size": 512 } }
          }
        }
        """;

    private static readonly float[] CellA = [8f / 512, 8f / 512, 136f / 512, 136f / 512];
    private static readonly float[] CellB = [152f / 512, 8f / 512, 280f / 512, 136f / 512];

    public UseEntryPartTests() : base("useentrypart")
    {
        Directory.CreateDirectory(Path.Combine(Root, "graphs"));
        Directory.CreateDirectory(Path.Combine(Root, "fonts"));
        var samples = Path.Combine(Paths.RepoRoot, "samples");
        File.Copy(Path.Combine(samples, "graphs", "keycap-legend.texgraph"), Path.Combine(Root, "graphs", "keycap-legend.texgraph"));
        File.Copy(Path.Combine(samples, "fonts", "IBMPlexSans-Bold.ttf"), Path.Combine(Root, "fonts", "IBMPlexSans-Bold.ttf"));
        File.WriteAllText(Path.Combine(Root, "graphs", "two.texgraph"), Atlas);
    }

    /// <summary>The cube 'mesh' with the key's top on the atlas material and the rest on plastic, and three kept instances k1, k2, k3.</summary>
    private async Task<ToolHarness> KeyAsync(int instances = 3)
    {
        var (carve, _) = await StartAsync();
        Ok(await carve.CallToolAsync("project_uvs", """{"method":"box","faces":[0,1,2,3,4,5]}"""));
        Ok(await carve.CallToolAsync("define_material", """{"name":"keys","base_colour_texture":{"graph":"graphs/two.texgraph","output":"base_colour","size":512}}"""));
        Ok(await carve.CallToolAsync("define_material", """{"name":"plastic","roughness":0.5}"""));
        Ok(await carve.CallToolAsync("set_material", """{"material":"keys","faces":[3]}"""));
        Ok(await carve.CallToolAsync("set_material", """{"material":"plastic","faces":[0,1,2,4,5]}"""));
        for (var i = 1; i <= instances; i++)
            Ok(await carve.CallToolAsync("define_part", $$"""{"part":"k{{i}}","instance_of":"mesh","keep":true,"translation":[{{i * 2}},0,0]}"""));
        return carve;
    }

    private static float[][] TopOf(PolygonMesh mesh) => [.. mesh.Uvs!.Of(3)!.Select(p => new[] { p.X, p.Y })];

    private static float[][] Into(float[][] uvs, float[] cell)
    {
        float u0 = uvs.Min(p => p[0]), v0 = uvs.Min(p => p[1]), u1 = uvs.Max(p => p[0]), v1 = uvs.Max(p => p[1]);
        return [.. uvs.Select(p => new[] {
            (float)(cell[0] + (p[0] - (double)u0) * (cell[2] - cell[0]) / (u1 - (double)u0)),
            (float)(cell[1] + (p[1] - (double)v0) * (cell[3] - cell[1]) / (v1 - (double)v0)) })];
    }

    private static async Task<JsonElement> PartsAsync(ToolHarness carve) =>
        JsonDocument.Parse(Ok(await carve.CallToolAsync("get_parts", "{}"))).RootElement.GetProperty("parts");

    [Fact]
    public async Task Three_instances_at_A_B_and_A_draw_their_own_legends_and_export_as_their_own_meshes()
    {
        await using var carve = await KeyAsync();
        await using var __ = carve;
        foreach (var (part, entry) in new[] { ("k1", "A"), ("k2", "B"), ("k3", "A") })
        {
            var answer = JsonDocument.Parse(Ok(await carve.CallToolAsync("use_entry", $$"""{"part":"{{part}}","entry":"{{entry}}"}"""))).RootElement;
            Assert.Equal(entry, answer.GetProperty("entry").GetString());
            Assert.Equal("mesh", answer.GetProperty("mesh").GetString());
            Assert.Equal([3], answer.GetProperty("faces").EnumerateArray().Select(x => x.GetInt32()));
        }
        var model = carve.Store.Current.Model;
        var stored = TopOf(model.Meshes[0].Mesh);

        var drawn = new GraphBakes().Resolve(model, CancellationToken.None).Model;
        Assert.Equal(Into(stored, CellA), TopOf(drawn.Shown(drawn.FindPart("k1")!)!));
        Assert.Equal(Into(stored, CellB), TopOf(drawn.Shown(drawn.FindPart("k2")!)!));
        Assert.Equal(Into(stored, CellA), TopOf(drawn.Shown(drawn.FindPart("k3")!)!));
        Assert.Equal(stored, TopOf(drawn.Meshes[0].Mesh)); // the source itself, and the stored UVs, are untouched
        Assert.Equal(stored, TopOf(model.Meshes[0].Mesh));

        var entries = (await PartsAsync(carve)).EnumerateArray().Where(p => p.TryGetProperty("entry", out _)).Select(p => (p.GetProperty("name").GetString(), p.GetProperty("entry").GetString())).ToArray();
        Assert.Equal([("k1", "A"), ("k2", "B"), ("k3", "A")], entries);
        Assert.DoesNotContain("\"entry\"", JsonSerializer.Serialize((await PartsAsync(carve)).EnumerateArray().First(p => p.GetProperty("name").GetString() == "mesh")));

        Ok(await carve.CallToolAsync("export", """{"path":"keys.glb"}"""));
        var glb = SharpGLTF.Schema2.ModelRoot.Load(Path.Combine(Root, "keys.glb"));
        // The source is static, so it is merged into the root's mesh; each instance differs from it, so each has its own.
        Assert.Equal(4, glb.LogicalMeshes.Count);
        var cells = new Dictionary<string, float[]> { ["k1"] = CellA, ["k2"] = CellB, ["k3"] = CellA };
        foreach (var (name, cell) in cells)
        {
            var uvs = glb.LogicalNodes.Single(n => n.Name == name).Mesh.Primitives.SelectMany(p => p.GetVertexAccessor("TEXCOORD_0").AsVector2Array()).Select(v => (v.X, v.Y)).ToHashSet();
            foreach (var p in Into(stored, cell)) Assert.Contains((p[0], p[1]), uvs);
        }
        Assert.NotSame(glb.LogicalNodes.Single(n => n.Name == "k1").Mesh, glb.LogicalNodes.Single(n => n.Name == "k3").Mesh);
    }

    [Fact]
    public async Task Instances_with_no_entry_share_one_mesh()
    {
        await using var carve = await KeyAsync(4);
        Ok(await carve.CallToolAsync("use_entry", """{"part":"k1","entry":"A"}"""));
        Ok(await carve.CallToolAsync("export", """{"path":"keys.glb"}"""));
        var glb = SharpGLTF.Schema2.ModelRoot.Load(Path.Combine(Root, "keys.glb"));
        // root (the source), k1 with an entry, and k2, k3 and k4 sharing one.
        Assert.Equal(3, glb.LogicalMeshes.Count);
        Assert.Same(glb.LogicalNodes.Single(n => n.Name == "k2").Mesh, glb.LogicalNodes.Single(n => n.Name == "k4").Mesh);
    }

    [Fact]
    public async Task A_part_entry_overrides_the_entry_stored_on_a_face_and_the_source_part_may_be_named()
    {
        await using var carve = await KeyAsync(1);
        Ok(await carve.CallToolAsync("use_entry", """{"entry":"B","faces":[3]}"""));
        Ok(await carve.CallToolAsync("use_entry", """{"part":"k1","entry":"A"}"""));
        var model = carve.Store.Current.Model;
        var stored = TopOf(model.Meshes[0].Mesh);
        var drawn = new GraphBakes().Resolve(model, CancellationToken.None).Model;
        Assert.Equal(Into(stored, CellA), TopOf(drawn.Shown(drawn.FindPart("k1")!)!));
        Assert.Equal(Into(stored, CellB), TopOf(drawn.Meshes[0].Mesh));
        Assert.Equal(Into(stored, CellB), TopOf(drawn.Shown(drawn.FindPart("mesh")!)!));

        Ok(await carve.CallToolAsync("use_entry", """{"part":"mesh","entry":"A"}"""));
        drawn = new GraphBakes().Resolve(carve.Store.Current.Model, CancellationToken.None).Model;
        Assert.Equal(Into(stored, CellA), TopOf(drawn.Shown(drawn.FindPart("mesh")!)!));
        Assert.Equal(Into(stored, CellA), TopOf(drawn.Shown(drawn.FindPart("k1")!)!));
    }

    [Fact]
    public async Task Undo_reverses_it_and_null_clears_it()
    {
        await using var carve = await KeyAsync(1);
        var before = carve.Store.Current.Model;
        Ok(await carve.CallToolAsync("use_entry", """{"part":"k1","entry":"A"}"""));
        Assert.Equal("A", carve.Store.Current.Model.FindPart("k1")!.Entry);
        Ok(await carve.CallToolAsync("undo", "{}"));
        Assert.Null(carve.Store.Current.Model.FindPart("k1")!.Entry);
        Assert.Equal(before.FindPart("k1"), carve.Store.Current.Model.FindPart("k1"));
        Ok(await carve.CallToolAsync("use_entry", """{"part":"k1","entry":"A"}"""));
        var cleared = JsonDocument.Parse(Ok(await carve.CallToolAsync("use_entry", """{"part":"k1","entry":null}"""))).RootElement;
        Assert.Equal(JsonValueKind.Null, cleared.GetProperty("entry").ValueKind);
        Assert.Null(carve.Store.Current.Model.FindPart("k1")!.Entry);
    }

    [Theory]
    [InlineData("""{"part":"k1","entry":"PGD"}""", "'PGD' is not an entry of two.texgraph's atlas 'keys'; the nearest are")]
    [InlineData("""{"part":"nope","entry":"A"}""", "no part named 'nope'")]
    [InlineData("""{"part":"empty","entry":"A"}""", "empty part with no geometry")]
    [InlineData("""{"part":"plain1","entry":"A"}""", "no face whose material has a graph slot fed by an atlas node")]
    [InlineData("""{"part":"k1","entry":"A","mesh":"mesh"}""", "part: give part alone")]
    [InlineData("""{"part":"k1","entry":"A","faces":[3]}""", "part: give part alone")]
    [InlineData("""{"part":"k1","entry":"A","group":"g"}""", "part: give part alone")]
    [InlineData("""{"part":"fractional","entry":"A"}""", "fractional uv_offset")]
    public async Task Each_refusal_leaves_the_model_unchanged(string call, string words)
    {
        await using var carve = await KeyAsync(1);
        Ok(await carve.CallToolAsync("define_part", """{"part":"empty"}"""));
        Ok(await carve.CallToolAsync("primitive", """{"kind":"box","name":"plain"}"""));
        Ok(await carve.CallToolAsync("define_part", """{"part":"plain1","instance_of":"plain"}"""));
        Ok(await carve.CallToolAsync("define_part", """{"part":"fractional","instance_of":"mesh","uv_offset":[0.5,0]}"""));
        var before = carve.Store.Current.Model;
        var refused = await carve.CallToolAsync("use_entry", call);
        Assert.True(IsError(refused), TextOf(refused));
        Assert.Contains(words, TextOf(refused));
        Assert.Same(before, carve.Store.Current.Model);
    }

    [Fact]
    public async Task A_fractional_uv_offset_is_refused_on_a_part_with_an_entry_and_a_whole_unit_is_not()
    {
        await using var carve = await KeyAsync(1);
        Ok(await carve.CallToolAsync("use_entry", """{"part":"k1","entry":"A"}"""));
        var before = carve.Store.Current.Model;
        var refused = await carve.CallToolAsync("define_part", """{"part":"k1","uv_offset":[0.25,0]}""");
        Assert.True(IsError(refused));
        Assert.Contains("fractional uv_offset", TextOf(refused));
        Assert.Same(before, carve.Store.Current.Model);
        Ok(await carve.CallToolAsync("define_part", """{"part":"k1","uv_offset":[1,-2]}"""));
    }

    [Fact]
    public async Task Save_and_open_keep_the_entry_and_one_gone_from_the_atlas_warns_naming_the_part()
    {
        await using var carve = await KeyAsync(2);
        Ok(await carve.CallToolAsync("use_entry", """{"part":"k2","entry":"B"}"""));
        Ok(await carve.CallToolAsync("save", """{"path":"keys.carve"}"""));
        var text = File.ReadAllText(Path.Combine(Root, "keys.carve"));
        Assert.Contains("\"carve\": 18", text);
        Assert.Contains("\"entry\": \"B\"", text);
        Assert.Contains("\"warnings\":[]", Ok(await carve.CallToolAsync("check", "{}")));

        File.WriteAllText(Path.Combine(Root, "graphs", "two.texgraph"), Atlas.Replace("""{ "name": "B", "parameters": { "label": "B" } }""", """{ "name": "C", "parameters": { "label": "C" } }"""));
        var warned = Ok(await carve.CallToolAsync("check", "{}")).Replace("\\u0027", "'");
        Assert.Contains("part 'k2': faces[3] of mesh 'mesh' show entry 'B'", warned);
        Ok(await carve.CallToolAsync("clear", "{}"));
        var opened = Ok(await carve.CallToolAsync("open", """{"path":"keys.carve"}""")).Replace("\\u0027", "'");
        Assert.Contains("part 'k2': faces[3] of mesh 'mesh' show entry 'B'", opened);
        Assert.Equal("B", carve.Store.Current.Model.FindPart("k2")!.Entry);
    }
}
