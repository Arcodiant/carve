using System.Text.Json;
using Carve.Core;
using Carve.Core.Tests;

namespace Carve.Server.Tests;

/// <summary>T-265 (Opus): each layer edit is one undo step, and get_mesh lists a material's layers in define_layer's shape.</summary>
[Trait("Tier", "unit")]
public class LayerStackTests : FileToolTests
{
    public LayerStackTests() : base("layers")
    {
    }

    private static MaterialLayer Paint(float opacity = 1) =>
        new("paint", new LayerMask(Faces: true), BaseColour: LayerChannel.Flat("#2E5E3A"), Opacity: opacity);

    private static string Masks(ModelStore store) =>
        string.Join(";", store.Current.Model.Find("box")!.Style?.FaceMasks.Select(m => $"{m.Material}/{m.Layer}:{string.Join(",", m.Faces)}") ?? []);

    [Fact]
    public void Each_layer_edit_is_one_step_that_undo_takes_back_with_its_face_mask()
    {
        var store = new ModelStore();
        store.DefineMaterial("define_material", new Material("m"), out _, out _);
        store.Define("box", TestMeshes.Cube().WithStyle(FaceStyle.None.WithMaterial([0, 1, 2, 3, 4, 5], "m")), "define_mesh");
        var steps = new (string Tool, Func<Model, (Model?, string?)> Change)[]
        {
            ("define_layer", m => (m.WithLayer("m", Paint(), null, new Dictionary<string, IReadOnlyList<int>> { ["box"] = [1, 2] }, out var p), p)),
            ("define_layer", m => (m.WithLayer("m", new MaterialLayer("dirt", new LayerMask(Group: "g")), 0, null, out var p), p)),
            ("define_layer", m => (m.WithLayer("m", Paint(0.5f), null, new Dictionary<string, IReadOnlyList<int>> { ["box"] = [3] }, out var p), p)),
            ("move_layer", m => (m.WithLayerMoved("m", "paint", 0, out var p), p)),
            ("delete_layer", m => (m.WithoutLayer("m", "paint", out var p), p)),
        };
        var seen = new List<(IReadOnlyList<Material> Materials, string Masks)> { (store.Current.Model.Materials, Masks(store)) };
        foreach (var (tool, change) in steps)
        {
            Assert.NotNull(store.Change(tool, change, out var problem));
            Assert.Null(problem);
            seen.Add((store.Current.Model.Materials, Masks(store)));
        }
        Assert.Equal("", seen[^1].Masks);
        Assert.Equal("m/paint:3", seen[^2].Masks);
        for (var i = steps.Length - 1; i >= 0; i--)
        {
            Assert.Equal(steps[i].Tool, store.Undo()!.Undone);
            Assert.Equal(seen[i].Materials, store.Current.Model.Materials);
            Assert.Equal(seen[i].Masks, Masks(store));
        }
    }

    [Fact]
    public void Define_material_on_a_layered_material_replaces_the_base_and_keeps_the_layers_and_undo_restores_it()
    {
        var store = new ModelStore();
        store.DefineMaterial("define_material", new Material("m"), out _, out _);
        store.Define("box", TestMeshes.Cube().WithStyle(FaceStyle.None.WithMaterial([0, 1, 2, 3, 4, 5], "m")), "define_mesh");
        store.Change("define_layer", m => (m.WithLayer("m", Paint(), null, new Dictionary<string, IReadOnlyList<int>> { ["box"] = [1, 2] }, out var p), p), out _);
        var before = store.Current.Model.FindMaterial("m")!;

        Assert.NotNull(store.DefineMaterial("define_material", new Material("m", Roughness: 0.3f), out var replaced, out var problems));
        Assert.True(replaced);
        Assert.Empty(problems);
        var after = store.Current.Model.FindMaterial("m")!;
        Assert.Equal(0.3f, after.Roughness);
        Assert.Equal(before.Layers, after.Layers);
        Assert.Equal("m/paint:1,2", Masks(store));

        Assert.Equal("define_material", store.Undo()!.Undone);
        Assert.Equal(before, store.Current.Model.FindMaterial("m"));
        Assert.Equal("m/paint:1,2", Masks(store));
    }

    [Fact]
    public async Task Get_mesh_lists_the_layered_crate_s_layers_in_define_layer_s_shape()
    {
        var crate = Path.Combine(Paths.RepoRoot, "samples", "crate-layered.carve");
        var graphs = Path.Combine(Paths.RepoRoot, "samples", "graphs");
        var (carve, _) = await StartAsync();
        using var scope = carve;
        Ok(await carve.CallToolAsync("open", JsonSerializer.Serialize(new { path = crate })));
        var body = JsonDocument.Parse(Ok(await carve.CallToolAsync("get_mesh", """{"mesh":"crate","include":["materials"]}"""))).RootElement;
        var layers = body.GetProperty("materials")[0].GetProperty("layers");
        Assert.Equal(2, layers.GetArrayLength());
        var paint = layers[0];
        Assert.Equal("paint", paint.GetProperty("name").GetString());
        Assert.Equal("#2E5E3A", paint.GetProperty("base_colour").GetString());
        Assert.Equal(0.6, paint.GetProperty("roughness").GetDouble(), 6);
        Assert.Equal("mix", paint.GetProperty("mode").GetString());
        Assert.Equal(1, paint.GetProperty("opacity").GetDouble());
        Assert.False(paint.TryGetProperty("metallic", out _));
        Assert.Equal(8, paint.GetProperty("mask").GetProperty("faces").GetProperty("crate").GetArrayLength());
        var speckle = paint.GetProperty("mask").GetProperty("breakup");
        Assert.Equal(Path.Combine(graphs, "breakup.texgraph"), speckle.GetProperty("graph").GetString());
        Assert.Equal("speckle", speckle.GetProperty("output").GetString());
        Assert.Equal(1024, speckle.GetProperty("size").GetInt32());
        var dirt = layers[1];
        Assert.Equal("multiply", dirt.GetProperty("mode").GetString());
        var map = dirt.GetProperty("mask").GetProperty("map");
        Assert.Equal(32, map.GetProperty("occlusion").GetProperty("rays").GetInt32());
        Assert.Equal(0.1, map.GetProperty("occlusion").GetProperty("reach").GetDouble(), 6);
        Assert.Equal([0.75, 0.98], map.GetProperty("range").EnumerateArray().Select(x => Math.Round(x.GetDouble(), 6)));
        Assert.True(map.GetProperty("invert").GetBoolean());
        Assert.False(dirt.GetProperty("mask").TryGetProperty("faces", out _));
    }
}
