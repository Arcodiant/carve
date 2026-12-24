using Patina.Graphs.Fonts;
using System.Collections.Immutable;
using Patina.Graphs.Imaging;
using Patina.Graphs.Nodes;

namespace Patina.Graphs;

/// <summary>
/// Everything wrong with a graph, all at once: each fault names its node and its port or parameter. In node id order:
/// a bad id, an unknown type (listing the types), an unknown parameter (listing the type's) or a wrong value (giving
/// the range), an input port the type has not (listing its inputs), a source that is not a node (listing the ids) or
/// names a port that node has not, a required input missing; then each cycle (naming the nodes on it), each input
/// given the wrong kind (greyscale where colour is wanted, or the other way), an output given both a role and a name, a
/// name that is a role's or the reserved metallic_roughness, two outputs with one role or one name, a metallic output with no roughness to be packed with,
/// and no output at all; then each exposed parameter's faults (T-139), in name order, each naming it
/// (<c>parameters['mortar']: ...</c>, <see cref="GraphFault.GraphParameter"/>): a bad name, no drives, a drive that is not
/// <c>"node.param"</c> or names no node or no parameter, a node parameter driven twice, a kind that cannot be driven (a
/// list or a name), two kinds in one parameter, min or max on a kind that is not a number, no range in common, and a
/// value out of the range. A node parameter a parameter drives takes its value, and its own value in the node is not
/// checked. Every input whose source is a node of a known type is checked for kinds, even when another input of its node
/// is at fault or its node is on a cycle; a fault does not cascade: an input whose source is missing, of unknown type or on a cycle is not kind-checked,
/// nor is anything its kind would decide (a port whose kind it could change, and what that port feeds).
/// </summary>
public static class GraphValidator
{
    /// <summary>How deep graphs used as nodes may nest: a graph using one using one ... 8 files down.</summary>
    public const int MaxDepth = 8;

    /// <summary>
    /// A cap on what nesting takes in (RV-76, RV-77): the graph's own nodes count toward it, but it is checked only as each
    /// nested file is expanded or read for a drive's range, all levels down, so a graph of its own nodes alone is never
    /// held to it. A file using another many times at each level would otherwise expand exponentially and hang where a
    /// fault is wanted. A graph node whose expansion would pass it is a fault on its <c>path</c>; a drive whose read would,
    /// a fault on its parameter.
    /// </summary>
    public const int MaxNodes = 4096;

    public static IReadOnlyList<GraphFault> Validate(TextureGraph graph, NodeRegistry? registry = null) =>
        Analyse(graph, registry ?? NodeRegistry.BuiltIn).Faults;

    /// <summary>
    /// Each <c>graph</c> node (T-140) as validation resolved it, in id order: its file, the nested graph's exposed
    /// parameters, inputs and outputs, and the nested files read for it, all levels down; get_graph and open show them.
    /// </summary>
    public static IReadOnlyList<NestedGraphUse> Uses(TextureGraph graph, NodeRegistry? registry = null) =>
        [.. Analyse(graph, registry ?? NodeRegistry.BuiltIn).Uses.OrderBy(u => u.Key, StringComparer.Ordinal).Select(u => u.Value.Public)];

    /// <summary>
    /// Every file validation reads (T-240), all levels down, each once, in the order read: each <c>graph</c> node's
    /// nested files, then each <c>image</c> node's PNG (a nested graph's among its files). carve's bake hashes them, and
    /// open names them. A PNG is listed when it is there, never read or decoded (RV-94: carve asks on every render), so one that is there but cannot be read is listed though validation faults it.
    /// </summary>
    public static IReadOnlyList<string> Files(TextureGraph graph, NodeRegistry? registry = null) =>
        [.. Analyse(graph, registry ?? NodeRegistry.BuiltIn, [], 0, new NodeBudget(graph.Nodes.Count) { ListOnly = true })
            .Files.Distinct(StringComparer.OrdinalIgnoreCase)];

    /// <summary>
    /// The graph's notes (T-388): what validation found that does not refuse the graph, all levels down, in node id order,
    /// each naming its node and parameter in the form <c>nodes['label'].params['text']: ...</c>. A <c>text</c> node gives
    /// them: a glyph its font lacks (drawn as .notdef) and a glyph wider than its box (clipped); lines outside its box's
    /// height are faults (the ruling of 2026-12-21). A node with a fault in its parameters or its font gives none; a node
    /// whose only faults are lines outside its box still gives its notes, beside those faults.
    /// </summary>
    public static IReadOnlyList<GraphNote> Notes(TextureGraph graph, NodeRegistry? registry = null) =>
        Analyse(graph, registry ?? NodeRegistry.BuiltIn).Notes;

    /// <summary>Each of the graph's own <c>image</c> nodes (T-240) as validation read it, in id order: its file (null when its path is not one) and the image's size (0 when it was not read; its faults say why). get_graph shows them.</summary>
    public static IReadOnlyList<ImageUse> Images(TextureGraph graph, NodeRegistry? registry = null)
    {
        var a = Analyse(graph, registry ?? NodeRegistry.BuiltIn);
        return [.. a.Images.Where(i => !a.Expanded.Contains(i.Key)).OrderBy(i => i.Key, StringComparer.Ordinal)
            .Select(i => new ImageUse(i.Key, i.Value.File, i.Value.Image?.Width ?? 0, i.Value.Image?.Height ?? 0))];
    }

    /// <summary>
    /// The atlas that feeds output <paramref name="output"/> of <paramref name="graph"/> (T-400, for carve's <c>use_entry</c>, T-402): the one
    /// <c>atlas</c> node whose outputs the output reads, all the way up, with its layout at its own size; or a fault, when the graph has
    /// faults, has no such output, or the output reads no atlas or more than one. What lies between the atlas and the output is not
    /// checked: a node that moves texels (transform, warp) moves them off the cells.
    /// </summary>
    public static AtlasFeed AtlasFeeding(TextureGraph graph, string output, NodeRegistry? registry = null)
    {
        var a = Analyse(graph, registry ?? NodeRegistry.BuiltIn);
        if (a.Faults.Count > 0) return new(null, null, $"the graph has faults: {string.Join("; ", a.Faults.Select(f => f.Message))}");
        if (!a.Outputs.TryGetValue(output, out var outputId))
            return new(null, null, $"the graph has no {output} output; it has {string.Join(", ", OutputRoles.Order(a.Outputs.Keys))}");
        var plans = new SortedDictionary<string, AtlasPlan>(StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var todo = new Stack<string>([outputId]);
        while (todo.TryPop(out var id))
        {
            if (!seen.Add(id) || !a.Nodes.TryGetValue(id, out var node)) continue;
            if (node.Parameters.Atlas is { } atlas) plans[atlas.Plan.Node] = atlas.Plan;
            foreach (var (from, _) in node.Sources.Values) todo.Push(from);
        }
        return plans.Count switch
        {
            0 => new(null, null, $"output {output} reads no atlas node"),
            1 => new(plans.Keys.Single(), plans.Values.Single().Layout, null),
            _ => new(null, null, $"output {output} reads {plans.Count} atlas nodes ({string.Join(", ", plans.Keys)}); an output an entry points into reads one"),
        };
    }

    /// <summary>The absolute path a <c>graph</c> node's <paramref name="path"/> names: against <see cref="TextureGraph.Folder"/> (the working directory when null), <c>.texgraph</c> added when missing; null for a path that is not one, or is not relative (<see cref="ParamSpec.IsRelativePath"/>).</summary>
    public static string? ResolvePath(TextureGraph graph, string path) =>
        Resolve(graph, path.EndsWith(TexGraphFile.Extension, StringComparison.OrdinalIgnoreCase) ? path : path + TexGraphFile.Extension);

    /// <summary>The absolute path <paramref name="path"/> names against <see cref="TextureGraph.Folder"/>, as it is (an <c>image</c> node's, T-240); null as for <see cref="ResolvePath"/>.</summary>
    public static string? Resolve(TextureGraph graph, string path)
    {
        if (!ParamSpec.IsRelativePath(path)) return null;
        try
        {
            return Path.GetFullPath(Path.Combine(graph.Folder ?? Directory.GetCurrentDirectory(), path));
        }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
        }
    }

