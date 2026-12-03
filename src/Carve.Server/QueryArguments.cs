using System.Text.Json;
using System.Text.Json.Nodes;
using Carve.Core;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Carve.Server;

/// <summary>
/// T-299: a <c>faces</c>, <c>vertices</c> or <c>edges</c> argument given in select's query form, <c>{"where": "..."}</c>, in place of
/// its ids. <see cref="Widen"/> finds a tool's id arguments and lets their schema take a query; <see cref="Resolve"/> turns each query
/// into the ids it matches on the target mesh as the call starts, before the tool reads its arguments. The journal keeps the query,
/// so save_script writes the call as it was sent.
/// </summary>
internal static class QueryArguments
{
    private static readonly (string Name, ElementKind Kind)[] Names =
        [("faces", ElementKind.Faces), ("vertices", ElementKind.Vertices), ("edges", ElementKind.Edges)];

    /// <summary>
    /// The arguments of <paramref name="schema"/> that take face or vertex ids or edge pairs, each widened in place to take a query too.
    /// An argument of another shape under one of those names (define_mesh's vertices and faces, get_mesh's faces) is left alone.
    /// </summary>
    public static IReadOnlyList<(string Name, ElementKind Kind)> Widen(JsonObject schema)
    {
        var found = new List<(string, ElementKind)>();
        if (schema["properties"] is not JsonObject properties) return found;
        foreach (var (name, kind) in Names)
        {
            if (properties[name] is not JsonObject list || !TakesIds(list, kind)) continue;
            var description = (string?)list["description"];
            list.Remove("description");
            // A node has one parent: the list leaves its place to move under anyOf, and the widened argument takes that place.
            var at = properties.IndexOf(name);
            properties.RemoveAt(at);
            properties.Insert(at, name, new JsonObject
            {
                ["description"] = $"{description} Or a select query, {{\"where\": \"...\"}} in select's grammar for {name}, matched on the mesh when the call runs.",
                ["anyOf"] = new JsonArray(list, new JsonObject
                {
                    ["type"] = "object",
                    ["properties"] = new JsonObject { ["where"] = new JsonObject { ["type"] = "string" } },
                    ["required"] = new JsonArray("where"),
                    ["additionalProperties"] = false,
                }),
            });
            found.Add((name, kind));
        }
        return found;
    }

    private static bool TakesIds(JsonObject list, ElementKind kind) =>
        (string?)list["type"] == "array" && list["items"] is JsonObject items
        && (string?)items["type"] == (kind == ElementKind.Edges ? "array" : "integer");

    /// <summary>
    /// Replaces each query among the call's arguments with the ids it matches on the call's target mesh in the store.
    /// Null when the call may go on (with nothing to resolve too); otherwise the tool error, the arguments left as they were sent.
    /// </summary>
    public static CallToolResult? Resolve(string tool, IReadOnlyList<(string Name, ElementKind Kind)> queryable, RequestContext<CallToolRequestParams> request)
    {
        if (request.Params?.Arguments is not { } arguments || request.Services?.GetService(typeof(ModelStore)) is not ModelStore store) return null;
        var errors = new List<string>();
        var resolved = new List<(string, JsonElement)>();
        // The target, found once and only if some argument is a query: a problem with it is listed once, beside every argument's own.
        var meshName = arguments.TryGetValue("mesh", out var m) ? (JsonElement?)m : null;
        var noMesh = false;
        var target = new Lazy<PolygonMesh?>(() =>
        {
            var before = errors.Count;
            var name = MeshToolSupport.MeshName(meshName, errors);
            if (errors.Count > before) return null;
            var found = store.Current.Model.Target(name, out var problem)?.Mesh;
            if (problem is not null) errors.Add(problem);
            noMesh = found is null && problem is null;
            return found;
        });
        foreach (var (name, kind) in queryable)
        {
            if (!arguments.TryGetValue(name, out var value) || value.ValueKind != JsonValueKind.Object) continue;
            if (Where(value) is not { } where)
            {
                errors.Add($"{name}: expected {(kind == ElementKind.Edges ? "an array of [a, b] pairs" : "an array of integer ids")} or a query {{\"where\": \"...\"}} (a string in select's grammar, and nothing else), got an object");
                continue;
            }
            var query = MeshQuery.Parse(where);
            var problems = query.ErrorsFor(kind);
            if (problems.Count > 0) { errors.AddRange(problems.Select(e => $"{name}.{e}")); continue; }

            if (target.Value is not { } mesh) continue;
            var selection = MeshQuery.Select(mesh, kind, query.Expression!);
            if (selection.Count == 0)
            {
                errors.Add($"{name}: the query \"{where}\" matches no {name} of the mesh; the call needs at least one (select with kind {name} shows what a where matches)");
                continue;
            }
            resolved.Add((name, kind == ElementKind.Edges
                ? JsonSerializer.SerializeToElement(selection.Edges.Select(e => new[] { e.Lo, e.Hi }))
                : JsonSerializer.SerializeToElement(selection.Ids)));
        }
        // No mesh at all is answered as the tools answer it: after the arguments' own problems, and only when there are none.
        if (noMesh && errors.Count == 0) return MeshToolSupport.Error($"{tool}: " + MeshToolSupport.NoMesh);
        if (errors.Count > 0) return MeshToolSupport.Failed(tool, errors);
        foreach (var (name, ids) in resolved) arguments[name] = ids;
        return null;
    }

    private static string? Where(JsonElement query)
    {
        string? where = null;
        foreach (var p in query.EnumerateObject())
        {
            if (p.Name != "where" || p.Value.ValueKind != JsonValueKind.String || where is not null) return null;
            where = p.Value.GetString();
        }
        return where;
    }
}
