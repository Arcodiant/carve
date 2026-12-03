using System.Text.Json;
using System.Text.Json.Nodes;
using Carve.Core;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using static Carve.Server.MeshToolSupport;

namespace Carve.Server;

/// <summary>The <c>align</c> tool (T-306): <see cref="Align"/> on the store's mesh, reported as move is, with the offset.</summary>
public sealed class AlignTool(ModelStore store)
{
    public const string Text =
        "Moves a whole mesh along one axis so that a bound of it sits on a target, without working out the offset. "
        + "axis is x, y or z; side is min, centre or max of the mesh's bounds on that axis (the bounds the report gives: the vertices its faces use). "
        + "to is a number, or {mesh, side} naming another mesh's bound (min, centre or max) on the same axis; gap (default 0) is added to the target along the axis. "
        + "Every vertex of the mesh moves by the one offset, as a move of the whole mesh does: ids, colours, UVs, weights and morph target deltas are kept. "
        + "A mesh already in place is a success with offset [0, 0, 0]. Each mesh's bounds are in its own coordinates (a part's own space in a part tree, not the placed one). "
        + "Returns JSON {vertices, faces, edges, closed, bounds:{min,max}, warnings:[], created:{vertices:[],faces:[]}, deleted:{vertices:[], faces:[]}, split:[], offset:[dx, dy, dz]}; created, deleted and split are always empty. "
        + "Bad input (an axis or side not in its list, to neither a number nor {mesh, side}, to naming the mesh being moved, an unknown mesh, a mesh with no faces, an argument align does not take) is a tool error naming the argument; the mesh is left unchanged and nothing is added to undo. "
        + "One undo step undoes it. Needs a mesh, from define_mesh or open, first; when the model has several meshes, mesh names the one to move. "
        + "Worked example, resting the mesh lamp on the mesh table (lamp's lowest point on table's highest):\n"
        + ExampleMarker + """{"mesh":"lamp","axis":"y","side":"min","to":{"mesh":"table","side":"max"}}""" + "\n"
        + "Centring the mesh on x = 0, and hanging it 0.1 below y = 2:\n"
        + ExampleMarker + """{"axis":"x","side":"centre","to":0}""" + "\n"
        + ExampleMarker + """{"axis":"y","side":"max","to":2,"gap":-0.1}""";

    private static JsonObject Side(string description) => new()
    {
        ["description"] = description,
        ["type"] = "string",
        ["enum"] = new JsonArray("min", "centre", "max"),
    };

    public static McpServerTool Create() => MeshToolSupport.Create<AlignTool>("align", Text, WithVerbosity(WithMesh(new JsonObject
    {
        ["type"] = "object",
        ["properties"] = new JsonObject
        {
            ["axis"] = new JsonObject { ["description"] = "The axis to move along: x, y or z.", ["type"] = "string", ["enum"] = new JsonArray("x", "y", "z") },
            ["side"] = Side("The bound of this mesh to place: min, centre or max on the axis."),
            ["to"] = new JsonObject
            {
                ["description"] = "The target: a number on the axis, or {mesh, side}, another mesh's bound on the same axis.",
                ["anyOf"] = new JsonArray(
                    new JsonObject { ["type"] = "number" },
                    new JsonObject
                    {
                        ["type"] = "object",
                        ["properties"] = new JsonObject
                        {
                            ["mesh"] = new JsonObject { ["description"] = "The other mesh's name.", ["type"] = "string" },
                            ["side"] = Side("Its bound: min, centre or max on the axis."),
                        },
                        ["required"] = new JsonArray("mesh", "side"),
                        ["additionalProperties"] = false,
                    }),
            },
            ["gap"] = new JsonObject { ["description"] = "Added to the target along the axis (default 0).", ["type"] = "number" },
        },
        ["required"] = new JsonArray("axis", "side", "to"),
    })));

    public CallToolResult Run(RequestContext<CallToolRequestParams> context,
        JsonElement? axis = null, JsonElement? side = null, JsonElement? to = null, JsonElement? gap = null, JsonElement? mesh = null, JsonElement? verbosity = null)
    {
        var errors = UnknownArguments("align", context, "axis", "side", "to", "gap", "mesh", "verbosity");
        var level = ReadVerbosity(verbosity, errors);
        var name = MeshName(mesh, errors);
        var a = RequiredString("axis", axis, errors) switch
        {
            null => -1,
            "x" => 0,
            "y" => 1,
            "z" => 2,
            var other => Problem(errors, $"axis: expected x, y or z, got \"{other}\"", -1),
        };
        var s = ReadSide("side", side, errors);
        var g = Number("gap", gap, errors, required: false) ?? 0;
        float? value = null;
        string? toMesh = null;
        AlignSide? toSide = null;
        if (Absent(to)) errors.Add("to: required but missing");
        else if (to!.Value.ValueKind == JsonValueKind.Number) value = Number("to", to, errors);
        else if (to.Value.ValueKind == JsonValueKind.Object)
        {
            foreach (var p in to.Value.EnumerateObject())
                if (p.Name is not ("mesh" or "side")) errors.Add($"to.{p.Name}: not a field of to; its fields are mesh, side");
            toMesh = RequiredString("to.mesh", to.Value.TryGetProperty("mesh", out var m) ? m : null, errors);
            toSide = ReadSide("to.side", to.Value.TryGetProperty("side", out var ts) ? ts : null, errors);
        }
        else errors.Add($"to: expected a number or {{mesh, side}}, got {Describe(to.Value)}");
        if (errors.Count > 0) return Failed("align", errors);

        var offset = System.Numerics.Vector3.Zero;
        return Edit(store, "align", name, (model, target) => toMesh is null
                ? Align.Place(target.Mesh, a, s!.Value, (double)value!.Value + g, out offset)
                : Align.PlaceAgainst(model, target, a, s!.Value, toMesh, toSide!.Value, g, out offset),
            (body, _) => body["offset"] = Array(offset), level);
    }

    private static T Problem<T>(List<string> errors, string problem, T value)
    {
        errors.Add(problem);
        return value;
    }

    private static AlignSide? ReadSide(string name, JsonElement? value, List<string> errors) => RequiredString(name, value, errors) switch
    {
        null => null,
        "min" => AlignSide.Min,
        "centre" => AlignSide.Centre,
        "max" => AlignSide.Max,
        var other => Problem<AlignSide?>(errors, $"{name}: expected min, centre or max, got \"{other}\"", null),
    };
}
