using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Carve.Core;
using Carve.Core.Scripts;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using static Carve.Server.MeshToolSupport;

namespace Carve.Server;

/// <summary>
/// run_script (M-34, T-233; M-35, T-246): runs a .carvescript in the script language (D-8, <i>The language</i>) on the current
/// model, all or nothing, as one undo step. Each tool call is the served <see cref="McpServerTool"/> itself, invoked in-process
/// by <see cref="ScriptRun"/>, the interpreter's host; a run_script statement runs its script inside the same run.
/// </summary>
public sealed partial class RunScriptTool(ModelStore store, ToolFolder toolFolder)
{
    /// <summary>
    /// The tools a statement may not be, each with why: everything that pushes no step (T-231's journalling rule), and
    /// undo. Explicit, since a tool's pushing is only known by running it; a test holds it to tools/list.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string> Refused = new Dictionary<string, string>
    {
        ["undo"] = "a script's steps are taken back together, by undo after run_script",
        ["save"] = Nothing, ["save_script"] = Nothing, ["export"] = Nothing, ["bake"] = Nothing, ["render"] = Nothing,
        ["render_glb"] = Nothing, ["select"] = Nothing, ["section"] = Nothing, ["measure"] = Nothing, ["cast_ray"] = Nothing, ["check"] = Nothing, ["help"] = Nothing, ["get_mesh"] = Nothing,
        ["get_parts"] = Nothing, ["get_skeleton"] = Nothing, ["get_weights"] = Nothing, ["get_clips"] = Nothing,
    };

    private const string Nothing = "it changes nothing in the model";

    /// <summary>The fixed face budget of a run (the person's ruling of 2026-11-28): the faces of the meshes the run created.</summary>
    public const int FaceBudget = 250_000;

    /// <summary>How many scripts deep run_script statements nest, the called script counting one.</summary>
    public const int MaxNesting = 8;

    /// <summary>The worked example's script file, LF line ends; a test writes it beside itself and runs it as written.</summary>
    public const string WorkedFile =
        "define_mesh(vertices: [[0, 0, 0], [1, 0, 0], [1, 1, 0], [0, 1, 0]], faces: [[0, 1, 2, 3]])\n" +
        "extrude(faces: [0], distance: 0.5)\n";

    public const string WorkedCall = """{"path":"slab.carvescript"}""";

    public const string WorkedResult = """{"statements":2,"meshes":[{"name":"mesh","vertices":8,"faces":5,"edges":12,"closed":false,"bounds":{"min":[0,0,0],"max":[1,1,0.5]},"warnings":["4 edges belong to only one face: e.g. edges[0-1], edges[0-3], edges[1-2]; select edges where open names them"]}]}""";

    /// <summary>The worked call with params, on the sample staircase; a test runs it as written.</summary>
    public const string StairsCall = """{"path":"samples/stairs.carvescript","params":{"steps":12}}""";

    public const string Text =
        "Runs a .carvescript file on the current model: tool calls as save_script writes them, plus # comments, param, let, for, if and fn (help {\"topic\":\"scripts\"} gives the language). Each tool call is a call of its tool, in order, with the same argument checks and refusals as a call made directly. "
        + "It acts on whatever the model is now, so a script that starts with clear() or open(...) rebuilds the model whole, and one that does not adds to it. "
        + "params (optional) sets the script's params by name; an unknown name, or a value not of its param's type (number, string or bool), is refused before anything runs. "
        + "A relative file argument in a statement resolves against the script's folder (a source's: carve's working directory). "
        + "A statement may be any tool that changes the model, or run_script, nested at most 8 scripts deep, a cycle refused naming the chain; undo, save, save_script, export, bake, render, render_glb, select, section, check, help and the get_ tools are refused, naming the line, before anything runs. "
        + "let r = tool(...) binds r to the tool's result at verbosity full. "
        + "place(part: f(...), name: ...) builds a part function once per call at the origin and places it; a repeat call is an instance_of the first; children are named placement/child. "
        + "The whole run, nested scripts included, has a budget of 1,000,000 steps and 250,000 faces (those of the meshes it created); passing one is a tool error naming it and the line. "
        + "All or nothing: when a statement fails, the result is a tool error naming its line, the tool and the tool's own message, and the model, undo history, save_script's list and the model's version are as before the call. "
        + "A malformed script is a tool error naming its line and column, and nothing runs. "
        + "A run is one undo step (undo answers undone \"run_script\"), and the list of calls gets this run_script call as made, not the statements, so save_script writes it (a clear() or whole-model open in the script starts the list again). "
        + "Takes path (a .carvescript) or source (the script's text, at most 1,000,000 characters), exactly one; then params and verbosity. "
        + "A source call is not recorded: its meshes are hand-made after it, so sending it again needs clear() first; a source statement in a file is recorded under the file. "
        + "Ownership: the model records the meshes each run made, under its script. A statement may change or delete only a mesh this run made or an earlier run of the same script recorded; any other is refused, naming the line and the owner (by hand, or the other script). "
        + "A rerun replaces its script's earlier meshes and removes those it did not make again, leaving the rest alone; a hand edit to one is overwritten, with a warning. detach makes a mesh hand-made. "
        + "Returns statements (the tool calls made, nested ones included) and meshes, each with name, vertices, faces, edges, closed, bounds and warnings, never the geometry ({\"ok\":true} at silent), parts {built, owners, instances, empties} when it placed any, and on a rerun replaced, removed, rebuilt, kept and warnings (lost hand edits). "
        + "Worked example, on an empty model, with slab.carvescript holding:\n"
        + WorkedFile
        + "it returns " + WorkedResult + "\n"
        + "With params, run_script " + StairsCall + " builds the sample staircase with 12 steps, meshes step1 to step12.\n"
        + ExampleMarker + WorkedCall;

