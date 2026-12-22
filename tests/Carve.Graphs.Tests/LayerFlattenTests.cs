using Carve.Core;
using Carve.Core.Baking;
using Xunit;
using static Carve.Graphs.Tests.LayerMaskBakeTests;

namespace Carve.Graphs.Tests;

/// <summary>
/// T-268: a material's layer stack flattened on the layered crate by <see cref="LayerFlatten"/>: the key and the empty mask first
/// (M-29's lessons), then a full mask, each of the seven modes and opacity on hand-worked texels, the normal renormalised, the
/// size rule, and a layer edit leaving every texel outside its mask byte-equal.
/// </summary>
[Trait("Tier", "unit")]
public class LayerFlattenTests(ITestOutputHelper output)
{
    private const int Size = 128;
    private static readonly string Bc = GraphSlotBake.BaseColour, Mr = GraphSlotBake.MetallicRoughness;

    private static string Sample(string file) => Path.Combine(MeshNodesTests.Root(), "samples", "graphs", file);

    /// <summary>The crate wearing a flat grey base (#C0C0C0, roughness 0.25) under <paramref name="layers"/>.</summary>
    private static Model Flat(params MaterialLayer[] layers) =>
        Crate().WithMaterial(new Material(Wood, BaseColour: "#C0C0C0", Roughness: 0.25f) { Layers = LayerStack.Of(layers) });

    /// <summary>#404040 and roughness 0.75 over every face (the material term: every face wears the wood).</summary>
    private static MaterialLayer Over(BlendMode mode, float opacity = 0.5f, LayerMask? mask = null) =>
        new("over", mask ?? new LayerMask(Material: Wood), BaseColour: LayerChannel.Flat("#404040"), Roughness: new LayerChannel(Factor: 0.75f), Mode: mode, Opacity: opacity);

    private static IReadOnlyDictionary<string, byte[]> Flatten(Model model, int size = Size) =>
        LayerFlatten.Rgba(model, "crate", model.FindMaterial(Wood)!, size, cancel: TestContext.Current.CancellationToken);

    private static string Key(Model model, int size = Size) => LayerFlatten.Key(model, "crate", model.FindMaterial(Wood)!, size);

