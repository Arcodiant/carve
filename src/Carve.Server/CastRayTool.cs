using System.Text.Json;
using System.Text.Json.Nodes;
using Carve.Core;
using Carve.Core.Measuring;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using static Carve.Server.MeshToolSupport;

namespace Carve.Server;

/// <summary>The <c>cast_ray</c> tool (M-11, T-338): <see cref="Measure.Ray"/> through the parts in world space; read-only.</summary>
public sealed class CastRayTool(ModelStore store)
{
    public const string Text =
        "Casts a ray through the parts in world space and lists every surface it meets, nearest first, in metres: \"what is directly below this wheel?\". It changes nothing (no undo step, never journalled). "
        + "Arguments: origin [x, y, z] and direction [x, y, z] (any length, not zero), both required; reach, a distance above 0 (default: unbounded); ignore, part names the ray passes through. "
        + "Returns JSON {hits:[{part, mesh, face, distance, point, normal, front}]}: part is the hit part (an instance's name), mesh its source mesh, face the face id, normal the face's unit normal placed in the world, "
        + "front true when the ray runs against the normal (it meets the face from outside). No hit is {hits:[]}. "
        + "Errors, each naming its argument: a missing or non-finite origin, a missing or zero direction, a reach of 0 or less, an unknown part in ignore. "
        + ExampleMarker + """{"origin":[0.5,2,0],"direction":[0,-1,0]}""" + " on the rover straight down above the cab gives the Cab first at distance 0.6, then the Chassis (its top, at 1.2), then each one's underside.\n"
        + """More: help {"tool":"cast_ray"} gives a worked example on the rover.""";

    public const string Reference =
        "cast_ray works on the placed parts (an instance as its source, each at its world transform), never a kept level. "
        + "A face the ray meets across both its triangles is listed once. Equal distances order by part, then face id. "
        + "ignore takes parts out of the cast, so \"what is below the wheel, past the chassis\" is a ray with ignore [\"Chassis\"].\n"
        + "Worked example on the rover; each line is a call:\n"
        + "1. open {\"path\":\"samples/rover.carve\"}\n"
        + "2. cast_ray {\"origin\":[0.5,2,0],\"direction\":[0,-1,0]}\n"
        + "3. cast_ray {\"origin\":[0.5,2,0],\"direction\":[0,-1,0],\"ignore\":[\"Cab\"]}\n"
        + "4. cast_ray {\"origin\":[0.5,2,0],\"direction\":[0,-1,0],\"reach\":1}";

    public static McpServerTool Create() => MeshToolSupport.Create<CastRayTool>("cast_ray", Text, new JsonObject
    {
        ["type"] = "object",
        ["properties"] = new JsonObject
        {
            ["origin"] = new JsonObject { ["description"] = "Where the ray starts, [x, y, z] in metres.", ["type"] = "array", ["items"] = new JsonObject { ["type"] = "number" }, ["minItems"] = 3, ["maxItems"] = 3 },
            ["direction"] = new JsonObject { ["description"] = "Where it points, [x, y, z], not zero.", ["type"] = "array", ["items"] = new JsonObject { ["type"] = "number" }, ["minItems"] = 3, ["maxItems"] = 3 },
            ["reach"] = new JsonObject { ["description"] = "How far it goes, above 0; default unbounded.", ["type"] = "number" },
            ["ignore"] = new JsonObject { ["description"] = "Part names the ray passes through.", ["type"] = "array", ["items"] = new JsonObject { ["type"] = "string" } },
        },
        ["required"] = new JsonArray("origin", "direction"),
    });

    public CallToolResult Run(RequestContext<CallToolRequestParams> context, JsonElement? origin = null, JsonElement? direction = null, JsonElement? reach = null, JsonElement? ignore = null)
    {
        var errors = UnknownArguments("cast_ray", context, "origin", "direction", "reach", "ignore");
        var from = Vec3("origin", origin, errors);
        var along = Vec3("direction", direction, errors);
        var far = float.PositiveInfinity;
        if (!Absent(reach))
        {
            if (reach!.Value.ValueKind != JsonValueKind.Number) errors.Add($"reach: expected a number, got {Describe(reach.Value)}");
            else far = (float)reach.Value.GetDouble();
        }
        var skip = new List<string>();
        if (!Absent(ignore))
        {
            if (ignore!.Value.ValueKind != JsonValueKind.Array) errors.Add($"ignore: expected an array of part names, got {Describe(ignore.Value)}");
            else
                foreach (var (name, i) in ignore.Value.EnumerateArray().Select((x, i) => (x, i)))
                    if (name.ValueKind == JsonValueKind.String) skip.Add(name.GetString()!);
                    else errors.Add($"ignore[{i}]: expected a string, got {Describe(name)}");
        }
        if (errors.Count > 0) return Failed("cast_ray", errors);
        try
        {
            var hits = Measure.Ray(store.Current.Model, from!.Value, along!.Value, far, skip);
            return Ok(new { hits = hits.Select(h => new { part = h.Part, mesh = h.Mesh, face = h.Face, distance = h.Distance, point = Array(h.Point), normal = Array(h.Normal), front = h.Front }).ToArray() });
        }
        catch (ArgumentException e)
        {
            return Failed("cast_ray", [e.Message]);
        }
    }
}
