using System.Security.Cryptography;
using System.Text;
using Carve.Core;
using Carve.Core.Baking;
using Patina.Graphs;
using Patina.Graphs.Evaluation;
using Patina.Graphs.Imaging;
using Patina.Graphs.Nodes;

namespace Carve.Graphs;

/// <summary>A layered material that cannot be flattened: <see cref="Where"/> names the slot or the layer and term below the material (<c>layers['dirt'].mask</c>), the inner exception the cause.</summary>
public sealed class LayerFlattenException(string where, Exception cause) : Exception($"{where}: {cause.Message}", cause)
{
    public string Where { get; } = where;
}

/// <summary>
/// A material's layer stack (M-30, T-268) flattened on one mesh into the material's slot images, engine-free. The base (the
/// material's own values and slots, its factors folded in) is laid down, then each layer in order: every channel it sets is
/// moved toward <c>mode(a, b)</c> by its opacity times its mask (<see cref="LayerMaskBake.Image"/>), texel by texel through
/// <see cref="BlendNode.Apply"/>, <c>blend</c>'s own formula, so the result tiles where its inputs do and is the same at every
/// tile size. The normal is always mixed and renormalised. Values are texel units (what a byte / 255 is: sRGB colour,
/// <c>0.5 + 0.5 n</c> for a normal). Every slot is <see cref="SizeOf"/> square; flat values become constant texels.
/// </summary>
public static class LayerFlatten
{
    public const int DefaultSize = 1024;

    /// <summary>The slots in the material's order.</summary>
    public static readonly IReadOnlyList<string> AllSlots =
        [GraphSlotBake.BaseColour, GraphSlotBake.MetallicRoughness, GraphSlotBake.Normal, GraphSlotBake.Emissive, GraphSlotBake.Occlusion];

    /// <summary>
    /// The flatten size (M-30; the person's rule, 2026-12-20, RV-169): the largest <c>size</c> any graph of the material names
    /// (its slots, its layers' channels and masks) and the width of each base slot that is a PNG, rounded up to a power of two and
    /// capped at <see cref="MaterialTexture.MaxSize"/>; when no graph names a size, never below <see cref="DefaultSize"/>.
    /// So it is always a bake layout size: a 1000-wide base PNG flattens at 1024, a 3000-wide one at 4096.
    /// </summary>
    public static int SizeOf(Material m)
    {
        var graphs = m.Textures.Select(t => t.Texture).OfType<MaterialGraph>().Concat(m.LayerGraphs).Select(g => g.Size).ToList();
        var largest = graphs.Concat(m.Textures.Select(t => t.Texture).OfType<MaterialTexture>().Select(t => t.Width)).DefaultIfEmpty(1).Max();
        var size = (int)Math.Min(MaterialTexture.MaxSize, System.Numerics.BitOperations.RoundUpToPowerOf2((uint)largest));
        return graphs.Count == 0 ? Math.Max(DefaultSize, size) : size;
    }

    /// <summary>
    /// Each base PNG the flatten reads (a slot of <see cref="SlotsOf"/>) that <see cref="PngReader"/> cannot decode, as
    /// <c>(slot, cause)</c>, the cause naming the file (RV-165): what <see cref="Rgba"/> refuses, for check to warn of.
    /// </summary>
    public static IEnumerable<(string Slot, string Problem)> PngProblems(Material m)
    {
        foreach (var slot in SlotsOf(m))
            if (BaseSlot(m, slot) is MaterialTexture png)
            {
                // shortcut: decodes the whole PNG to find out; a header check would do for every refusal but a damaged body.
                string? problem = null;
                try { Read(png); }
                catch (PngReadException e) { problem = e.Message; }
                if (problem is not null) yield return (slot, problem);
            }
    }

    /// <summary>The slots the flatten writes: each the base fills with a graph, and each a layer sets a channel of. A base PNG no layer touches is left as it is.</summary>
    public static IReadOnlyList<string> SlotsOf(Material m) =>
    [
        .. AllSlots.Where(s => BaseSlot(m, s) is MaterialGraph || m.Layers.Any(l => l.Channels.Any(c => c.Channel is not null && SlotOfChannel(c.Field) == s))),
    ];

