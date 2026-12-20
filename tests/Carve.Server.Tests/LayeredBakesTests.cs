using System.Text.Json;
using Carve.Core;
using Carve.Graphs;

namespace Carve.Server.Tests;

/// <summary>
/// T-268: a layered material through the server's cache on the in-process harness, as render and export resolve it: the strip
/// wearing a flat base under one layer (a group mask times a 64 breakup, so the flatten size is 64) becomes its per-mesh copy
/// with ordinary PNG slots, baked once per slot and again only after an edit it depends on; a stack that cannot be baked names
/// the layer and term; and check warns of a layer that cannot be laid on the mesh.
/// </summary>
[Trait("Tier", "unit")]
public class LayeredBakesTests : FileToolTests
{
    public LayeredBakesTests() : base("layeredbakes")
    {
    }

    private const string Layer = """{"material":"m","name":"rust","base_colour":"#803010","roughness":0.9,"mode":"multiply","mask":{"group":"left","breakup":{"graph":"grey.texgraph","output":"occlusion","size":64}}}""";

    private void WriteGrey(int seed = 2) =>
        File.WriteAllText(Path.Combine(Root, "grey.texgraph"), $$"""{ "version": 2, "size": 64, "seed": 1, "nodes": { "n": { "type": "fbm", "params": { "basis": "gradient", "cells": [4, 4], "octaves": 1, "seed": {{seed}} } }, "o": { "type": "output", "inputs": { "in": "n" }, "params": { "role": "occlusion" } } } }""");

    private async Task<ToolHarness> StartStripAsync()
    {
        WriteGrey();
        var (carve, _) = await StartAsync(BakeToolTests.Strip);
        Ok(await carve.CallToolAsync("set_uvs", BakeToolTests.StripUvs()));
        Ok(await carve.CallToolAsync("define_group", """{"name":"left","faces":[0,1]}"""));
        Ok(await carve.CallToolAsync("define_material", """{"name":"m","base_colour":"#C0C0C0","roughness":0.4}"""));
        Ok(await carve.CallToolAsync("set_material", """{"material":"m","faces":[0,1,2,3]}"""));
        Ok(await carve.CallToolAsync("define_layer", Layer));
        return carve;
    }

    private static string[] Slots(GraphBakes.Drawn drawn) => [.. drawn.Baked.Select(b => $"{b.Material}/{b.Mesh}/{b.Slot}/{b.Size}")];

    [Fact]
    public async Task A_layered_material_is_flattened_per_mesh_once_and_again_only_after_an_edit_it_depends_on()
    {
        await using var carve = await StartStripAsync();
        var bakes = new GraphBakes();
        var cancel = TestContext.Current.CancellationToken;
        GraphBakes.Drawn Resolve() => bakes.Resolve(carve.Store.Current.Model, cancel);

        // Unresolved, the frame thread draws the base and the pump marks the frame unbaked.
        Assert.Equal("m", GraphBakes.DrawnOf(carve.Store.Current.Model, null).Find("strip")!.Style!.Materials[0]);

        var first = Resolve();
        Assert.Equal(["m/strip/base_colour_texture/64", "m/strip/metallic_roughness_texture/64"], Slots(first));
        Assert.Contains("""baked: [{"material":"m","mesh":"strip","slot":"base_colour_texture","size":64,"ms":""", GraphBakes.Text(first.Baked));
        Assert.Empty(Resolve().Baked);

        var copy = first.Model.FindMaterial("m@strip")!;
        Assert.Empty(copy.Layers);
        Assert.IsType<MaterialTexture>(copy.BaseColourTexture);
        Assert.IsType<MaterialTexture>(copy.MetallicRoughnessTexture);
        Assert.Null(copy.NormalTexture);
        Assert.Equal(("#FFFFFF", 1f, 1f), (copy.BaseColour, copy.Roughness, copy.Metallic)); // the factors the textures now carry
        Assert.All(Enumerable.Range(0, 4), f => Assert.Equal("m@strip", first.Model.Find("strip")!.Style!.Materials[f]));
        Assert.Equal([("m@strip", "m", "strip")], first.Copies);

        // The base's colour under the mask's group is multiplied; the faces outside it keep the base's #C0C0C0 bytes.
        var rgba = Patina.Graphs.Imaging.PngReader.Decode([.. ((MaterialTexture)copy.BaseColourTexture!).Png]).Rgba;
        Assert.Equal([0xC0, 0xC0, 0xC0, 255], rgba.AsSpan((32 * 64 + 56) * 4, 4).ToArray()); // face 3
        Assert.NotEqual(0xC0, rgba[(32 * 64 + 8) * 4]); // face 0

        Ok(await carve.CallToolAsync("define_layer", Layer.Replace("0.9", "0.8")));
        Assert.Equal(2, Slots(Resolve()).Length);
        Ok(await carve.CallToolAsync("undo", "{}"));
        Assert.Empty(Resolve().Baked);

        Ok(await carve.CallToolAsync("define_group", """{"name":"left","faces":[0]}"""));
        Assert.Equal(2, Slots(Resolve()).Length);
        Ok(await carve.CallToolAsync("move", """{"vertices":[0],"by":[0,0,0.5]}"""));
        Assert.Equal(2, Slots(Resolve()).Length);
        Ok(await carve.CallToolAsync("unwrap", "{}"));
        Assert.Equal(2, Slots(Resolve()).Length);
        WriteGrey(3);
        Assert.Equal(2, Slots(Resolve()).Length);
        Assert.Empty(Resolve().Baked);
    }

