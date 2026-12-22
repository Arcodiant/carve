using System.Text.Json;
using System.Text.Json.Nodes;
using Carve.Core;
using Carve.Graphs;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Patina.Graphs;
using static Carve.Server.MeshToolSupport;

namespace Carve.Server;

/// <summary>The layer tools' shared parts (M-30, T-267): the reply and the warnings for the meshes that wear the material.</summary>
internal static class LayerReply
{
    public static CallToolResult Of(string tool, ModelSnapshot snapshot, string material, string layer, Verbosity level, bool? replaced = null, IReadOnlyList<string>? warnings = null)
    {
        var layers = snapshot.Model.FindMaterial(material)!.Layers.Select(l => l.Name).ToArray();
        var body = new Dictionary<string, object?> { ["layer"] = layer, ["layers"] = layers };
        if (replaced is { } r) body["replaced"] = r;
        if (warnings is not null) body["warnings"] = warnings;
        return Quiet(Ok(body), level);
    }

    /// <summary>
    /// For each mesh wearing <paramref name="material"/> that cannot feed the layer's mask: no UVs (or UVs that overlap), a group or
    /// material it lacks. The layer is stored all the same, as set_material stores a material on bare faces.
    /// </summary>
    public static List<string> Warnings(Model model, string material, MaterialLayer layer, IReadOnlyDictionary<string, IReadOnlyList<int>>? faces = null)
    {
        var warnings = new List<string>();
        foreach (var (mesh, ids) in faces ?? new Dictionary<string, IReadOnlyList<int>>())
        {
            var style = model.Find(mesh)?.Style;
            if (ids.Count == 0) warnings.Add($"mask.faces.{mesh}: no faces, so '{layer.Name}' shows nowhere on '{mesh}'");
            else if (!ids.Any(f => style?.MaterialOf(f) == material)) warnings.Add($"mask.faces.{mesh}: none of its faces wears '{material}', so '{layer.Name}' shows nowhere on '{mesh}'");
        }
        // The flatten's size, not the layer's own: overlaps are judged at texel centres, so they differ by size (B-31).
        var size = model.FindMaterial(material) is { } owner ? LayerFlatten.SizeOf(owner) : layer.Graphs.Select(g => g.Size).DefaultIfEmpty(1024).Max();
        foreach (var n in model.Meshes.Where(n => Model.MaterialsUsedBy(n.Mesh).Contains(material)))
        {
            var source = new MeshBakeSource(model, n.Name);
            if (layer.Mask.Group is { } g && !source.Groups.Contains(g))
                warnings.Add($"mask.group: mesh '{n.Name}' has no group '{g}', so '{layer.Name}' shows nowhere on it; define_group it");
            if (layer.Mask.Material is { } m && !source.Materials.Contains(m))
                warnings.Add($"mask.material: mesh '{n.Name}' has no face wearing '{m}', so '{layer.Name}' shows nowhere on it");
            try { source.Layout(size); }
            catch (MeshMapsException e) { warnings.Add($"layers['{layer.Name}']: {GraphSlotProblem.Cause(e)}; the layer is kept, and a render of '{material}' on it fails until the UVs are right"); }
        }
        warnings.AddRange(GraphSlotProblem.LayerNotes(layer)); // RV-194: a glyph note on a layer's graph, never a refusal
        return warnings;
    }
}

