using System.Text.Json;
using Carve.Core;
using Carve.Graphs;

namespace Carve.Server.Tests;

/// <summary>
/// T-163: the server's cache of graph slot bakes, driven by the tools on the in-process harness and resolved as render
/// resolves before it queues a frame: what is baked first and then found, which edits bake again (a move, an unwrap, a graph
/// file and a nested file rewritten) and which do not (undo to a state already baked), the drawn model's per-mesh copy, the
/// 5 s warning through an injected clock, a slot that cannot be baked, and reads_mesh in get_mesh.
/// </summary>
[Trait("Tier", "unit")]
public class GraphBakesTests : FileToolTests
{
    public GraphBakesTests() : base("graphbakes")
    {
    }

    private string Write(string name, string nodes)
    {
        var path = Path.Combine(Root, name);
        File.WriteAllText(path, $$"""{ "version": 2, "size": 64, "seed": 1, "nodes": { {{nodes}} } }""");
        return path;
    }

    private const string Curvature = """ "m": { "type": "mesh_curvature" }, "o": { "type": "output", "inputs": { "in": "m" }, "params": { "role": "occlusion" } } """;
    private const string Inner = """ "c": { "type": "colour", "params": { "colour": "#808080" } }, "o": { "type": "output", "inputs": { "in": "c" }, "params": { "role": "base_colour" } } """;
    private const string Outer = """ "g": { "type": "graph", "params": { "path": "inner.texgraph" } }, "o": { "type": "output", "inputs": { "in": "g.base_colour" }, "params": { "role": "base_colour" } } """;

    /// <summary>The strip with UVs wearing 'm': a flat nested graph in base colour, a curvature graph (reads the mesh) in occlusion.</summary>
    private async Task<ToolHarness> StartStripAsync()
    {
        Write("inner.texgraph", Inner);
        Write("flat.texgraph", Outer);
        Write("curv.texgraph", Curvature);
        var (carve, _) = await StartAsync(BakeToolTests.Strip);
        Ok(await carve.CallToolAsync("set_uvs", BakeToolTests.StripUvs()));
        Ok(await carve.CallToolAsync("define_material", """{"name":"m","base_colour_texture":{"graph":"flat.texgraph","output":"base_colour","size":64},"occlusion_texture":{"graph":"curv.texgraph","output":"occlusion","size":64}}"""));
        Ok(await carve.CallToolAsync("set_material", """{"material":"m","faces":[0,1,2,3]}"""));
        return carve;
    }

    private static string[] Slots(GraphBakes.Drawn drawn) => [.. drawn.Baked.Select(b => $"{b.Material}/{b.Mesh}/{b.Slot}/{b.Size}")];

    /// <summary>
    /// RV-83: T-217's slot table through the cache. With base colour's bake of each of the planks' outputs cached, every slot given that
    /// output refuses it exactly when its own bake would: a slot keyed as base colour is never served a bake it would refuse.
    /// </summary>
    [Fact]
    public void Every_slot_refuses_an_output_from_the_cache_exactly_when_its_own_bake_would()
    {
        var planks = Path.Combine(Paths.RepoRoot, "samples", "graphs", "planks.texgraph");
        var outputs = new Patina.Graphs.Evaluation.GraphEvaluator(Patina.Graphs.TexGraphFile.ReadFile(planks, GraphSlotBake.Unbound).Graph!, GraphSlotBake.Unbound).Outputs;
        string[] slots = [GraphSlotBake.BaseColour, GraphSlotBake.MetallicRoughness, GraphSlotBake.Normal, GraphSlotBake.Emissive, GraphSlotBake.Occlusion];
        var ct = TestContext.Current.CancellationToken;
        var refused = 0;
        foreach (var output in outputs)
        {
            var g = new MaterialGraph(planks, output, 64);
            var bakes = new GraphBakes();
            bakes.Resolve(Model.Empty.WithMaterial(new Material("b", BaseColourTexture: g)), ct);
            foreach (var slot in slots)
            {
                var own = Record.Exception(() => GraphSlotBake.Rgba(g, slot, Model.Empty, null, ct)) is GraphOutputException;
                Material m = slot switch
                {
                    GraphSlotBake.BaseColour => new("s", BaseColourTexture: g),
                    GraphSlotBake.MetallicRoughness => new("s", MetallicRoughnessTexture: g),
                    GraphSlotBake.Normal => new("s", NormalTexture: g),
                    GraphSlotBake.Emissive => new("s", EmissiveTexture: g),
                    _ => new("s", OcclusionTexture: g),
                };
                var cached = Record.Exception(() => bakes.Resolve(Model.Empty.WithMaterial(m), ct)) is GraphSlotProblemException;
                Assert.True(own == cached, $"{slot} given '{output}': its bake {(own ? "refuses" : "takes")} it, from the cache it {(cached ? "refuses" : "takes")} it");
                if (own) refused++;
            }
        }
        Assert.True(refused > 0, "no slot refused an output of the planks");
    }