    [Fact]
    public void The_key_changes_with_every_input()
    {
        var crate = Crate();
        var wood = crate.FindMaterial(Wood)!;
        var paint = Layer(crate, "paint");
        var dirt = Layer(crate, "dirt");
        Model With(Material m) => crate.WithMaterial(m);
        Model Layers(MaterialLayer p, MaterialLayer d) => With(wood with { Layers = LayerStack.Of([p, d]) });
        var mesh = crate.Meshes[0].Mesh;
        var temp = Directory.CreateTempSubdirectory("carve-flatten-key").FullName;
        var copy = Path.Combine(temp, "breakup.texgraph");
        File.Copy(Sample("breakup.texgraph"), copy);
        var copied = Layers(paint with { Mask = paint.Mask with { Breakup = paint.Mask.Breakup! with { Path = copy } } }, dirt);
        Assert.Equal(Key(crate), Key(copied)); // a copy of the same bytes elsewhere is the same bake (the key holds content, not where it is)
        File.AppendAllText(copy, "\n");

        var keys = new (string Changed, string Key)[]
        {
            ("nothing", Key(crate)),
            ("size", Key(crate, 256)),
            ("base colour", Key(With(wood with { BaseColour = "#FFFFFE" }))),
            ("metallic", Key(With(wood with { Metallic = 0.5f }))),
            ("roughness", Key(With(wood with { Roughness = 0.5f }))),
            ("emissive", Key(With(wood with { Emissive = "#010000" }))),
            ("occlusion strength", Key(With(wood with { Occlusion = 0.5f }))),
            ("a base slot's size", Key(With(wood with { BaseColourTexture = (wood.BaseColourTexture as MaterialGraph)! with { Size = 512 } }))),
            ("a base slot's output", Key(With(wood with { OcclusionTexture = (wood.OcclusionTexture as MaterialGraph)! with { Output = "height" } }))),
            ("a base slot dropped", Key(With(wood with { NormalTexture = null }))),
            ("the layer order", Key(Layers(dirt, paint))),
            ("a layer's name", Key(Layers(paint with { Name = "paint2" }, dirt))),
            ("a layer's mode", Key(Layers(paint with { Mode = BlendMode.Max }, dirt))),
            ("a layer's opacity", Key(Layers(paint with { Opacity = 0.9f }, dirt))),
            ("a layer's colour", Key(Layers(paint with { BaseColour = LayerChannel.Flat("#2E5E3B") }, dirt))),
            ("a layer's factor", Key(Layers(paint with { Roughness = new LayerChannel(Factor: 0.61f) }, dirt))),
            ("a layer's new channel", Key(Layers(paint with { Metallic = new LayerChannel(Factor: 0f) }, dirt))),
            ("a layer's graph channel", Key(Layers(paint with { Roughness = LayerChannel.Of(paint.Mask.Breakup!) }, dirt))),
            ("a mask's range", Key(Layers(paint, dirt with { Mask = dirt.Mask with { Map = dirt.Mask.Map! with { Lo = 0.7f } } }))),
            ("a mask's invert", Key(Layers(paint, dirt with { Mask = dirt.Mask with { Map = dirt.Mask.Map! with { Invert = false } } }))),
            ("a mask's rays", Key(Layers(paint, dirt with { Mask = dirt.Mask with { Map = dirt.Mask.Map! with { Rays = 16 } } }))),
            ("a breakup's output", Key(Layers(paint with { Mask = paint.Mask with { Breakup = paint.Mask.Breakup! with { Output = "grime" } } }, dirt))),
            ("a breakup's bytes", Key(copied)),
            ("a channel's label", Key(Layers(paint with { Roughness = LayerChannel.Of(paint.Mask.Breakup! with { Parameters = Labelled("A") }) }, dirt))),
            ("a channel's other label", Key(Layers(paint with { Roughness = LayerChannel.Of(paint.Mask.Breakup! with { Parameters = Labelled("B") }) }, dirt))),
            ("the masked faces", Key(crate.With("crate", mesh.WithStyle(mesh.Style!.WithFaceMask(Wood, "paint", [50, 52]))))),
            ("a vertex", Key(crate.With("crate", mesh.WithVertices([.. mesh.Vertices.Select((v, i) => i == 0 ? v + new System.Numerics.Vector3(0, 0.001f, 0) : v)])))),
            ("the UVs", Key(crate.With("crate", mesh.WithUvs(mesh.Uvs!.WithFace(mesh.Uvs.MappedFaces[0], [.. mesh.Uvs.Of(mesh.Uvs.MappedFaces[0])!.Select(u => u * 0.99f)]))))),
        };
        foreach (var group in keys.GroupBy(k => k.Key).Where(g => g.Count() > 1))
            Assert.Fail($"one key for: {string.Join(", ", group.Select(k => k.Changed))}");
        Assert.Equal(Key(crate), Key(Crate())); // and nothing else moves it
    }

    private static GraphSlotParameters Labelled(string text) => GraphSlotParameters.Of([new("label", GraphSlotValue.Of(text))]);

    [Fact]
    public void An_empty_mask_equals_the_base()
    {
        // A faces term with no ids on the mesh: 0 on every island texel (and 0 past the padding too, by the person's gutter rule, RV-165).
        var empty = Over(BlendMode.Mix, 1f, new LayerMask(Faces: true));
        var flat = Flatten(Flat(empty));
        var none = Flatten(Flat(Over(BlendMode.Mix, 0f)));
        var mask = LayerMaskBake.Image(Flat(empty), "crate", Wood, empty, Size, cancel: TestContext.Current.CancellationToken).Values.ToArray();
        var layout = BakeLayout.Create(Crate().Meshes[0].Mesh, Size).Layout!;
        Assert.All(layout.Texels(), t => Assert.Equal(0f, mask[t.Y * Size + t.X]));
        var zero = 0;
        foreach (var slot in new[] { Bc, Mr })
            for (var i = 0; i < mask.Length; i++)
            {
                if (mask[i] != 0f) continue;
                zero++;
                Assert.True(flat[slot].AsSpan(i * 4, 4).SequenceEqual(none[slot].AsSpan(i * 4, 4)), $"{slot} texel {i}");
            }
        Assert.True(zero >= 2 * layout.Texels().Count());
        Assert.Equal([0xC0, 0xC0, 0xC0, 255], none[Bc][..4]); // opacity 0 is the base: the flat colour as constant texels
        Assert.Equal([255, 64, 0, 255], none[Mr][..4]); // roughness 0.25 in G, metallic 0 in B
    }

