using System.Security.Cryptography;
using System.Text;
using Carve.Core;
using Carve.Core.Baking;
using Patina.Graphs.Imaging;
using Patina.Graphs.Evaluation;
using Patina.Graphs.Nodes;

namespace Carve.Graphs;

/// <summary>A layer's mask that cannot be evaluated for a reason of its own (a bad term, such as a range); the message names the field below the layer (<c>mask.map.range: ...</c>).</summary>
public sealed class LayerMaskException(string message) : Exception(message);

/// <summary>
/// A layer's mask (M-30, T-266) evaluated on one mesh's UV layout, engine-free: <see cref="Image"/> gives the grey image and
/// <see cref="Key"/> the content key a server caches it under. The mask is an <b>image source</b>, not nodes: T-268's flatten
/// reads the image as <c>blend</c>'s mask. It is the product of its terms (M-30): <c>group</c> and <c>material</c> as
/// <c>mesh_mask</c> reads them; <c>faces</c> 1 on the mesh's faces in the layer's face mask; <c>map</c> occlusion or curvature
/// mapped from <c>[lo, hi]</c> to 0..1, clamped, then inverted if asked; <c>breakup</c> a grey graph output, evaluated as a
/// graph slot is at the mask's size. A mask with a term that reads the mesh is padded <see cref="MeshBakeSource.Padding"/>
/// texels past its islands after the product. Past that a mask with a <c>faces</c>, <c>group</c> or <c>material</c> term
/// reads 0, so the layer stays off the UV gutter (the person's rule, 2026-12-19, RV-165), and any other reads the product
/// of its terms' neutral values; a mask of a breakup alone that reads no mesh is left as evaluated, so it tiles.
/// </summary>
public static class LayerMaskBake
{
    /// <summary>
    /// <paramref name="layer"/>'s mask, a layer of <paramref name="material"/>, on mesh <paramref name="mesh"/> of
    /// <paramref name="model"/> at <paramref name="size"/>: one channel, <paramref name="size"/> square. Throws
    /// <see cref="LayerMaskException"/> (a term's problem), <see cref="MeshMapsException"/> (the layout refused, a group or
    /// material the mesh lacks), <see cref="GraphSlotException"/> (the breakup's file, or an output it lacks or that is not grey),
    /// <see cref="GraphFaultException"/>, or <see cref="OperationCanceledException"/> between tiles.
    /// </summary>
    public static BakeImage Image(Model model, string mesh, string material, MaterialLayer layer, int size, int? tileSize = null, CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(layer);
        var mask = layer.Mask;
        if (mask.Problems() is [var (field, problem), ..])
            throw new LayerMaskException($"{(field.Length == 0 ? "mask" : "mask." + field)}: {problem}");
        var source = new MeshBakeSource(model, mesh);
        var breakup = mask.Breakup is { } b ? GraphSlotBake.Read(b.Path) : null;
        var layout = ReadsMesh(mask, breakup) ? source.Layout(size) : null;

        var image = new BakeImage(size, size, 1);
        image.Values.Fill(1f);
        if (mask.Group is { } group) Multiply(image, source.Mask(size, MaskSource.Group, group));
        if (mask.Material is { } wearing) Multiply(image, source.Mask(size, MaskSource.Material, wearing));
        if (mask.Faces)
        {
            var faces = model.Meshes.First(m => m.Name == mesh).Mesh.Style?.FacesOfMask(material, layer.Name) ?? [];
            Multiply(image, MeshBakeSource.Finish(Bake.FacesMask(layout!, faces), layout!, MeshMaskNode.Neutral));
        }
        if (mask.Map is { } map)
        {
            var values = (map.Kind == MaskMapKind.Occlusion ? source.Occlusion(size, map.Rays, map.Reach) : source.Curvature(size, map.Width)).Values;
            var into = image.Values;
            for (var i = 0; i < into.Length; i++)
            {
                var t = Math.Clamp((values[i] - map.Lo) / (map.Hi - map.Lo), 0f, 1f);
                into[i] *= map.Invert ? 1f - t : t;
            }
        }
        if (mask.Breakup is { } graph) MultiplyBreakup(image, graph, breakup!, source, size, tileSize, cancel);
        if (mask.Group is not null || mask.Material is not null || mask.Faces)
        {
            // A selection reads 0 past the padding: 1 on the islands and their padding, 0 beyond.
            var reach = new BakeImage(size, size, 1);
            reach.Values.Fill(1f);
            Multiply(image, MeshBakeSource.Finish(reach, layout!, 0f));
        }
        return layout is null ? image : Bake.Pad(image, layout, MeshBakeSource.Padding);
    }