    [Fact]
    public async Task A_stack_that_cannot_be_baked_names_the_layer_and_term()
    {
        await using var carve = await StartStripAsync();
        File.Delete(Path.Combine(Root, "grey.texgraph"));
        var e = Assert.Throws<GraphSlotProblemException>(() => new GraphBakes().Resolve(carve.Store.Current.Model, TestContext.Current.CancellationToken));
        Assert.StartsWith($"materials['m'].layers['rust'].mask.breakup: no file at {Path.Combine(Root, "grey.texgraph")}", e.Message);
        Assert.EndsWith("; the model is unchanged: define the material again with a graph that bakes, or restore the file", e.Message);
    }

    [Fact]
    public async Task A_mask_group_the_mesh_lacks_fails_the_bake_and_check_warns_of_it()
    {
        await using var carve = await StartStripAsync();
        Ok(await carve.CallToolAsync("define_layer", Layer.Replace("\"left\"", "\"right\"")));
        var e = Assert.Throws<GraphSlotProblemException>(() => new GraphBakes().Resolve(carve.Store.Current.Model, TestContext.Current.CancellationToken));
        Assert.StartsWith("materials['m'].layers['rust'].mask: ", e.Message);
        Assert.Contains("right", e.Message);

        var warnings = JsonDocument.Parse(TextOf(await carve.CallToolAsync("check", "{}"))).RootElement.GetProperty("warnings").EnumerateArray().Select(w => w.GetString()!);
        Assert.Contains("materials['m'].layers['rust'].mask.group: mesh 'strip' has no group 'right', so render and export refuse 'm' on it; define_group it", warnings);
    }

