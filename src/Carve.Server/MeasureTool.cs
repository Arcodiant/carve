using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Carve.Core;
using Carve.Core.Measuring;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using static Carve.Server.MeshToolSupport;

namespace Carve.Server;

/// <summary>The <c>measure</c> tool (M-11, T-338): Core's <see cref="Measure"/> queries on the parts in world space; read-only.</summary>
public sealed class MeasureTool(ModelStore store)
{
    public const string Text =
        "Measures between parts in world space, in metres (single precision), as numbers and the surface points they come from. It changes nothing (no undo step, never journalled). "
        + "Arguments: kind (required), a (required, a part name; a mesh name in a model with no part tree), and by kind:\n"
        + "- distance {a, b}: the shortest surface-to-surface distance, 0 when they touch or cross. Returns {distance, a_point, b_point, a_face, b_face}.\n"
        + "- gap {a, b, axis}: how far a moves along axis (+x -x +y -y +z -z) before it touches b; negative when they already cross, by how far a must back off. Returns {gap, a_point, b_point}; {gap:null, note} when a would never meet b.\n"
        + "- overlap {a, b}: Returns {crossing, pairs:[{a_face, b_face}] (the first 20), count, a_inside_b, b_inside_a}; each containment is true, false or \"not tested (open)\" when the container is not a closed mesh.\n"
        + "- clearance {a}: the nearest other part. Returns {nearest, distance, a_point, b_point}; nearest null for a lone part.\n"
        + "Errors, each naming its argument: a missing or unknown kind, an unknown or empty part, a missing b or axis, an argument the kind does not take (clearance with b is refused), a and b the same part. "
        + ExampleMarker + """{"kind":"distance","a":"Wheel_FL","b":"Chassis"}""" + " on the rover gives distance 0.02 (0.01999998), the wheel's face against the chassis's side.\n"
        + """More: help {"tool":"measure"} gives every kind's example on the rover.""";

    public const string Reference =
        "measure reads the placed parts (an instance as its source, each at its world transform), never a kept level. "
        + "Points are on the parts' surfaces: a_point is on a, b_point on b, each with the face it lies on where the kind gives one. "
        + "For gap, a_point is where a is now and b_point is where it would touch, so b_point - a_point is gap along the axis. "
        + "Contact is not crossing: faces cross only where one pierces the other by more than 1e-6 m. "
        + "overlap's containment is tested only where the container is closed. count is the crossing face pairs; pairs lists the first 20. crossing is also true with no pair when a point of one lies strictly inside the other, closed (a cube sunk into one of the same footprint); against an open part that test is not run.\n"
        + "Worked example on the rover (answers in single precision: 0.02 reads 0.01999998); each line is a call:\n"
        + "1. open {\"path\":\"samples/rover.carve\"}\n"
        + "2. measure {\"kind\":\"distance\",\"a\":\"Wheel_FL\",\"b\":\"Chassis\"}\n"
        + "3. measure {\"kind\":\"gap\",\"a\":\"Wheel_FL\",\"b\":\"Chassis\",\"axis\":\"-z\"}\n"
        + "4. measure {\"kind\":\"overlap\",\"a\":\"Cab\",\"b\":\"Chassis\"}\n"
        + "5. measure {\"kind\":\"clearance\",\"a\":\"Wheel_FL\"}";

    public static McpServerTool Create() => MeshToolSupport.Create<MeasureTool>("measure", Text, new JsonObject
    {
        ["type"] = "object",
        ["properties"] = new JsonObject
        {
            ["kind"] = new JsonObject { ["description"] = "distance, gap, overlap or clearance.", ["type"] = "string", ["enum"] = new JsonArray("distance", "gap", "overlap", "clearance") },
            ["a"] = new JsonObject { ["description"] = "The part measured from.", ["type"] = "string" },
            ["b"] = new JsonObject { ["description"] = "distance, gap, overlap: the part measured to.", ["type"] = "string" },
            ["axis"] = new JsonObject { ["description"] = "gap: +x -x +y -y +z -z.", ["type"] = "string" },
        },
        ["required"] = new JsonArray("kind", "a"),
    });

    private static readonly string[] Kinds = ["distance", "gap", "overlap", "clearance"];

    public CallToolResult Run(RequestContext<CallToolRequestParams> context, JsonElement? kind = null, JsonElement? a = null, JsonElement? b = null, JsonElement? axis = null)
    {
        var errors = UnknownArguments("measure", context, "kind", "a", "b", "axis");
        var k = RequiredString("kind", kind, errors);
        var first = RequiredString("a", a, errors);
        var (second, along) = (OptionalString("b", b, errors), OptionalString("axis", axis, errors));
        if (k is not null && !Kinds.Contains(k)) errors.Add($"kind: '{k}' is not a kind; the kinds are {string.Join(", ", Kinds)}");
        else if (k is not null)
        {
            if (k != "clearance" && second is null && errors.Count == 0) errors.Add($"b: {k} needs b, the part measured to");
            if (k == "clearance" && second is not null) errors.Add("b: clearance takes no b; it finds the nearest part itself");
            if (k == "gap" && along is null && errors.Count == 0) errors.Add("axis: gap needs an axis, one of +x -x +y -y +z -z");
            if (k != "gap" && along is not null) errors.Add($"axis: {k} takes no axis");
        }
        if (errors.Count > 0) return Failed("measure", errors);

        var model = store.Current.Model;
        try
        {
            return k switch
            {
                "distance" => Distance(Measure.Distance(model, first!, second!)),
                "gap" => Measure.Gap(model, first!, second!, along!) is { } g
                    ? Ok(new Dictionary<string, object> { ["gap"] = g.Gap, ["a_point"] = Array(g.A.Point), ["b_point"] = Array(g.B.Point) })
                    : Ok(new Dictionary<string, object?> { ["gap"] = null, ["note"] = $"{first} would never meet {second} moving along {along}" }),
                "overlap" => Overlap(Measure.Overlap(model, first!, second!)),
                _ => Measure.Clearance(model, first!) is { } c
                    ? Ok(new Dictionary<string, object> { ["nearest"] = c.B.Part, ["distance"] = c.Distance, ["a_point"] = Array(c.A.Point), ["b_point"] = Array(c.B.Point) })
                    : Ok(new Dictionary<string, object?> { ["nearest"] = null, ["note"] = $"{first} is the only part with geometry" }),
            };
        }
        catch (ArgumentException e)
        {
            return Failed("measure", [e.Message]);
        }
    }

    private static CallToolResult Distance(PartDistance d) => Ok(new Dictionary<string, object>
    {
        ["distance"] = d.Distance, ["a_point"] = Array(d.A.Point), ["b_point"] = Array(d.B.Point), ["a_face"] = d.A.Face, ["b_face"] = d.B.Face,
    });

    private static CallToolResult Overlap(PartOverlap o)
    {
        static object Inside(bool? x) => x is { } known ? known : "not tested (open)";
        return Ok(new Dictionary<string, object>
        {
            ["crossing"] = o.Crosses,
            ["pairs"] = o.Pairs.Select(p => new { a_face = p.A.Face, b_face = p.B.Face }).ToArray(),
            ["count"] = o.Crossings,
            ["a_inside_b"] = Inside(o.AInsideB),
            ["b_inside_a"] = Inside(o.BInsideA),
        });
    }
}
