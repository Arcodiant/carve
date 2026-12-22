using System.Text.Json;
using System.Text.Json.Nodes;
using Carve.Core;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using static Carve.Server.MeshToolSupport;

namespace Carve.Server;

/// <summary>The <c>relate</c> tool (M-11, T-337): declares, or replaces by name, a relationship between parts.</summary>
public sealed class RelateTool(ModelStore store)
{
    public const string Text =
        "Declares a named relationship between parts, kept by the model: by every edit and undo, in save_script's script and in the Carve file (version 14, 15 with a layered material, 16 with an LOD or a collision level, 17 with a graph slot's parameters). "
        + "Arguments: name (required; a name the model has is replaced in place), kind (required), a (required), and by kind:\n"
        + "- rests_on {a, on?, axis?}: a sits on the one part on (to rest on several parts, one relationship each), moving along axis (+x -x +y -y +z -z, default -y). on left out is the ground, the plane y = 0, and then axis must be -y.\n"
        + "- centred_on {a, on, axes}: a's centre is on's along each of axes, distinct letters from xyz (\"z\", \"xz\").\n"
        + "- clear_of {a, b, min?}: a keeps at least min metres (default 0) from b.\n"
        + "- symmetric {a, b?, axis, at?}: a mirrors b across the plane axis = at (axis x, y or z; at default 0); b left out, a is symmetric in itself.\n"
        + "Every kind takes tolerance, in metres, more than 0, default 0.001. "
        + "Operands are part names (or mesh names, in a model with no part tree) and must exist when declared; a and on (or b) are two parts. "
        + "A part later deleted or emptied leaves its relationship kept. Declaring does not move anything. "
        + "One step for undo and a statement a script may run at its top level (a part function's body refuses it: relationships belong to the model). "
        + "Returns JSON {relationship:{name, kind, a, on|b, axis, axes, at, min, tolerance, each its kind has, defaults filled in}, replaced}. Like every call that changes the model, it also gives a relations block (held, broken, fixed) while the model has relationships; help gives its fields. "
        + "Errors, changing nothing, each naming its argument: a missing or unknown kind, an argument the kind does not take, a value out of range, an unknown part, a and on the same part. "
        + ExampleMarker + """{"name":"cab-seat","kind":"rests_on","a":"Cab","on":"Chassis"}""" + "\n"
        + """More: help {"tool":"relate"} gives a worked example on the rover, declaring six relationships.""";

    /// <summary>The worked example on the rover: each numbered line is a call, run as written by a test.</summary>
    public const string Reference =
        "relate stores a relationship; whether it holds is measured after every edit (see check and get_parts). "
        + "The fields stored are those the kind takes, with defaults written out: rests_on's axis -y, clear_of's min 0, symmetric's at 0 and every tolerance 0.001. "
        + "The second operand is on for rests_on and centred_on, and b for clear_of and symmetric; the other name is an error. "
        + "A model with a relationship is saved as Carve file version 14 (15 if a material also has layers, 16 with an LOD or a collision level, 17 with a graph slot's parameters), with relationships after parts, one per line in declaration order.\n"
        + "Worked example: the rover with six relationships, each holding as built; each line is a call:\n"
        + "1. open {\"path\":\"samples/rover.carve\"}\n"
        + "2. relate {\"name\":\"cab-seat\",\"kind\":\"rests_on\",\"a\":\"Cab\",\"on\":\"Chassis\"}\n"
        + "3. relate {\"name\":\"mast-seat\",\"kind\":\"rests_on\",\"a\":\"Mast\",\"on\":\"Chassis\"}\n"
        + "4. relate {\"name\":\"wheel-down\",\"kind\":\"rests_on\",\"a\":\"Wheel_FL\"}\n"
        + "5. relate {\"name\":\"cab-centre\",\"kind\":\"centred_on\",\"a\":\"Cab\",\"on\":\"Chassis\",\"axes\":\"z\"}\n"
        + "6. relate {\"name\":\"wheel-clear\",\"kind\":\"clear_of\",\"a\":\"Wheel_FL\",\"b\":\"Chassis\",\"min\":0.01}\n"
        + "7. relate {\"name\":\"front-pair\",\"kind\":\"symmetric\",\"a\":\"Wheel_FL\",\"b\":\"Wheel_FR\",\"axis\":\"z\"}\n"
        + "8. define_part {\"part\":\"Cab\",\"translation\":[0.5,0.85,0]}\n"
        + RelationsText + "\n"
        + "Step 8 lifts the Cab 0.05 off the chassis; its result ends:\n"
        + Step8Relations;

