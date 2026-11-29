using System.Text.Json;
using System.Text.Json.Nodes;
using Carve.Core;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using static Carve.Server.MeshToolSupport;

namespace Carve.Server;

/// <summary>The <c>delete_mesh</c> tool (M-35, T-261): removes one whole mesh, and its entry in the record of generated meshes.</summary>
public sealed class DeleteMeshTool(ModelStore store)
{
    public const string Text =
        "Removes one whole mesh from the model by name: delete_mesh(mesh). Nothing else changes. delete takes vertices and faces and keeps a face; this takes the mesh, so a hand-made old attempt can go before a script makes that name. "
        + "One step for undo, which puts the mesh back as it was, and a statement a script may run: inside run_script it may remove only what that script may change (the owner is named otherwise). "
        + "A mesh a script run made is dropped from that run's record. "
        + "Returns JSON {deleted: the name}. "
        + "Errors, changing nothing: an unknown mesh (the error lists the meshes), a mesh a part uses as an instance or a child (the error names the part), mesh missing or not a string. "
        + ExampleMarker + """{"mesh":"post_3"}""";

    public static McpServerTool Create() => MeshToolSupport.Create<DeleteMeshTool>("delete_mesh", Text, WithVerbosity(new JsonObject
    {
        ["type"] = "object",
        ["properties"] = new JsonObject
        {
            ["mesh"] = new JsonObject { ["description"] = "The mesh to remove, by name.", ["type"] = "string" },
        },
        ["required"] = new JsonArray("mesh"),
    }));

    public CallToolResult Run(RequestContext<CallToolRequestParams> context, JsonElement? mesh = null, JsonElement? verbosity = null)
    {
        var errors = UnknownArguments("delete_mesh", context, "mesh", "verbosity");
        var level = ReadVerbosity(verbosity, errors);
        string? name = null;
        if (Absent(mesh)) errors.Add("mesh: required but missing");
        else if (mesh!.Value.ValueKind != JsonValueKind.String) errors.Add($"mesh: expected a string, got {Describe(mesh.Value)}");
        else name = mesh.Value.GetString();
        if (errors.Count > 0) return Failed("delete_mesh", errors);
        var done = store.Change("delete_mesh", model =>
        {
            if (model.Find(name!) is null)
                return (null, $"'{name}' is not a mesh" + (model.Meshes.Count == 0 ? "; the model has no meshes" : $"; the meshes are {string.Join(", ", model.Meshes.Select(m => m.Name))}"));
            if (model.Parts.FirstOrDefault(p => p.InstanceOf == name || p.Parent == name) is { } part)
                return (null, $"'{name}' cannot be removed: the part '{part.Name}' points at it; change or remove the part first");
            var runs = model.Generated
                .Select(r => new GeneratedRun(r.Script, r.Sha256, r.Params, [.. r.Meshes.Where(g => g.Name != name)]))
                .Where(r => r.Meshes.Count > 0).ToList();
            return (model.WithoutMeshes([name!]).WithGenerated(runs), null);
        }, out var problem);
        if (done is null) return Failed("delete_mesh", [problem!]);
        return Quiet(Ok(new { deleted = name }), level);
    }
}