    [Fact]
    public void The_warning_names_the_slot_and_node_that_cost_most_not_a_later_slot_that_shared_the_map()
    {
        // base_colour made the shared curvature map (0.9 s of its 2 s); metallic_roughness, 4 s of its own nodes, asked for it again at no cost.
        GraphBakes.Baked[] baked =
        [
            new("iron", "barrel", "base_colour_texture", 1024, 2000, "mesh_curvature 'curv'", 900, "barrel"),
            new("iron", "barrel", "metallic_roughness_texture", 1024, 4000, "mesh_curvature 'curv'", 0, "barrel"),
        ];
        Assert.Equal(["material 'iron' on 'barrel' took 6.0 s to bake (base_colour_texture 1024: mesh_curvature 'curv' 0.9 s); lower its size or the node's rays"], GraphBakes.Warnings(baked));
    }

    [Fact]
    public void A_layered_materials_warning_names_the_flatten_not_a_slot()
    {
        GraphBakes.Baked[] baked =
        [
            new("crate", "crate", "base_colour_texture", 1024, 3000, GraphBakes.Flatten, 0, "crate"),
            new("crate", "crate", "metallic_roughness_texture", 1024, 3000, GraphBakes.Flatten, 0, "crate"),
        ];
        Assert.Equal(["material 'crate' on 'crate' took 6.0 s to bake (the layer flatten 1024, mostly its masks); lower its size or the node's rays"], GraphBakes.Warnings(baked));
    }

    [Fact]
    public async Task A_file_edited_during_its_bake_is_not_cached_under_the_bytes_read_before()
    {
        // RV-82: the key is taken from the bytes read first, the image from the file read again for the bake.
        await using var carve = await StartStripAsync();
        var inner = Path.Combine(Root, "inner.texgraph");
        var before = File.ReadAllText(inner);
        var edited = false;
        // The clock is first asked as the base colour slot's bake starts, after its key is taken.
        var bakes = new GraphBakes(() =>
        {
            if (!edited) { edited = true; File.WriteAllText(inner, before.Replace("#808080", "#ff0000")); }
            return 0;
        });
        var cancel = TestContext.Current.CancellationToken;
        Assert.Contains("m//base_colour_texture/64", Slots(bakes.Resolve(carve.Store.Current.Model, cancel)));
        File.WriteAllText(inner, before);
        Assert.Contains("m//base_colour_texture/64", Slots(bakes.Resolve(carve.Store.Current.Model, cancel)));
    }

    [Fact]
    public async Task Two_slots_that_pack_one_output_differently_bake_apart_and_alike_share()
    {
        // RV-82's probe: roughness in base colour is grey RGB, in metallic-roughness G with metallic in B.
        await using var carve = await StartStripAsync();
        File.Copy(Path.Combine(Paths.RepoRoot, "samples", "graphs", "planks.texgraph"), Path.Combine(Root, "planks.texgraph"));
        const string rough = """{"graph":"planks.texgraph","output":"roughness","size":64}""";
        Ok(await carve.CallToolAsync("define_material", $$"""{"name":"m","base_colour_texture":{{rough}},"metallic_roughness_texture":{{rough}},"emissive_texture":{{rough}}}"""));
        var drawn = new GraphBakes().Resolve(carve.Store.Current.Model, TestContext.Current.CancellationToken);
        Assert.Equal(["m//base_colour_texture/64", "m//metallic_roughness_texture/64"], Slots(drawn).Order());
        var m = drawn.Model.FindMaterial("m")!;
        byte[] Bytes(MaterialSlot? slot) => [.. Assert.IsType<MaterialTexture>(slot).Png];
        Assert.NotEqual(Bytes(m.BaseColourTexture), Bytes(m.MetallicRoughnessTexture));
        Assert.Equal(Bytes(m.BaseColourTexture), Bytes(m.EmissiveTexture));
    }