public sealed class DefineLayerTool(ModelStore store, ToolFolder toolFolder)
{
    public const string Text =
        "Adds a layer to a material's stack, or replaces the layer of that name: define_layer(material, name, mask, and any of index, base_colour, metallic, roughness, emissive, occlusion, normal, mode, opacity). "
        + "A layer is laid over what is below it (the material's own values, then the layers under it) where its mask is. A channel you leave out passes through. "
        + "A channel is flat (base_colour and emissive #RRGGBB; metallic, roughness and occlusion 0 to 1) or a graph output {graph, output, size} as define_material's slots are; normal is a graph output only. "
        + "mode is mix (default), multiply, add, subtract, difference, min or max; opacity 0 to 1, default 1. "
        + "mask is the product of its terms, at least one: faces {mesh: [ids]}, group or material (give one of the three), map, breakup {graph, output, size}. "
        + "A new name goes on top; an existing one is replaced whole, in its place. index (0 is just over the base) puts it elsewhere. Faces named in a faces term replace the layer's earlier ones. "
        + "One undo step, one script statement. It renders nothing: it warns of each mesh wearing the material that cannot feed the mask (no UVs, overlapping UVs, a group or material it lacks, a faces term whose faces are none or wear another material). "
        + "Returns JSON {replaced, layer, layers:[names, bottom to top], warnings:[]}. "
        + "Errors, each naming its argument and changing nothing: an unknown material (the names are listed), an empty name, a mode that is not listed, an opacity or factor outside 0 to 1, a channel the slot refuses, a mask with no term or with two of faces, group and material, an unknown mesh or face id, an index outside the stack, an argument not taken. "
        + "Worked example, the crate's green paint on eight planks:\n"
        + ExampleMarker + """{"material":"crate-wood","name":"paint","base_colour":"#2E5E3A","roughness":0.6,"mask":{"faces":{"crate":[106,110,114,118,124,128,136,140]},"breakup":{"graph":"graphs/breakup.texgraph","output":"speckle","size":1024}}}"""
        + "\n"
        + """More: help {"tool":"define_layer"} gives the map term, the breakup, the faces rule and every error.""";

    /// <summary>What left the description: the mask's map and breakup terms and the rules around them.</summary>
    public const string Reference =
        "The mask's map term reads a baked map of the mesh: {occlusion:{rays, reach}, range:[lo, hi], invert} or {curvature:{width}, range:[lo, hi], invert}. "
        + "rays is a whole number from 1 to 1024, reach and width are metres above 0, 0 <= lo < hi <= 1. The map's [lo, hi] is mapped to 0..1, clamped, and inverted when invert is true; invert belongs to the map term alone. "
        + "breakup is a texture graph's grey output {graph, output, size}, read as a define_material slot is and multiplied in. A mask is the product of its terms. "
        + "faces is {mesh: [ids]}, the face ids of each mesh as get_mesh reports them; they are kept on the mesh as a group's are and follow its edits (an extrude's walls from a masked face join it, a deleted face leaves it). A call with a faces term replaces every mesh's ids for that layer; define_material on the material keeps its layers. "
        + "A graph channel or the breakup also takes parameters, {graph, output, size, parameters}, set on the graph for that channel as a define_material slot's are. Graph channels are checked as define_material checks a slot: base_colour and emissive take any output, normal the 'normal' output or a colour one, metallic, roughness and occlusion and the breakup a grey one. "
        + "Replacing a layer by name keeps its place unless index is given; index must be from 0 to the number of other layers (so the layer can go on top). A layer's channels, mode, opacity and mask are read back by get_mesh, in this shape. "
        + "Errors name the argument (name, index, mode, opacity, base_colour, mask, mask.faces.crate, mask.map.range, mask.breakup.graph and so on).";

    private static readonly string[] Known =
    [
        "material", "name", "index", "base_colour", "metallic", "roughness", "emissive", "occlusion", "normal", "mode", "opacity", "mask", "verbosity",
    ];

    private static readonly string[] ChannelFields = ["base_colour", "metallic", "roughness", "emissive", "occlusion", "normal"];

    private static JsonObject Str(string text) => new() { ["description"] = text, ["type"] = "string" };

    private static JsonObject GraphSchema(string text) => new()
    {
        ["description"] = text,
        ["type"] = "object",
        ["properties"] = new JsonObject
        {
            ["graph"] = Str("A .texgraph path, resolved as a PNG's is."),
            ["output"] = Str("The graph output's name."),
            ["size"] = new JsonObject { ["description"] = "A power of two from 64 to 4096; default the graph's own size.", ["type"] = "integer" },
            ["parameters"] = new JsonObject { ["description"] = "The graph's exposed parameters to set for this channel, by name: a number, a text, or [w, h].", ["type"] = "object" },
        },
        ["required"] = new JsonArray("graph", "output"),
        ["additionalProperties"] = false,
    };