    /// <summary>The longest source a call may give, in characters.</summary>
    public const int MaxSource = 1_000_000;

    public static McpServerTool Create()
    {
        var schema = WithVerbosity(PathSchema("The .carvescript file to run, absolute or relative to carve's working directory; give this or source."));
        schema["properties"]!.AsObject()["source"] = new JsonObject
        {
            ["description"] = "The script's text, run as a file's would be with carve's working directory as its folder; give this or path.",
            ["type"] = "string",
        };
        schema["properties"]!.AsObject()["params"] = new JsonObject
        {
            ["description"] = "The script's params by name, each a number, string or bool of its param's type; a param not given keeps its default.",
            ["type"] = "object",
        };
        schema.Remove("required");
        return MeshToolSupport.Create<RunScriptTool>("run_script", Text, schema, "path");
    }

    public CallToolResult Run(RequestContext<CallToolRequestParams> context, JsonElement? path = null, JsonElement? source = null, JsonElement? @params = null, JsonElement? verbosity = null)
    {
        var errors = Arguments(context, path, source, @params, verbosity, out var level, out var text, out var inline, out var parameters);
        if (errors.Count > 0) return Failed("run_script", errors);
        var (script, loadError) = inline is not null ? Inline(inline, toolFolder.Directory) : Load(text!, toolFolder.Directory);
        if (script is null) return Error(loadError!);
        if (!script.Inline && JournalCall.Current is { } call) call.Hash = script.Hash;

        var run = new ScriptRun(store, context.Services!, context.Server, context.JsonRpcRequest);
        var pushed = store.Batch("run_script", () => run.Start(script, parameters), out var problem);
        if (pushed is null)
            return Error(problem! + $"; nothing of {(script.Inline ? "the source" : script.FullPath)} was kept, the model is as before the call");

        var body = new Dictionary<string, object>
        {
            ["statements"] = run.Statements,
            ["meshes"] = Reports(pushed.Model.Meshes, level),
        };
        // T-247: the generated meshes this rerun made again and removed, and those whose hand edits it overwrote.
        if (run.Replaced.Count > 0) body["replaced"] = run.Replaced;
        if (run.Removed.Count > 0) body["removed"] = run.Removed;
        if (run.Lost.Count > 0) body["warnings"] = LostLines(run.Lost, level == Verbosity.Full);
        // T-290: what the place statements did, as counts; each owner's geometry is reported under meshes.
        if (run.Rerun) (body["rebuilt"], body["kept"]) = (Folded(run.Rebuilt, level), Folded(run.Kept, level));
        if (run.Owners + run.Instances + run.Empties > 0) body["parts"] = new { built = run.Builds, owners = run.Owners, instances = run.Instances, empties = run.Empties };
        return Quiet(Ok(body), level);
    }

    /// <summary>T-291: placement names, each once; past three, folded to a count and the first three, unless at full.</summary>
    internal static object Folded(IReadOnlyList<string> names, Verbosity level)
    {
        var once = names.Distinct(StringComparer.Ordinal).ToList();
        return level == Verbosity.Full || once.Count <= MeshWarningGroups.ListedLimit ? once
            : $"{once.Count.ToString(CultureInfo.InvariantCulture)} placements, e.g. {string.Join(", ", once.Take(MeshWarningGroups.Samples).Select(n => $"'{n}'"))}";
    }

    /// <summary>The warning for meshes whose hand edits a rerun overwrote: one line per mesh at full, else folded into one (M-23).</summary>
    public static string[] LostLines(IReadOnlyList<string> lost, bool full) =>
        full ? [.. lost.Select(n => $"hand edits were lost on '{n}': the rerun replaced it")]
        : lost.Count <= MeshWarningGroups.ListedLimit ? [$"hand edits were lost on {string.Join(", ", lost.Select(n => $"'{n}'"))}: the rerun replaced them"]
        : [$"hand edits were lost on {lost.Count.ToString(CultureInfo.InvariantCulture)} meshes, e.g. {string.Join(", ", lost.Take(MeshWarningGroups.Samples).Select(n => $"'{n}'"))}: the rerun replaced them"];