    /// <summary>
    /// The content key of a flatten of <paramref name="m"/> on <paramref name="mesh"/> at <paramref name="size"/>: the base's
    /// factors and slots (a graph's files' hash, output and size; a PNG's bytes), each layer's name, mode, opacity and channels,
    /// its mask's <see cref="LayerMaskBake.Key"/>, and the mesh as <see cref="GraphSlotBake.Key"/> writes it (a layered material
    /// always reads the mesh). <paramref name="read"/> reads a graph's files (default <see cref="GraphSlotBake.Read"/>). Throws <see cref="LayerFlattenException"/>.
    /// </summary>
    public static string Key(Model model, string mesh, Material m, int size, Func<string, GraphSlotFiles>? read = null)
    {
        read ??= GraphSlotBake.Read;
        using var stream = new MemoryStream();
        using var w = new BinaryWriter(stream, Encoding.UTF8);
        w.Write("layer-flatten 1");
        w.Write(size);
        w.Write(m.BaseColour); w.Write(m.Metallic); w.Write(m.Roughness); w.Write(m.Emissive); w.Write(m.Occlusion);
        foreach (var (field, slot) in m.Textures) WriteSlot(w, field, slot, read);
        foreach (var layer in m.Layers)
        {
            var at = $"layers['{layer.Name}']";
            w.Write(layer.Name); w.Write((int)layer.Mode); w.Write(layer.Opacity);
            foreach (var (field, channel) in layer.Channels)
            {
                w.Write(channel?.Colour ?? "\0");
                w.Write(channel?.Factor ?? -1f);
                WriteSlot(w, $"{at}.{field}", channel?.Graph, read);
            }
            var breakup = layer.Mask.Breakup is { } b ? At($"{at}.mask.breakup", () => read(b.Path)) : null;
            w.Write(At($"{at}.mask", () => LayerMaskBake.Key(model, mesh, m.Name, layer, size, breakup)));
        }
        GraphSlotBake.WriteMesh(w, model, mesh);
        w.Flush();
        return Convert.ToHexString(SHA256.HashData(stream.ToArray()));
    }

    /// <summary>
    /// The RGBA8 image of each of <see cref="SlotsOf"/>, <paramref name="size"/> square, packed by the slot rules (metallic-roughness
    /// R 255, G roughness, B metallic; occlusion grey). Throws <see cref="LayerFlattenException"/> or <see cref="OperationCanceledException"/>.
    /// </summary>
    public static IReadOnlyDictionary<string, byte[]> Rgba(Model model, string mesh, Material m, int size, int? tileSize = null, CancellationToken cancel = default, Func<string, GraphSlotFiles>? read = null)
    {
        read ??= GraphSlotBake.Read;
        var source = new MeshBakeSource(model, mesh);
        var slots = SlotsOf(m);
        var acc = slots.ToDictionary(s => s, s => Base(m, s, source, size, tileSize, cancel, read));
        foreach (var layer in m.Layers)
        {
            var at = $"layers['{layer.Name}']";
            var channels = layer.Channels.Where(c => c.Channel is not null).ToList();
            if (channels.Count == 0) continue;
            // Only the breakup's graph throws a graph's exceptions in a mask, so those name its term.
            var mask = At($"{at}.mask", () => At($"{at}.mask.breakup", () => LayerMaskBake.Image(model, mesh, m.Name, layer, size, tileSize, cancel),
                e => e is GraphSlotException or GraphFaultException)).Values.ToArray();
            for (var i = 0; i < mask.Length; i++) mask[i] *= layer.Opacity;
            foreach (var (field, channel) in channels)
            {
                cancel.ThrowIfCancellationRequested();
                var into = acc[SlotOfChannel(field)];
                var offset = field == "metallic" ? 1 : 0;
                var width = field is "base_colour" or "emissive" or "normal" ? 3 : 1;
                var b = Value(channel!, field, width, source, size, tileSize, cancel, read, $"{at}.{field}");
                if (field == "normal") MixNormal(into, b, mask);
                else Lay(into, offset, b, width, mask, MaterialLayer.ModeName(layer.Mode));
            }
        }
        return acc.ToDictionary(p => p.Key, p => Pack(p.Key, p.Value));
    }