    private static JsonObject Channel(string text, string flat, string flatType) => new()
    {
        ["description"] = text + " Left out: passes through.",
        ["anyOf"] = new JsonArray(new JsonObject { ["type"] = flatType, ["description"] = flat }, GraphSchema("A graph output.")),
    };

    public static McpServerTool Create() => MeshToolSupport.Create<DefineLayerTool>("define_layer", Text, WithVerbosity(new JsonObject
    {
        ["type"] = "object",
        ["properties"] = new JsonObject
        {
            ["material"] = Str("The name of a material from define_material."),
            ["name"] = Str("The layer's name; an existing one is replaced."),
            ["index"] = new JsonObject { ["description"] = "Its place in the stack, 0 just over the base; default the top (a new layer) or where it is.", ["type"] = "integer" },
            ["base_colour"] = Channel("The layer's colour.", "sRGB hex #RRGGBB.", "string"),
            ["metallic"] = Channel("Metallic.", "0 to 1.", "number"),
            ["roughness"] = Channel("Roughness.", "0 to 1.", "number"),
            ["emissive"] = Channel("Light given off.", "sRGB hex #RRGGBB.", "string"),
            ["occlusion"] = Channel("Occlusion strength.", "0 to 1.", "number"),
            ["normal"] = GraphSchema("A normal map from a graph output; left out: passes through."),
            ["mode"] = Str("mix (default), multiply, add, subtract, difference, min or max."),
            ["opacity"] = new JsonObject { ["description"] = "0 to 1; default 1.", ["type"] = "number" },
            ["mask"] = new JsonObject
            {
                ["description"] = "Where the layer shows: the product of its terms, at least one of faces, group, material, map, breakup.",
                ["type"] = "object",
                ["properties"] = new JsonObject
                {
                    ["faces"] = new JsonObject { ["description"] = "{mesh: [face ids]}. Give one of faces, group and material.", ["type"] = "object" },
                    ["group"] = Str("A group name (define_group)."),
                    ["material"] = Str("A material name; the faces wearing it."),
                    ["map"] = new JsonObject { ["description"] = "{occlusion:{rays, reach} or curvature:{width}, range:[lo, hi], invert}.", ["type"] = "object" },
                    ["breakup"] = GraphSchema("A grey graph output multiplied in."),
                },
                ["additionalProperties"] = false,
            },
        },
        ["required"] = new JsonArray("material", "name", "mask"),
    }), "base_colour.graph", "metallic.graph", "roughness.graph", "emissive.graph", "occlusion.graph", "normal.graph", "mask.breakup.graph");

