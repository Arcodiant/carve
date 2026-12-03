using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Carve.Core;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using static Carve.Server.MeshToolSupport;

namespace Carve.Server;

/// <summary>T-285, prism: a flat outline with holes pushed out to a depth by Core's <see cref="Prism"/>, closed, wound outward or (inward) inside out and marked interior, UVs in metres.</summary>
public sealed class PrismTool(ModelStore store)
{
    public const string Example = """{"name":"slab","outline":[[0,0],[2,0],[2,1],[0,1]],"holes":[[[0.5,0.25],[1.5,0.25],[1.5,0.75],[0.5,0.75]]],"depth":0.1}""";

    public const string Text =
        "Defines one mesh of the model: a prism, prism(name, outline, holes, depth, inward, ...), a flat outline in the z = 0 plane pushed out to z = depth: a beam, slab, door, pane or frame, closed and wound outward. "
        + "outline is points [x, y] in metres, three to 1,024 in all with the holes, in either winding; holes is optional outlines strictly inside it, apart from each other. "
        + "The caps are single faces with holes, the sides one quad per outline and hole edge. "
        + "inward: true winds every face inward and marks the mesh interior (as define_mesh's interior), to be seen from inside, e.g. a niche; check is silent on it. "
        + "Naming, parts (define_part), the refusal to replace a mesh with morph targets unless drop_targets: true, and one step for undo are define_mesh's; a failed call changes nothing. "
        + "UVs are part-local metres, never mirrored as seen from the side each face winds toward, every edge a seam. "
        + "It marks the mesh tiling, so check does not warn of UV overlap; unwrap before bake. "
        + "Returns what define_mesh returns: JSON {vertices, faces, edges, closed, bounds:{min,max}, warnings:[], deleted:{vertices:[], faces:[]}, split:[]}. "
        + "Errors name the argument (holes[0]: ...) and change nothing: fewer than 3 points, repeated or collinear points, an outline or hole that crosses itself, a hole not strictly inside the outline, holes that overlap or touch, depth not above 0, more than 1,024 points. "
        + "One example:\n"
        + ExampleMarker + Example + "\n"
        + """More: help {"tool":"prism"} gives the vertex, face and UV layout.""";

    public const string Reference =
        "prism: ids and UVs.\n"
        + "The outline is normalised to run counter-clockwise seen from +z and each hole clockwise (a loop given the other way is reversed first). Vertices: the outline's points at z = 0, then the same at z = depth (each id plus the outline's count n), then each hole's the same way in order.\n"
        + "Faces: the z = depth cap (the outline, with the holes), the z = 0 cap, then one side per edge, the outline's edges 0..n-1 and then each hole's, edge k running from point k to point k + 1 (wrapping), wound a0, b0, b1, a1 (z = 0 before z = depth). Outward, every normal points out of the solid; with inward: true every loop is reversed.\n"
        + "UVs in metres, u right and v down as glTF sees a face from the side it winds toward, so none is mirrored and every face's UV area has the same sign: the z = depth cap (x, -y); the z = 0 cap (-x, -y); a side (distance along its loop to the edge's start, -z). With inward: true the same seen from inside: the z = depth cap (-x, -y), the z = 0 cap (x, -y), and a side's u is loop length minus the outward u. Every edge is a seam.\n"
        + ExampleMarker + Example;

    public static McpServerTool Create() => MeshToolSupport.Create<PrismTool>("prism", Text, WithVerbosity(new JsonObject
    {
        ["type"] = "object",
        ["properties"] = new JsonObject
        {
            ["name"] = new JsonObject { ["description"] = "The mesh's name as define_mesh takes it; default mesh. An existing name replaces that mesh.", ["type"] = "string" },
            ["outline"] = Points("The outline: points [x, y] in metres in the z = 0 plane, either winding."),
            ["holes"] = new JsonObject
            {
                ["description"] = "Optional holes, each a list of points [x, y] strictly inside the outline.",
                ["type"] = "array",
                ["items"] = Points("One hole."),
            },
            ["depth"] = new JsonObject { ["description"] = "Metres from z = 0 to z = depth, above 0.", ["type"] = "number", ["exclusiveMinimum"] = 0 },
            ["inward"] = new JsonObject { ["description"] = "true winds every face inward and marks the mesh interior; default false.", ["type"] = "boolean" },
            ["drop_targets"] = new JsonObject { ["description"] = "As define_mesh: true replaces a mesh that has morph targets and drops them.", ["type"] = "boolean" },
        },
        ["required"] = new JsonArray("outline", "depth"),
    }));