    /// <summary>
    /// <paramref name="m"/> as drawn from its flatten: named <paramref name="name"/>, no layers, each of <paramref name="slots"/> in
    /// its slot, and the factors a texture now carries neutral (base colour and emissive <c>#FFFFFF</c>, metallic, roughness and occlusion 1).
    /// </summary>
    public static Material Flattened(Material m, string name, IReadOnlyDictionary<string, MaterialTexture> slots)
    {
        MaterialSlot? Of(string slot, MaterialSlot? own) => slots.TryGetValue(slot, out var t) ? t : own;
        bool Has(string slot) => slots.ContainsKey(slot);
        return m with
        {
            Name = name,
            Layers = LayerStack.Empty,
            BaseColour = Has(GraphSlotBake.BaseColour) ? "#FFFFFF" : m.BaseColour,
            Metallic = Has(GraphSlotBake.MetallicRoughness) ? 1f : m.Metallic,
            Roughness = Has(GraphSlotBake.MetallicRoughness) ? 1f : m.Roughness,
            Emissive = Has(GraphSlotBake.Emissive) ? "#FFFFFF" : m.Emissive,
            Occlusion = Has(GraphSlotBake.Occlusion) ? 1f : m.Occlusion,
            BaseColourTexture = Of(GraphSlotBake.BaseColour, m.BaseColourTexture),
            MetallicRoughnessTexture = Of(GraphSlotBake.MetallicRoughness, m.MetallicRoughnessTexture),
            NormalTexture = Of(GraphSlotBake.Normal, m.NormalTexture),
            EmissiveTexture = Of(GraphSlotBake.Emissive, m.EmissiveTexture),
            OcclusionTexture = Of(GraphSlotBake.Occlusion, m.OcclusionTexture),
        };
    }

    /// <summary>The slot a layer channel lands in.</summary>
    public static string SlotOfChannel(string field) => field switch
    {
        "base_colour" => GraphSlotBake.BaseColour,
        "metallic" or "roughness" => GraphSlotBake.MetallicRoughness,
        "normal" => GraphSlotBake.Normal,
        "emissive" => GraphSlotBake.Emissive,
        "occlusion" => GraphSlotBake.Occlusion,
        _ => throw new ArgumentException($"'{field}' is not a layer channel", nameof(field)),
    };

    /// <summary>The slot a layer channel's graph is read as (T-267's rule): colours as base colour or emissive, a normal as normal, a factor as occlusion (a grey output).</summary>
    public static string GraphSlotOfChannel(string field) => field switch
    {
        "base_colour" => GraphSlotBake.BaseColour,
        "emissive" => GraphSlotBake.Emissive,
        "normal" => GraphSlotBake.Normal,
        _ => GraphSlotBake.Occlusion,
    };

    private static MaterialSlot? BaseSlot(Material m, string slot) => m.Textures.First(t => t.Field == slot).Texture;

    private static int Channels(string slot) => slot switch
    {
        GraphSlotBake.MetallicRoughness => 2, // roughness, metallic
        GraphSlotBake.Occlusion => 1,
        _ => 3,
    };

    /// <summary>The base of <paramref name="slot"/>: its texture (factor folded in) or its flat value, in texel units.</summary>
    private static float[] Base(Material m, string slot, MeshBakeSource source, int size, int? tileSize, CancellationToken cancel, Func<string, GraphSlotFiles> read)
    {
        var ch = Channels(slot);
        var own = BaseSlot(m, slot);
        float[] t;
        if (own is MaterialGraph g) t = Texels(g, slot, ch, source, size, tileSize, cancel, read, slot);
        else if (own is MaterialTexture png) t = Decoded(png, slot, ch, size);
        else
        {
            float[] flat = slot switch
            {
                GraphSlotBake.BaseColour => Hex(m.BaseColour),
                GraphSlotBake.MetallicRoughness => [m.Roughness, m.Metallic],
                GraphSlotBake.Normal => [0.5f, 0.5f, 1f],
                GraphSlotBake.Emissive => Hex(m.Emissive),
                _ => [1f], // occlusion with no map has no effect
            };
            return Constant(flat, size);
        }
        // The factor the texture is scaled by, folded in (glTF: colour factors multiply in linear, occlusion strength lerps from 1).
        switch (slot)
        {
            case GraphSlotBake.BaseColour or GraphSlotBake.Emissive:
                var f = FaceStyle.ToLinear(slot == GraphSlotBake.BaseColour ? m.BaseColour : m.Emissive);
                float[] lf = [f.X, f.Y, f.Z];
                if (lf.Any(v => v != 1f))
                    for (var i = 0; i < t.Length; i++) t[i] = ToSrgb(ToLinear(t[i]) * lf[i % 3]);
                break;
            case GraphSlotBake.MetallicRoughness:
                for (var i = 0; i < t.Length; i += 2) { t[i] *= m.Roughness; t[i + 1] *= m.Metallic; }
                break;
            case GraphSlotBake.Occlusion:
                for (var i = 0; i < t.Length; i++) t[i] = 1f + m.Occlusion * (t[i] - 1f);
                break;
        }
        return t;
    }

