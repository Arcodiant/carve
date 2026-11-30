using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Carve.Core;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using static Carve.Server.MeshToolSupport;

namespace Carve.Server;

public sealed class ScaleTool(ModelStore store)
{
    public static readonly string Text =
        "Scales parts of the current mesh about a pivot. "
        + RotateTool.Shared("scaled", RotateTool.Option)
        + "by is one number, the same factor on every axis, or three [sx, sy, sz], one per axis; each must be above 0 (to flip, use mirror). "
        + RotateTool.Refusals("a factor that is 0 or less or not finite, every factor 1, a scale that moves no vertex")
        + PartSpaceText
        + SymmetricText
        + "Worked example on define_mesh's unit cube, stretching the whole cube to 2 m along x, keeping the corner at the origin:\n"
        + ExampleMarker + """{"faces":[0,1,2,3,4,5],"by":[2,1,1],"pivot":[0,0,0]}"""
        + "\nWith symmetric, on a box centred on the origin (primitive box, whose face 3 is +y), halving the top face halves the bottom face too:\n"
        + ExampleMarker + """{"faces":[3],"by":0.5,"symmetric":"y"}"""
        + "\nWith symmetric and a pivot, on a fresh box: the top face (y = 0.5) doubles its height above [0, 0.25, 0] to y = 0.75, and the bottom face doubles below the mirrored pivot [0, -0.25, 0] to y = -0.75:\n"
        + ExampleMarker + """{"faces":[3],"by":[1,2,1],"pivot":[0,0.25,0],"symmetric":"y"}""";

    public static McpServerTool Create()
    {
        var properties = RotateTool.Selection("scale");
        properties["symmetric"] = SymmetricSchema("scaled");
        properties["by"] = new JsonObject
        {
            ["description"] = "One factor for every axis, or [sx, sy, sz]; each above 0.",
            ["oneOf"] = new JsonArray(
                new JsonObject { ["type"] = "number" },
                new JsonObject { ["type"] = "array", ["items"] = new JsonObject { ["type"] = "number" }, ["minItems"] = 3, ["maxItems"] = 3 }),
        };
        return MeshToolSupport.Create<ScaleTool>("scale", Text, WithVerbosity(WithMesh(new JsonObject
        {
            ["type"] = "object",
            ["properties"] = properties,
            ["required"] = new JsonArray("by"),
        })));
    }

    public CallToolResult Run(RequestContext<CallToolRequestParams> context,
        JsonElement? vertices = null, JsonElement? edges = null, JsonElement? faces = null, JsonElement? by = null,
        JsonElement? pivot = null, JsonElement? transform_targets = null, JsonElement? symmetric = null, JsonElement? mesh = null, JsonElement? verbosity = null)
    {
        var errors = UnknownArguments("scale", context, "vertices", "edges", "faces", "by", "pivot", RotateTool.Option, "symmetric", "mesh", "verbosity");
        var level = ReadVerbosity(verbosity, errors);
        var name = MeshName(mesh, errors);
        var v = Ids("vertices", vertices, errors);
        var e = Pairs("edges", edges, errors);
        var f = Ids("faces", faces, errors);
        Vector3? factors = !Absent(by) && by!.Value.ValueKind == JsonValueKind.Number
            ? Number("by", by, errors) is { } s ? new Vector3(s) : null
            : Vec3("by", by, errors);
        var about = Pivot(pivot, errors);
        var targets = OptionalBool(RotateTool.Option, transform_targets, errors);
        var plane = Symmetric(symmetric, errors);
        if (errors.Count > 0) return Failed("scale", errors);

        return Edit(store, "scale", name, m => MeshEdits.Scale(m, v, e, f, factors!.Value, about, targets, plane),
            (body, result) => body["moved"] = Moved(result.MovedVertices, level), level);
    }
}