    internal static GraphAnalysis Analyse(TextureGraph graph, NodeRegistry registry) => Analyse(graph, registry, [], 0, new NodeBudget(graph.Nodes.Count));

    /// <summary>
    /// The nodes taken in so far by one validation, all levels down, against <see cref="MaxNodes"/>: each nested file
    /// expanded, and each nested file read for a drive's range (RV-77), so neither path can grow past it. A file read for
    /// a drive is read once a validation for each chain of files above it (<see cref="NestedParameters"/>).
    /// </summary>
    internal sealed class NodeBudget(int taken)
    {
        public int Taken { get; set; } = taken;

        /// <summary>The nested files read for drives, by the chain of files above and the file: what <see cref="NestedParameters"/> gave.</summary>
        public Dictionary<string, NestedParameterSet?> Read { get; } = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>Each PNG decoded so far, by its full path (RV-94): one file read by several image nodes, or by a graph used many times, is decoded and held once.</summary>
        public Dictionary<string, PngImage> Images { get; } = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>Each font parsed so far, by its full path (T-388), held once as a PNG is.</summary>
        public Dictionary<string, FontFace> Fonts { get; } = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>For <see cref="Files"/>: an image node's PNG is listed when it is there, never read or decoded.</summary>
        public bool ListOnly { get; init; }
    }

    private static GraphAnalysis Analyse(TextureGraph graph, NodeRegistry registry, IReadOnlyList<string> chain, int depth, NodeBudget budget)
    {
        var a = new GraphAnalysis();
        var ids = string.Join(", ", graph.Nodes.Keys);
        // The exposed parameters first: what they drive takes their value, and its own value in the node is not checked.
        var exposed = GraphParameters.Analyse(graph, registry, chain, budget);

        // Each graph node expanded inline (T-140): the nodes analysed are the graph's own and, for each graph node, the
        // nested graph's nodes renamed <node>/<id>. A graph node is never one of them; a source naming it resolves to the
        // nested output's own source.
        var nodes = new SortedDictionary<string, GraphNode>(StringComparer.Ordinal);
        var useFaults = new Dictionary<string, List<GraphFault>>(StringComparer.Ordinal);
        var wiredHere = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (id, node) in graph.Nodes)
        {
            // The graph's own node with an id expansion also makes (an outer "g/c" beside graph node "g" whose file has "c",
            // RV-76) stays the graph's own, so its id is checked as one, and the nested node is not put over it.
            if (registry.Find(node.Type) is AtlasNode atlasType)
            {
                a.Uses[id] = Atlas(id, node, atlasType, graph, registry, chain, depth, budget, useFaults[id] = [], a, exposed);
                continue;
            }
            if (registry.Find(node.Type) is not NestedGraphNode) { nodes[id] = node; continue; }
            var faults = useFaults[id] = [];
            a.Uses[id] = Expand(id, node, graph, registry, chain, depth, budget, faults, nodes, a, wiredHere, exposed);
        }

        foreach (var id in nodes.Keys.Concat(useFaults.Keys).Order(StringComparer.Ordinal))
        {
            if (useFaults.TryGetValue(id, out var fromUse)) { a.Faults.AddRange(fromUse); continue; }
            var node = nodes[id];
            var isExpanded = a.Expanded.Contains(id) && !graph.Nodes.ContainsKey(id);
            if (!(isExpanded ? GraphNames.IsValidPath(id) : GraphNames.IsValid(id)))
                a.Fault(id, null, null, $"node '{id}': an id is {GraphNames.Pattern} (lower case letters, digits and _, starting with a letter)");
            var type = registry.Find(node.Type);
            if (type is null)
            {
                a.Fault(id, null, null, $"node '{id}': unknown type '{node.Type}'; the types are {string.Join(", ", registry.Names)}");
                continue;
            }
            var values = new Dictionary<string, ParamValue>(node.Params, StringComparer.Ordinal);
            foreach (var spec in type.Parameters)
                if (exposed.DrivenBy.ContainsKey((id, spec.Name)))
                {
                    values.Remove(spec.Name);
                    if (exposed.Values.TryGetValue((id, spec.Name), out var drivenValue)) values[spec.Name] = drivenValue;
                }
            var faultsBeforeParameters = a.Faults.Count;
            foreach (var (name, value) in node.Params)
            {
                if (exposed.DrivenBy.ContainsKey((id, name))) continue;
                var spec = type.Parameter(name);
                if (spec is null)
                    a.Fault(id, null, name, $"node '{id}' parameter '{name}': {type.Name} has no such parameter; its parameters are {List(type.Parameters.Select(p => p.Name))}");
                else if (spec.Check(value) is { } wrong)
                    a.Fault(id, null, name, $"node '{id}' parameter '{name}' {wrong}");
            }
            PngImage? image = null;
            if (type is ImageNode)
                image = isExpanded ? a.Images.GetValueOrDefault(id).Image : ReadImage(a, id, graph, node, budget);
            FontFace? font = null;
            if (type is TextNode)
                font = isExpanded ? a.Fonts.GetValueOrDefault(id).Face : ReadFont(a, id, graph, node, budget);
            var resolved = new ResolvedNode(id, type, new NodeParameters(type, values) { Image = image }, values);
            if (a.Faults.Count == faultsBeforeParameters)
                foreach (var (parameter, message) in type.CheckParameters(resolved.Parameters))
                    a.Fault(id, null, parameter, parameter is null ? $"node '{id}': {message}" : $"node '{id}' parameter '{parameter}': {message}");
            if (font is not null && a.Faults.Count == faultsBeforeParameters)
            {
                var plan = resolved.Parameters.TextPlan = ((TextNode)type).Plan(resolved.Parameters, font, Path.GetFileName(a.Fonts[id].File!));
                foreach (var message in TextNode.LineFaults(plan))
                    a.Fault(id, null, "text", $"node '{id}' parameter 'text': {message}");
                foreach (var message in TextNode.Notes(plan, resolved.Parameters.Text("text")))
                    a.Notes.Add(new GraphNote(id, "text", $"nodes['{id}'].params['text']: {message}"));
            }
            if (type is InputNode && !isExpanded) InputFaults(a, id, node, resolved.Parameters);
            resolved.Connected.UnionWith(node.Inputs.Keys);
            var faultsBefore = a.Faults.Count;
            var sourceOfUnknownType = false;
            foreach (var (port, source) in node.Inputs)
            {
                if (type.Input(port) is null)
                {
                    a.Fault(id, port, null, $"node '{id}' input '{port}': {type.Name} has no such input; its inputs are {List(type.Inputs.Select(p => p.Name))}");
                    continue;
                }
                // An expanded node's sources are expanded ids; a source a file gives (this graph's own nodes, and what a
                // graph node's input was given) is a plain one.
                var plain = !isExpanded || wiredHere.Contains(id);
                string from;
                string? fromPort;
                if (!(plain ? GraphNames.TryParseSource(source, out from, out fromPort) : GraphNames.TryParsePathSource(source, out from, out fromPort)))
                {
                    a.Fault(id, port, null, $"node '{id}' input '{port}': '{source}' is not a source; a source is \"<id>\" or \"<id>.<port>\"");
                    continue;
                }
                if (plain && a.Uses.TryGetValue(from, out var use))
                {
                    if (use.Failed) { sourceOfUnknownType = true; continue; } // its own faults say why
                    if (fromPort is null)
                    {
                        if (use.Outputs.Count == 1) fromPort = use.Outputs.Keys.Single();
                        else
                        {
                            a.Fault(id, port, null, $"node '{id}' input '{port}': names '{from}', a graph node using {use.FileName}, which has several outputs, so name one: {List(use.Order.Select(o => from + "." + o))}");
                            continue;
                        }
                    }
                    if (!use.Outputs.TryGetValue(fromPort, out var inner))
                    {
                        a.Fault(id, port, null, $"node '{id}' input '{port}': names '{source}', but {use.FileName} has no output '{fromPort}'; its outputs are {List(use.Order.Select(o => from + "." + o))}");
                        continue;
                    }
                    resolved.Sources[port] = inner;
                    continue;
                }
                if (!nodes.TryGetValue(from, out var target) || (plain && a.Expanded.Contains(from)))
                {
                    a.Fault(id, port, null, $"node '{id}' input '{port}': names '{from}', which is not a node; the nodes are {ids}");
                    continue;
                }
                var targetType = registry.Find(target.Type);
                if (targetType is null) { sourceOfUnknownType = true; continue; } // its own fault says so, and this input is not kind-checked
                if (fromPort is null)
                {
                    if (targetType.Outputs.Count == 1) fromPort = targetType.Outputs[0];
                    else
                    {
                        a.Fault(id, port, null, targetType.Outputs.Count == 0
                            ? $"node '{id}' input '{port}': names '{from}', a node of type {targetType.Name}, which has no output port"
                            : $"node '{id}' input '{port}': names '{from}', which has several output ports, so name one: {List(targetType.Outputs.Select(o => from + "." + o))}");
                        continue;
                    }
                }
                else if (!targetType.Outputs.Contains(fromPort))
                {
                    a.Fault(id, port, null, targetType.Outputs.Count == 0
                        ? $"node '{id}' input '{port}': names '{source}', but '{from}', a node of type {targetType.Name}, has no output port"
                        : $"node '{id}' input '{port}': names '{source}', but '{from}' has no port '{fromPort}'; its output ports are {List(targetType.Outputs)}");
                    continue;
                }
                resolved.Sources[port] = (from, fromPort);
            }
            foreach (var input in type.Inputs.Where(p => p.Required && !node.Inputs.ContainsKey(p.Name)))
                a.Fault(id, input.Name, null, $"node '{id}' input '{input.Name}': {type.Name} needs it connected, and it is not");
            resolved.InputsAtFault = sourceOfUnknownType || a.Faults.Skip(faultsBefore).Any(f => f.Port is not null);
            a.Nodes[id] = resolved;
        }