    /// <summary>A layer channel's value: flat (one texel's worth, <c>width</c> long) or its graph's texels.</summary>
    private static float[] Value(LayerChannel c, string field, int width, MeshBakeSource source, int size, int? tileSize, CancellationToken cancel, Func<string, GraphSlotFiles> read, string at) =>
        c.Colour is { } hex ? Hex(hex)
        : c.Factor is { } v ? [v]
        : Texels(c.Graph!, GraphSlotOfChannel(field), width, source, size, tileSize, cancel, read, at);

    /// <summary><paramref name="g"/>'s output as <paramref name="slot"/> packs it, in texel units, <paramref name="ch"/> a texel; padded past the islands when it reads the mesh.</summary>
    private static float[] Texels(MaterialGraph g, string slot, int ch, MeshBakeSource source, int size, int? tileSize, CancellationToken cancel, Func<string, GraphSlotFiles> read, string at) => At(at, () =>
    {
        var files = read(g.Path);
        var registry = MeshNodes.Register(NodeRegistry.BuiltIn, files.ReadsMesh ? source : null);
        var evaluator = new GraphEvaluator(GraphSlotBake.Load(g, registry), registry);
        var role = GraphSlotBake.PackingOf(slot, evaluator, g.Output);
        var image = new BakeImage(size, size, ch);
        evaluator.Evaluate(g.Output, size, tile =>
        {
            cancel.ThrowIfCancellationRequested();
            for (var y = tile.Rect.Y; y < tile.Rect.Bottom; y++)
                for (var x = tile.Rect.X; x < tile.Rect.Right; x++)
                {
                    if (ch < 3) { image[x, y] = tile.Grey(x, y); continue; }
                    var (r, gr, b) = tile.Colour(x, y);
                    if (role == OutputRole.Normal) { r = 0.5f + 0.5f * r; gr = 0.5f + 0.5f * gr; b = 0.5f + 0.5f * b; }
                    image[x, y, 0] = r; image[x, y, 1] = gr; image[x, y, 2] = b;
                }
        }, tileSize);
        var metallic = OutputRoles.Name(OutputRole.Metallic);
        if (ch == 2 && evaluator.Has(metallic)) // metallic-roughness: metallic in the second channel, 0 when the graph has none (as packed)
            evaluator.Evaluate(metallic, size, tile =>
            {
                cancel.ThrowIfCancellationRequested();
                for (var y = tile.Rect.Y; y < tile.Rect.Bottom; y++)
                    for (var x = tile.Rect.X; x < tile.Rect.Right; x++)
                        image[x, y, 1] = tile.Grey(x, y);
            }, tileSize);
        if (files.ReadsMesh) image = Bake.Pad(image, source.Layout(size), MeshBakeSource.Padding);
        return image.Values.ToArray();
    });