    public CallToolResult Run(RequestContext<CallToolRequestParams> context,
        JsonElement? material = null, JsonElement? name = null, JsonElement? index = null,
        JsonElement? base_colour = null, JsonElement? metallic = null, JsonElement? roughness = null, JsonElement? emissive = null,
        JsonElement? occlusion = null, JsonElement? normal = null, JsonElement? mode = null, JsonElement? opacity = null,
        JsonElement? mask = null, JsonElement? verbosity = null)
    {
        var errors = UnknownArguments("define_layer", context, Known);
        var level = ReadVerbosity(verbosity, errors);
        var materialName = RequiredString("material", material, errors);
        var layerName = RequiredString("name", name, errors);
        int? at = null;
        if (!Absent(index))
        {
            if (index!.Value.ValueKind == JsonValueKind.Number && index.Value.TryGetInt32(out var i)) at = i;
            else errors.Add($"index: expected an integer, got {Describe(index.Value)}");
        }
        var given = new Dictionary<string, JsonElement?>
        {
            ["base_colour"] = base_colour, ["metallic"] = metallic, ["roughness"] = roughness,
            ["emissive"] = emissive, ["occlusion"] = occlusion, ["normal"] = normal,
        };
        var channels = new Dictionary<string, LayerChannel?>();
        foreach (var field in ChannelFields)
            channels[field] = ParseChannel(field, given[field], errors);
        var modeName = OptionalString("mode", mode, errors);
        var blend = BlendMode.Mix;
        if (modeName is not null)
        {
            if (MaterialLayer.ModeOf(modeName) is { } b) blend = b;
            else errors.Add($"mode: '{modeName}' is not one of {MaterialLayer.ModeNames}");
        }
        var alpha = Number("opacity", opacity, errors, required: false) ?? 1f;
        var (layerMask, faces) = ParseMask(mask, errors);
        if (errors.Count > 0) return Failed("define_layer", errors);

        var layer = new MaterialLayer(layerName!, layerMask!, channels["base_colour"], channels["metallic"], channels["roughness"],
            channels["emissive"], channels["occlusion"], channels["normal"]?.Graph, blend, alpha);
        var replaced = false;
        var snapshot = store.Change("define_layer", m =>
        {
            replaced = m.FindMaterial(materialName!)?.Layers.IndexOf(layer.Name) is >= 0;
            return (m.WithLayer(materialName!, layer, at, faces, out var problem), problem);
        }, out var refused);
        if (snapshot is null) return Failed("define_layer", [refused!]);
        return LayerReply.Of("define_layer", snapshot, materialName!, layer.Name, level, replaced, LayerReply.Warnings(snapshot.Model, materialName!, layer, faces));
    }