        Cycles(a);
        Kinds(a);
        Outputs(a, nodes);
        InputNames(a);
        a.Faults.AddRange(exposed.Faults);
        // A fault on what a graph node's input was given is named on the graph node's input (wall's in), not on the
        // nested input node's port.
        for (var i = 0; i < a.Faults.Count; i++)
            if (a.Faults[i] is { Node: { } n, Port: InputNode.ValuePort } f && a.PassThrough.TryGetValue(n, out var at))
            {
                var head = $"node '{n}' input '{InputNode.ValuePort}':";
                var rest = f.Message.StartsWith(head, StringComparison.Ordinal) ? f.Message[head.Length..] : " " + f.Message;
                a.Faults[i] = f with { Node = at.Node, Port = at.Input, Message = $"node '{at.Node}' input '{at.Input}':{rest} ({at.FileName}'s input '{at.Input}')" };
            }
        return a;
    }

    /// <summary>An input node's own faults: no name, a default of the other kind, a file wiring its value port, and no default (which only stops the graph being evaluated on its own).</summary>
    private static void InputFaults(GraphAnalysis a, string id, GraphNode node, NodeParameters parameters)
    {
        if (!node.Params.ContainsKey("name"))
            a.Fault(id, null, "name", $"node '{id}' parameter 'name': an input needs a name, {GraphNames.Pattern}: the input port a graph node using this graph gives it");
        if (InputNode.CheckDefault(parameters) is { } wrong)
            a.Fault(id, null, "default", $"node '{id}' parameter 'default' {wrong}");
        var port = InputNode.PortName(parameters) ?? id;
        if (node.Inputs.ContainsKey(InputNode.ValuePort))
            a.Fault(id, InputNode.ValuePort, null, $"node '{id}' input '{InputNode.ValuePort}': an input node takes nothing in its own file; a graph node using this graph gives it, as its input '{port}'");
        else if (!node.Params.ContainsKey("default"))
            a.Faults.Add(new(id, null, "default", $"node '{id}' parameter 'default': input '{port}' has no default, so the graph cannot be evaluated on its own; give it a default, or use the graph as a graph node that connects '{port}'") { OnItsOwn = true });
    }

    /// <summary>
    /// An image node's PNG (T-240) read and decoded, or a fault on its <c>path</c> naming the file: no path, a file that is
    /// not there or cannot be read, and one <see cref="PngReader"/> does not decode or does not read. A path at fault as a
    /// value has its own fault already.
    /// </summary>
    private static PngImage? ReadImage(GraphAnalysis a, string id, TextureGraph graph, GraphNode node, NodeBudget budget)
    {
        if (!node.Params.TryGetValue("path", out var pathValue))
        {
            a.Fault(id, null, "path", $"node '{id}' parameter 'path': an image node needs path, the .png it reads, relative to this graph's file");
            return null;
        }
        if (ParamSpec.FilePath("path").Check(pathValue) is not null) return null;
        var full = Resolve(graph, pathValue.Text!);
        a.Images[id] = (full, null);
        if (full is null)
        {
            a.Fault(id, null, "path", $"node '{id}' parameter 'path' is {pathValue}, which is not a path");
            return null;
        }
        if (!File.Exists(full))
        {
            a.Fault(id, null, "path", $"node '{id}' parameter 'path': {Missing(full, ".png")}");
            return null;
        }
        var known = budget.Images.GetValueOrDefault(full);
        if (budget.ListOnly || known is not null)
        {
            a.Files.Add(full);
            a.Images[id] = (full, known);
            return known;
        }
        byte[] bytes;
        try
        {
            bytes = File.ReadAllBytes(full);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            a.Fault(id, null, "path", $"node '{id}' parameter 'path': could not read {full}: {e.Message}");
            return null;
        }
        a.Files.Add(full);
        try
        {
            var image = budget.Images[full] = PngReader.Decode(bytes);
            a.Images[id] = (full, image);
            return image;
        }
        catch (PngReadException e)
        {
            a.Fault(id, null, "path", $"node '{id}' parameter 'path': {full} is not a PNG patina reads: {e.Message}");
            return null;
        }
    }

    /// <summary>
    /// A text node's font (T-388) read and parsed, or a fault on its <c>font</c> naming the file: no font, a file that is
    /// not there or cannot be read, and one <see cref="FontFace"/> refuses (a collection, not a font). A font at fault as a
    /// value has its own fault already.
    /// </summary>
    private static FontFace? ReadFont(GraphAnalysis a, string id, TextureGraph graph, GraphNode node, NodeBudget budget)
    {
        if (!node.Params.TryGetValue("font", out var fontValue))
        {
            a.Fault(id, null, "font", $"node '{id}' parameter 'font': a text node needs font, the .ttf or .otf it draws in, relative to this graph's file; there is no default font");
            return null;
        }
        if (ParamSpec.FilePath("font").Check(fontValue) is not null) return null;
        var full = Resolve(graph, fontValue.Text!);
        a.Fonts[id] = (full, null);
        if (full is null)
        {
            a.Fault(id, null, "font", $"node '{id}' parameter 'font' is {fontValue}, which is not a path");
            return null;
        }
        if (!File.Exists(full))
        {
            var extension = Path.GetExtension(full);
            a.Fault(id, null, "font", $"node '{id}' parameter 'font': {Missing(full, extension.Length > 0 ? extension : ".ttf")}");
            return null;
        }
        var known = budget.Fonts.GetValueOrDefault(full);
        if (budget.ListOnly || known is not null)
        {
            a.Files.Add(full);
            a.Fonts[id] = (full, known);
            return known;
        }
        byte[] bytes;
        try
        {
            bytes = File.ReadAllBytes(full);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            a.Fault(id, null, "font", $"node '{id}' parameter 'font': could not read {full}: {e.Message}");
            return null;
        }
        a.Files.Add(full);
        try
        {
            var face = budget.Fonts[full] = FontFace.Load(bytes);
            a.Fonts[id] = (full, face);
            return face;
        }
        catch (FontException e)
        {
            a.Fault(id, null, "font", $"node '{id}' parameter 'font': {full} is not a font patina reads: {e.Message}");
            return null;
        }
    }

    /// <summary>Two input nodes of one name.</summary>
    private static void InputNames(GraphAnalysis a)
    {
        var byName = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var node in a.Nodes.Values.Where(n => n.Type is InputNode && !a.Expanded.Contains(n.Id)).OrderBy(n => n.Id, StringComparer.Ordinal))
            if (InputNode.PortName(node.Parameters) is { } name && !byName.TryAdd(name, node.Id))
                a.Fault(node.Id, null, "name", $"node '{node.Id}' parameter 'name': {name} is already the name of input '{byName[name]}'; a graph has one input per name");
    }

    /// <summary>
    /// One graph node expanded: its file resolved and read, the values set on it checked against the nested graph's
    /// parameters and set through <see cref="GraphParameters.WithOverrides"/>, the nested graph analysed with the chain of
    /// files above it, and its nodes added to <paramref name="nodes"/> as <c>&lt;id&gt;/&lt;nested id&gt;</c> with their
    /// sources resolved and driven parameters set. Faults go to <paramref name="faults"/>; a use with any is
    /// <see cref="GraphUse.Failed"/>, and nothing of it is added.
    /// </summary>
    private static GraphUse Expand(string id, GraphNode node, TextureGraph graph, NodeRegistry registry, IReadOnlyList<string> chain, int depth, NodeBudget budget,
        List<GraphFault> faults, SortedDictionary<string, GraphNode> nodes, GraphAnalysis a, HashSet<string> wiredHere, ParameterAnalysis exposed)
    {
        var use = new GraphUse(id);
        void Fault(string? port, string? parameter, string message) => faults.Add(new(id, port, parameter, message));
        if (!GraphNames.IsValid(id))
            Fault(null, null, $"node '{id}': an id is {GraphNames.Pattern} (lower case letters, digits and _, starting with a letter)");
        if (ReadNested(id, node, "path", "a graph node needs path", graph, chain, depth, Fault, a, use) is not { } nested) return use;
        var full = use.File!;
        var fileName = use.FileName;

        // The values set on the node: the nested graph's exposed parameters by name, each checked alone so every one at fault is named.
        // A value an outer parameter drives ("wall.mortar") is that parameter's, already checked against this range by
        // GraphParameters (its own value in the node is ignored); one at fault leaves the nested graph's own value.
        var overrides = node.Params.Where(p => p.Key != "path" && !exposed.DrivenBy.ContainsKey((id, p.Key))).ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);
        foreach (var (name, value) in overrides.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            var where = $"nodes['{id}'].params['{name}']";
            if (!nested.Parameters.ContainsKey(name))
            {
                Fault(null, name, $"{where}: {fileName} has no such parameter; its parameters are {(nested.Parameters.Count == 0 ? "none" : string.Join(", ", nested.Parameters.Keys))}");
                continue;
            }
            var one = GraphParameters.WithOverrides(nested, new Dictionary<string, ParamValue> { [name] = value }, registry, chain: [.. chain, full], budget: budget);
            if (one.Error is { } error)
            {
                var head = GraphParameters.Where(name) + ": ";
                Fault(null, name, $"{where}: {(error.StartsWith(head, StringComparison.Ordinal) ? error[head.Length..] : error)} ({fileName}, parameter '{name}')");
            }
        }
        if (faults.Count > 0) return use;
        foreach (var ((driven, name), value) in exposed.Values)
            if (driven == id) overrides[name] = value;
        var set = GraphParameters.WithOverrides(nested, overrides, registry, chain: [.. chain, full], budget: budget).Graph!;

        if (budget.Taken + set.Nodes.Count > MaxNodes)
        {
            Fault(null, "path", $"node '{id}' parameter 'path': uses {fileName}, which takes the nodes validated past {MaxNodes} (the graph's own and each nested file's each time it is used, all levels down)");
            return use;
        }
        budget.Taken += set.Nodes.Count;
        var inner = Analyse(set, registry, [.. chain, full], depth + 1, budget);
        use.Files.AddRange(inner.Files);
        a.Files.AddRange(inner.Files);
        use.Parameters = GraphParameters.Analyse(set, registry, [.. chain, full], budget).Exposed;
        foreach (var f in inner.Faults.Where(f => !f.OnItsOwn))
        {
            var path = f.Node is null ? id : $"{id}/{f.Node}";
            var message = NestedMessage(id, f);
            faults.Add(f with { Node = path, Message = f.File is null ? $"{message} ({fileName})" : message, File = f.File ?? full });
        }

        // The nested graph's ports: its own input nodes (not those of graphs it uses) and its outputs.
        var inputs = inner.Nodes.Values.Where(n => n.Type is InputNode && !inner.Expanded.Contains(n.Id) && InputNode.PortName(n.Parameters) is not null)
            .GroupBy(n => InputNode.PortName(n.Parameters)!, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        use.Inputs = [.. inputs.OrderBy(i => i.Key, StringComparer.Ordinal).Select(i => new NestedGraphInput(i.Key, InputNode.KindOf(i.Value.Parameters), i.Value.Parameters.Has("default")))];
        use.Order = [.. OutputRoles.Order(inner.Outputs.Keys)];
        if (faults.Count > 0) return use;
        foreach (var (port, _) in node.Inputs.Where(p => !inputs.ContainsKey(p.Key)))
            Fault(port, null, $"node '{id}' input '{port}': {fileName} has no such input; its inputs are {List(use.Inputs.Select(i => $"{i.Name} ({PortKinds.Name(i.Kind)})"))}");
        foreach (var input in use.Inputs.Where(i => !i.HasDefault && !node.Inputs.ContainsKey(i.Name)))
            Fault(input.Name, null, $"node '{id}' input '{input.Name}': {fileName}'s input '{input.Name}' has no default, so a graph node using it must connect it, and it is not");
        if (faults.Count > 0) return use;

        // An atlas resolves into nodes with a plan validation made (T-400), which inline expansion cannot carry.
        if (inner.Nodes.Values.FirstOrDefault(n => n.Type is AtlasNode) is { } atlasInside)
        {
            Fault(null, "path", $"node '{id}' parameter 'path': {fileName} has an atlas node ('{atlasInside.Id.Split('/')[0]}'), and a graph with an atlas cannot be used as a graph node; use it as a material's graph, or as an atlas's graph");
            return use;
        }

        // An outer graph node with an id this expansion makes ("g/c" a graph node beside "g", RV-77) has no node of its own to
        // stand in the nested node's place, so what named that node would name nothing: the use is left unexpanded, as a use
        // at fault is, and the outer node's id fault is the one said.
        if (inner.Flat().Any(n => graph.Nodes.TryGetValue($"{id}/{n.Id}", out var outer) && registry.Find(outer.Type) is NestedGraphNode)) return use;
        foreach (var (nestedId, flat) in inner.Flat())
        {
            var newId = $"{id}/{nestedId}";
            if (graph.Nodes.ContainsKey(newId)) continue; // the graph's own node of that id is kept, and faulted for its id
            var flatInputs = flat.Inputs.Select(p => KeyValuePair.Create(p.Key, $"{id}/{p.Value}")).ToList();
            if (inner.Nodes[nestedId].Type is InputNode && !inner.Expanded.Contains(nestedId)
                && InputNode.PortName(inner.Nodes[nestedId].Parameters) is { } name && node.Inputs.TryGetValue(name, out var given))
            {
                flatInputs.Add(KeyValuePair.Create(InputNode.ValuePort, given));
                wiredHere.Add(newId);
                a.PassThrough[newId] = (id, name, fileName);
            }
            nodes[newId] = flat with { Inputs = ImmutableSortedDictionary.CreateRange(StringComparer.Ordinal, flatInputs) };
            a.Expanded.Add(newId);
        }
        foreach (var output in use.Order)
        {
            var (from, port) = inner.Nodes[inner.Outputs[output]].Sources["in"];
            use.Outputs[output] = ($"{id}/{from}", port);
        }
        foreach (var (nestedId, image) in inner.Images) a.Images[$"{id}/{nestedId}"] = image;
        foreach (var (nestedId, font) in inner.Fonts) a.Fonts[$"{id}/{nestedId}"] = font;
        use.Failed = false;
        return use;
    }


    /// <summary>
    /// An <c>atlas</c> node (T-400): its nested graph read once, then analysed once per entry with that entry's parameters; with no
    /// fault, one node of <see cref="AtlasNode"/> stands in for each of the nested graph's outputs, id <c>&lt;node&gt;/&lt;output&gt;</c>,
    /// and the use maps each output to it, so a source names <c>keys.base_colour</c> as a graph node's. Every fault is on the atlas
    /// node, a nested one prefixed by its entry, <c>entries['F1']: </c>; a nested note is the atlas node's, prefixed the same way.
    /// </summary>
    private static GraphUse Atlas(string id, GraphNode node, AtlasNode type, TextureGraph graph, NodeRegistry registry, IReadOnlyList<string> chain,
        int depth, NodeBudget budget, List<GraphFault> faults, GraphAnalysis a, ParameterAnalysis exposed)
    {
        var use = new GraphUse(id);
        void Fault(string? port, string? parameter, string message) => faults.Add(new(id, port, parameter, message));
        if (!GraphNames.IsValid(id))
            Fault(null, null, $"node '{id}': an id is {GraphNames.Pattern} (lower case letters, digits and _, starting with a letter)");
        var values = new Dictionary<string, ParamValue>(node.Params, StringComparer.Ordinal);
        foreach (var ((driven, name), value) in exposed.Values)
            if (driven == id) values[name] = value;
        foreach (var (name, value) in values.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            if (exposed.DrivenBy.ContainsKey((id, name))) continue;
            if (type.Parameter(name) is not { } spec)
                Fault(null, name, $"node '{id}' parameter '{name}': atlas has no such parameter; its parameters are {List(type.Parameters.Select(p => p.Name))}");
            else if (name != "graph" && spec.Check(value) is { } wrong)
                Fault(null, name, $"node '{id}' parameter '{name}' {wrong}");
        }
        if (!values.TryGetValue("entries", out var entriesValue))
            Fault(null, "entries", $"node '{id}' parameter 'entries': an atlas needs entries, [{{\"name\": \"A\", \"parameters\": {{...}}}}, ...], one cell each");
        if (faults.Count > 0) return use;
        var given = new NodeParameters(type, values);
        var entries = entriesValue!.Entries;
        var laid = AtlasLayout.Create(given.Has("size") ? given.Int("size") : graph.Size, given.Int("cell"), given.Int("padding"), [.. entries.Select(e => e.Name)], id);
        faults.AddRange(laid.Faults);
        if (ReadNested(id, node, "graph", "an atlas needs graph", graph, chain, depth, Fault, a, use) is not { } nested || faults.Count > 0) return use;
        var full = use.File!;
        var fileName = use.FileName;
        if (budget.Taken + nested.Nodes.Count > MaxNodes)
        {
            Fault(null, "graph", $"node '{id}' parameter 'graph': uses {fileName}, which takes the nodes validated past {MaxNodes} (the graph's own and each nested file's each time it is used, all levels down)");
            return use;
        }

        // Each entry is the same graph with other values, so it is charged once against the budget: the entries after the
        // first cost what the first did, and 1,024 of them never take a small graph past MaxNodes.
        budget.Taken += nested.Nodes.Count;
        var charged = -1;
        var analysed = new List<(string Name, TextureGraph Graph, GraphAnalysis Analysis)>();
        foreach (var entry in entries)
        {
            var at = $"node '{id}' parameter 'entries': entries['{entry.Name}']";
            var before = faults.Count;
            foreach (var (name, value) in entry.Parameters)
                if (GraphParameters.WithOverrides(nested, new Dictionary<string, ParamValue> { [name] = value }, registry, [.. chain, full], budget).Error is { } error)
                    Fault(null, "entries", $"{at}: {error} ({fileName})");
            if (faults.Count > before) continue;
            var set = GraphParameters.WithOverrides(nested, entry.Parameters, registry, [.. chain, full], budget).Graph!;
            var inner = Analyse(set, registry, [.. chain, full], depth + 1, budget);
            if (charged < 0) charged = budget.Taken; else budget.Taken = charged;
            foreach (var file in inner.Files)
                if (!a.Files.Contains(file, StringComparer.OrdinalIgnoreCase)) { a.Files.Add(file); use.Files.Add(file); }
            foreach (var f in inner.Faults)
                faults.Add(new(id, null, "entries", $"{at}: {f.Message}{(f.File is null ? $" ({fileName})" : "")}") { File = f.File ?? full });
            foreach (var n in inner.Notes)
                a.Notes.Add(new GraphNote(id, "entries", $"nodes['{id}'].params['entries']: entries['{entry.Name}']: {n.Message}"));
            if (analysed.Count == 0)
            {
                // What the graph is does not change with an entry's values, so the first entry's analysis says it.
                if (inner.Nodes.Values.Where(n => n.Type is InputNode && !inner.Expanded.Contains(n.Id)).Select(n => n.Id).ToList() is { Count: > 0 } inputs)
                {
                    Fault(null, "graph", $"node '{id}' parameter 'graph': {fileName} has input nodes ({string.Join(", ", inputs)}); an atlas's graph takes no inputs, so give it parameters instead");
                    return use;
                }
                if (inner.Nodes.Values.FirstOrDefault(n => NodeRegistry.BuiltIn.Find(n.Type.Name) is null) is { } foreign)
                {
                    Fault(null, "graph", $"node '{id}' parameter 'graph': {fileName} has node '{foreign.Id}' of type {foreign.Type.Name}, which is not one of patina's own types (a mesh node reads the mesh); an atlas's graph may not read the mesh");
                    return use;
                }
            }
            analysed.Add((entry.Name, set, inner));
        }
        if (faults.Count > 0) return use;

        var first = analysed[0].Analysis;
        var plan = new AtlasPlan(id, laid.Layout!, analysed);
        use.Order = [.. OutputRoles.Order(first.Outputs.Keys)];
        foreach (var output in use.Order)
        {
            var (from, port) = first.Nodes[first.Outputs[output]].Sources["in"];
            var resolvedId = $"{id}/{output}";
            a.Nodes[resolvedId] = new ResolvedNode(resolvedId, type,
                new NodeParameters(type, values) { Atlas = new AtlasOutput(plan, output, first.Nodes[from].OutputKinds[port]) }, values);
            a.Expanded.Add(resolvedId);
            use.Outputs[output] = (resolvedId, "out");
        }
        use.Failed = false;
        return use;
    }

    /// <summary>
    /// The nested graph a <c>graph</c> node's <c>path</c> or an <c>atlas</c>'s <c>graph</c> names (T-400), read but not validated, its file in
    /// <paramref name="use"/>'s and <paramref name="a"/>'s files; null, with a fault on <paramref name="parameter"/>, when it is not given, not
    /// a path, a cycle, too deep, missing, unreadable or not a graph.
    /// </summary>
    private static TextureGraph? ReadNested(string id, GraphNode node, string parameter, string needs, TextureGraph graph, IReadOnlyList<string> chain,
        int depth, Action<string?, string?, string> Fault, GraphAnalysis a, GraphUse use)
    {
        if (!node.Params.TryGetValue(parameter, out var pathValue))
        {
            Fault(null, parameter, $"node '{id}' parameter '{parameter}': {needs}, the .texgraph it uses, relative to this graph's file");
            return null;
        }
        var spec = ParamSpec.FilePath(parameter);
        var full = spec.Check(pathValue) is null ? ResolvePath(graph, pathValue.Text!) : null;
        if (full is null)
        {
            Fault(null, parameter, $"node '{id}' parameter '{parameter}' {spec.Check(pathValue) ?? $"is {pathValue}, which is not a path"}");
            return null;
        }
        use.File = full;
        var fileName = use.FileName;
        var at = chain.ToList().FindIndex(f => string.Equals(f, full, StringComparison.OrdinalIgnoreCase));
        if (at >= 0)
        {
            Fault(null, parameter, $"node '{id}' parameter '{parameter}': uses {fileName}, a cycle through files: {string.Join(" -> ", chain.Skip(at).Append(full).Select(Path.GetFileName))} (each file uses the next as a node)");
            return null;
        }
        if (depth >= MaxDepth)
        {
            Fault(null, parameter, $"node '{id}' parameter '{parameter}': uses {fileName}, nesting deeper than {MaxDepth} files ({string.Join(" -> ", chain.Append(full).Select(Path.GetFileName))})");
            return null;
        }
        if (!File.Exists(full))
        {
            Fault(null, parameter, $"node '{id}' parameter '{parameter}': {Missing(full, TexGraphFile.Extension)}");
            return null;
        }
        string text;
        try
        {
            text = File.ReadAllText(full);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Fault(null, parameter, $"node '{id}' parameter '{parameter}': could not read {full}: {e.Message}");
            return null;
        }
        a.Files.Add(full);
        use.Files.Add(full);
        var read = TexGraphFile.Parse(text, null, Path.GetDirectoryName(full));
        if (read.Graph is null)
        {
            Fault(null, parameter, $"node '{id}' parameter '{parameter}': {full} is not a graph patina reads: {read.Error}");
            return null;
        }
        return read.Graph;
    }

    /// <summary>
    /// A nested graph's fault named from the level above, in the form the graph node's own faults take (the person's
    /// ruling, 2026-11-20): <c>node 'layout' parameter 'gap' is ...</c> becomes <c>nodes['wall/layout'].params['gap']: is ...</c>,
    /// an input <c>nodes['wall/x'].inputs['in']: ...</c>, a node <c>nodes['wall/x']: ...</c>, and one already in this form
    /// (from a level further down) gains the prefix; a fault on no node (a nested parameter's) is put under the graph node.
    /// </summary>
    private static string NestedMessage(string id, GraphFault f)
    {
        if (f.Node is null) return $"nodes['{id}']: {f.Message}";
        var path = $"{id}/{f.Node}";
        var m = f.Message;
        string Rest(string head) => m[head.Length..].TrimStart(':', ' ');
        if (f.Parameter is { } p && m.StartsWith($"node '{f.Node}' parameter '{p}'", StringComparison.Ordinal))
            return $"nodes['{path}'].params['{p}']: {Rest($"node '{f.Node}' parameter '{p}'")}";
        if (f.Port is { } q && m.StartsWith($"node '{f.Node}' input '{q}'", StringComparison.Ordinal))
            return $"nodes['{path}'].inputs['{q}']: {Rest($"node '{f.Node}' input '{q}'")}";
        if (m.StartsWith($"node '{f.Node}'", StringComparison.Ordinal))
            return $"nodes['{path}']: {Rest($"node '{f.Node}'")}";
        if (m.StartsWith("nodes['", StringComparison.Ordinal))
            return "nodes['" + id + "/" + m["nodes['".Length..];
        return $"nodes['{path}']: {m}";
    }

    /// <summary>
    /// What a <c>graph</c> node's parameters are, for an outer parameter driving one (<c>"wall.mortar"</c>): the nested
    /// file's name, its parameters, and those not at fault with their ranges. Null when the file cannot be read, is in
    /// <paramref name="chain"/> or is too deep; the graph node's own faults say why.
    /// </summary>
    internal static NestedParameterSet? NestedParameters(TextureGraph graph, GraphNode node, NodeRegistry registry, IReadOnlyList<string> chain, NodeBudget budget)
    {
        if (chain.Count >= MaxDepth || !node.Params.TryGetValue("path", out var pathValue) || ParamSpec.FilePath("path").Check(pathValue) is not null) return null;
        if (ResolvePath(graph, pathValue.Text!) is not { } full || chain.Contains(full, StringComparer.OrdinalIgnoreCase)) return null;
        // Read once a validation for each chain (RV-77): a file driven many times at each level would otherwise be read
        // and analysed again for each drive, all levels down, which is exponential however few nodes it expands to.
        var key = string.Join("|", chain.Append(full));
        if (budget.Read.TryGetValue(key, out var known)) return known;
        var set = Read(full);
        if (set is { OverBudget: false }) budget.Read[key] = set;
        else if (set is null) budget.Read[key] = null;
        return set;

        NestedParameterSet? Read(string full)
        {
            if (!File.Exists(full)) return null;
            string text;
            try
            {
                text = File.ReadAllText(full);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                return null;
            }
            if (TexGraphFile.Parse(text, null, Path.GetDirectoryName(full)).Graph is not { } nested) return null;
            var name = Path.GetFileName(full);
            var cost = Math.Max(1, nested.Nodes.Count);
            if (budget.Taken + cost > MaxNodes) return new(name, [.. nested.Parameters.Keys], new Dictionary<string, ExposedParameter>(), OverBudget: true);
            budget.Taken += cost;
            return new(name, [.. nested.Parameters.Keys], GraphParameters.Analyse(nested, registry, [.. chain, full], budget).Exposed);
        }
    }

    /// <summary>A missing nested file, as open's missing file (and carve's missing texture, T-81) gives it: the path and the files of <paramref name="extension"/> in its folder.</summary>
    private static string Missing(string full, string extension)
    {
        const int limit = 20;
        var where = Path.GetDirectoryName(full)!;
        var head = $"no file at {full}; ";
        if (!Directory.Exists(where)) return head + $"the folder {where} does not exist";
        List<string> names;
        try
        {
            names = [.. Directory.GetFiles(where, "*" + extension).Select(f => Path.GetFileName(f)!).Order(StringComparer.Ordinal)];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return head + $"the folder {where} could not be listed: {e.Message}";
        }
        if (names.Count == 0) return head + $"there are no {extension} files in {where}";
        var shown = string.Join(", ", names.Take(limit)) + (names.Count > limit ? $" and {names.Count - limit} more" : "");
        return head + $"the {extension} files in {where} ({names.Count}) are: {shown}";
    }

    private static void Cycles(GraphAnalysis a)
    {
        // Tarjan's strongly connected components over node -> source edges.
        var index = new Dictionary<string, int>();
        var low = new Dictionary<string, int>();
        var stack = new Stack<string>();
        var onStack = new HashSet<string>();
        var components = new List<List<string>>();

        void Visit(string v)
        {
            index[v] = low[v] = index.Count;
            stack.Push(v); onStack.Add(v);
            foreach (var (w, _) in a.Nodes[v].Sources.Values)
            {
                if (!a.Nodes.ContainsKey(w)) continue;
                if (!index.ContainsKey(w)) { Visit(w); low[v] = Math.Min(low[v], low[w]); }
                else if (onStack.Contains(w)) low[v] = Math.Min(low[v], index[w]);
            }
            if (low[v] != index[v]) return;
            var component = new List<string>();
            string x;
            do { x = stack.Pop(); onStack.Remove(x); component.Add(x); } while (x != v);
            components.Add(component);
        }

        foreach (var id in a.Nodes.Keys.Order(StringComparer.Ordinal))
            if (!index.ContainsKey(id)) Visit(id);

        foreach (var component in components)
        {
            var members = component.ToHashSet();
            var start = component.Min(StringComparer.Ordinal)!;
            if (component.Count == 1 && !a.Nodes[start].Sources.Values.Any(s => s.Node == start)) continue;
            a.Cyclic.UnionWith(members);
            // The shortest way round from start back to start, inputs in port order.
            var previous = new Dictionary<string, (string Node, string Port)>();
            var queue = new Queue<string>([start]);
            var found = false;
            while (queue.Count > 0 && !found)
            {
                var v = queue.Dequeue();
                foreach (var (port, (w, _)) in a.Nodes[v].Sources.OrderBy(p => p.Key, StringComparer.Ordinal))
                {
                    if (!members.Contains(w)) continue;
                    if (w == start) { previous[start] = (v, port); found = true; break; }
                    if (previous.ContainsKey(w)) continue;
                    previous[w] = (v, port);
                    queue.Enqueue(w);
                }
            }
            // Walk back from start: start, the node taking start, ..., start again; then read it forwards.
            var path = new List<string> { start };
            string firstPort;
            for (var at = previous[start]; ; at = previous[at.Node])
            {
                path.Add(at.Node);
                if (at.Node == start) { firstPort = at.Port; break; }
            }
            path.Reverse();
            var forwards = path;
            a.Fault(start, firstPort, null, $"node '{start}' input '{firstPort}': is on a cycle, {string.Join(" -> ", forwards)} (each node takes the next as an input)");
        }
    }

    private static void Kinds(GraphAnalysis a)
    {
        var done = new HashSet<string>();

        void Visit(string id)
        {
            if (!done.Add(id)) return;
            var node = a.Nodes[id];
            foreach (var (source, _) in node.Sources.Values)
                if (a.Nodes.ContainsKey(source) && !a.Cyclic.Contains(source)) Visit(source);
            var cyclic = a.Cyclic.Contains(id);

            // What each input carries where its source's kind is known; an input that is at fault, or whose source's kind
            // is not known, could carry either, so every way it could go is tried and only what holds for all of them is said.
            // A node on a cycle is checked the same way: an input from the cycle is unknown, so only what its inputs from off
            // the cycle settle is said, and its own outputs are given no kind (the cycle's inputs would decide them).
            var inputs = new Dictionary<string, PortKind>();
            var unknown = new List<string>();
            foreach (var input in node.Type.Inputs)
            {
                // A source may name no resolved node: a use's output resolving to an outer node of an id the expansion also
                // makes, faulted and left out for its type (RV-78). Its kind is not known, as an input at fault's is not.
                if (node.Sources.TryGetValue(input.Name, out var from) && !a.Cyclic.Contains(from.Node)
                    && a.Nodes.TryGetValue(from.Node, out var giver) && giver.OutputKinds.TryGetValue(from.Port, out var gives))
                    inputs[input.Name] = gives;
                else if (node.Connected.Contains(input.Name) || input.Required)
                    unknown.Add(input.Name);
            }
            foreach (var (port, gives) in inputs)
            {
                var takes = node.Type.Input(port)!.Kind;
                if (takes != PortKind.Any && takes != gives)
                    a.Fault(id, port, null, $"node '{id}' input '{port}': takes {PortKinds.Name(takes)}, but '{node.Sources[port].Node}' gives {PortKinds.Name(gives)}");
            }

            var ways = Ways(inputs, unknown);
            List<(string Port, string Message)>? always = null;
            foreach (var way in ways)
            {
                var found = node.Type.CheckInputKinds(way, node.Parameters).Where(f => inputs.ContainsKey(f.Port)).ToList();
                always = always is null ? found : [.. always.Where(found.Contains)];
            }
            foreach (var (port, message) in always!)
                a.Fault(id, port, null, $"node '{id}' input '{port}': {message}");
            if (cyclic) return;
            foreach (var port in node.Type.Outputs)
            {
                var kinds = ways.Select(way => node.Type.OutputKind(port, way, node.Parameters)).Distinct().ToList();
                if (kinds.Contains(PortKind.Any)) throw new InvalidOperationException($"type '{node.Type.Name}' gives port '{port}' no kind");
                if (kinds.Count == 1) node.OutputKinds[port] = kinds[0];
            }
            if (unknown.Count == 0 && !node.InputsAtFault) a.Order.Add(id);
        }

        foreach (var id in a.Nodes.Keys.Order(StringComparer.Ordinal)) Visit(id);
    }

    /// <summary>The inputs as they are, with each unknown one given each kind it could carry: one way when none is unknown.</summary>
    private static List<Dictionary<string, PortKind>> Ways(Dictionary<string, PortKind> inputs, List<string> unknown)
    {
        var ways = new List<Dictionary<string, PortKind>> { inputs };
        foreach (var port in unknown)
            ways = [.. ways.SelectMany(w => new[] { PortKind.Grey, PortKind.Colour }.Select(k => new Dictionary<string, PortKind>(w) { [port] = k }))];
        return ways;
    }

    private static void Outputs(GraphAnalysis a, IReadOnlyDictionary<string, GraphNode> nodes)
    {
        // Each output's role's name or its own name, to the output's id.
        var byName = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var node in a.Nodes.Values.Where(n => n.Type is OutputNode).OrderBy(n => n.Id, StringComparer.Ordinal))
        {
            // A role or name already at fault is not counted against another output's: no cascade.
            if (a.Faults.Any(f => f.Node == node.Id && f.Parameter is "role" or "name")) continue;
            var given = nodes[node.Id].Params;
            if (given.ContainsKey("role") && given.ContainsKey("name"))
            {
                a.Fault(node.Id, null, "name", $"node '{node.Id}' parameter 'name': an output has a role or a name, not both; drop role to name an extra image, or name to give a role");
                continue;
            }
            if (OutputNode.GivenName(node.Parameters) is { } name)
            {
                if (OutputRoles.TryParse(name, out _))
                    a.Fault(node.Id, null, "name", $"node '{node.Id}' parameter 'name': {name} is a role; give it as role, or name the output something else");
                else if (name == Checks.CheckSet.PackedRole)
                    a.Fault(node.Id, null, "name", $"node '{node.Id}' parameter 'name': {name} is reserved for the packed image export writes as roughness.png (check's role for it); name the output something else");
                else if (byName.TryGetValue(name, out var other))
                    a.Fault(node.Id, null, "name", $"node '{node.Id}' parameter 'name': {name} is already the name of output '{other}'; a graph has one output per name");
                else byName[name] = node.Id;
                continue;
            }
            var role = OutputRoles.Name(OutputNode.Role(node.Parameters));
            if (byName.TryGetValue(role, out var first))
                a.Fault(node.Id, null, "role", $"node '{node.Id}' parameter 'role': {role} is already the role of output '{first}'; a graph has one output per role");
            else byName[role] = node.Id;
        }
        if (byName.TryGetValue(OutputRoles.Name(OutputRole.Metallic), out var metallic) && !byName.ContainsKey(OutputRoles.Name(OutputRole.Roughness)))
            a.Fault(metallic, null, "role", $"node '{metallic}' parameter 'role': metallic is packed with roughness, so the graph needs a roughness output too (glTF's metallic-roughness image, roughness.png: R 255, G roughness, B metallic)");
        if (!a.Nodes.Values.Any(n => n.Type is OutputNode))
            a.Fault(null, null, null, $"the graph has no output: add an output node with a role ({string.Join(", ", OutputRoles.Names)})");
        a.Outputs = byName;
    }

    private static string List(IEnumerable<string> names)
    {
        var list = names.ToList();
        return list.Count == 0 ? "none" : string.Join(", ", list);
    }
}

