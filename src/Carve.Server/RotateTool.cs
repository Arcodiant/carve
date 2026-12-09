using System.Text.Json;
using System.Text.Json.Nodes;
using Carve.Core;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using static Carve.Server.MeshToolSupport;

namespace Carve.Server;

public sealed class RotateTool(ModelStore store)
{
    /// <summary>The sentences rotate and scale share: what they pick, the pivot, the morph target option and the result.</summary>
    internal static string Shared(string verb, string option) =>
        "Give any mix of vertices, edges and faces, with move's ids and rules: every vertex they touch is " + verb + " once; at least one is required (vertices {\"where\":\"all\"} takes the whole mesh). "
        + "pivot is an optional point [x, y, z] in the mesh's coordinates (1 unit = 1 m, Y up); without it the pivot is the centre of the axis-aligned bounds of the vertices " + verb + ". "
        + "With symmetric the pivot (given, or by default from the + side and on-plane vertices) is the + side's; a - side vertex is " + verb + " about the pivot's mirror image across the plane, so the two sides stay mirrored. "
        + "Positions are all that change: ids, face loops, UVs, seams, groups and weights stay as move keeps them, and the counts stay the same. "
        + "A morph target's deltas are kept as they are by default, as move keeps them; " + option + " true " + (verb == "turned" ? "turns" : "scales") + " each moved vertex's deltas with it. "
        + "Moving some corners of a face off its plane gives a non-planar warning on a flat mesh, none on a smooth one (select faces where non_planar). "
        + "Returns move's JSON report {vertices, faces, edges, closed, bounds:{min,max}, warnings:[], created, deleted, split (always empty), moved: the vertices " + verb + ", {count, first: the first 10 ids, ascending} at the default summary verbosity and the whole ascending id list at full}. ";

    internal static string Refusals(string own) =>
        "Bad input (an unknown vertex or face id, a pair that is not an edge, nothing listed, " + own + ", a non-finite pivot, an argument the tool does not take) is a tool error "
        + "that lists every problem by element, e.g. faces[6]; the mesh is left unchanged and nothing is added to undo. "
        + "So is a result in which a face would cross itself (a bow-tie), checked for the call as a whole. "
        + "Needs a mesh, from define_mesh or open, first; when the model has several meshes, mesh names the one to change. ";

    public const string Option = "transform_targets";

    public static readonly string Text =
        "Turns parts of the current mesh about an axis through a pivot. "
        + Shared("turned", Option)
        + "axis is \"x\", \"y\" or \"z\", or a direction [x, y, z] (any non-zero length; it is normalised). angle is in degrees, by the right hand: a positive angle turns counter-clockwise seen from the axis's tip looking back at the pivot. "
        + "A multiple of 90 about x, y or z is exact: a quarter turn about z puts (1, 0, 0) on (0, 1, 0) with no rounding. "
        + Refusals("a zero or non-finite axis, an angle that is not finite or a whole number of turns (a multiple of 360), a turn that moves no vertex")
        + PartSpaceText
        + SymmetricText
        + "Worked example on define_mesh's unit cube, turning the top face (face 3, y = 1) 45 degrees about y about its own centre:\n"
        + ExampleMarker + """{"faces":[3],"axis":"y","angle":45}"""
        + "\nWith symmetric, on a box centred on the origin (primitive box, whose face 5 is +x), tilting the +x face 10 degrees about z tilts the -x face the mirrored way:\n"
        + ExampleMarker + """{"faces":[5],"axis":"z","angle":10,"symmetric":"x"}""";

    internal static JsonObject Selection(string verb) => new()
    {
        ["vertices"] = new JsonObject
        {
            ["description"] = $"Vertex ids to {verb}.",
            ["type"] = "array",
            ["items"] = new JsonObject { ["type"] = "integer" },
        },
        ["edges"] = new JsonObject
        {
            ["description"] = $"Edges to {verb}, each a [a, b] pair of vertex ids joined by an edge; both ends are taken.",
            ["type"] = "array",
            ["items"] = new JsonObject
            {
                ["type"] = "array",
                ["items"] = new JsonObject { ["type"] = "integer" },
                ["minItems"] = 2,
                ["maxItems"] = 2,
            },
        },
        ["faces"] = new JsonObject
        {
            ["description"] = $"Face ids to {verb}; every corner is taken.",
            ["type"] = "array",
            ["items"] = new JsonObject { ["type"] = "integer" },
        },
        ["pivot"] = Vec3Schema("The point [x, y, z] to " + verb + " about, in the mesh's coordinates; by default the centre of the bounds of the vertices taken."),
        [Option] = new JsonObject
        {
            ["description"] = $"true to {verb} each moved vertex's morph target deltas with it; by default they are kept as they are.",
            ["type"] = "boolean",
        },
    };

    public static McpServerTool Create()
    {
        var properties = Selection("turn");
        properties["symmetric"] = SymmetricSchema("turned");
        properties["axis"] = AxisSchema("\"x\", \"y\" or \"z\", or a non-zero direction [x, y, z].");
        properties["angle"] = new JsonObject { ["description"] = "Degrees, right hand about the axis.", ["type"] = "number" };
        return MeshToolSupport.Create<RotateTool>("rotate", Text, WithVerbosity(WithMesh(new JsonObject
        {
            ["type"] = "object",
            ["properties"] = properties,
            ["required"] = new JsonArray("axis", "angle"),
        })));
    }

    public CallToolResult Run(RequestContext<CallToolRequestParams> context,
        JsonElement? vertices = null, JsonElement? edges = null, JsonElement? faces = null, JsonElement? axis = null, JsonElement? angle = null,
        JsonElement? pivot = null, JsonElement? transform_targets = null, JsonElement? symmetric = null, JsonElement? mesh = null, JsonElement? verbosity = null)
    {
        var errors = UnknownArguments("rotate", context, "vertices", "edges", "faces", "axis", "angle", "pivot", Option, "symmetric", "mesh", "verbosity");
        var level = ReadVerbosity(verbosity, errors);
        var name = MeshName(mesh, errors);
        var v = Ids("vertices", vertices, errors);
        var e = Pairs("edges", edges, errors);
        var f = Ids("faces", faces, errors);
        var turnAxis = Axis("axis", axis, errors);
        // Read as float to range-check it as every number is, then worked in double.
        var degrees = Number("angle", angle, errors) is null ? 0 : angle!.Value.GetDouble();
        var about = Pivot(pivot, errors);
        var targets = OptionalBool(Option, transform_targets, errors);
        var plane = Symmetric(symmetric, errors);
        if (errors.Count > 0) return Failed("rotate", errors);

        return Edit(store, "rotate", name, m => MeshEdits.Rotate(m, v, e, f, turnAxis!.Value, degrees, about, targets, plane),
            (body, result) => body["moved"] = Moved(result.MovedVertices, level), level);
    }
}
