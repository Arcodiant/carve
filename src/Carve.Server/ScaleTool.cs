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
        + "Worked example on define_mesh's unit cube, stretching the whole cube to 2 m along x, keeping the corner at the origin:\n"
        + ExampleMarker + """{"faces":[0,1,2,3,4,5],"by":[2,1,1],"pivot":[0,0,0]}""";

    public static McpServerTool Create()
    {
        var properties = RotateTool.Selection("scale");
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
        JsonElement? pivot = null, JsonElement? transform_targets = null, JsonElement? mesh = null, JsonElement? verbosity = null)
    {
        var errors = UnknownArguments("scale", context, "vertices", "edges", "faces", "by", "pivot", RotateTool.Option, "mesh", "verbosity");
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
        if (errors.Count > 0) return Failed("scale", errors);

        return Edit(store, "scale", name, m => MeshEdits.Scale(m, v, e, f, factors!.Value, about, targets),
            (body, result) => body["moved"] = Moved(result.MovedVertices, level), level);
    }
}