/// <summary>What validation learns on the way: each node's type, parameters and sources, what each port carries, and an order that puts every node after its inputs.</summary>
internal sealed class GraphAnalysis
{
    public List<GraphFault> Faults { get; } = [];
    public Dictionary<string, ResolvedNode> Nodes { get; } = new(StringComparer.Ordinal);
    public HashSet<string> Cyclic { get; } = new(StringComparer.Ordinal);
    public List<string> Order { get; } = [];
    /// <summary>Each output by its role's name or its own name, to its node's id.</summary>
    public Dictionary<string, string> Outputs { get; set; } = new(StringComparer.Ordinal);

    public void Fault(string? node, string? port, string? parameter, string message) => Faults.Add(new(node, port, parameter, message));

    /// <summary>Each graph node by id (T-140), resolved or failed.</summary>
    public Dictionary<string, GraphUse> Uses { get; } = new(StringComparer.Ordinal);

    /// <summary>The ids expansion made, <c>&lt;node&gt;/&lt;id&gt;</c>.</summary>
    public HashSet<string> Expanded { get; } = new(StringComparer.Ordinal);

    /// <summary>Each nested input node a graph node's input was wired to: the graph node, the input's name, the nested file's name.</summary>
    public Dictionary<string, (string Node, string Input, string FileName)> PassThrough { get; } = new(StringComparer.Ordinal);