    private LayerChannel? ParseChannel(string field, JsonElement? value, List<string> errors)
    {
        if (Absent(value)) return null;
        var v = value!.Value;
        var colour = field is "base_colour" or "emissive";
        if (v.ValueKind == JsonValueKind.Object)
        {
            var before = errors.Count;
            if (DefineMaterialTool.ParseGraph("define_layer", field, v, toolFolder.Directory, errors, "a graph channel", "a graph channel") is not { } graph) return null;
            return CheckedGraph(graph, field, errors, before);
        }
        if (field == "normal") errors.Add($"normal: expected a graph output {{graph, output, size}}, got {Describe(v)}");
        else if (colour && v.ValueKind == JsonValueKind.String) return LayerChannel.Flat(v.GetString()!);
        else if (!colour && v.ValueKind == JsonValueKind.Number) return Number(field, v, errors) is { } f ? LayerChannel.Flat(f) : null;
        else errors.Add($"{field}: expected {(colour ? "a colour #RRGGBB" : "a number from 0 to 1")} or a graph output {{graph, output, size}}, got {Describe(v)}");
        return null;
    }

    private static LayerChannel? CheckedGraph(MaterialGraph graph, string field, List<string> errors, int before)
    {
        try
        {
            if (MaterialGraph.OutputProblem(graph.Output) is null) GraphSlotBake.Validate(graph, LayerFlatten.GraphSlotOfChannel(field));
        }
        catch (Exception e) when (GraphSlotProblem.IsCause(e))
        {
            errors.Add($"{field}.{(e is GraphOutputException ? "output" : "graph")}: {GraphSlotProblem.Cause(e)}");
        }
        return errors.Count > before ? null : LayerChannel.Of(graph);
    }

    private (LayerMask? Mask, IReadOnlyDictionary<string, IReadOnlyList<int>>? Faces) ParseMask(JsonElement? value, List<string> errors)
    {
        if (Absent(value)) { errors.Add("mask: required but missing"); return (null, null); }
        var m = value!.Value;
        if (m.ValueKind != JsonValueKind.Object) { errors.Add($"mask: expected an object, got {Describe(m)}"); return (null, null); }
        string[] keys = ["faces", "group", "material", "map", "breakup"];
        foreach (var key in m.EnumerateObject().Select(p => p.Name).Where(k => !keys.Contains(k)))
            errors.Add($"mask.{key}: a mask takes only {string.Join(", ", keys)}");
        JsonElement? Get(string key) => m.TryGetProperty(key, out var e) ? e : null;
        Dictionary<string, IReadOnlyList<int>>? faces = null;
        if (Get("faces") is { } f)
        {
            if (f.ValueKind != JsonValueKind.Object) errors.Add($"mask.faces: expected {{mesh: [face ids]}}, got {Describe(f)}");
            else
            {
                faces = [];
                foreach (var p in f.EnumerateObject())
                    if (Ids($"mask.faces.{p.Name}", p.Value, errors) is { } ids) faces[p.Name] = ids.Distinct().Order().ToArray();
            }
        }
        var group = OptionalString("mask.group", Get("group"), errors);
        var material = OptionalString("mask.material", Get("material"), errors);
        var map = Get("map") is { } mp ? ParseMap(mp, errors) : null;
        MaterialGraph? breakup = null;
        if (Get("breakup") is { } b)
        {
            if (b.ValueKind != JsonValueKind.Object) errors.Add($"mask.breakup: expected {{graph, output, size}}, got {Describe(b)}");
            else
            {
                var before = errors.Count;
                if (DefineMaterialTool.ParseGraph("define_layer", "mask.breakup", b, toolFolder.Directory, errors, "a breakup graph", "a breakup graph") is { } g
                    && CheckedGraph(g, "mask.breakup", errors, before) is not null) breakup = g;
            }
        }
        return (new LayerMask(group, material, faces is not null, map, breakup), faces);
    }

    private static MaskMap? ParseMap(JsonElement map, List<string> errors)
    {
        if (map.ValueKind != JsonValueKind.Object) { errors.Add($"mask.map: expected an object, got {Describe(map)}"); return null; }
        string[] keys = ["occlusion", "curvature", "range", "invert"];
        foreach (var key in map.EnumerateObject().Select(p => p.Name).Where(k => !keys.Contains(k)))
            errors.Add($"mask.map.{key}: a map takes only {string.Join(", ", keys)}");
        JsonElement? Get(JsonElement from, string key) => from.TryGetProperty(key, out var e) ? e : null;
        var before = errors.Count;
        float? Param(string kind, JsonElement from, string key)
        {
            if (from.ValueKind != JsonValueKind.Object) { errors.Add($"mask.map.{kind}: expected an object, got {Describe(from)}"); return null; }
            return Number($"mask.map.{kind}.{key}", Get(from, key), errors);
        }
        var occlusion = Get(map, "occlusion");
        var curvature = Get(map, "curvature");
        if ((occlusion is null) == (curvature is null)) errors.Add("mask.map: give one of occlusion {rays, reach} or curvature {width}");
        var lo = 0f;
        var hi = 0f;
        if (Get(map, "range") is { ValueKind: JsonValueKind.Array } range && range.GetArrayLength() == 2)
        {
            lo = Number("mask.map.range[0]", range[0], errors) ?? 0f;
            hi = Number("mask.map.range[1]", range[1], errors) ?? 0f;
        }
        else errors.Add("mask.map.range: expected [lo, hi], two numbers from 0 to 1");
        var invert = Get(map, "invert");
        var inverted = false;
        if (invert is { } inv)
        {
            if (inv.ValueKind is JsonValueKind.True or JsonValueKind.False) inverted = inv.GetBoolean();
            else errors.Add($"mask.map.invert: expected true or false, got {Describe(inv)}");
        }
        if (occlusion is { } o)
        {
            var rays = Param("occlusion", o, "rays");
            var reach = Param("occlusion", o, "reach");
            if (rays is { } r && r != Math.Floor(r)) errors.Add($"mask.map.occlusion.rays: {r} is not a whole number");
            return errors.Count > before ? null : MaskMap.Occlusion((int)rays!.Value, reach!.Value, lo, hi, inverted);
        }
        if (curvature is { } c)
        {
            var width = Param("curvature", c, "width");
            return errors.Count > before ? null : MaskMap.Curvature(width!.Value, lo, hi, inverted);
        }
        return null;
    }
}

public sealed class MoveLayerTool(ModelStore store)
{
    public const string Text =
        "Moves a layer of a material's stack to another place: move_layer(material, name, index). "
        + "index is the layer's new place among the layers, 0 just over the base and the last the top; the others keep their order. "
        + "One undo step, one script statement. Returns JSON {layer, layers:[names, bottom to top]}. "
        + "Errors, each naming its argument and changing nothing: an unknown material or layer (the names are listed), an index outside 0 to the last place. "
        + "Worked example, the crate's dirt under its paint:\n"
        + ExampleMarker + """{"material":"crate-wood","name":"dirt","index":0}""";