    /// <summary>What every model change reports of the relationships (T-339), in relate's help entry.</summary>
    public const string RelationsText =
        "After every call that changes the model (each edit, relate and unrelate, undo and open; a run_script once for the whole run, not per statement), "
        + "while the model has a relationship, the result gains relations:{held, broken:[{name, kind, new, measured, tolerance, message}], fixed:[names]}, "
        + "each relationship measured on the parts' live geometry (never a kept level): held counts those that hold; new marks one broken by this call (it held before); "
        + "fixed lists those this call mended. A broken relationship is a warning, never a refusal: the edit lands. At verbosity silent there is no block, and a model with no relationship gets none. "
        + "measured is {gap} for rests_on (null when a is not over on), {offset:{z}} for centred_on, {distance} for clear_of (null when one is inside the other past min plus the tolerance) and {worst} for symmetric (the farthest a vertex lies from the mirror of its nearest partner), in metres. "
        + "rests_on holds when the gap along axis to a face of on facing against axis is within the tolerance (touching from the side or from under is not resting); centred_on when the world bounds' centres differ by at most the tolerance on each axis; "
        + "clear_of when the surfaces do not cross (a point of one strictly inside the other, closed, counts as crossing), neither lies inside the other and the distance is at least min less the tolerance; "
        + "symmetric when every vertex of each lies within the tolerance of the mirror of one of the other's. A part deleted or emptied breaks its relationship: \"part Cab does not exist\" or \"part Cab has no geometry\". "
        + "check gives each broken one as a warning, and get_parts lists them all with their state.";

    /// <summary>The relations block of step 8 of the worked example, as the result gives it; a test finds it in the real result.</summary>
    public const string Step8Relations =
        "\"relations\":" + """{"held":5,"broken":[{"name":"cab-seat","kind":"rests_on","new":true,"measured":{"gap":0.05},"tolerance":0.001,"message":"Cab is 0.05 m above Chassis along -y"}],"fixed":[]}""";

    public static McpServerTool Create() => MeshToolSupport.Create<RelateTool>("relate", Text, WithVerbosity(new JsonObject
    {
        ["type"] = "object",
        ["properties"] = new JsonObject
        {
            ["name"] = new JsonObject { ["description"] = "The relationship's name; one the model has is replaced in place.", ["type"] = "string" },
            ["kind"] = new JsonObject { ["description"] = "rests_on, centred_on, clear_of or symmetric.", ["type"] = "string", ["enum"] = new JsonArray("rests_on", "centred_on", "clear_of", "symmetric") },
            ["a"] = new JsonObject { ["description"] = "The first part.", ["type"] = "string" },
            ["on"] = new JsonObject { ["description"] = "rests_on (left out: the ground, y = 0) and centred_on: the part a is on.", ["type"] = "string" },
            ["b"] = new JsonObject { ["description"] = "clear_of and symmetric (left out: a against itself): the second part.", ["type"] = "string" },
            ["axis"] = new JsonObject { ["description"] = "rests_on: +x -x +y -y +z -z, default -y. symmetric: x, y or z.", ["type"] = "string" },
            ["axes"] = new JsonObject { ["description"] = "centred_on: distinct letters from xyz, e.g. \"xz\".", ["type"] = "string" },
            ["at"] = new JsonObject { ["description"] = "symmetric: the mirror plane is axis = at, default 0.", ["type"] = "number" },
            ["min"] = new JsonObject { ["description"] = "clear_of: the least distance in metres, default 0.", ["type"] = "number" },
            ["tolerance"] = new JsonObject { ["description"] = "In metres, more than 0, default 0.001.", ["type"] = "number" },
        },
        ["required"] = new JsonArray("name", "kind", "a"),
    }));

    public CallToolResult Run(RequestContext<CallToolRequestParams> context, JsonElement? name = null, JsonElement? kind = null, JsonElement? a = null,
        JsonElement? on = null, JsonElement? b = null, JsonElement? axis = null, JsonElement? axes = null, JsonElement? at = null, JsonElement? min = null,
        JsonElement? tolerance = null, JsonElement? verbosity = null)
    {
        var errors = UnknownArguments("relate", context, "name", "kind", "a", "on", "b", "axis", "axes", "at", "min", "tolerance", "verbosity");
        var level = ReadVerbosity(verbosity, errors);
        var named = RequiredString("name", name, errors);
        var kindName = RequiredString("kind", kind, errors);
        var first = RequiredString("a", a, errors);
        var (onName, bName, axisText, axesText) = (OptionalString("on", on, errors), OptionalString("b", b, errors), OptionalString("axis", axis, errors), OptionalString("axes", axes, errors));
        var (atValue, minValue, toleranceValue) = (Real("at", at, errors), Real("min", min, errors), Real("tolerance", tolerance, errors));
        var found = Relationship.KindOf(kindName);
        if (kindName is not null && found is null) errors.Add($"kind: '{kindName}' is not a kind; the kinds are {Relationship.KindNames}");
        if (found is { } k)
        {
            // The second operand goes by on or b, by kind; the other name is one the kind does not take.
            var other = Relationship.SecondName(k) == "on" ? ("b", bName) : ("on", onName);
            if (other.Item2 is not null) errors.Add($"{other.Item1}: {Relationship.KindName(k)} takes no {other.Item1}; name its second part with {Relationship.SecondName(k)}");
        }
        if (errors.Count > 0) return Failed("relate", errors);

        var kindValue = found!.Value;
        var declared = Relationship.Declared(named!, kindValue, first!, Relationship.SecondName(kindValue) == "on" ? onName : bName,
            axisText, axesText, atValue, minValue, toleranceValue);
        var replaced = false;
        var done = store.Change("relate", model =>
        {
            if (Relationship.Problems(declared, model) is { Count: > 0 } problems)
                return (null, string.Join("; ", problems.Select(p => $"{p.Field}: {p.Problem}")));
            replaced = model.Relationships.Any(r => r.Name == declared.Name);
            return (model.WithRelationship(declared), null);
        }, out var problem);
        if (done is null) return Failed("relate", [problem!]);
        return Quiet(Ok(new Dictionary<string, object> { ["relationship"] = Body(declared), ["replaced"] = replaced }), level);
    }

