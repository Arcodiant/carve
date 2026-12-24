using System.Collections.Immutable;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using Carve.Core;
using Carve.Core.Baking;
using Carve.Graphs;

namespace Carve.Server;

/// <summary>
/// The bakes of graph slots (M-29, T-163), cached in memory by content (<see cref="GraphSlotBake.Key"/>), never in the Carve
/// file: nothing has to be told that something changed. <see cref="Resolve"/> reads and hashes every graph file again and
/// gives the model to draw, each graph slot a <see cref="MaterialTexture"/> of its bake's PNG, so <see cref="PbrMaterials"/>
/// uploads it as a PNG material's. A material whose graphs read the mesh becomes one copy per mesh, <c>&lt;material&gt;@&lt;mesh&gt;</c>
/// (a kept level's <c>&lt;material&gt;@&lt;part&gt;@&lt;level&gt;</c>), and that mesh's faces are renamed to it. Capped at
/// <see cref="CapBytes"/> of the PNG bytes it holds (RV-165: one form per entry, so a 4096 flatten's slots on two meshes fit; RV-169: a flatten's slots one entry),
/// the least recently used dropped first. Safe to share between threads.
/// </summary>
internal sealed class GraphBakes(Func<double>? clockMs = null, long capBytes = GraphBakes.CapBytes)
{
    public const long CapBytes = 512L << 20;
    public const double WarnMs = 5000;

    private readonly Func<double> _clock = clockMs ?? (() => Stopwatch.GetTimestamp() * 1000.0 / Stopwatch.Frequency);
    // A value is one slot's PNG, or a layer flatten's every slot (RV-169: kept or evicted together, so a mesh never half-misses).
    private readonly Dictionary<string, LinkedListNode<(string Key, object Value, long Bytes)>> _entries = [];
    private readonly LinkedList<(string Key, object Value, long Bytes)> _lru = new();
    private readonly ConditionalWeakTable<Model, Drawn> _drawn = [];
    private readonly Lock _lock = new();
    private long _bytes;

    /// <summary>
    /// One slot baked in a call: <paramref name="Mesh"/> null for a slot that does not read the mesh; the mesh map that cost most,
    /// if any; <paramref name="On"/> the mesh of the material's copy its time counts toward (null for a material that does not read the mesh).
    /// </summary>
    /// <remarks><paramref name="Held"/>: set when the bakes the call needs (each cache key once, RV-171) took more PNG bytes than the cache holds (RV-169), so the next render bakes some again.</remarks>
    internal sealed record Baked(string Material, string? Mesh, string Slot, int Size, double Ms, string? Node, double NodeMs, string? On = null, long Held = 0);

    /// <summary>
    /// The model to draw, the key of every bake it uses, what this call baked, a warning per material over <see cref="WarnMs"/>, and
    /// each per-mesh copy this resolve made for a live mesh (RV-83: export names a copy by this, never by the name's shape).
    /// </summary>
    internal sealed record Drawn(Model Model, string Key, IReadOnlyList<Baked> Baked, IReadOnlyList<string> Warnings, IReadOnlyList<(string Copy, string Material, string Mesh)> Copies);

    /// <summary>The cache's PNG bytes and entries now.</summary>
    public long Bytes { get { lock (_lock) return _bytes; } }

    public int Count { get { lock (_lock) return _entries.Count; } }

    /// <summary>The model last resolved for <paramref name="model"/>, or null: never reads or bakes (the frame thread's check).</summary>
    public Model? Peek(Model model)
    {
        var drawn = _drawn.TryGetValue(model, out var d) ? d.Model : null;
        AfterPeek?.Invoke(model);
        return drawn;
    }

    /// <summary>A test's seam (RV-83): runs right after <see cref="Peek"/> has read, so a test can land a <see cref="Resolve"/> there.</summary>
    internal Action<Model>? AfterPeek { get; set; }