    [Fact]
    public async Task Check_warns_of_a_layer_graph_its_channel_cannot_take_and_of_a_mesh_without_uvs()
    {
        await using var carve = await StartStripAsync();
        // Every face on one cell: overlapping UVs, which no flatten can lay out.
        Ok(await carve.CallToolAsync("set_uvs", "{\"faces\":[" + string.Join(",", Enumerable.Range(0, 4).Select(i => $$"""{"face":{{i}},"uv":[[0,0.5],[0.5,0.5],[0.5,0],[0,0]]}""")) + "]}"));
        File.WriteAllText(Path.Combine(Root, "grey.texgraph"), File.ReadAllText(Path.Combine(Root, "grey.texgraph")).Replace("\"occlusion\"", "\"base_colour\""));
        var warnings = JsonDocument.Parse(TextOf(await carve.CallToolAsync("check", "{}"))).RootElement.GetProperty("warnings").EnumerateArray().Select(w => w.GetString()!).ToList();
        Assert.Contains(warnings, w => w.StartsWith("materials['m'].layers['rust'].mask.breakup: ", StringComparison.Ordinal));
        Assert.Contains(warnings, w => w.StartsWith("materials['m'].layers: mesh 'strip': ", StringComparison.Ordinal) && w.EndsWith("until the UVs are right", StringComparison.Ordinal));
        Assert.Throws<GraphSlotProblemException>(() => new GraphBakes().Resolve(carve.Store.Current.Model, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Define_layer_judges_the_uvs_at_the_materials_flatten_size_not_the_layers_own()
    {
        await using var carve = await StartStripAsync();
        // Faces 0 and 1 share a sliver holding a 2048 texel centre and no 64 one: an overlap at 2048 only.
        var sliver = "[[0.1,0.1],[0.10098,0.1],[0.10098,0.10098],[0.1,0.10098]]";
        Ok(await carve.CallToolAsync("set_uvs", $$"""{"faces":[{"face":0,"uv":{{sliver}}},{"face":1,"uv":{{sliver}}}]}"""));
        Ok(await carve.CallToolAsync("define_layer", """{"material":"m","name":"fine","roughness":0.2,"mask":{"breakup":{"graph":"grey.texgraph","output":"occlusion","size":2048}}}"""));
        // B-31: this layer's own size is 64, but 'fine' makes the material flatten at 2048, where the render fails.
        var body = JsonDocument.Parse(TextOf(await carve.CallToolAsync("define_layer", """{"material":"m","name":"small","roughness":0.3,"mask":{"breakup":{"graph":"grey.texgraph","output":"occlusion","size":64}}}"""))).RootElement;
        Assert.Contains(body.GetProperty("warnings").EnumerateArray().Select(w => w.GetString()!), w => w.StartsWith("layers['small']: ", StringComparison.Ordinal) && w.Contains("overlap", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_flattens_slots_do_not_evict_one_another_where_their_pngs_fit_the_cap()
    {
        await using var carve = await StartStripAsync();
        // RV-165: the cap counts the PNG bytes held, not decoded bytes never held; under the old count the second slot evicted the first.
        var bakes = new GraphBakes(capBytes: 2 * 64 * 64 * 4 - 1);
        var cancel = TestContext.Current.CancellationToken;
        Assert.Equal(2, bakes.Resolve(carve.Store.Current.Model, cancel).Baked.Count);
        Assert.Empty(bakes.Resolve(carve.Store.Current.Model, cancel).Baked);
        Assert.Equal(1, bakes.Count); // RV-169: a flatten's slots are one entry
    }

    [Fact]
    public async Task A_meshs_flattened_slots_are_evicted_together_and_a_call_past_the_cap_warns()
    {
        await using var carve = await StartStripAsync();
        // RV-169: with room for one mesh's flatten, the second evicted the first's slots one by one, so it half-missed and thrashed silently.
        Ok(await carve.CallToolAsync("define_mesh", BakeToolTests.Strip.Replace("\"strip\"", "\"strip2\"")));
        Ok(await carve.CallToolAsync("set_uvs", BakeToolTests.StripUvs().Replace("{\"faces\"", "{\"mesh\":\"strip2\",\"faces\"")));
        Ok(await carve.CallToolAsync("define_group", """{"mesh":"strip2","name":"left","faces":[0,1]}"""));
        Ok(await carve.CallToolAsync("set_material", """{"mesh":"strip2","material":"m","faces":[0,1,2,3]}"""));
        var cancel = TestContext.Current.CancellationToken;
        var one = new GraphBakes();
        Assert.Equal(4, one.Resolve(carve.Store.Current.Model, cancel).Baked.Count);
        Assert.DoesNotContain("more than the bake cache keeps", GraphBakes.Text(one.Resolve(carve.Store.Current.Model, cancel).Baked.Concat(new GraphBakes().Resolve(carve.Store.Current.Model, cancel).Baked).ToList()));
        var bakes = new GraphBakes(capBytes: one.Bytes * 3 / 4); // one mesh's flatten and a slot fit, two flattens do not
        var first = bakes.Resolve(carve.Store.Current.Model, cancel);
        Assert.Equal((1, one.Bytes / 2), (bakes.Count, bakes.Bytes)); // the first mesh's slots went together, none left to half-miss
        Assert.Contains("more than the bake cache keeps, so the next render bakes some again", GraphBakes.Text(first.Baked));
    }

    [Fact]
    public async Task The_over_cap_warning_offers_only_a_remedy_that_works()
    {
        await using var carve = await StartStripAsync();
        // RV-170: render flattens every mesh that wears the material, so "render one mesh at a time" could not help.
        var text = GraphBakes.Text(new GraphBakes(capBytes: 1).Resolve(carve.Store.Current.Model, TestContext.Current.CancellationToken).Baked);
        Assert.Matches(@"the bakes this call needs take \d+ MiB, more than the bake cache keeps, so the next render bakes some again; lower their sizes$", text.TrimEnd());
        Assert.DoesNotContain("one mesh at a time", text);
    }

    [Fact]
    public async Task A_call_whose_slot_bakes_and_flattens_together_pass_the_cap_warns()
    {
        await using var carve = await StartStripAsync();
        var cancel = TestContext.Current.CancellationToken;
        var flatten = new GraphBakes();
        flatten.Resolve(carve.Store.Current.Model, cancel);
        var cap = flatten.Bytes + 1; // the flatten alone fits
        Assert.DoesNotContain("more than the bake cache keeps", GraphBakes.Text(new GraphBakes(capBytes: cap).Resolve(carve.Store.Current.Model, cancel).Baked));
        Ok(await carve.CallToolAsync("define_mesh", BakeToolTests.Strip.Replace("\"strip\"", "\"strip2\"")));
        Ok(await carve.CallToolAsync("set_uvs", BakeToolTests.StripUvs().Replace("{\"faces\"", "{\"mesh\":\"strip2\",\"faces\"")));
        Ok(await carve.CallToolAsync("define_material", """{"name":"p","occlusion_texture":{"graph":"grey.texgraph","output":"occlusion","size":64}}"""));
        Ok(await carve.CallToolAsync("set_material", """{"mesh":"strip2","material":"p","faces":[0,1,2,3]}"""));
        var warned = new GraphBakes(capBytes: cap).Resolve(carve.Store.Current.Model, cancel);
        Assert.Equal(3, warned.Baked.Count); // 2 flatten slots and one plain slot
        Assert.Contains("more than the bake cache keeps", GraphBakes.Text(warned.Baked));
    }

    [Fact]
    public async Task Six_meshes_sharing_one_graph_material_with_no_layers_count_its_shared_bake_once()
    {
        // RV-171: the 4096 base colour reads no mesh, so its one cache entry serves all six meshes; the curvature slot makes the material resolve per mesh.
        File.WriteAllText(Path.Combine(Root, "planks.texgraph"), """{ "version": 2, "size": 64, "seed": 1, "nodes": { "n": { "type": "fbm", "params": { "basis": "gradient", "cells": [4, 4], "octaves": 1, "seed": 3 } }, "o": { "type": "output", "inputs": { "in": "n" }, "params": { "role": "base_colour" } } } }""");
        File.WriteAllText(Path.Combine(Root, "curv.texgraph"), """{ "version": 2, "size": 64, "seed": 1, "nodes": { "m": { "type": "mesh_curvature" }, "o": { "type": "output", "inputs": { "in": "m" }, "params": { "role": "occlusion" } } } }""");
        var (harness, _) = await StartAsync(BakeToolTests.Strip);
        await using var carve = harness;
        Ok(await carve.CallToolAsync("define_material", """{"name":"wood","base_colour_texture":{"graph":"planks.texgraph","output":"base_colour","size":4096},"occlusion_texture":{"graph":"curv.texgraph","output":"occlusion","size":64}}"""));
        for (var i = 1; i <= 6; i++)
        {
            var name = i == 1 ? "strip" : $"strip{i}";
            if (i > 1) Ok(await carve.CallToolAsync("define_mesh", BakeToolTests.Strip.Replace("\"strip\"", $"\"{name}\"")));
            Ok(await carve.CallToolAsync("set_uvs", BakeToolTests.StripUvs().Replace("{\"faces\"", $"{{\"mesh\":\"{name}\",\"faces\"")));
            Ok(await carve.CallToolAsync("set_material", $$"""{"mesh":"{{name}}","material":"wood","faces":[0,1,2,3]}"""));
        }
        var cancel = TestContext.Current.CancellationToken;
        var all = new GraphBakes();
        all.Resolve(carve.Store.Current.Model, cancel);
        Assert.Equal(7, all.Count); // the shared base colour once and six curvature bakes
        var drawn = new GraphBakes(capBytes: all.Bytes).Resolve(carve.Store.Current.Model, cancel); // the cache keeps every entry this call needs
        Assert.Equal(7, drawn.Baked.Count);
        Assert.DoesNotContain("more than the bake cache keeps", GraphBakes.Text(drawn.Baked));
    }

    [Fact]
    public async Task LayerImage_caches_under_the_layer_views_keys_and_answers_a_hit_with_no_bake()
    {
        await using var carve = await StartStripAsync();
        // RV-169: B-29's cache had no unit test; a null Baked on a hit is what SheetVersions.Uvs must not add.
        var cancel = TestContext.Current.CancellationToken;
        var model = carve.Store.Current.Model;
        foreach (var mask in new[] { false, true })
        {
            var bakes = new GraphBakes();
            var view = new GraphBakes.LayerView("m", "rust", mask);
            var (image, baked) = bakes.LayerImage(model, "strip", view, null, cancel);
            Assert.NotNull(baked);
            Assert.Equal(1, bakes.Count);
            var (again, hit) = bakes.LayerImage(model, "strip", view, null, cancel);
            Assert.Null(hit);
            Assert.Equal(image.Png, again.Png);
            Assert.Equal(1, bakes.Count);
            Assert.Empty(bakes.Resolve(model, cancel, view).Baked); // the 3D layer view reads the same entry
            Assert.Equal(1, bakes.Count);
        }
    }

    [Fact]
    public async Task A_uvs_image_of_a_layer_with_no_channels_is_refused_naming_it_and_its_mask_drawn()
    {
        await using var carve = await StartStripAsync();
        // RV-169: define_layer keeps a mask-only layer; alone it has nothing to draw, and slots[0] of none read as a broken mask.
        Ok(await carve.CallToolAsync("define_layer", """{"material":"m","name":"bare","mask":{"group":"left"}}"""));
        var cancel = TestContext.Current.CancellationToken;
        var model = carve.Store.Current.Model;
        var e = Assert.Throws<GraphSlotProblemException>(() => new GraphBakes().LayerImage(model, "strip", new("m", "bare", false), 64, cancel));
        Assert.Equal("image: layers['bare'] has no channels, so it has nothing to draw alone; give mask true to see its mask, or define_layer it with a channel", e.Message);
        Assert.NotNull(new GraphBakes().LayerImage(model, "strip", new("m", "bare", true), 64, cancel).Baked);
    }

    [Fact]
    public async Task A_base_png_the_flatten_cannot_read_is_refused_naming_the_slot_and_file_and_check_warns()
    {
        await using var carve = await StartStripAsync();
        var png = Patina.Graphs.Imaging.Png.Encode(new byte[4 * 4 * 4], 4, 4);
        png[28] = 1; // interlaced (Adam7), which the flatten's reader refuses; the IHDR's CRC again
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(png.AsSpan(29), Crc32(png.AsSpan(12, 17)));
        var path = Path.Combine(Root, "interlaced.png");
        File.WriteAllBytes(path, png);
        Ok(await carve.CallToolAsync("define_material", $$"""{"name":"m","base_colour":"#C0C0C0","roughness":0.4,"base_colour_texture":{{JsonSerializer.Serialize(path)}}}"""));
        Ok(await carve.CallToolAsync("define_layer", Layer));
        var e = Assert.Throws<GraphSlotProblemException>(() => new GraphBakes().Resolve(carve.Store.Current.Model, TestContext.Current.CancellationToken));
        Assert.StartsWith($"materials['m'].base_colour_texture: the PNG {path} cannot be read: it is an interlaced PNG", e.Message);
        var warnings = JsonDocument.Parse(TextOf(await carve.CallToolAsync("check", "{}"))).RootElement.GetProperty("warnings").EnumerateArray().Select(w => w.GetString()!);
        Assert.Contains(warnings, w => w.StartsWith($"materials['m'].base_colour_texture: the PNG {path} cannot be read: it is an interlaced PNG", StringComparison.Ordinal));
    }

    private static uint Crc32(ReadOnlySpan<byte> data)
    {
        var c = 0xFFFFFFFFu;
        foreach (var b in data)
        {
            c ^= b;
            for (var k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
        }
        return c ^ 0xFFFFFFFFu;
    }

    [Fact]
    public async Task A_layer_view_of_a_layer_gone_from_the_model_baked_is_refused_not_indexed()
    {
        await using var carve = await StartStripAsync();
        // RV-165: render checks the layer on its snapshot, and an edit can land before the bake reads the store again.
        Ok(await carve.CallToolAsync("delete_layer", """{"material":"m","name":"rust"}"""));
        var cancel = TestContext.Current.CancellationToken;
        foreach (var mask in new[] { false, true })
        {
            var view = new GraphBakes.LayerView("m", "rust", mask);
            var e = Assert.Throws<GraphSlotProblemException>(() => new GraphBakes().Resolve(carve.Store.Current.Model, cancel, view));
            Assert.Equal("layer: material 'm' has no layers (define_layer adds one)", e.Message);
            e = Assert.Throws<GraphSlotProblemException>(() => new GraphBakes().LayerImage(carve.Store.Current.Model, "strip", view, null, cancel));
            Assert.Equal("layer: material 'm' has no layers (define_layer adds one)", e.Message);
        }
    }
}