    /// <summary>A relationship as the tools answer it: the fields its kind has, the second operand as on or b.</summary>
    public static Dictionary<string, object> Body(Relationship r)
    {
        var body = new Dictionary<string, object> { ["name"] = r.Name, ["kind"] = Relationship.KindName(r.Kind), ["a"] = r.A };
        if (r.B is not null) body[Relationship.SecondName(r.Kind)] = r.B;
        if (r.Axis is not null) body["axis"] = r.Axis;
        if (r.Axes is not null) body["axes"] = r.Axes;
        if (r.At is { } atPlane) body["at"] = atPlane;
        if (r.Min is { } least) body["min"] = least;
        body["tolerance"] = r.Tolerance;
        return body;
    }

    /// <summary>An optional finite number as a double (a relationship keeps its values as given), or a problem.</summary>
    private static double? Real(string name, JsonElement? value, List<string> errors)
    {
        if (Absent(value)) return null;
        if (value!.Value.ValueKind == JsonValueKind.Number && double.IsFinite(value.Value.GetDouble())) return value.Value.GetDouble();
        errors.Add($"{name}: expected a number, got {Describe(value.Value)}");
        return null;
    }
}

/// <summary>The <c>unrelate</c> tool (M-11, T-337): drops one relationship by name.</summary>
public sealed class UnrelateTool(ModelStore store)
{
    public const string Text =
        "Drops one relationship relate declared, by name: unrelate(name). The parts are unchanged. "
        + "One step for undo and a statement a script may run at its top level (a part function's body refuses it). "
        + "Returns JSON {unrelated: the name, relationships: [the names left, in order]}. "
        + "A name the model has no relationship of is a tool error that lists the ones it has, and changes nothing. "
        + ExampleMarker + """{"name":"cab-seat"}""" + "\n"
        + """More: help {"tool":"unrelate"} gives a worked example on the rover.""";

    /// <summary>The worked example on the rover: each numbered line is a call, run as written by a test.</summary>
    public const string Reference =
        "unrelate drops the relationship and nothing else; undo puts it back in its place. "
        + "Worked example: a relationship declared on the rover and dropped; each line is a call:\n"
        + "1. open {\"path\":\"samples/rover.carve\"}\n"
        + "2. relate {\"name\":\"cab-seat\",\"kind\":\"rests_on\",\"a\":\"Cab\",\"on\":\"Chassis\"}\n"
        + "3. unrelate {\"name\":\"cab-seat\"}";

    public static McpServerTool Create() => MeshToolSupport.Create<UnrelateTool>("unrelate", Text, WithVerbosity(new JsonObject
    {
        ["type"] = "object",
        ["properties"] = new JsonObject
        {
            ["name"] = new JsonObject { ["description"] = "The relationship to drop.", ["type"] = "string" },
        },
        ["required"] = new JsonArray("name"),
    }));

    public CallToolResult Run(RequestContext<CallToolRequestParams> context, JsonElement? name = null, JsonElement? verbosity = null)
    {
        var errors = UnknownArguments("unrelate", context, "name", "verbosity");
        var level = ReadVerbosity(verbosity, errors);
        var named = RequiredString("name", name, errors);
        if (errors.Count > 0) return Failed("unrelate", errors);
        var done = store.Change("unrelate", model =>
            model.Relationships.Any(r => r.Name == named)
                ? (model.WithoutRelationship(named!), null)
                : (null, $"name: no relationship named '{named}'; " + (model.Relationships.Count == 0
                    ? "the model has none"
                    : $"the relationships are {NameList.Quoted(model.Relationships.Select(r => r.Name))}")), out var problem);
        if (done is null) return Failed("unrelate", [problem!]);
        return Quiet(Ok(new { unrelated = named, relationships = done.Model.Relationships.Select(r => r.Name).ToArray() }), level);
    }
}