    /// <summary>The run in <paramref name="model"/>'s record for the script at <paramref name="path"/>, or null.</summary>
    internal static GeneratedRun? Recorded(Model model, string path) =>
        model.Generated.FirstOrDefault(r => string.Equals(r.Script, path, StringComparison.OrdinalIgnoreCase));

    /// <summary>A script's params as it ran: each declared param, in order, with the value given or else its default (T-244's record).</summary>
    private static List<GeneratedParam> Merged(ScriptProgram program, IReadOnlyDictionary<string, JsonElement> given) =>
        [.. program.Statements.OfType<ParamStatement>().Select(p => new GeneratedParam(p.Name, given.TryGetValue(p.Name, out var g)
            ? g.ValueKind switch { JsonValueKind.Number => g.GetDouble(), JsonValueKind.String => g.GetString()!, _ => (object)g.GetBoolean() }
            : p.Value switch
            {
                NumberLiteral n => n.Value,
                StringLiteral t => t.Value,
                BoolLiteral b => b.Value,
                _ => throw new InvalidOperationException($"param {p.Name}: not a literal"),
            }))];

    /// <summary>run_script's arguments, read the same for a call and for a run_script statement; the problems, empty when none.</summary>
    private static List<string> Arguments(RequestContext<CallToolRequestParams> context, JsonElement? path, JsonElement? source, JsonElement? @params, JsonElement? verbosity,
        out Verbosity level, out string? text, out string? inline, out Dictionary<string, JsonElement> parameters)
    {
        var errors = UnknownArguments("run_script", context, "path", "source", "params", "verbosity");
        level = ReadVerbosity(verbosity, errors);
        if (Absent(path) == Absent(source))
        {
            errors.Add(Absent(path) ? "path or source: required, one of the two, but both are missing" : "path and source: give one of the two, not both");
            (text, inline) = (null, null);
        }
        else
        {
            text = OptionalString("path", path, errors);
            inline = OptionalString("source", source, errors);
            if (inline?.Length > MaxSource)
                errors.Add($"source: {inline.Length.ToString("N0", CultureInfo.InvariantCulture)} characters, over the limit of {MaxSource.ToString("N0", CultureInfo.InvariantCulture)}; write it to a .carvescript file and give its path");
        }
        parameters = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        if (@params is { ValueKind: not JsonValueKind.Null } given)
        {
            if (given.ValueKind != JsonValueKind.Object) errors.Add($"params: must be an object of param names and values, not {given.GetRawText()}");
            else foreach (var p in given.EnumerateObject()) parameters[p.Name] = p.Value.Clone();
        }
        return errors;
    }

    /// <summary>
    /// A script read and parsed, the SHA-256 of its bytes, and the folder its relative file arguments resolve against (null: carve's
    /// working directory). An inline one (T-305) has no file: its FullPath is <see cref="SourceKey"/>.
    /// </summary>
    internal sealed record Script(string FullPath, ScriptProgram Program, string Hash, string? Folder, bool Inline = false);

    /// <summary>A source's key among a run's scripts and its name in a refusal or a chain: only a call's source has a frame, so one a run.</summary>
    private const string SourceKey = "source";

    /// <summary>A source given in the call, parsed, its folder <paramref name="folder"/>: the script, or the tool error.</summary>
    private static (Script? Script, string? Error) Inline(string source, string? folder)
    {
        var (program, formatError) = ScriptReader.Parse(source);
        if (program is null) return (null, $"run_script: source: {formatError}; nothing ran");
        var hash = Sha256(Encoding.UTF8.GetBytes(source));
        return (new Script(SourceKey, program, hash, folder, Inline: true), null);
    }

    /// <summary>Resolves <paramref name="text"/> against <paramref name="folder"/>, reads and parses it; the script, or the tool error.</summary>
    private static (Script? Script, string? Error) Load(string text, string? folder)
    {
        var target = ToolPaths.Resolve("run_script", text, SaveScriptTool.Extension, out var pathError, folder, verb: "reads");
        if (target is null) return (null, pathError);
        if (!File.Exists(target.FullPath)) return (null, $"run_script: there is no file {target.FullPath}");
        byte[] bytes;
        try { bytes = File.ReadAllBytes(target.FullPath); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return (null, $"run_script: could not read {target.FullPath}: {e.Message}");
        }
        string content;
        using (var reader = new StreamReader(new MemoryStream(bytes), Encoding.UTF8, detectEncodingFromByteOrderMarks: true)) content = reader.ReadToEnd();
        var (program, formatError) = ScriptReader.Parse(content);
        if (program is null) return (null, $"run_script: {target.FullPath}: {formatError}; nothing ran");
        return (new Script(target.FullPath, program, Sha256(bytes), Path.GetDirectoryName(target.FullPath)), null);
    }

