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
public sealed class RunScriptTool(ModelStore store, ToolFolder toolFolder)
{
    /// <summary>
    /// The tools a statement may not be, each with why: everything that pushes no step (T-231's journalling rule), and
    /// undo. Explicit, since a tool's pushing is only known by running it; a test holds it to tools/list.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string> Refused = new Dictionary<string, string>
    {
        ["undo"] = "a script's steps are taken back together, by undo after run_script",
        ["save"] = Nothing, ["save_script"] = Nothing, ["export"] = Nothing, ["bake"] = Nothing, ["render"] = Nothing,
        ["render_glb"] = Nothing, ["select"] = Nothing, ["check"] = Nothing, ["help"] = Nothing, ["get_mesh"] = Nothing,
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
        + "A relative file argument in a statement (open's path, define_target's file, define_material's textures and graphs, displace's graph, run_script's path) is resolved against the script's folder, not carve's working directory. "
        + "A statement may be any tool that changes the model, or run_script, nested at most 8 scripts deep, a cycle refused naming the chain; undo, save, save_script, export, bake, render, render_glb, select, check, help and the get_ tools are refused, naming the line, before anything runs. "
        + "let r = tool(...) binds r to the tool's result at verbosity full. "
        + "The whole run, nested scripts included, has a budget of 1,000,000 steps and 250,000 faces (those of the meshes it created); passing one is a tool error naming it and the line. "
        + "All or nothing: when a statement fails, the result is a tool error naming its line, the tool and the tool's own message, and the model, undo history, the list of calls save_script writes and the model's version are as before the call. "
        + "A malformed script is a tool error naming its line and column, and nothing runs. "
        + "A run is one undo step (undo answers undone \"run_script\"), and the list of calls gets this run_script call with its path and params, not the statements, so save_script writes it (a clear() or whole-model open in the script starts the list again). "
        + "Takes path (required, ending in .carvescript, absolute or relative to carve's working directory), params and verbosity. "
        + "Returns statements (the tool calls made, nested ones included) and meshes, each with name, vertices, faces, edges, closed, bounds and warnings, never the geometry ({\"ok\":true} at silent). "
        + "Worked example, on an empty model, with slab.carvescript holding:\n"
        + WorkedFile
        + "it returns " + WorkedResult + "\n"
        + "With params, run_script " + StairsCall + " builds the sample staircase with 12 steps, meshes step1 to step12.\n"
        + ExampleMarker + WorkedCall;

    public static McpServerTool Create()
    {
        var schema = WithVerbosity(PathSchema("The .carvescript file to run, absolute or relative to carve's working directory."));
        schema["properties"]!.AsObject()["params"] = new JsonObject
        {
            ["description"] = "The script's params by name, each a number, string or bool of its param's type; a param not given keeps its default.",
            ["type"] = "object",
        };
        return MeshToolSupport.Create<RunScriptTool>("run_script", Text, schema, "path");
    }

    public CallToolResult Run(RequestContext<CallToolRequestParams> context, JsonElement? path = null, JsonElement? @params = null, JsonElement? verbosity = null)
    {
        var errors = Arguments(context, path, @params, verbosity, out var level, out var text, out var parameters);
        if (errors.Count > 0) return Failed("run_script", errors);
        var (script, loadError) = Load(text!, toolFolder.Directory);
        if (script is null) return Error(loadError!);
        if (JournalCall.Current is { } call) call.Hash = script.Hash;

        var run = new ScriptRun(store, context.Services!, context.Server, context.JsonRpcRequest);
        var pushed = store.Batch("run_script", () => run.Start(script, parameters), out var problem);
        if (pushed is null)
            return Error(problem! + $"; nothing of {script.FullPath} was kept, the model is as before the call");

        var body = new Dictionary<string, object>
        {
            ["statements"] = run.Statements,
            ["meshes"] = Reports(pushed.Model.Meshes, level),
        };
        return Quiet(Ok(body), level);
    }

    /// <summary>run_script's arguments, read the same for a call and for a run_script statement; the problems, empty when none.</summary>
    private static List<string> Arguments(RequestContext<CallToolRequestParams> context, JsonElement? path, JsonElement? @params, JsonElement? verbosity,
        out Verbosity level, out string? text, out Dictionary<string, JsonElement> parameters)
    {
        var errors = UnknownArguments("run_script", context, "path", "params", "verbosity");
        level = ReadVerbosity(verbosity, errors);
        text = RequiredString("path", path, errors);
        parameters = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        if (@params is { ValueKind: not JsonValueKind.Null } given)
        {
            if (given.ValueKind != JsonValueKind.Object) errors.Add($"params: must be an object of param names and values, not {given.GetRawText()}");
            else foreach (var p in given.EnumerateObject()) parameters[p.Name] = p.Value.Clone();
        }
        return errors;
    }

    /// <summary>A script read and parsed, and the SHA-256 of its bytes.</summary>
    internal sealed record Script(string FullPath, ScriptProgram Program, string Hash);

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
        return (new Script(target.FullPath, program, Sha256(bytes)), null);
    }