    [Fact]
    public async Task A_slot_is_baked_once_and_again_only_after_an_edit_it_depends_on()
    {
        await using var carve = await StartStripAsync();
        var bakes = new GraphBakes();
        var cancel = TestContext.Current.CancellationToken;
        GraphBakes.Drawn Resolve() => bakes.Resolve(carve.Store.Current.Model, cancel);

        // Before any render resolves it, the frame thread draws the graph slots empty and bakes nothing.
        Assert.Null(GraphBakes.DrawnOf(carve.Store.Current.Model, bakes.Peek(carve.Store.Current.Model)).FindMaterial("m")!.BaseColourTexture);
        Assert.Equal(0, bakes.Count);

        var first = Resolve();
        Assert.Equal(["m//base_colour_texture/64", "m/strip/occlusion_texture/64"], Slots(first).Order());
        Assert.StartsWith("""

            baked: [{"material":"m","mesh":null,"slot":"base_colour_texture","size":64,"ms":
            """.ReplaceLineEndings("\n"), GraphBakes.Text(first.Baked));
        Assert.Empty(Resolve().Baked);
        Assert.Equal("", GraphBakes.Text([]));

        // The material reads the mesh, so the strip wears its own copy, each graph slot a PNG of its bake.
        var copy = first.Model.FindMaterial("m@strip")!;
        Assert.All(new[] { copy.BaseColourTexture, copy.OcclusionTexture }, t => Assert.IsType<MaterialTexture>(t));
        Assert.All(Enumerable.Range(0, 4), f => Assert.Equal("m@strip", first.Model.Find("strip")!.Style!.Materials[f]));

        Ok(await carve.CallToolAsync("move", """{"vertices":[0],"by":[0,0,0.5]}"""));
        Assert.Equal(["m/strip/occlusion_texture/64"], Slots(Resolve()));
        Ok(await carve.CallToolAsync("undo", "{}"));
        Assert.Empty(Resolve().Baked);

        Ok(await carve.CallToolAsync("unwrap", "{}"));
        Assert.Equal(["m/strip/occlusion_texture/64"], Slots(Resolve()));

        var curv = Path.Combine(Root, "curv.texgraph");
        File.WriteAllText(curv, File.ReadAllText(curv).Replace("\"seed\": 1", "\"seed\": 2"));
        Assert.Equal(["m/strip/occlusion_texture/64"], Slots(Resolve()));

        Write("inner.texgraph", Inner.Replace("#808080", "#808081"));
        Assert.Equal(["m//base_colour_texture/64"], Slots(Resolve()));
        Assert.Empty(Resolve().Baked);
    }

    [Fact]
    public async Task A_material_over_five_seconds_warns_naming_the_costliest_slot_and_node()
    {
        await using var carve = await StartStripAsync();
        var now = 0.0;
        var bakes = new GraphBakes(() => now += 3000);
        var drawn = bakes.Resolve(carve.Store.Current.Model, TestContext.Current.CancellationToken);
        // Each clock read is 3 s on: the flat slot reads it twice (3 s), the curvature slot four times (9 s, its node 3 s); both count toward the strip's copy.
        Assert.Equal(["material 'm' on 'strip' took 12.0 s to bake (occlusion_texture 64: mesh_curvature 'm' 3.0 s); lower its size or the node's rays"], drawn.Warnings);
        Assert.EndsWith("\nwarning: " + drawn.Warnings[0], GraphBakes.Text(drawn.Baked));
    }

    [Fact]
    public async Task A_slot_that_cannot_be_baked_names_the_material_slot_and_cause()
    {
        await using var carve = await StartStripAsync();
        File.Delete(Path.Combine(Root, "curv.texgraph"));
        var e = Assert.Throws<GraphSlotProblemException>(() => new GraphBakes().Resolve(carve.Store.Current.Model, TestContext.Current.CancellationToken));
        Assert.Equal($"materials['m'].occlusion_texture: no file at {Path.Combine(Root, "curv.texgraph")}; the .texgraph files in {Root} (2) are: flat.texgraph, inner.texgraph; the model is unchanged: define the material again with a graph that bakes, or restore the file", e.Message);
    }

    [Fact]
    public async Task Get_mesh_reports_whether_each_graph_slot_reads_the_mesh()
    {
        await using var carve = await StartStripAsync();
        var material = JsonDocument.Parse(TextOf(await carve.CallToolAsync("get_mesh", "{}"))).RootElement.GetProperty("materials")[0];
        Assert.False(material.GetProperty("base_colour_texture").GetProperty("reads_mesh").GetBoolean());
        Assert.True(material.GetProperty("occlusion_texture").GetProperty("reads_mesh").GetBoolean());
    }
}