    /// <summary>The SHA-256 of <paramref name="bytes"/>, lower-case hex, as the journal keeps a script's.</summary>
    internal static string Sha256(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    /// <summary>The SHA-256 of the script at <paramref name="path"/> now, or null when it is gone or cannot be read (open's out_of_date, save_script's warning).</summary>
    internal static string? Sha256Now(string path)
    {
        try { return File.Exists(path) ? Sha256(File.ReadAllBytes(path)) : null; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    /// <summary>Every tool call a script's statements hold, in order, inside loops, ifs and part bodies (a fn may not call a tool), and whether in a body.</summary>
    private static IEnumerable<(ToolCall Call, bool InBody)> ToolCalls(IEnumerable<SyntaxStatement> statements, bool inBody = false)
    {
        foreach (var s in statements)
            switch (s)
            {
                case ToolStatement t:
                    yield return (t.Call, inBody);
                    break;
                case LetStatement { Value: ToolCall c }:
                    yield return (c, inBody);
                    break;
                case ForStatement f:
                    foreach (var c in ToolCalls(f.Body, inBody))
                        yield return c;
                    break;
                // T-290: a part function's body, wherever it is placed from.
                case PartStatement p:
                    foreach (var c in ToolCalls(p.Body, true))
                        yield return c;
                    break;
                case IfStatement i:
                    // An else-if chain is walked in a loop, as the interpreter runs it, so its length never reaches the stack.
                    for (var arm = i; arm is not null; arm = arm.Else is [IfStatement next] ? next : null)
                        foreach (var c in ToolCalls(arm.Else is [IfStatement] ? arm.Then : arm.Then.Concat(arm.Else), inBody))
                            yield return c;
                    break;
            }
    }

    /// <summary>
    /// One run_script call (for M-35 to build on): the state the interpreter's host keeps across the script and every script it
    /// runs: the served tools, one step counter, the meshes the run created and the tool calls made. Must run inside
    /// <see cref="ModelStore.Batch"/>, which makes it all or nothing.
    /// </summary>
    internal sealed partial class ScriptRun(ModelStore store, IServiceProvider services, McpServer server, JsonRpcRequest request)
    {
        private readonly Dictionary<string, McpServerTool> tools = services.GetServices<McpServerTool>().ToDictionary(t => t.ProtocolTool.Name);
        private readonly ModelStore Store = store;
        private readonly IServiceProvider Services = services;
        private readonly McpServer Server = server;
        private readonly JsonRpcRequest Request = request;
        private readonly ScriptSteps steps = new();
        private readonly HashSet<string> defined = new(StringComparer.Ordinal);
        private Model before = Model.Empty;
        private readonly Dictionary<string, Frame> frames = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// One script's share of a run (T-247), by its full path, a script run twice in one run sharing one: what its own statements
        /// made or changed (Made), its hash and params as last run, the recorded meshes whose hash did not match when it began
        /// (Edited), and whether a clear or whole-model open in it made it a whole-model script.
        /// </summary>
        private sealed class Frame(string path)
        {
            public string Path { get; } = path;
            public string Hash { get; set; } = "";
            public IReadOnlyList<GeneratedParam> Params { get; set; } = [];
            public HashSet<string> Made { get; } = new(StringComparer.Ordinal);
            /// <summary>What its latest run made, Made as it would be had it run once: a script run twice keeps only these (RV-114 W1).</summary>
            public HashSet<string> Pass { get; } = new(StringComparer.Ordinal);
            public HashSet<string> Edited { get; } = new(StringComparer.Ordinal);
            public bool WholeModel { get; set; }
            /// <summary>Given as source (T-305): what it makes is never recorded.</summary>
            public bool Inline { get; init; }
            /// <summary>The scripts that ran this one, at any depth: each may change what this one made (the filter's answer, 2026-11-29).</summary>
            public HashSet<string> Callers { get; } = new(StringComparer.OrdinalIgnoreCase);
            /// <summary>Each made mesh's hash as this script left it, the hash its record keeps.</summary>
            public Dictionary<string, string> Hashes { get; } = new(StringComparer.Ordinal);
            /// <summary>T-290: its latest pass's placements, as its record keeps them; the names it placed in any pass; its latest pass's top-level ones.</summary>
            public List<GeneratedPlacement> Placements { get; } = [];
            public HashSet<string> Parts { get; } = new(StringComparer.Ordinal);
            public HashSet<string> TopLevel { get; } = new(StringComparer.Ordinal);
            /// <summary>T-291: each top-level placement's call key in the record this script's run began with.</summary>
            public Dictionary<string, string> RecordedKeys { get; } = new(StringComparer.Ordinal);
        }

        /// <summary>The meshes a detach statement of this run cut loose (T-247): the run may change them, and detach them again, unrecorded.</summary>
        private readonly HashSet<string> freed = new(StringComparer.Ordinal);

        /// <summary>
        /// The meshes a detach statement cut loose from another script's record (RV-116 F1, F2): the scripts that ran the detaching
        /// one may change them, as a hand edit after it was in the session; the detaching script may not. Each keeps its owner for the refusal.
        /// </summary>
        private readonly Dictionary<string, (string Owner, HashSet<string> Callers)> loose = new(StringComparer.Ordinal);

        /// <summary>The generated meshes the run made again, those it removed, and those whose hand edits it overwrote, in record order.</summary>
        public List<string> Replaced { get; } = [];
        public List<string> Removed { get; } = [];
        public List<string> Lost { get; } = [];

        /// <summary>Tool calls made, a run_script statement and each call of its script counting one each.</summary>
        public int Statements { get; private set; }

        /// <summary>Runs the outermost script; null, or the first failure as <c>line L: ...</c>.</summary>
        public string? Start(Script script, IReadOnlyDictionary<string, JsonElement> parameters)
        {
            before = Store.Current.Model;
            Store.RunMade = () => frames.Values.SelectMany(f => f.Made).Concat(freed).Concat(loose.Keys).Where(n => Store.Current.Model.Find(n) is not null).ToList();
            // A mesh the run placed by name counts, and stays counted through later edits; the store tells every placement, whatever the tool.
            Store.Placed = name => defined.Add(name);
            try { return Run(script, parameters, []) ?? Finish(); }
            finally { Store.RunMade = null; Store.Placed = null; }
        }

        /// <summary>
        /// Ownership (T-247): what a statement of <paramref name="frame"/> did to the meshes, <paramref name="model"/> before and
        /// <paramref name="now"/> after, compared mesh by mesh, never by tool. A changed or removed mesh must be the frame's own:
        /// made by it in this run, or recorded for its path by an earlier run; the refusal, else null.
        /// </summary>
        private string? Own(Frame frame, string tool, Model model, Model now)
        {
            foreach (var m in model.Meshes)
            {
                var after = now.Find(m.Name);
                if (ReferenceEquals(after, m.Mesh)) continue;
                // A mesh this run detached is hand-made but still the run's to change, as a hand edit after the detach was in the session.
                if (freed.Contains(m.Name) || loose.TryGetValue(m.Name, out var cut) && cut.Callers.Contains(frame.Path)) continue;
                // A caller owns what the scripts it ran made: the mesh stays theirs, at their hash, so the change reads as a hand edit
                // and an exported script that edits a generated mesh after its run replays to the same model and record.
                if (frames.Values.Any(f => f != frame && f.Made.Contains(m.Name) && f.Callers.Contains(frame.Path))) continue;
                if (!frame.WholeModel && !frame.Made.Contains(m.Name) && Recorded(model, frame.Path)?.Meshes.Any(g => g.Name == m.Name) != true)
                    return $"{tool}: '{m.Name}' was made by {Owner(model, m.Name)}, not by this script";
                if (after is null) { frame.Made.Remove(m.Name); frame.Pass.Remove(m.Name); } else { frame.Made.Add(m.Name); frame.Pass.Add(m.Name); }
            }
            foreach (var m in now.Meshes) if (model.Find(m.Name) is null) { frame.Made.Add(m.Name); frame.Pass.Add(m.Name); }
            return null;
        }

        /// <summary>Whether <paramref name="frame"/> may change <paramref name="name"/> under the ownership rule, as <see cref="Own"/> reads it.</summary>
        private bool Mine(Frame frame, string name, Model model) => frame.WholeModel || frame.Made.Contains(name) || freed.Contains(name)
            || loose.TryGetValue(name, out var cut) && cut.Callers.Contains(frame.Path)
            || frames.Values.Any(f => f != frame && f.Made.Contains(name) && f.Callers.Contains(frame.Path))
            || Recorded(model, frame.Path)?.Meshes.Any(g => g.Name == name) == true;

        private string Owner(Model model, string name) =>
            loose.TryGetValue(name, out var cut) ? cut.Owner
            : frames.Values.FirstOrDefault(f => f.Made.Contains(name) || f.Parts.Contains(name)) is { } f ? Path.GetFileName(f.Path)
            : model.Generated.FirstOrDefault(r => r.Meshes.Any(g => g.Name == name) || r.Placements.Any(g => g.Name == name)) is { } r ? Path.GetFileName(r.Script)
            : "hand";

        /// <summary>
        /// The end of a good run (T-247), inside its batch: each script's earlier meshes it did not make again are removed, and
        /// its record entry is replaced by this run's, in place; a mesh this run claimed leaves any other entry. The refusal, else null.
        /// </summary>
        private string? Finish()
        {
            var model = Store.Current.Model;
            foreach (var frame in frames.Values)
            {
                // RV-114 W1: a script run twice in one run keeps what its last run made; what only an earlier run of it made goes.
                var dropped = frame.Made.Where(n => !frame.Pass.Contains(n)).ToList();
                frame.Made.ExceptWith(dropped);
                var earlier = Recorded(model, frame.Path);
                // RV-114 F3: a clear or whole-model open emptied the record, so a whole-model rerun reads what it made again from the record it began with.
                var begun = earlier is null && frame.WholeModel ? Recorded(before, frame.Path) : null;
                foreach (var g in (earlier ?? begun)?.Meshes.Where(g => model.Find(g.Name) is not null && (begun is null || frame.Made.Contains(g.Name))) ?? [])
                {
                    (frame.Made.Contains(g.Name) ? Replaced : Removed).Add(g.Name);
                    if (frame.Edited.Contains(g.Name)) Lost.Add(g.Name);
                }
                Removed.AddRange(dropped.Where(n => model.Find(n) is not null && !Removed.Contains(n)));
                // T-290: a placed part with no mesh of its own (an instance or an empty) that this script placed before, in an
                // earlier run or pass, and not again, goes as its meshes do.
                var placedBefore = (earlier ?? begun)?.Placements.Select(p => p.Name).Concat(frame.Parts) ?? frame.Parts;
                Removed.AddRange(placedBefore.Distinct().Where(n => model.Find(n) is null && model.FindPart(n) is not null
                    && frame.Placements.All(p => p.Name != n) && !Removed.Contains(n)).ToList());
            }
            // The person's ruling (2026-11-29): a part still pointing at a mesh the rerun would remove refuses the rerun.
            foreach (var name in Removed)
                if (model.Parts.FirstOrDefault(p => (p.InstanceOf == name || p.Parent == name) && !Removed.Contains(p.Name)) is { } part)
                    return $"the rerun would remove '{name}', which it did not make again, but the part '{part.Name}' points at it; detach '{name}' to keep it, or change the part, and run again";
            model = model.WithoutMeshes(Removed).Reordered(order, materialOrder);
            var claimed = frames.Values.SelectMany(f => f.Made).Where(n => model.Find(n) is not null).ToHashSet(StringComparer.Ordinal);
            GeneratedRun? Entry(Frame frame)
            {
                var made = model.Meshes.Where(m => frame.Made.Contains(m.Name)).Select(m => new GeneratedMesh(m.Name, frame.Hashes[m.Name])).ToList();
                // T-305, the person's ruling (2026-12-03): an inline run is not recorded, so its meshes are hand-made once it ends.
                return made.Count == 0 && frame.Placements.Count == 0 || frame.Inline ? null
                    : new GeneratedRun(frame.Path, frame.Hash, frame.Params, made, frame.Placements.Count > 0 ? [.. frame.Placements] : null);
            }
            var runs = model.Generated.Select(r => frames.TryGetValue(r.Script, out var f) ? Entry(f)
                    : r.Without(claimed.Contains))
                .Concat(frames.Values.Where(f => Recorded(model, f.Path) is null).Select(Entry))
                .OfType<GeneratedRun>().ToList();
            var call = JournalCall.Current;
            JournalCall.Current = null;
            try { Store.Change("run_script", _ => (model.WithGenerated(runs), null), out _); }
            finally { JournalCall.Current = call; }
            return null;
        }

        /// <summary>
        /// The meshes this run created, computed here only (T-247 builds ownership on the same set): those in <paramref name="now"/>
        /// whose names were absent before the run, or that a define_mesh or primitive in it made, replacing one of that name (nested runs included).
        /// </summary>
        public IEnumerable<NamedMesh> Created(Model now) => now.Meshes.Where(m => defined.Contains(m.Name) || before.Find(m.Name) is null);

        /// <summary>
        /// Runs <paramref name="script"/> in its own frame, or for a nested source in <paramref name="caller"/>'s (T-305, the filter's
        /// answer of 2026-12-03): what it makes is its calling script's, as though its text stood in that script.
        /// </summary>
        private string? Run(Script script, IReadOnlyDictionary<string, JsonElement> parameters, IReadOnlyList<string> chain, Frame? caller = null)
        {
            foreach (var (call, inBody) in ToolCalls(script.Program.Statements))
            {
                var line = call.Line.ToString(CultureInfo.InvariantCulture);
                if (Refused.TryGetValue(call.Tool, out var why)) return $"line {line}: {call.Tool} is not a statement a script can run: {why}";
                if (inBody && RefusedInBody.TryGetValue(call.Tool, out why)) return $"line {line}: {call.Tool} is not a statement a part's body can run: {why}";
                if (!tools.ContainsKey(call.Tool)) return $"line {line}: carve has no tool '{call.Tool}'";
            }
            foreach (var part in script.Program.Statements.OfType<PartStatement>())
                if (ToolCalls(part.Body, true).Any(c => c.Call.Tool == "define_material")) defining.Add(part.Name);
            foreach (var part in script.Program.Statements.OfType<PartStatement>().Where(p => Places(p.Body))) parenting.Add(part.Name);
            if (caller is not null)
                return ScriptInterpreter.Run(script.Program, parameters, new Host(this, caller, script.Folder, [.. chain, script.FullPath]), steps).Error?.ToString();
            if (!frames.TryGetValue(script.FullPath, out var frame))
            {
                frames.Add(script.FullPath, frame = new Frame(script.FullPath) { Inline = script.Inline });
                var model = Store.Current.Model;
                foreach (var g in Recorded(model, script.FullPath)?.Meshes ?? [])
                    if (model.Find(g.Name) is not null && CarveFile.MeshHash(model, g.Name) != g.Hash) frame.Edited.Add(g.Name);
                Remember(frame, model);
            }
            else
            {
                frame.Pass.Clear();
                frame.Placements.Clear();
                frame.TopLevel.Clear();
            }
            frame.Callers.UnionWith(chain);
            var host = new Host(this, frame, script.Folder, [.. chain, script.FullPath]);
            var error = ScriptInterpreter.Run(script.Program, parameters, host, steps).Error?.ToString();
            if (error is not null) return error;
            (frame.Hash, frame.Params) = (script.Hash, Merged(script.Program, parameters));
            var now = Store.Current.Model;
            foreach (var name in frame.Made.Where(n => now.Find(n) is not null)) frame.Hashes[name] = CarveFile.MeshHash(now, name);
            return null;
        }

        private static readonly JsonElement Full = JsonSerializer.SerializeToElement("full");
        private static readonly string Faces = FaceBudget.ToString("N0", CultureInfo.InvariantCulture);

        private sealed class Host(ScriptRun run, Frame frame, string? folder, IReadOnlyList<string> chain, Body? body = null) : IScriptHost
        {
            private readonly FolderServices scoped = new(run.Services, new ToolFolder(folder));
            public Frame Frame => frame;
            public string? Folder => folder;
            public IReadOnlyList<string> Chain => chain;
            /// <summary>The part body this host builds, or null for a script's own statements.</summary>
            public Body? Body => body;

            public string? Place(ScriptPlacement placement) => run.Place(this, placement);

            public ScriptToolAnswer Call(ScriptStatement s)
            {
                var arguments = s.Arguments.ToDictionary(a => a.Name, a => JsonSerializer.SerializeToElement(a.Value, Compact));
                var model = run.Store.Current.Model;
                var restarts = run.Store.BatchRestarts;
                if (body is not null && ReadsFile(s.Tool, arguments) is { } read)
                    return ScriptToolAnswer.Fail($"{s.Tool}: {read} is read from a file, which a part's body may not do: a part function does no I/O, so its call key covers all it reads; do it outside the body");
                var answer = s.Tool == "run_script" ? Nested(arguments) : Invoke(s.Tool, arguments);
                if (answer.Error is not null) return answer;
                run.Statements++;
                var now = run.Store.Current.Model;
                // A nested run_script's statements are checked in its own frame. A clear or whole-model open replaces everything:
                // the script is a whole-model one from then on, and records what it makes after that point (T-247).
                // A body's calls change only its scratch model, all its own (T-290); clear, open, run_script and detach are refused in it.
                if (body is null && s.Tool != "run_script")
                {
                    if (run.Store.BatchRestarts != restarts)
                    {
                        foreach (var f in run.frames.Values) { f.Made.Clear(); f.Pass.Clear(); f.Placements.Clear(); f.Parts.Clear(); f.TopLevel.Clear(); }
                        frame.WholeModel = true;
                    }
                    else if (run.Own(frame, s.Tool, model, now) is { } refusal) return ScriptToolAnswer.Fail(refusal);
                    if (run.Store.BatchRestarts != restarts) { run.order.Clear(); run.materialOrder.Clear(); }
                    run.Enter(model, now);
                }
                // A detached mesh this run made is hand-made from here on: no frame records it (detach drops it from earlier runs).
                if (body is null && s.Tool == "detach")
                    foreach (var name in arguments["meshes"].EnumerateArray().Select(e => e.GetString()!))
                    {
                        // RV-114 F2: a mesh another script owns is cut loose but not freed, so the detaching script changing it after is still
                        // refused; RV-116 F1: the scripts that ran it may, so an exported session that edited it by hand after replays.
                        var mine = run.Mine(frame, name, model);
                        if (!mine && !run.loose.ContainsKey(name)) run.loose[name] = (run.Owner(model, name), new(frame.Callers, StringComparer.OrdinalIgnoreCase));
                        // RV-157 P2: its placement goes with it, as detach drops it from an earlier run's record; its instances stay.
                        foreach (var f in run.frames.Values) { f.Made.Remove(name); f.Pass.Remove(name); f.Hashes.Remove(name); f.Placements.RemoveAll(p => p.Name == name); }
                        if (mine) run.freed.Add(name);
                    }
                // Counted: a mesh the run placed by name (ModelStore.Placed) or new to the model; an edit of a mesh the run did not make, as after an open, is not creating it (D-8).
                return run.CountedFaces() > FaceBudget
                    ? ScriptToolAnswer.Fail($"the script passed its budget of {Faces} faces")
                    : answer;
            }

            /// <summary>RV-157 P3: the argument of a statement that reads a file, which a body may not hold (D-8: no I/O), or null.</summary>
            private static string? ReadsFile(string tool, Dictionary<string, JsonElement> arguments) => tool switch
            {
                "define_material" => arguments.FirstOrDefault(a => a.Key.EndsWith("_texture", StringComparison.Ordinal) && a.Value.ValueKind != JsonValueKind.Null).Key,
                "displace" when arguments.TryGetValue("source", out var source) && source.ValueKind == JsonValueKind.Object && source.TryGetProperty("graph", out _) => "source.graph",
                _ => null,
            };

            private RequestContext<CallToolRequestParams> Context(string tool, Dictionary<string, JsonElement> arguments) =>
                new(run.Server, run.Request, new CallToolRequestParams { Name = tool, Arguments = arguments })
                { Services = scoped, MatchedPrimitive = run.tools[tool] };

            private ScriptToolAnswer Invoke(string name, Dictionary<string, JsonElement> arguments)
            {
                var tool = run.tools[name];
                // A named result is the full one (the person's ruling): verbosity changes only what a tool answers, so every
                // call is made at full unless its verbosity is malformed, which the tool then refuses as a direct call would.
                if (tool.ProtocolTool.InputSchema.TryGetProperty("properties", out var properties) && properties.TryGetProperty("verbosity", out _)
                    && (!arguments.TryGetValue("verbosity", out var given) || given.ValueKind == JsonValueKind.String && given.GetString() is "silent" or "summary" or "full"))
                    arguments["verbosity"] = Full;
                CallToolResult result;
                try
                {
                    var pending = tool.InvokeAsync(Context(name, arguments));
                    // The batch holds the store's lock on this thread; every statement tool is synchronous (the async ones, render and render_glb, are refused).
                    if (!pending.IsCompleted) throw new InvalidOperationException($"{name} did not finish synchronously, which a script statement must");
                    result = pending.GetAwaiter().GetResult();
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    return ScriptToolAnswer.Fail($"{name}: {e.Message}");
                }
                var message = string.Join("\n", result.Content.OfType<TextContentBlock>().Select(b => b.Text));
                if (result.IsError == true)
                    return ScriptToolAnswer.Fail(message.StartsWith(name + " ", StringComparison.Ordinal) || message.StartsWith(name + ":", StringComparison.Ordinal) ? message : $"{name}: {message}");
                try
                {
                    using var document = JsonDocument.Parse(message);
                    return ScriptToolAnswer.Ok(document.RootElement.Clone());
                }
                catch (JsonException)
                {
                    return ScriptToolAnswer.Ok(JsonSerializer.SerializeToElement(message));
                }
            }

            // A run_script statement: its script runs inside this run, on its step counter, created meshes and batch.
            private ScriptToolAnswer Nested(Dictionary<string, JsonElement> arguments)
            {
                JsonElement? Get(string key) => arguments.TryGetValue(key, out var v) ? v : null;
                var errors = Arguments(Context("run_script", arguments), Get("path"), Get("source"), Get("params"), Get("verbosity"), out _, out var text, out var inline, out var parameters);
                if (errors.Count > 0) return ScriptToolAnswer.Fail("run_script: " + string.Join("; ", errors));
                // The outer call's journal entry is the only one; the nested path is not its argument, so is not noted as read by it.
                var call = JournalCall.Current;
                JournalCall.Current = null;
                (Script? Script, string? Error) loaded;
                // A nested source has no folder either: its files resolve against carve's working directory, as a call's do.
                try { loaded = inline is not null ? Inline(inline, run.Services.GetRequiredService<ToolFolder>().Directory) : Load(text!, folder); }
                finally { JournalCall.Current = call; }
                if (loaded.Script is not { } script) return ScriptToolAnswer.Fail(loaded.Error!);
                var names = string.Join(" > ", chain.Append(script.FullPath).Select(Path.GetFileName));
                // A source cannot hold itself, so only a file closes a cycle.
                if (!script.Inline && chain.Contains(script.FullPath, StringComparer.OrdinalIgnoreCase))
                    return ScriptToolAnswer.Fail($"run_script: the scripts run in a cycle: {names}");
                if (chain.Count >= MaxNesting)
                    return ScriptToolAnswer.Fail($"run_script: scripts nest at most {MaxNesting} deep, and this is {chain.Count + 1}: {names}");
                var made = run.Statements;
                if (run.Run(script, parameters, chain, script.Inline ? frame : null) is { } problem)
                    return ScriptToolAnswer.Fail($"run_script: {Path.GetFileName(script.FullPath)}: {problem}");
                return ScriptToolAnswer.Ok(JsonSerializer.SerializeToElement(new Dictionary<string, object>
                {
                    ["statements"] = run.Statements - made,
                    ["meshes"] = Reports(run.Store.Current.Model.Meshes, Verbosity.Full),
                }));
            }
        }
    }

    // A value as an MCP client sends it, with the script's spacing and line breaks gone (numbers keep their text), so a statement's call reads as a direct call's.
    private static readonly JsonSerializerOptions Compact = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>The server's services with <see cref="ToolFolder"/> replaced: the one place a statement's file base changes.</summary>
    private sealed class FolderServices(IServiceProvider inner, ToolFolder folder) : IServiceProvider
    {
        public object? GetService(Type serviceType) => serviceType == typeof(ToolFolder) ? folder : inner.GetService(serviceType);
    }
}