    /// <summary>Every nested file read, all levels down, in the order read: graph nodes' files and image nodes' PNGs (T-240).</summary>
    public List<string> Files { get; } = [];

    /// <summary>Each image node (T-240), the graph's own and expanded ones, to the file its path names and the image decoded from it (null at fault).</summary>
    public Dictionary<string, (string? File, PngImage? Image)> Images { get; } = new(StringComparer.Ordinal);

    /// <summary>Each text node's font (T-388), as <see cref="Images"/> holds image nodes' PNGs.</summary>
    public Dictionary<string, (string? File, FontFace? Face)> Fonts { get; } = new(StringComparer.Ordinal);

    /// <summary>The notes (T-388), in node id order.</summary>
    public List<GraphNote> Notes { get; } = [];

    /// <summary>
    /// The graph as plain nodes for a graph using it to take in (T-140): every node but the outputs, its sources resolved
    /// (<c>"id.port"</c>, graph nodes already expanded) and its driven parameters set to their values. Only for a graph with no faults.
    /// </summary>
    public IEnumerable<(string Id, GraphNode Node)> Flat() =>
        Nodes.Values.Where(n => n.Type is not OutputNode).OrderBy(n => n.Id, StringComparer.Ordinal).Select(n => (n.Id, GraphNode.Of(n.Type.Name,
            n.Sources.Select(s => KeyValuePair.Create(s.Key, $"{s.Value.Node}.{s.Value.Port}")),
            n.Values)));
}