    /// <summary>A base PNG slot in texel units, sampled at the flatten size by the nearest texel.</summary>
    private static float[] Decoded(MaterialTexture png, string slot, int ch, int size) => At(slot, () =>
    {
        var image = Read(png);
        var t = new float[(long)size * size * ch];
        // Which bytes of a texel each channel reads: metallic-roughness G and B, occlusion R.
        int[] from = slot switch { GraphSlotBake.MetallicRoughness => [1, 2], GraphSlotBake.Occlusion => [0], _ => [0, 1, 2] };
        for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var src = ((long)(y * image.Height / size) * image.Width + x * image.Width / size) * 4;
                for (var c = 0; c < ch; c++) t[((long)y * size + x) * ch + c] = image.Rgba[src + from[c]] / 255f;
            }
        return t;
    });

    /// <summary>The decoded PNG; its refusal names the file.</summary>
    private static PngImage Read(MaterialTexture png)
    {
        try
        {
            return PngReader.Decode([.. png.Png]);
        }
        catch (PngReadException e)
        {
            throw new PngReadException($"the PNG {png.Path} cannot be read: {e.Message}");
        }
    }

    /// <summary>Lays <paramref name="b"/> (flat when one texel long) over channels <paramref name="offset"/>.. of <paramref name="into"/> by <c>blend</c>'s formula, k the opacity times the mask.</summary>
    private static void Lay(float[] into, int offset, float[] b, int width, float[] k, string mode)
    {
        var ch = into.Length / k.Length;
        var flat = b.Length == width;
        for (var i = 0; i < k.Length; i++)
        {
            if (k[i] == 0f) continue; // outside the mask every texel keeps its bytes
            for (var c = 0; c < width; c++)
            {
                ref var a = ref into[i * ch + offset + c];
                a = BlendNode.Apply(mode, a, flat ? b[c] : b[i * width + c], k[i]);
            }
        }
    }

    /// <summary>The normal: always mixed, then renormalised (as a unit vector, back in texel units) wherever the layer reaches.</summary>
    private static void MixNormal(float[] into, float[] b, float[] k)
    {
        for (var i = 0; i < k.Length; i++)
        {
            if (k[i] == 0f) continue;
            var o = i * 3;
            float x = 2f * BlendNode.Apply("mix", into[o], b[o], k[i]) - 1f;
            float y = 2f * BlendNode.Apply("mix", into[o + 1], b[o + 1], k[i]) - 1f;
            float z = 2f * BlendNode.Apply("mix", into[o + 2], b[o + 2], k[i]) - 1f;
            var length = MathF.Sqrt(x * x + y * y + z * z);
            if (length < 1e-12f) (x, y, z, length) = (0f, 0f, 1f, 1f);
            into[o] = 0.5f + 0.5f * x / length; into[o + 1] = 0.5f + 0.5f * y / length; into[o + 2] = 0.5f + 0.5f * z / length;
        }
    }

    private static byte[] Pack(string slot, float[] t)
    {
        var ch = Channels(slot);
        var texels = t.Length / ch;
        var rgba = new byte[(long)texels * 4];
        for (var i = 0; i < texels; i++)
        {
            var o = i * 4;
            switch (slot)
            {
                case GraphSlotBake.MetallicRoughness:
                    rgba[o] = 255; rgba[o + 1] = Byte(t[i * 2]); rgba[o + 2] = Byte(t[i * 2 + 1]);
                    break;
                case GraphSlotBake.Occlusion:
                    rgba[o] = rgba[o + 1] = rgba[o + 2] = Byte(t[i]);
                    break;
                default:
                    rgba[o] = Byte(t[i * 3]); rgba[o + 1] = Byte(t[i * 3 + 1]); rgba[o + 2] = Byte(t[i * 3 + 2]);
                    break;
            }
            rgba[o + 3] = 255;
        }
        return rgba;
    }

    private static byte Byte(float v) => OutputPacking.Byte(255f * v);

    private static float[] Constant(float[] texel, int size)
    {
        var t = new float[(long)size * size * texel.Length];
        for (var i = 0; i < t.Length; i++) t[i] = texel[i % texel.Length];
        return t;
    }

    private static float[] Hex(string hex) =>
        [Convert.ToInt32(hex[1..3], 16) / 255f, Convert.ToInt32(hex[3..5], 16) / 255f, Convert.ToInt32(hex[5..7], 16) / 255f];

    private static float ToLinear(float c) => c <= 0.04045f ? c / 12.92f : MathF.Pow((c + 0.055f) / 1.055f, 2.4f);

    private static float ToSrgb(float c) => c <= 0.0031308f ? c * 12.92f : 1.055f * MathF.Pow(c, 1f / 2.4f) - 0.055f;

    private static void WriteSlot(BinaryWriter w, string at, MaterialSlot? slot, Func<string, GraphSlotFiles> read)
    {
        switch (slot)
        {
            case MaterialGraph g:
                w.Write(1); w.Write(At(at, () => read(g.Path)).Hash); w.Write(g.Output); w.Write(g.Size); GraphSlotBake.WriteParameters(w, g.Parameters);
                break;
            case MaterialTexture t:
                w.Write(2); w.Write(Convert.ToHexString(SHA256.HashData(t.Png.AsSpan())));
                break;
            default:
                w.Write(0);
                break;
        }
    }

    private static T At<T>(string where, Func<T> make, Func<Exception, bool>? only = null)
    {
        try
        {
            return make();
        }
        catch (Exception e) when (e is GraphSlotException or GraphFaultException or MeshMapsException or LayerMaskException or ArgumentException or IOException or PngReadException
                                  && (only is null || only(e)))
        {
            throw new LayerFlattenException(where, e);
        }
    }
}