    /// <summary>Whether a term reads the mesh: a selection or a map always, a breakup when its graph has a mesh node (<paramref name="breakup"/> is its <see cref="GraphSlotBake.Read"/>).</summary>
    public static bool ReadsMesh(LayerMask mask, GraphSlotFiles? breakup) =>
        mask.Group is not null || mask.Material is not null || mask.Faces || mask.Map is not null || breakup?.ReadsMesh == true;

    /// <summary>
    /// The content key of <see cref="Image"/>: the size; each term (the group or material name, whether faces, the map's kind,
    /// range, invert and parameters, the breakup's output and its files' hash, <paramref name="breakup"/>); and, when a term reads
    /// the mesh, the mesh's surface and the other meshes' shapes as <see cref="GraphSlotBake.Key"/> writes them, and for a faces
    /// term the layer's face ids on the mesh. The breakup's own <c>size</c> is not in it: it is evaluated at the mask's.
    /// </summary>
    public static string Key(Model model, string mesh, string material, MaterialLayer layer, int size, GraphSlotFiles? breakup)
    {
        ArgumentNullException.ThrowIfNull(layer);
        var mask = layer.Mask;
        if ((mask.Breakup is null) != (breakup is null)) throw new ArgumentException("pass the breakup's files exactly when the mask has a breakup", nameof(breakup));
        using var stream = new MemoryStream();
        using var w = new BinaryWriter(stream, Encoding.UTF8);
        w.Write("layer-mask");
        w.Write(size);
        w.Write(mask.Group ?? "\0");
        w.Write(mask.Material ?? "\0");
        w.Write(mask.Faces);
        w.Write(mask.Map is not null);
        if (mask.Map is { } map)
        {
            w.Write((int)map.Kind); w.Write(map.Lo); w.Write(map.Hi); w.Write(map.Invert);
            w.Write(map.Rays); w.Write(map.Reach); w.Write(map.Width);
        }
        w.Write(breakup is not null);
        if (breakup is not null) { w.Write(breakup.Hash); w.Write(mask.Breakup!.Output); GraphSlotBake.WriteParameters(w, mask.Breakup.Parameters); }
        if (ReadsMesh(mask, breakup))
        {
            GraphSlotBake.WriteMesh(w, model, mesh);
            if (mask.Faces)
            {
                var faces = model.Meshes.First(m => m.Name == mesh).Mesh.Style?.FacesOfMask(material, layer.Name) ?? [];
                w.Write(faces.Count);
                foreach (var f in faces) w.Write(f);
            }
        }
        w.Flush();
        return Convert.ToHexString(SHA256.HashData(stream.ToArray()));
    }

    private static void Multiply(BakeImage into, BakeImage by)
    {
        var a = into.Values;
        var b = by.Values;
        for (var i = 0; i < a.Length; i++) a[i] *= b[i];
    }

    private static void MultiplyBreakup(BakeImage into, MaterialGraph graph, GraphSlotFiles files, MeshBakeSource source, int size, int? tileSize, CancellationToken cancel)
    {
        var registry = MeshNodes.Register(NodeRegistry.BuiltIn, files.ReadsMesh ? source : null);
        var evaluator = new GraphEvaluator(GraphSlotBake.Load(graph, registry), registry);
        if (!evaluator.Has(graph.Output))
            throw new GraphOutputException($"the graph has no output '{graph.Output}'; its outputs are {string.Join(", ", evaluator.Outputs)}");
        if (evaluator.KindOf(graph.Output) != PortKind.Grey)
            throw new GraphOutputException($"'{graph.Output}' is a colour output; a mask's breakup takes a grey one");
        evaluator.Evaluate(graph.Output, size, tile =>
        {
            cancel.ThrowIfCancellationRequested();
            for (var y = tile.Rect.Y; y < tile.Rect.Bottom; y++)
            for (var x = tile.Rect.X; x < tile.Rect.Right; x++)
                into[x, y] *= tile.Grey(x, y);
        }, tileSize);
    }
}