/// <summary>A graph node as validation resolved it (T-140).</summary>
internal sealed class GraphUse(string id)
{
    public string Id { get; } = id;
    public string? File { get; set; }
    public string FileName => File is null ? "the file" : Path.GetFileName(File);
    public bool Failed { get; set; } = true;
    public IReadOnlyDictionary<string, ExposedParameter> Parameters { get; set; } = new Dictionary<string, ExposedParameter>();
    public IReadOnlyList<NestedGraphInput> Inputs { get; set; } = [];
    /// <summary>The nested graph's outputs, in sheet order.</summary>
    public IReadOnlyList<string> Order { get; set; } = [];
    /// <summary>Each output to the expanded node and port it comes from; empty for a failed use.</summary>
    public Dictionary<string, (string Node, string Port)> Outputs { get; } = new(StringComparer.Ordinal);
    public List<string> Files { get; } = [];

    public NestedGraphUse Public => new(Id, File, !Failed, Parameters, Inputs, Order, Files);
}

internal sealed class ResolvedNode(string id, NodeType type, NodeParameters parameters, IReadOnlyDictionary<string, ParamValue> values)
{
    /// <summary>The parameter values the node is evaluated with, driven ones set.</summary>
    public IReadOnlyDictionary<string, ParamValue> Values { get; } = values;