    [Fact]
    public void A_one_layer_stack_with_a_full_mask_equals_the_layers_values()
    {
        var model = Flat(Over(BlendMode.Mix, 1f));
        var flat = Flatten(model);
        Assert.Equal([Bc, Mr], flat.Keys.Order());
        // the islands and their padding; past it the material term reads 0 (the person's rule, 2026-12-19, RV-165) and the base stays
        var layout = BakeLayout.Create(model.Find("crate")!, Size).Layout!;
        var reach = layout.NewImage(1);
        foreach (var t in layout.Texels()) reach[t.X, t.Y] = 1f;
        reach = Bake.Pad(reach, layout, MeshBakeSource.Padding);
        for (var i = 0; i < Size * Size; i++)
        {
            var on = reach.Values[i] == 1f;
            Assert.Equal(on ? [0x40, 0x40, 0x40, 255] : [0xC0, 0xC0, 0xC0, 255], flat[Bc][(i * 4)..(i * 4 + 4)]);
            Assert.Equal(on ? [255, 191, 0, 255] : [255, 64, 0, 255], flat[Mr][(i * 4)..(i * 4 + 4)]);
        }
    }

    /// <summary>
    /// Base colour a = 192/255 under b = 64/255, roughness a = 0.25 under b = 0.75, opacity 0.5: <c>a + (mode(a, b) - a) * 0.5</c>, by hand.
    /// Colour: mix 128, multiply (a b = 0.18897) 120, add (1.00392) 224, subtract (0.50196) 160, difference 160, min 128, max 192.
    /// Roughness: mix 0.5 = 128, multiply (0.1875) 0.21875 = 56, add (1) 0.625 = 159, subtract (-0.5) -0.125 = 0, difference (0.5) 0.375 = 96, min 0.25 = 64, max 0.5 = 128.
    /// </summary>
    [Theory]
    [InlineData(BlendMode.Mix, 128, 128)]
    [InlineData(BlendMode.Multiply, 120, 56)]
    [InlineData(BlendMode.Add, 224, 159)]
    [InlineData(BlendMode.Subtract, 160, 0)]
    [InlineData(BlendMode.Difference, 160, 96)]
    [InlineData(BlendMode.Min, 128, 64)]
    [InlineData(BlendMode.Max, 192, 128)]
    public void Each_mode_lays_blends_formula_on_hand_worked_texels(BlendMode mode, int colour, int roughness)
    {
        var model = Flat(Over(mode));
        var flat = Flatten(model, 64);
        var t = BakeLayout.Create(model.Find("crate")!, 64).Layout!.Texels().First();
        var i = (t.Y * 64 + t.X) * 4;
        Assert.Equal([(byte)colour, (byte)colour, (byte)colour, 255], flat[Bc][i..(i + 4)]);
        Assert.Equal([255, (byte)roughness, 0, 255], flat[Mr][i..(i + 4)]);
        // every texel is laid, or past the padding, where the material term reads 0 (the person's rule, 2026-12-19, RV-165), keeps the base
        var values = Enumerable.Range(0, 64 * 64).Select(k => flat[Bc][k * 4]).ToHashSet();
        Assert.Subset(new HashSet<byte> { (byte)colour, 192 }, values);
        Assert.Contains((byte)colour, values);
    }

    [Theory]
    [InlineData(0f, 64)] // the base's 0.25
    [InlineData(0.25f, 96)] // 0.25 + 0.5 * 0.25 = 0.375 (95.6)
    [InlineData(1f, 191)] // the layer's 0.75
    public void Opacity_scales_the_layer(float opacity, int roughness)
    {
        var flat = Flatten(Flat(Over(BlendMode.Mix, opacity)), 64);
        Assert.Equal((byte)roughness, flat[Mr][1]);
    }

