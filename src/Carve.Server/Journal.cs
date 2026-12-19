using System.Text.Json;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Carve.Server;

/// <summary>
/// One call in the journal (M-34, T-231): the tool, its arguments as the MCP call sent them (in the order sent, each the
/// raw <see cref="JsonElement"/>, numbers kept as their text), and for each argument naming a file the tool read, the
/// absolute path it was resolved to, keyed by where the argument is (<c>path</c>, <c>file</c>, <c>normal_texture</c>,
/// <c>normal_texture.graph</c>, <c>source.graph</c>). <paramref name="Hash"/> is the SHA-256 (hex) of the script a
/// run_script call ran (T-246), so save_script can tell when its bytes have changed; null for every other call.
/// </summary>
public sealed record JournalEntry(string Tool, IReadOnlyList<KeyValuePair<string, JsonElement>> Arguments, IReadOnlyDictionary<string, string> Files, string? Hash = null);

/// <summary>
/// The tool call under way on this async flow, set by <see cref="JournalledTool"/> for the length of the call, so that
/// <see cref="ModelStore"/> can journal it when it pushes a step and <see cref="ToolPaths.Resolve"/> can say what it read,
/// with no tool changed.
/// </summary>
internal sealed class JournalCall(string tool, IReadOnlyList<KeyValuePair<string, JsonElement>> arguments, IReadOnlyList<string> reads, bool fillsMesh = false)
{
    private static readonly AsyncLocal<JournalCall?> current = new();
    private readonly Dictionary<string, string> _resolved = [];

    public static JournalCall? Current { get => current.Value; set => current.Value = value; }

    public string Tool => tool;

    /// <summary>Whether this call has pushed its step: a second push in one call is a bug (T-231).</summary>
    public bool Pushed { get; set; }

    /// <summary>The SHA-256 of the script a run_script call ran, kept in its entry.</summary>
    public string? Hash { get; set; }

    /// <summary>Notes that the call read the file <paramref name="given"/> as <paramref name="fullPath"/> (from <see cref="ToolPaths.Resolve"/>).</summary>
    public void Read(string given, string fullPath) => _resolved[given] = fullPath;

    /// <summary>
    /// The call as an entry. Throws when it read a file through an argument its tool does not declare, so a new
    /// file-reading argument is declared (in its tool's <c>Create</c>) rather than journalled without its path.
    /// A call that left out <c>mesh</c> (or sent it null) on a tool whose left-out mesh is the model's one mesh gets that mesh's name in
    /// <paramref name="before"/>, the model the call worked on, first among its arguments (T-300), so the script it is
    /// written into means the same on a model with more meshes.
    /// </summary>
    public JournalEntry Entry(Carve.Core.Model before)
    {
        var files = new Dictionary<string, string>();
        foreach (var at in reads)
            if (Find(at) is { ValueKind: JsonValueKind.String } value && _resolved.TryGetValue(value.GetString()!, out var full))
                files[at] = full;
        var undeclared = _resolved.Keys.Except(files.Keys.Select(k => Find(k)!.Value.GetString()!)).ToList();
        if (undeclared.Count > 0)
            throw new InvalidOperationException($"{tool} read {string.Join(", ", undeclared)} through an argument it does not declare as one it reads");
        // A "mesh": null is left out too (MeshName reads it as absent), so it is dropped and the name written first.
        var written = fillsMesh && before.Meshes is [var only] && Find("mesh") is null or { ValueKind: JsonValueKind.Null }
            ? [KeyValuePair.Create("mesh", JsonSerializer.SerializeToElement(only.Name)), .. arguments.Where(a => a.Key != "mesh")]
            : arguments;
        return new JournalEntry(tool, written, files, Hash);
    }

    /// <summary>The argument at <paramref name="at"/>: a name, or <c>name.property</c> for a field of an object argument.</summary>
    private JsonElement? Find(string at)
    {
        var parts = at.Split('.');
        JsonElement? value = arguments.FirstOrDefault(a => a.Key == parts[0]) is { Key: not null } a ? a.Value : null;
        for (var i = 1; i < parts.Length && value is not null; i++)
            value = value.Value.ValueKind == JsonValueKind.Object && value.Value.TryGetProperty(parts[i], out var p) ? p : null;
        return value;
    }
}

/// <summary>A tool that sets <see cref="JournalCall.Current"/> for each call; <see cref="Reads"/> are the arguments naming a file it reads.</summary>
/// <paramref name="prepare"/> runs after the journal has kept the call's arguments and before the tool reads them: it may rewrite them
/// (T-299: a select query to its ids, so the journal keeps the query) or refuse the call with a result.
public sealed class JournalledTool(McpServerTool inner, IReadOnlyList<string> reads, Func<RequestContext<CallToolRequestParams>, CallToolResult?>? prepare = null)
    : DelegatingMcpServerTool(inner)
{
    public IReadOnlyList<string> Reads => reads;

    /// <summary>Whether a left-out <c>mesh</c> means the model's one mesh: every tool taking <c>mesh</c> but open, whose left-out mesh is the whole model (T-300).</summary>
    private readonly bool fillsMesh = inner.ProtocolTool.Name != "open"
        && inner.ProtocolTool.InputSchema.TryGetProperty("properties", out var properties) && properties.TryGetProperty("mesh", out _);

    public override async ValueTask<CallToolResult> InvokeAsync(RequestContext<CallToolRequestParams> request, CancellationToken cancellationToken = default)
    {
        var arguments = (request.Params?.Arguments ?? new Dictionary<string, JsonElement>())
            .Select(a => KeyValuePair.Create(a.Key, a.Value.Clone())).ToArray();
        // Set inside this async method, so it is seen by the call and gone again when it returns.
        var call = JournalCall.Current = new JournalCall(ProtocolTool.Name, arguments, reads, fillsMesh);
        if (prepare?.Invoke(request) is { } refused) return refused;
        var store = request.Services?.GetService(typeof(ModelStore)) as ModelStore;
        var before = store?.Current.Model;
        var result = await base.InvokeAsync(request, cancellationToken);
        // T-339: a call that changed the model reports its relationships, once for a whole run_script and never at silent.
        if (store is null || store.InBatch || result.IsError == true || !(call.Pushed || ProtocolTool.Name == "undo")) return result;
        if (arguments.Any(a => a.Key == "verbosity" && a.Value.ValueKind == JsonValueKind.String && a.Value.GetString() == "silent")) return result;
        // A whole-model open has no "before": what arrives with the file is neither new nor fixed (T-339, RV-161).
        var opened = ProtocolTool.Name == "open" && !arguments.Any(a => a.Key == "mesh");
        return RelationsReport.Add(result, opened ? store.Current.Model.WithRelationships([]) : before!, store.Current.Model);
    }
}