    private static JsonObject Points(string text) => new()
    {
        ["description"] = text,
        ["type"] = "array",
        ["items"] = new JsonObject { ["type"] = "array", ["items"] = new JsonObject { ["type"] = "number" }, ["minItems"] = 2, ["maxItems"] = 2 },
    };

    private static List<Vector2>? ReadPoints(string name, JsonElement value, List<string> errors)
    {
        if (value.ValueKind != JsonValueKind.Array) { errors.Add($"{name}: expected an array of [x, y] points, got {Describe(value)}"); return null; }
        var list = new List<Vector2>();
        var ok = true;
        foreach (var (item, i) in value.EnumerateArray().Select((e, i) => (e, i)))
        {
            var at = $"{name}[{i}]";
            if (item.ValueKind != JsonValueKind.Array || item.GetArrayLength() != 2) { errors.Add($"{at}: expected [x, y], got {Describe(item)}"); ok = false; continue; }
            var xy = item.EnumerateArray().Select((e, k) => Number($"{at}[{k}]", e, errors)).ToArray();
            if (xy.Any(v => v is null)) ok = false; else list.Add(new(xy[0]!.Value, xy[1]!.Value));
        }
        return ok ? list : null;
    }

    public CallToolResult Run(RequestContext<CallToolRequestParams> context, JsonElement? name = null, JsonElement? outline = null, JsonElement? holes = null,
        JsonElement? depth = null, JsonElement? inward = null, JsonElement? drop_targets = null, JsonElement? verbosity = null)
    {
        var errors = UnknownArguments("prism", context, "name", "outline", "holes", "depth", "inward", "drop_targets", "verbosity");
        var level = ReadVerbosity(verbosity, errors);
        var dropTargets = OptionalBool("drop_targets", drop_targets, errors);
        var wound = OptionalBool("inward", inward, errors);
        var meshName = OptionalString("name", name, errors);
        if (meshName is not null && Model.NameProblem(meshName) is { } nameProblem) errors.Add($"name: {nameProblem}");
        meshName ??= Model.DefaultName;

        var d = Number("depth", depth, errors);
        List<Vector2>? shape = null;
        if (Absent(outline)) errors.Add("outline: required but missing");
        else shape = ReadPoints("outline", outline!.Value, errors);
        var list = new List<IReadOnlyList<Vector2>>();
        var parsed = shape is not null;
        if (!Absent(holes))
        {
            if (holes!.Value.ValueKind != JsonValueKind.Array) { errors.Add($"holes: expected an array of outlines, got {Describe(holes.Value)}"); parsed = false; }
            else
                foreach (var (item, i) in holes.Value.EnumerateArray().Select((e, i) => (e, i)))
                {
                    if (ReadPoints($"holes[{i}]", item, errors) is { } hole) list.Add(hole); else parsed = false;
                }
        }
        if (d is { } && parsed && errors.Count == 0) errors.AddRange(Prism.Problems(shape!, list, d.Value));
        if (errors.Count > 0) return Failed("prism", errors);

        var mesh = Prism.Build(shape!, list, d!.Value, wound);
        // The refusals are define_mesh's, made under the store's write lock with the push; one push, so one undo step. The flag is set as given.
        if (store.Define(meshName, mesh, "prism", ReplaceRefusal("prism", meshName, dropTargets), out var refusal, wound, tiling: true) is null)
            return Failed("prism", [refusal!]);
        var body = Report(mesh, level);
        body["deleted"] = Deleted(DeletedElements.None);
        body["split"] = Split([]);
        return Quiet(Ok(body), level);
    }
}