    /// <summary>The SHA-256 of <paramref name="bytes"/>, lower-case hex, as the journal keeps a script's.</summary>
    internal static string Sha256(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    /// <summary>Every tool call a script's statements hold, in order, inside loops and ifs (a fn may not call a tool).</summary>
    private static IEnumerable<ToolCall> ToolCalls(IEnumerable<SyntaxStatement> statements) => statements.SelectMany(s => s switch
    {
        ToolStatement t => [t.Call],
        LetStatement { Value: ToolCall c } => [c],
        ForStatement f => ToolCalls(f.Body),
        IfStatement i => ToolCalls(i.Then).Concat(ToolCalls(i.Else)),
        _ => Enumerable.Empty<ToolCall>(),
    });

    /// <summary>
    /// One run_script call (for M-35 to build on): the state the interpreter's host keeps across the script and every script it
    /// runs: the served tools, one step counter, the meshes the run created and the tool calls made. Must run inside
    /// <see cref="ModelStore.Batch"/>, which makes it all or nothing.
    /// </summary>
    internal sealed class ScriptRun(ModelStore store, IServiceProvider services, McpServer server, JsonRpcRequest request)
    {
        private readonly Dictionary<string, McpServerTool> tools = services.GetServices<McpServerTool>().ToDictionary(t => t.ProtocolTool.Name);
        private readonly ModelStore Store = store;
        private readonly IServiceProvider Services = services;
        private readonly McpServer Server = server;
        private readonly JsonRpcRequest Request = request;
        private readonly ScriptSteps steps = new();
        private readonly HashSet<string> defined = new(StringComparer.Ordinal);
        private Model before = Model.Empty;

        /// <summary>Tool calls made, a run_script statement and each call of its script counting one each.</summary>
        public int Statements { get; private set; }

        /// <summary>Runs the outermost script; null, or the first failure as <c>line L: ...</c>.</summary>
        public string? Start(Script script, IReadOnlyDictionary<string, JsonElement> parameters)
        {
            before = Store.Current.Model;
            return Run(script, parameters, []);
        }

        /// <summary>
        /// The meshes this run created, computed here only (T-247 builds ownership on the same set): those in <paramref name="now"/>
        /// whose names were absent before the run, or that a define_mesh in it made (nested runs included).
        /// </summary>
        public IEnumerable<NamedMesh> Created(Model now) => now.Meshes.Where(m => defined.Contains(m.Name) || before.Find(m.Name) is null);

        private string? Run(Script script, IReadOnlyDictionary<string, JsonElement> parameters, IReadOnlyList<string> chain)
        {
            foreach (var call in ToolCalls(script.Program.Statements))
            {
                var line = call.Line.ToString(CultureInfo.InvariantCulture);
                if (Refused.TryGetValue(call.Tool, out var why)) return $"line {line}: {call.Tool} is not a statement a script can run: {why}";
                if (!tools.ContainsKey(call.Tool)) return $"line {line}: carve has no tool '{call.Tool}'";
            }
            var host = new Host(this, Path.GetDirectoryName(script.FullPath)!, [.. chain, script.FullPath]);
            return ScriptInterpreter.Run(script.Program, parameters, host, steps).Error?.ToString();
        }

        private static readonly JsonElement Full = JsonSerializer.SerializeToElement("full");
        private static readonly string Faces = FaceBudget.ToString("N0", CultureInfo.InvariantCulture);

        private sealed class Host(ScriptRun run, string folder, IReadOnlyList<string> chain) : IScriptHost
        {
            private readonly FolderServices scoped = new(run.Services, new ToolFolder(folder));

            public ScriptToolAnswer Call(ScriptStatement s)
            {
                var arguments = s.Arguments.ToDictionary(a => a.Name, a => JsonSerializer.SerializeToElement(a.Value, Compact));
                var model = run.Store.Current.Model;
                var answer = s.Tool == "run_script" ? Nested(arguments) : Invoke(s.Tool, arguments);
                if (answer.Error is not null) return answer;
                run.Statements++;
                var now = run.Store.Current.Model;
                if (s.Tool == "define_mesh")
                    foreach (var m in now.Meshes.Where(m => !ReferenceEquals(model.Find(m.Name), m.Mesh))) run.defined.Add(m.Name);
                return run.Created(now).Sum(m => (long)m.Mesh.LiveFaceCount) > FaceBudget
                    ? ScriptToolAnswer.Fail($"the script passed its budget of {Faces} faces")
                    : answer;
            }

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
                var errors = Arguments(Context("run_script", arguments), Get("path"), Get("params"), Get("verbosity"), out _, out var text, out var parameters);
                if (errors.Count > 0) return ScriptToolAnswer.Fail("run_script: " + string.Join("; ", errors));
                // The outer call's journal entry is the only one; the nested path is not its argument, so is not noted as read by it.
                var call = JournalCall.Current;
                JournalCall.Current = null;
                (Script? Script, string? Error) loaded;
                try { loaded = Load(text!, folder); }
                finally { JournalCall.Current = call; }
                if (loaded.Script is not { } script) return ScriptToolAnswer.Fail(loaded.Error!);
                var names = string.Join(" > ", chain.Append(script.FullPath).Select(Path.GetFileName));
                if (chain.Contains(script.FullPath, StringComparer.OrdinalIgnoreCase))
                    return ScriptToolAnswer.Fail($"run_script: the scripts run in a cycle: {names}");
                if (chain.Count >= MaxNesting)
                    return ScriptToolAnswer.Fail($"run_script: scripts nest at most {MaxNesting} deep, and this is {chain.Count + 1}: {names}");
                var made = run.Statements;
                if (run.Run(script, parameters, chain) is { } problem)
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