    [Fact]
    public void The_normal_is_mixed_and_renormalised_whatever_the_mode()
    {
        var planks = new MaterialGraph(Sample("planks.texgraph"), "normal", 128);
        var layer = new MaterialLayer("bumps", new LayerMask(Material: Wood), Normal: planks, Mode: BlendMode.Multiply, Opacity: 0.5f);
        var normal = Flatten(Flat(layer))[GraphSlotBake.Normal];
        float worst = 0, tilted = 0;
        for (var i = 0; i < normal.Length; i += 4)
        {
            float x = normal[i] / 127.5f - 1, y = normal[i + 1] / 127.5f - 1, z = normal[i + 2] / 127.5f - 1;
            worst = MathF.Max(worst, MathF.Abs(MathF.Sqrt(x * x + y * y + z * z) - 1));
            tilted = MathF.Max(tilted, MathF.Sqrt(x * x + y * y));
        }
        output.WriteLine($"largest |n| - 1: {worst}; most tilted: {tilted}");
        Assert.True(worst < 0.012f, $"a normal is {worst} off unit"); // within 8-bit rounding
        Assert.True(tilted > 0.1f, "the planks' normal tilts somewhere, so the check is not vacuous");
    }

    [Fact]
    public void The_size_is_the_largest_any_graph_of_the_stack_names_or_base_png_is_wide_else_1024()
    {
        var crate = Crate().FindMaterial(Wood)!;
        Assert.Equal(1024, LayerFlatten.SizeOf(new Material("m") { Layers = LayerStack.Of([Over(BlendMode.Mix)]) }));
        Assert.Equal(1024, LayerFlatten.SizeOf(crate));
        Assert.Equal(256, LayerFlatten.SizeOf(new Material("m", BaseColourTexture: new MaterialGraph(Sample("planks.texgraph"), "base_colour", 256)) { Layers = LayerStack.Of([Over(BlendMode.Mix)]) }));
        var breakup = new MaterialGraph(Sample("breakup.texgraph"), "speckle", 2048);
        Assert.Equal(2048, LayerFlatten.SizeOf(new Material("m", BaseColourTexture: new MaterialGraph(Sample("planks.texgraph"), "base_colour", 512)) { Layers = LayerStack.Of([Over(BlendMode.Mix, 1, new LayerMask(Breakup: breakup))]) }));
        var channel = Over(BlendMode.Mix) with { Roughness = LayerChannel.Of(breakup with { Size = 4096 }) };
        Assert.Equal(4096, LayerFlatten.SizeOf(crate with { Layers = LayerStack.Of([.. crate.Layers, channel]) }));
        // the person's rule (2026-12-19, RV-165): a base PNG slot's width counts too, so a layer does not shrink it
        var png = new MaterialTexture(Sample("wide.png"), [], 2048, 512);
        Assert.Equal(2048, LayerFlatten.SizeOf(new Material("m", BaseColourTexture: png) { Layers = LayerStack.Of([Over(BlendMode.Mix)]) }));
        Assert.Equal(2048, LayerFlatten.SizeOf(new Material("m", OcclusionTexture: png, BaseColourTexture: new MaterialGraph(Sample("planks.texgraph"), "base_colour", 256)) { Layers = LayerStack.Of([Over(BlendMode.Mix)]) }));
        Assert.Equal(4096, LayerFlatten.SizeOf(crate with { BaseColourTexture = png, Layers = LayerStack.Of([.. crate.Layers, channel]) }));
        // the person's rule (2026-12-20, RV-169): rounded up to a power of two, capped at 4096, never below 1024 with no graph
        Material Based(int width, MaterialGraph? graph = null) =>
            new Material("m", BaseColourTexture: new MaterialTexture(Sample("base.png"), [], width, width), OcclusionTexture: graph) { Layers = LayerStack.Of([Over(BlendMode.Mix)]) };
        Assert.Equal(1024, LayerFlatten.SizeOf(Based(1000)));
        Assert.Equal(1024, LayerFlatten.SizeOf(Based(32)));
        Assert.Equal(4096, LayerFlatten.SizeOf(Based(3000)));
        Assert.Equal(2048, LayerFlatten.SizeOf(Based(2048, new MaterialGraph(Sample("planks.texgraph"), "base_colour", 512))));
        var at256 = new MaterialGraph(Sample("breakup.texgraph"), "speckle", 256);
        Assert.Equal(256, LayerFlatten.SizeOf(new Material("m", MetallicRoughnessTexture: at256) { Layers = LayerStack.Of([Over(BlendMode.Mix, 1, new LayerMask(Breakup: at256)) with { Roughness = LayerChannel.Of(at256) }]) }));
    }