    /// <summary>
    /// The model to draw for <paramref name="model"/> (the frame thread's; never bakes), given <paramref name="resolved"/>, the
    /// caller's one <see cref="Peek"/> of it: itself without graph slots, else <paramref name="resolved"/>, else, not yet resolved
    /// (an edit shown before any render baked it), its graph slots left empty. No render returns that: the pump marks the frame
    /// <see cref="RenderedFrame.Unbaked"/> from the same <paramref name="resolved"/> (RV-83), so render bakes that model and draws again.
    /// </summary>
    public static Model DrawnOf(Model model, Model? resolved)
    {
        if (!model.Materials.Any(Bakes)) return model;
        if (resolved is not null) return resolved;
        static MaterialSlot? Png(MaterialSlot? slot) => slot is MaterialGraph ? null : slot;
        foreach (var m in model.Materials.Where(m => m.HasGraph))
            model = model.WithMaterial(m with
            {
                BaseColourTexture = Png(m.BaseColourTexture),
                MetallicRoughnessTexture = Png(m.MetallicRoughnessTexture),
                NormalTexture = Png(m.NormalTexture),
                EmissiveTexture = Png(m.EmissiveTexture),
                OcclusionTexture = Png(m.OcclusionTexture),
            });
        return model;
    }

    /// <summary>Reads every graph file again and bakes what the cache lacks. Throws <see cref="GraphSlotProblemException"/> or <see cref="OperationCanceledException"/>.</summary>
    public Drawn Resolve(Model model, CancellationToken cancel, LayerView? view = null)
    {
        // RV-165: the view is checked on the model baked, not only on render's snapshot, which an edit may have left behind.
        if (view is not null && LayerRefusal(model, view) is { } gone) throw new GraphSlotProblemException(gone);
        if (!model.Materials.Any(Bakes)) return new(model, "", [], [], []);
        var files = new Dictionary<string, GraphSlotFiles>(StringComparer.Ordinal);
        var baked = new List<Baked>();
        var keys = new List<string>();
        var next = model;
        var renamed = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal); // mesh -> material -> copy
        var levels = new Dictionary<(string Part, int Level), Dictionary<string, string>>();
        // One mesh source per drawn mesh in this call, so its maps (each once per size) serve every slot that reads them.
        var sources = new Dictionary<string, IMeshMaps>(StringComparer.Ordinal);
        long held = 0; // the PNG bytes of every bake (flatten or plain slot) this call needs
        var counted = new HashSet<string>(StringComparer.Ordinal); // RV-171: each cache key once, however many meshes, levels, materials or slots share it

        GraphSlotFiles FilesOf(Material m, string field, MaterialGraph g)
        {
            if (files.TryGetValue(g.Path, out var f)) return f;
            try
            {
                return files[g.Path] = GraphSlotBake.Read(g.Path);
            }
            catch (Exception e) when (GraphSlotProblem.IsCause(e))
            {
                throw GraphSlotProblem.Failed(m.Name, field, e);
            }
        }

        // A layered material always reads the mesh: its masks are on it (M-30).
        bool ReadsMesh(Material m) => m.Layers.Count > 0 || m.Textures.Any(t => t.Texture is MaterialGraph g && FilesOf(m, t.Field, g).ReadsMesh);

        MaterialSlot? Slot(Material m, string field, MaterialSlot? slot, Model source, string? mesh, string? label)
        {
            if (slot is not MaterialGraph g) return slot;
            var f = FilesOf(m, field, g);
            var on = f.ReadsMesh ? mesh : null;
            var key = GraphSlotBake.Key(f, g.Output, g.Size, field, source, on, g.Parameters);
            keys.Add(key);
            // RV-83: normal and occlusion share base colour's key but refuse some outputs it takes, so they refuse before the cache is asked.
            if (field is GraphSlotBake.Normal or GraphSlotBake.Occlusion)
                try
                {
                    GraphSlotBake.Validate(g, field);
                }
                catch (Exception e) when (GraphSlotProblem.IsCause(e))
                {
                    throw GraphSlotProblem.Failed(m.Name, field, e);
                }
            if (Get(key) is not { } png)
            {
                cancel.ThrowIfCancellationRequested();
                var timed = new TimedMaps(_clock);
                var start = _clock();
                try
                {
                    png = GraphSlotBake.Png(g, field, source, on, cancel, s => timed.Over(sources.TryGetValue(label!, out var shared) ? shared : sources[label!] = s));
                }
                catch (Exception e) when (GraphSlotProblem.IsCause(e))
                {
                    throw GraphSlotProblem.Failed(m.Name, field, e);
                }
                var (node, nodeMs) = timed.Costliest(f);
                baked.Add(new(m.Name, f.ReadsMesh ? label : null, field, g.Size, _clock() - start, node, nodeMs, label));
                if (GraphSlotBake.Unchanged(f)) Put(key, png);
            }
            if (counted.Add(key)) held += png.Length; // RV-170: a plain slot bake takes cache room too
            return new MaterialTexture(g.Path, [.. png], g.Size, g.Size);
        }