    private static readonly string[] Known = ["material", "name", "index", "verbosity"];

    public static McpServerTool Create() => MeshToolSupport.Create<MoveLayerTool>("move_layer", Text, WithVerbosity(new JsonObject
    {
        ["type"] = "object",
        ["properties"] = new JsonObject
        {
            ["material"] = new JsonObject { ["description"] = "The name of a material.", ["type"] = "string" },
            ["name"] = new JsonObject { ["description"] = "The layer to move.", ["type"] = "string" },
            ["index"] = new JsonObject { ["description"] = "Its new place, 0 just over the base.", ["type"] = "integer" },
        },
        ["required"] = new JsonArray("material", "name", "index"),
    }));

    public CallToolResult Run(RequestContext<CallToolRequestParams> context,
        JsonElement? material = null, JsonElement? name = null, JsonElement? index = null, JsonElement? verbosity = null)
    {
        var errors = UnknownArguments("move_layer", context, Known);
        var level = ReadVerbosity(verbosity, errors);
        var materialName = RequiredString("material", material, errors);
        var layerName = RequiredString("name", name, errors);
        var at = 0;
        if (Absent(index)) errors.Add("index: required but missing");
        else if (index!.Value.ValueKind == JsonValueKind.Number && index.Value.TryGetInt32(out var i)) at = i;
        else errors.Add($"index: expected an integer, got {Describe(index.Value)}");
        if (errors.Count > 0) return Failed("move_layer", errors);

        var snapshot = store.Change("move_layer", m => (m.WithLayerMoved(materialName!, layerName!, at, out var problem), problem), out var refused);
        return snapshot is null ? Failed("move_layer", [refused!]) : LayerReply.Of("move_layer", snapshot, materialName!, layerName!, level);
    }
}

public sealed class DeleteLayerTool(ModelStore store)
{
    public const string Text =
        "Removes a layer from a material's stack, with its face masks: delete_layer(material, name). "
        + "The layers above it move down one place. One undo step, one script statement. Returns JSON {layer, layers:[names left, bottom to top]}. "
        + "Errors, each naming its argument and changing nothing: an unknown material or layer (the names are listed). "
        + "Worked example, the crate's dirt gone:\n"
        + ExampleMarker + """{"material":"crate-wood","name":"dirt"}""";

    private static readonly string[] Known = ["material", "name", "verbosity"];

    public static McpServerTool Create() => MeshToolSupport.Create<DeleteLayerTool>("delete_layer", Text, WithVerbosity(new JsonObject
    {
        ["type"] = "object",
        ["properties"] = new JsonObject
        {
            ["material"] = new JsonObject { ["description"] = "The name of a material.", ["type"] = "string" },
            ["name"] = new JsonObject { ["description"] = "The layer to remove.", ["type"] = "string" },
        },
        ["required"] = new JsonArray("material", "name"),
    }));

    public CallToolResult Run(RequestContext<CallToolRequestParams> context,
        JsonElement? material = null, JsonElement? name = null, JsonElement? verbosity = null)
    {
        var errors = UnknownArguments("delete_layer", context, Known);
        var level = ReadVerbosity(verbosity, errors);
        var materialName = RequiredString("material", material, errors);
        var layerName = RequiredString("name", name, errors);
        if (errors.Count > 0) return Failed("delete_layer", errors);

        var snapshot = store.Change("delete_layer", m => (m.WithoutLayer(materialName!, layerName!, out var problem), problem), out var refused);
        return snapshot is null ? Failed("delete_layer", [refused!]) : LayerReply.Of("delete_layer", snapshot, materialName!, layerName!, level);
    }
}
