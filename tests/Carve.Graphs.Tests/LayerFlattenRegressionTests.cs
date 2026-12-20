using System.Diagnostics;
using Carve.Core;
using Carve.Core.Baking;
using Xunit;
using static Carve.Graphs.Tests.LayerMaskBakeTests;

namespace Carve.Graphs.Tests;

/// <summary>
/// T-268: the layered crate (planks under paint and dirt) flattened at 256 and 1024: equal at every tile size, and held to the
/// planning probe's shape (dirt only beside the bands, paint only on the masked planks). The flatten's times at 256, 1024 and
/// 4096 (the paint's breakup named at 4096; only with CARVE_FLATTEN_4096=1) are written to the log and to artifacts/layer-flatten-times.txt.
/// </summary>
[Trait("Tier", "regression")]
public class LayerFlattenRegressionTests(ITestOutputHelper output)
{
    private static IReadOnlyDictionary<string, byte[]> Flatten(Model model, int size, int? tile = null) =>
        LayerFlatten.Rgba(model, "crate", model.FindMaterial(Wood)!, size, tile, TestContext.Current.CancellationToken);

    private static Model Only(Model crate, params string[] layers) =>
        crate.WithMaterial(crate.FindMaterial(Wood)! with { Layers = LayerStack.Of(layers.Select(l => Layer(crate, l))) });

    [Theory]
    [InlineData(256)]
    [InlineData(1024)]
    public void The_crate_flattens_equal_at_every_tile_size(int size)
    {
        var crate = Crate();
        var expected = Flatten(crate, size);
        Assert.Equal([GraphSlotBake.BaseColour, GraphSlotBake.MetallicRoughness, GraphSlotBake.Normal, GraphSlotBake.Occlusion], expected.Keys.Order());
        var folder = Directory.CreateDirectory(Path.Combine(MeshNodesTests.Root(), "artifacts", "layer-flatten")).FullName;
        foreach (var (slot, rgba) in expected)
            File.WriteAllBytes(Path.Combine(folder, $"{size}-{slot}.png"), Patina.Graphs.Imaging.Png.Encode(rgba, size, size));
        foreach (var tile in new[] { 16, 64, 256 })
        {
            var made = Flatten(crate, size, tile);
            foreach (var (slot, rgba) in expected)
                Assert.True(rgba.AsSpan().SequenceEqual(made[slot]), $"{slot} at {size}, tile {tile}, differs from the default tiling");
        }
    }

    [Theory]
    [InlineData(256)]
    [InlineData(1024)]
    public void Paint_lands_only_on_the_masked_planks_and_dirt_only_beside_the_bands(int size)
    {
        var crate = Crate();
        var mesh = crate.Meshes[0].Mesh;
        var layout = BakeLayout.Create(mesh, size).Layout!;
        var bare = Flatten(Only(crate), size);
        var painted = Flatten(Only(crate, "paint"), size);
        var dirty = Flatten(Only(crate, "dirt"), size);
        var masked = mesh.Style!.FacesOfMask(Wood, "paint")!.ToHashSet();
        bool Moved(IReadOnlyDictionary<string, byte[]> a, int i) => a.Any(p => !p.Value.AsSpan(i * 4, 4).SequenceEqual(bare[p.Key].AsSpan(i * 4, 4)));
        int paint = 0, dirt = 0, lid = 0, mid = 0;
        foreach (var t in layout.Texels())
        {
            var i = t.Y * size + t.X;
            if (Moved(painted, i)) { paint++; Assert.True(masked.Contains(t.Face), $"paint on face {t.Face}, not a masked plank"); }
            var y = t.Position.Y;
            var isLid = t.FaceNormal.Y > 0.9f && y > 0.59f;
            var midPlank = MathF.Abs(mesh.FaceNormal(t.Face).Y) < 0.5f && mesh.FaceCentre(t.Face).Y is > 0.1f and < 0.5f && y is > 0.18f and < 0.42f
                && (MathF.Abs(t.FaceNormal.Z) > 0.5f ? MathF.Abs(t.Position.X) : MathF.Abs(t.Position.Z)) < 0.17f; // about 8 cm from a corner post's face (posts' inner walls at 0.25), stricter than T-270's ruling of over 10 cm: dirt beside a post is the crevice
            if (isLid) lid++;
            if (midPlank) mid++;
            if (!Moved(dirty, i)) continue;
            dirt++;
            Assert.False(isLid, $"dirt on the lid at {t.Position}");
            Assert.False(midPlank, $"dirt mid-plank, over 10 cm from a band, at {t.Position}");
        }
        output.WriteLine($"at {size}: paint moved {paint} texels, dirt {dirt}; the lid ({lid}) and mid-plank ({mid}) texels held");
        Assert.True(paint > 0 && dirt > 0 && lid > 0 && mid > 0);
    }

    [Theory]
    [InlineData(256)]
    [InlineData(1024)]
    [InlineData(4096)]
    public void The_crate_flatten_is_timed(int size)
    {
        // 4096 took 148 s and 2.2 GiB once (T-268's As built), so it is run when asked, not on every verify.
        Assert.SkipUnless(size < 4096 || Environment.GetEnvironmentVariable("CARVE_FLATTEN_4096") == "1", "set CARVE_FLATTEN_4096=1 to time the crate at 4096");
        var crate = Crate();
        if (size != LayerFlatten.SizeOf(crate.FindMaterial(Wood)!))
        {
            // The stack names the size: the paint's breakup at it (above 1024), or every graph at it (below).
            var wood = crate.FindMaterial(Wood)!;
            MaterialGraph? At(MaterialSlot? s) => s is MaterialGraph g ? g with { Size = size } : null;
            var paint = Layer(crate, "paint");
            var dirt = Layer(crate, "dirt");
            wood = size > 1024
                ? wood with { Layers = LayerStack.Of([paint with { Mask = paint.Mask with { Breakup = paint.Mask.Breakup! with { Size = size } } }, dirt]) }
                : wood with
                {
                    BaseColourTexture = At(wood.BaseColourTexture), MetallicRoughnessTexture = At(wood.MetallicRoughnessTexture),
                    NormalTexture = At(wood.NormalTexture), OcclusionTexture = At(wood.OcclusionTexture),
                    Layers = LayerStack.Of([paint with { Mask = paint.Mask with { Breakup = paint.Mask.Breakup! with { Size = size } } }, dirt with { Mask = dirt.Mask with { Breakup = dirt.Mask.Breakup! with { Size = size } } }]),
                };
            crate = crate.WithMaterial(wood);
        }
        Assert.Equal(size, LayerFlatten.SizeOf(crate.FindMaterial(Wood)!));
        var clock = Stopwatch.StartNew();
        var slots = Flatten(crate, size);
        var ms = clock.ElapsedMilliseconds;
        clock.Restart();
        Flatten(Only(crate), size); // the base's slots alone: what the layers add is the difference
        var line = $"crate flatten at {size}: {ms} ms ({clock.ElapsedMilliseconds} ms of it the base's slots alone), {slots.Count} slots, peak working set {Process.GetCurrentProcess().PeakWorkingSet64 >> 20} MiB";
        output.WriteLine(line);
        var folder = Directory.CreateDirectory(Path.Combine(MeshNodesTests.Root(), "artifacts")).FullName;
        File.AppendAllText(Path.Combine(folder, "layer-flatten-times.txt"), $"{DateTime.UtcNow:O} {line}\n");
        Assert.Equal(4, slots.Count);
    }
}