        Material Resolved(Material m, Model source, string? mesh, string? label, string name) =>
            view is { } v && v.Material == m.Name ? Viewed(m, v, source, mesh!, label!, name)
            : m.Layers.Count > 0 ? Layered(m, source, mesh!, label!, name) : m with
        {
            Name = name,
            BaseColourTexture = Slot(m, GraphSlotBake.BaseColour, m.BaseColourTexture, source, mesh, label),
            MetallicRoughnessTexture = Slot(m, GraphSlotBake.MetallicRoughness, m.MetallicRoughnessTexture, source, mesh, label),
            NormalTexture = Slot(m, GraphSlotBake.Normal, m.NormalTexture, source, mesh, label),
            EmissiveTexture = Slot(m, GraphSlotBake.Emissive, m.EmissiveTexture, source, mesh, label),
            OcclusionTexture = Slot(m, GraphSlotBake.Occlusion, m.OcclusionTexture, source, mesh, label),
        };

        // RV-82: a copy never takes a name the model has; refused before anything bakes.
        foreach (var clash in GraphSlotProblem.Clashes(model, ReadsMesh, GraphSlotProblem.ClashRefused).Take(1))
            throw new GraphSlotProblemException(clash.Message);

        // T-268: a layered material is flattened on each mesh that wears it into ordinary PNG slots, one bake for all its slots.
        Material Layered(Material m, Model source, string mesh, string label, string name)
        {
            var size = LayerFlatten.SizeOf(m);
            GraphSlotFiles Read(string path) => files.TryGetValue(path, out var f) ? f : files[path] = GraphSlotBake.Read(path);
            try
            {
                var key = LayerFlatten.Key(source, mesh, m, size, Read);
                var slots = LayerFlatten.SlotsOf(m);
                keys.Add(key);
                if (Find(key) is not IReadOnlyDictionary<string, byte[]> pngs)
                {
                    cancel.ThrowIfCancellationRequested();
                    var start = _clock();
                    var rgba = LayerFlatten.Rgba(source, mesh, m, size, cancel: cancel, read: Read);
                    pngs = rgba.ToDictionary(p => p.Key, p => Patina.Graphs.Imaging.Png.Encode(p.Value, size, size));
                    var ms = (_clock() - start) / slots.Count; // one flatten makes every slot, so baked: shares its time out and the warning names the flatten
                    var unchanged = m.Textures.Select(t => t.Texture).OfType<MaterialGraph>().Concat(m.LayerGraphs).All(g => GraphSlotBake.Unchanged(files[g.Path]));
                    foreach (var s in slots) baked.Add(new(m.Name, label, s, size, ms, Flatten, 0, label));
                    if (unchanged) Put(key, pngs, pngs.Values.Sum(p => (long)p.Length));
                }
                if (counted.Add(key)) held += pngs.Values.Sum(p => (long)p.Length);
                var path = m.Textures.Select(t => t.Texture).OfType<MaterialSlot>().Concat(m.LayerGraphs).FirstOrDefault()?.Path ?? Path.GetFullPath(m.Name + ".png");
                return LayerFlatten.Flattened(m, name, pngs.ToDictionary(p => p.Key, p => new MaterialTexture(path, [.. p.Value], size, size)));
            }
            catch (LayerFlattenException e)
            {
                throw GraphSlotProblem.Failed(m.Name, e.Where, e.InnerException!);
            }
        }