    public string Id { get; } = id;
    public NodeType Type { get; } = type;
    public NodeParameters Parameters { get; } = parameters;
    public Dictionary<string, (string Node, string Port)> Sources { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, PortKind> OutputKinds { get; } = new(StringComparer.Ordinal);

    /// <summary>The input ports the graph connects, whether or not their source resolved.</summary>
    public HashSet<string> Connected { get; } = new(StringComparer.Ordinal);

    /// <summary>An input of this node is at fault (a bad port, source or a required one missing) or names a node of unknown type, so the node is not put in the evaluation order.</summary>
    public bool InputsAtFault { get; set; }
}

/// <summary>An <c>image</c> node as validation read it (T-240), for get_graph: the file its path names (null when it is not one), and the image's size (0 by 0 when it was not read).</summary>
public sealed record ImageUse(string Node, string? File, int Width, int Height);

/// <summary>A nested graph's input port (T-140): its name, kind, and whether it has a default (one without must be connected).</summary>
public sealed record NestedGraphInput(string Name, PortKind Kind, bool HasDefault);

/// <summary>
/// A <c>graph</c> node as validation resolved it (T-140), for get_graph: the file it names (null when its path is not one),
/// whether it expanded (false: its faults say why), the nested graph's exposed parameters with the values set on the node,
/// its inputs and its outputs (sheet order), and every nested file read for it, all levels down.
/// </summary>
public sealed record NestedGraphUse(string Node, string? File, bool Expanded, IReadOnlyDictionary<string, ExposedParameter> Parameters,
    IReadOnlyList<NestedGraphInput> Inputs, IReadOnlyList<string> Outputs, IReadOnlyList<string> Files);

/// <summary>A nested graph's parameters as an outer parameter driving its graph node reads them: see <see cref="GraphValidator.NestedParameters"/>.
/// <c>OverBudget</c>: reading it would take the nodes validated past <see cref="GraphValidator.MaxNodes"/>, so it was not analysed.</summary>
internal sealed record NestedParameterSet(string FileName, IReadOnlyList<string> Declared, IReadOnlyDictionary<string, ExposedParameter> Exposed, bool OverBudget = false);

/// <summary>What <see cref="GraphValidator.AtlasFeeding"/> found (T-400): the atlas node and its layout at its own size, or the fault (the others null).</summary>
public sealed record AtlasFeed(string? Node, Imaging.AtlasLayout? Layout, string? Fault);