    [Fact]
    public void A_base_png_1000_wide_under_a_faces_masked_layer_flattens_at_1024()
    {
        // RV-169: a width that is no layout size made every render and export refuse the material.
        var png = MaterialTexture.FromPng(Path.Combine(Path.GetTempPath(), "thousand.png"), Patina.Graphs.Imaging.Png.Encode(new byte[1000 * 1000 * 4], 1000, 1000), out var problem);
        Assert.Null(problem);
        var model = Crate();
        var m = new Material(Wood, BaseColourTexture: png) { Layers = LayerStack.Of([Over(BlendMode.Mix, 1, new LayerMask(Faces: true)) with { Name = "paint" }]) };
        var size = LayerFlatten.SizeOf(m);
        Assert.Equal(1024, size);
        var slots = LayerFlatten.Rgba(model.WithMaterial(m), "crate", m, size, cancel: TestContext.Current.CancellationToken);
        Assert.Equal(1024 * 1024 * 4, slots[Bc].Length);
    }

    [Fact]
    public void A_base_png_it_cannot_read_is_refused_naming_the_slot_and_the_file()
    {
        var png = Patina.Graphs.Imaging.Png.Encode(new byte[4 * 4 * 4], 4, 4);
        png[24] = 16; // a 16-bit PNG: IHDR's bit depth, then the chunk's CRC again
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(png.AsSpan(29), Crc32(png.AsSpan(12, 17)));
        var path = Path.Combine(Path.GetTempPath(), "sixteen-bit.png");
        var texture = MaterialTexture.FromPng(path, png, out var problem);
        Assert.Null(problem); // the Core takes it, as the engine draws it
        var model = Flat(Over(BlendMode.Mix));
        var m = model.FindMaterial(Wood)! with { BaseColourTexture = texture };
        var e = Assert.Throws<LayerFlattenException>(() => LayerFlatten.Rgba(model.WithMaterial(m), "crate", m, 16, cancel: TestContext.Current.CancellationToken));
        Assert.Equal(Bc, e.Where);
        Assert.Contains(path, e.Message);
        Assert.Contains("16-bit", e.Message);
        Assert.Equal([(Bc, e.InnerException!.Message)], LayerFlatten.PngProblems(m));
        Assert.Empty(LayerFlatten.PngProblems(m with { BaseColourTexture = null }));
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
    public void A_layer_edit_leaves_every_texel_outside_its_mask_byte_equal()
    {
        var crate = Crate();
        var wood = crate.FindMaterial(Wood)!;
        var paint = Layer(crate, "paint");
        var edited = crate.WithMaterial(wood with { Layers = LayerStack.Of([paint with { BaseColour = LayerChannel.Flat("#AA2020"), Roughness = new LayerChannel(Factor: 0.1f) }, Layer(crate, "dirt")]) });
        var before = Flatten(crate);
        var after = Flatten(edited);
        var mask = LayerMaskBake.Image(crate, "crate", Wood, paint, Size, cancel: TestContext.Current.CancellationToken).Values.ToArray();
        int outside = 0, moved = 0;
        foreach (var slot in before.Keys)
            for (var i = 0; i < mask.Length; i++)
            {
                var same = before[slot].AsSpan(i * 4, 4).SequenceEqual(after[slot].AsSpan(i * 4, 4));
                if (mask[i] == 0f) { outside++; Assert.True(same, $"{slot} texel {i} moved outside the paint's mask"); }
                else if (!same) moved++;
            }
        output.WriteLine($"{outside} slot texels outside the mask held; {moved} inside moved");
        Assert.True(outside > 0 && moved > 0);
    }
}