        // T-269: one layer alone over flat grey, or its mask for the unlit look (the copy's name ends in MaskSuffix, which RenderSystem reads).
        Material Viewed(Material m, LayerView v, Model source, string mesh, string label, string name)
        {
            var layer = m.Layers[m.Layers.IndexOf(v.Layer)]; // Resolve refused a view of a layer the model lacks
            if (!v.Mask) return Layered(new Material(m.Name, "#808080") { DoubleSided = m.DoubleSided, Layers = LayerStack.Of([layer]) }, source, mesh, label, name);
            var size = LayerFlatten.SizeOf(new Material(m.Name) { Layers = LayerStack.Of([layer]) });
            GraphSlotFiles Read(string path) => files.TryGetValue(path, out var f) ? f : files[path] = GraphSlotBake.Read(path);
            try
            {
                var key = "mask:" + LayerMaskBake.Key(source, mesh, m.Name, layer, size, layer.Mask.Breakup is { } b ? Read(b.Path) : null);
                keys.Add(key);
                if (Get(key) is not { } png)
                {
                    cancel.ThrowIfCancellationRequested();
                    var start = _clock();
                    png = MaskPng(source, mesh, m.Name, layer, size, cancel);
                    baked.Add(new(m.Name, label, "mask", size, _clock() - start, null, 0, label));
                    if (layer.Mask.Breakup is not { } g || GraphSlotBake.Unchanged(files[g.Path])) Put(key, png);
                }
                return new Material(name) { BaseColourTexture = new MaterialTexture(Path.GetFullPath(m.Name + ".mask.png"), [.. png], size, size) };
            }
            catch (Exception e) when (GraphSlotProblem.IsCause(e) || e is LayerMaskException or MeshMapsException)
            {
                throw GraphSlotProblem.Failed(m.Name, $"layers['{layer.Name}'].mask", e);
            }
        }

        foreach (var m in model.Materials.Where(Bakes))
        {
            if (!ReadsMesh(m))
            {
                next = next.WithMaterial(Resolved(m, model, null, null, m.Name));
                continue;
            }
            foreach (var (name, mesh) in model.Meshes.Where(n => Model.MaterialsUsedBy(n.Mesh).Contains(m.Name)))
            {
                var copy = $"{m.Name}@{name}" + (view is { Mask: true } && view.Material == m.Name ? MaskSuffix : "");
                next = next.WithMaterial(Resolved(m, model, name, name, copy));
                (renamed.TryGetValue(name, out var r) ? r : renamed[name] = [])[m.Name] = copy;
            }
            // A kept level is its own mesh with its own bake, cast against the model's other live meshes.
            foreach (var part in model.Parts)
                foreach (var level in part.Levels.Where(l => Model.MaterialsUsedBy(l.Mesh).Contains(m.Name)))
                {
                    var copy = $"{m.Name}@{part.Name}@{level.Number}" + (view is { Mask: true } && view.Material == m.Name ? MaskSuffix : "");
                    next = next.WithMaterial(Resolved(m, model.With(part.Name, level.Mesh), part.Name, $"{part.Name} level {level.Number}", copy));
                    (levels.TryGetValue((part.Name, level.Number), out var r) ? r : levels[(part.Name, level.Number)] = [])[m.Name] = copy;
                }
        }
        foreach (var (name, copies) in renamed) next = next.With(name, Renamed(next.Find(name)!, copies));
        foreach (var part in model.Parts.Where(p => p.Levels.Any(l => levels.ContainsKey((p.Name, l.Number)))))
            next = next.WithPart(next.FindPart(part.Name)! with
            {
                Levels = [.. part.Levels.Select(l => levels.TryGetValue((part.Name, l.Number), out var c) ? l with { Mesh = Renamed(l.Mesh, c) } : l)],
            });

