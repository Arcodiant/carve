using System.Text.Json;
using System.Text.Json.Nodes;
using Carve.Core;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using static Carve.Server.MeshToolSupport;

namespace Carve.Server;

/// <summary>The <c>detach</c> tool (M-35, T-247): cuts generated meshes loose from the record of the script runs that made them.</summary>
public sealed class DetachTool(ModelStore store)
{
    public const string Text =
        "Cuts generated meshes loose from the script that made them: detach(meshes). Each is hand-made from then on: a rerun of its script (run_script) leaves it alone, "
        + "and a rerun whose statements would make or change it again is refused, naming the line. The mesh itself is not changed. "
        + "One step for undo, and a statement a script may run. "
        + "Returns JSON {detached: the names}. "
        + "Errors, changing nothing: a name no script run made (the error lists the generated meshes), meshes not a non-empty list of strings. "
        + ExampleMarker + """{"meshes":["step3"]}""";

    public static McpServerTool Create() => MeshToolSupport.Create<DetachTool>("detach", Text, WithVerbosity(new JsonObject
    {
        ["type"] = "object",
        ["properties"] = new JsonObject
        {
            ["meshes"] = new JsonObject
            {
                ["description"] = "The generated meshes to cut loose, by name.",
                ["type"] = "array",
                ["items"] = new JsonObject { ["type"] = "string" },
            },
        },
        ["required"] = new JsonArray("meshes"),
    }));

    public CallToolResult Run(RequestContext<CallToolRequestParams> context, JsonElement? meshes = null, JsonElement? verbosity = null)
    {
        var errors = UnknownArguments("detach", context, "meshes", "verbosity");
        var level = ReadVerbosity(verbosity, errors);
        var names = new List<string>();
        if (Absent(meshes)) errors.Add("meshes: required but missing");
        else if (meshes!.Value.ValueKind != JsonValueKind.Array || meshes.Value.GetArrayLength() == 0)
            errors.Add($"meshes: expected a non-empty list of mesh names, got {Describe(meshes.Value)}");
        else
        {
            var i = 0;
            foreach (var e in meshes.Value.EnumerateArray())
            {
                if (e.ValueKind == JsonValueKind.String) names.Add(e.GetString()!);
                else errors.Add($"meshes[{i}]: expected a string, got {Describe(e)}");
                i++;
            }
        }
        if (errors.Count > 0) return Failed("detach", errors);
        var done = store.Change("detach", model =>
        {
            var generated = model.Generated.SelectMany(r => r.Meshes).Select(g => g.Name).Concat(store.RunMade?.Invoke() ?? []).Distinct().ToList();
            var unknown = names.Where(n => !generated.Contains(n)).Distinct().ToList();
            if (unknown.Count > 0)
                return (null, string.Join("; ", unknown.Select(n => $"'{n}' is not a generated mesh: no script run made it")) + (generated.Count == 0
                    ? "; the model has no generated meshes" : $"; the generated meshes are {string.Join(", ", generated)}"));
            var runs = model.Generated
                .Select(r => new GeneratedRun(r.Script, r.Sha256, r.Params, [.. r.Meshes.Where(g => !names.Contains(g.Name))]))
                .Where(r => r.Meshes.Count > 0).ToList();
            return (model.WithGenerated(runs), null);
        }, out var problem);
        if (done is null) return Failed("detach", [problem!]);
        return Quiet(Ok(new { detached = names.Distinct().ToArray() }), level);
    }
}