        next = AtlasEntries.Shown(next, model); // T-402: faces showing an atlas entry, their UVs mapped onto its cell
        if (held > capBytes) for (var i = 0; i < baked.Count; i++) baked[i] = baked[i] with { Held = held };
        var made = renamed.SelectMany(r => r.Value.Select(c => (Copy: c.Value, Material: c.Key, Mesh: r.Key))).ToList();
        var drawn = new Drawn(next, string.Join(",", keys), baked, Warnings(baked), made);
        lock (_lock)
        {
            // The same bakes give the same model, so the frame thread does not put the mesh in again for nothing.
            if (_drawn.TryGetValue(model, out var last) && last.Key == drawn.Key) drawn = drawn with { Model = last.Model };
            _drawn.AddOrUpdate(model, drawn);
        }
        return drawn;
    }

    /// <summary>
    /// One graph output as a picture for render's <c>uvs</c> look (T-165): evaluated on <paramref name="mesh"/> as a base colour slot
    /// takes it (a grey output as grey, <c>roughness</c> as its own grey, <c>normal</c> as its colours), through the same cache.
    /// Throws <see cref="GraphSlotProblemException"/> or <see cref="OperationCanceledException"/>.
    /// </summary>
    public (MaterialTexture Texture, Baked? Baked) Image(Model model, string mesh, MaterialGraph g, CancellationToken cancel)
    {
        var name = Path.GetFileName(g.Path);
        try
        {
            var f = GraphSlotBake.Read(g.Path);
            var on = f.ReadsMesh ? mesh : null;
            var key = GraphSlotBake.Key(f, g.Output, g.Size, GraphSlotBake.BaseColour, model, on, g.Parameters);
            if (Get(key) is { } hit) return (new MaterialTexture(g.Path, [.. hit], g.Size, g.Size), null);
            var timed = new TimedMaps(_clock);
            var start = _clock();
            var png = GraphSlotBake.Png(g, GraphSlotBake.BaseColour, model, on, cancel, s => timed.Over(s));
            var (node, nodeMs) = timed.Costliest(f);
            if (GraphSlotBake.Unchanged(f)) Put(key, png);
            return (new MaterialTexture(g.Path, [.. png], g.Size, g.Size), new Baked(name, f.ReadsMesh ? mesh : null, "image", g.Size, _clock() - start, node, nodeMs));
        }
        catch (Exception e) when (GraphSlotProblem.IsCause(e))
        {
            throw new GraphSlotProblemException(GraphSlotProblem.Of("image", e), e);
        }
    }

    /// <summary>True when <paramref name="m"/> is drawn from a bake: a graph slot (T-163) or a layer stack (T-268).</summary>
    /// <summary>What a copy's name ends in when it draws a layer's mask unlit (T-269); a copy has an @, which no material name holds.</summary>
    internal const string MaskSuffix = "~mask";

    /// <summary>One layer of one material seen alone (<see cref="Mask"/> false: over flat grey) or as its mask, for render's layer look and uvs image.</summary>
    internal sealed record LayerView(string Material, string Layer, bool Mask);

    /// <summary>Why <paramref name="v"/> names no layer of <paramref name="model"/>, listing the names that exist; or null.</summary>
    internal static string? LayerRefusal(Model model, GraphBakes.LayerView v)
    {
        if (model.Materials.FirstOrDefault(m => m.Name == v.Material) is not { } material)
        {
            var layered = model.Materials.Where(m => m.Layers.Count > 0).Select(m => m.Name).ToArray();
            return $"layer: no material named '{v.Material}'; " + (layered.Length == 0 ? "no material has layers (define_layer adds one)" : $"the layered materials are {NameList.Quoted(layered)}");
        }
        if (material.Layers.Count == 0) return $"layer: material '{v.Material}' has no layers (define_layer adds one)";
        return material.Layers.IndexOf(v.Layer) < 0 ? $"layer: material '{v.Material}' has no layer named '{v.Layer}'; its layers are {NameList.Quoted(material.Layers.Select(l => l.Name))}" : null;
    }

    /// <summary>A layer's mask as a grey PNG, white 1 and black 0.</summary>
    internal static byte[] MaskPng(Model model, string mesh, string material, MaterialLayer layer, int size, CancellationToken cancel)
    {
        var values = LayerMaskBake.Image(model, mesh, material, layer, size, null, cancel).Values;
        var rgba = new byte[size * size * 4];
        for (var i = 0; i < size * size; i++)
        {
            var g = (byte)Math.Round(Math.Clamp(values[i], 0f, 1f) * 255f);
            rgba[4 * i] = rgba[4 * i + 1] = rgba[4 * i + 2] = g;
            rgba[4 * i + 3] = 255;
        }
        return Patina.Graphs.Imaging.Png.Encode(rgba, size, size);
    }

    /// <summary>
    /// One layer's mask (or the layer alone, its base colour or first channel) as render's <c>uvs</c> picture (T-269), under the
    /// keys a view's bake uses, so a view and this share it. Throws <see cref="GraphSlotProblemException"/> (naming the layer and
    /// term, or the layer gone from <paramref name="model"/>) or <see cref="OperationCanceledException"/>.
    /// </summary>
    public (MaterialTexture Texture, Baked? Baked) LayerImage(Model model, string mesh, LayerView v, int? size, CancellationToken cancel)
    {
        if (LayerRefusal(model, v) is { } gone) throw new GraphSlotProblemException(gone);
        var material = model.Materials.First(m => m.Name == v.Material);
        var layer = material.Layers[material.Layers.IndexOf(v.Layer)];
        var shown = new Material(material.Name, "#808080") { Layers = LayerStack.Of([layer]) };
        var at = size ?? LayerFlatten.SizeOf(shown);
        var files = new Dictionary<string, GraphSlotFiles>();
        GraphSlotFiles Read(string path) => files.TryGetValue(path, out var f) ? f : files[path] = GraphSlotBake.Read(path);
        MaterialTexture Texture(byte[] png) => new(Path.GetFullPath(material.Name + (v.Mask ? ".mask.png" : ".layer.png")), [.. png], at, at);
        try
        {
            var slots = LayerFlatten.SlotsOf(shown);
            // RV-169: define_layer keeps a layer with a mask and no channel, which lays nothing, so alone it has nothing to draw.
            if (!v.Mask && slots.Count == 0)
                throw new GraphSlotProblemException($"image: layers['{layer.Name}'] has no channels, so it has nothing to draw alone; give mask true to see its mask, or define_layer it with a channel");
            var slot = v.Mask ? "" : slots.Contains(GraphSlotBake.BaseColour) ? GraphSlotBake.BaseColour : slots[0];
            var key = v.Mask ? "mask:" + LayerMaskBake.Key(model, mesh, material.Name, layer, at, layer.Mask.Breakup is { } b ? Read(b.Path) : null)
                : LayerFlatten.Key(model, mesh, shown, at, Read);
            switch (Find(key))
            {
                case byte[] hit when v.Mask: return (Texture(hit), null);
                case IReadOnlyDictionary<string, byte[]> flat when !v.Mask: return (Texture(flat[slot]), null);
            }
            var start = _clock();
            byte[] png;
            if (v.Mask)
            {
                png = MaskPng(model, mesh, material.Name, layer, at, cancel);
                if (files.Values.All(GraphSlotBake.Unchanged)) Put(key, png, png.Length);
            }
            else
            {
                // every slot, as the 3D layer view caches it under the same key
                var pngs = LayerFlatten.Rgba(model, mesh, shown, at, cancel: cancel, read: Read).ToDictionary(p => p.Key, p => Patina.Graphs.Imaging.Png.Encode(p.Value, at, at));
                if (files.Values.All(GraphSlotBake.Unchanged)) Put(key, pngs, pngs.Values.Sum(p => (long)p.Length));
                png = pngs[slot];
            }
            return (Texture(png), new Baked(material.Name, mesh, v.Mask ? "mask" : "layer", at, _clock() - start, null, 0));
        }
        catch (LayerFlattenException e)
        {
            throw new GraphSlotProblemException(GraphSlotProblem.Of($"image: {e.Where}", e.InnerException!), e);
        }
        catch (Exception e) when (GraphSlotProblem.IsCause(e) || e is LayerMaskException or MeshMapsException)
        {
            throw new GraphSlotProblemException(GraphSlotProblem.Of($"image: layers['{layer.Name}'].mask", e), e);
        }
    }

    public static bool Bakes(Material m) => m.HasGraph || m.Layers.Count > 0;

    private static PolygonMesh Renamed(PolygonMesh mesh, IReadOnlyDictionary<string, string> copies)
    {
        var style = mesh.Style!;
        foreach (var group in style.Materials.Where(p => copies.ContainsKey(p.Value)).GroupBy(p => p.Value).ToList())
            style = style.WithMaterial(group.Select(p => p.Key), copies[group.Key]);
        return mesh.WithStyle(style);
    }

    /// <summary>The lines render's text gains: <c>baked: [{material, mesh, slot, size, ms}]</c> and a warning per material over <see cref="WarnMs"/>; empty when nothing was baked.</summary>
    public static string Text(IReadOnlyList<Baked> baked) => baked.Count == 0 ? ""
        : "\nbaked: " + System.Text.Json.JsonSerializer.Serialize(baked.Select(b => new { material = b.Material, mesh = b.Mesh, slot = b.Slot, size = b.Size, ms = (long)Math.Round(b.Ms) }))
          + string.Concat(Warnings(baked).Select(w => "\nwarning: " + w));

    /// <summary>The <see cref="Baked.Node"/> of a layered material's slots: one flatten made them all (T-268).</summary>
    internal const string Flatten = "the layer flatten";

    internal static List<string> Warnings(IReadOnlyList<Baked> baked) =>
    [
        .. baked.GroupBy(b => (b.Material, b.On)).Where(g => g.Sum(b => b.Ms) > WarnMs).Select(g =>
        {
            // The node that cost most, in the slot that made its map: a mesh's maps are shared within a bake, so a later slot that reads one is charged nothing for it.
            var worst = g.Any(b => b.NodeMs > 0) ? g.MaxBy(b => b.NodeMs)! : g.MaxBy(b => b.Ms)!;
            var on = g.Key.On is { } mesh ? $" on '{mesh}'" : "";
            var node = worst.Node is { } n ? $": {n} {Seconds(worst.NodeMs)} s" : "";
            var what = worst.Node == Flatten ? $"{Flatten} {worst.Size}, mostly its masks" : $"{worst.Slot} {worst.Size}{node}";
            return $"material '{g.Key.Material}'{on} took {Seconds(g.Sum(b => b.Ms))} s to bake ({what}); lower its size or the node's rays";
        }),
        .. baked.Where(b => b.Held > 0).Take(1).Select(b =>
            $"the bakes this call needs take {b.Held >> 20} MiB, more than the bake cache keeps, so the next render bakes some again; lower their sizes"),
    ];

    private static string Seconds(double ms) => (ms / 1000).ToString("0.0", CultureInfo.InvariantCulture);

    private byte[]? Get(string key) => Find(key) as byte[];

    private object? Find(string key)
    {
        lock (_lock)
        {
            if (!_entries.TryGetValue(key, out var node)) return null;
            _lru.Remove(node);
            _lru.AddFirst(node);
            return node.Value.Value;
        }
    }

    private void Put(string key, byte[] png) => Put(key, png, png.Length);

    private void Put(string key, object value, long bytes)
    {
        lock (_lock)
        {
            if (_entries.ContainsKey(key)) return;
            var entry = _lru.AddFirst((key, value, bytes));
            _entries[key] = entry;
            _bytes += entry.Value.Bytes;
            while (_bytes > capBytes && _lru.Last is { } oldest && oldest != entry)
            {
                _lru.RemoveLast();
                _entries.Remove(oldest.Value.Key);
                _bytes -= oldest.Value.Bytes;
            }
        }
    }

    /// <summary>Times each mesh map a bake reads, to name the costliest in the warning.</summary>
    private sealed class TimedMaps(Func<double> clock)
    {
        private readonly List<(string Type, double Ms)> _calls = [];

        public IMeshMaps Over(IMeshMaps inner) => new Timed(inner, this);

        private T Time<T>(string type, Func<T> make)
        {
            var start = clock();
            var made = make();
            lock (_calls) _calls.Add((type, clock() - start));
            return made;
        }

        /// <summary>The costliest map's node, as <c>type 'id'</c> (the first node of that type in the graph's files), and its time.</summary>
        public (string? Node, double Ms) Costliest(GraphSlotFiles files)
        {
            if (_calls.Count == 0) return (null, 0);
            var (type, ms) = _calls.MaxBy(c => c.Ms);
            // shortcut: names the first node of the type across the files; two of one type are told apart only by type.
            var id = files.Files.Where(f => f.EndsWith(Patina.Graphs.TexGraphFile.Extension, StringComparison.OrdinalIgnoreCase)).Prepend(files.Path)
                .Select(f => Patina.Graphs.TexGraphFile.ReadFile(f, GraphSlotBake.Unbound).Graph)
                .SelectMany(g => g?.Nodes ?? ImmutableSortedDictionary<string, Patina.Graphs.GraphNode>.Empty)
                .FirstOrDefault(n => n.Value.Type == type).Key;
            return (id is null ? type : $"{type} '{id}'", ms);
        }

        private sealed class Timed(IMeshMaps inner, TimedMaps timer) : IMeshMaps
        {
            public BakeImage Curvature(int size, double width) => timer.Time(MeshCurvatureNode.TypeName, () => inner.Curvature(size, width));
            public BakeImage Occlusion(int size, int rays, float reach) => timer.Time(MeshOcclusionNode.TypeName, () => inner.Occlusion(size, rays, reach));
            public BakeImage Mask(int size, MaskSource source, string name) => timer.Time(MeshMaskNode.TypeName, () => inner.Mask(size, source, name));
            public BakeImage Position(int size) => timer.Time(MeshPositionNode.TypeName, () => inner.Position(size));
        }
    }
}
