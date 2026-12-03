using System.Text.Json;
using System.Text.Json.Nodes;
using Carve.Core;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using static Carve.Server.MeshToolSupport;

namespace Carve.Server;

/// <summary>T-284: wall, a wall with rectangular openings built by Core's <see cref="Wall"/>, closed, wound outward, UVs in metres, as define_mesh answers.</summary>
public sealed class WallTool(ModelStore store)
{
    public const string Example = """{"name":"wall","length":4,"height":2.5,"thickness":0.3,"openings":[{"x":0.6,"y":1,"width":1,"height":1.2},{"x":2.6,"y":0,"width":0.9,"height":2.1}]}""";

    public const string Text =
        "Defines one mesh of the model: a wall, wall(name, length, height, thickness, openings, ...), closed and wound outward. "
        + "It runs from x = 0 to length and y = 0 to height, z from -thickness/2 to +thickness/2 (centred on its thickness). "
        + "openings is up to 64 of {x, y, width, height} in metres, measured from the wall's left end and its floor, each cut through the whole thickness: a window (y above 0) is a hole in the front and back faces, a door (y = 0) a notch in their outline. "
        + "Naming, parts (define_part), the refusal to replace a mesh with morph targets unless drop_targets: true, and one step for undo are define_mesh's; a failed call changes nothing. "
        + "UVs are part-local metres, never mirrored seen from outside, every edge a seam. "
        + "It marks the mesh tiling, so check does not warn of UV overlap; unwrap before bake. "
        + "Returns what define_mesh returns: JSON {vertices, faces, edges, closed, bounds:{min,max}, warnings:[], deleted:{vertices:[], faces:[]}, split:[]}. "
        + "Errors name the argument (openings[1]: ...) and change nothing: a size not above 0 or not finite, an opening that leaves the wall (past either end, or below the floor), touches its ends or reaches its top, two openings that overlap or touch, more than 64 openings. "
        + "One example:\n"
        + ExampleMarker + Example + "\n"
        + """More: help {"tool":"wall"} gives the face and UV layout.""";

    public const string Reference =
        "wall: ids and UVs.\n"
        + "Vertices: the front (+z) outline, then the back's copy of it (each id plus the outline's count), then each window's four corners, front then back. "
        + "The outline runs (0,0), each door's four corners (bottom left, top left, top right, bottom right) in x order, (length,0), (length,height), (0,height); a door is a notch in it.\n"
        + "Faces: front (holes in opening order), back, top, the bottom pieces left to right (a door splits it), the left end, the right end, then for each opening in order its left jamb, right jamb, head and, for a window, its sill.\n"
        + "UVs in metres, u right and v down seen from outside (glTF's axes), so a face's UV area has the sign of its winding and none is mirrored: front (x, -y); back (length - x, -y), so a texture reads the same from behind; top (x, z); bottom pieces (x, -z); the ends and jambs (+-z, -y); head (x, -z); sill (x, z). Every edge is a seam.\n"
        + "An opening that touches the wall's end is refused as leaving it: it would leave no wall beside it.\n"
        + ExampleMarker + Example;

    public static McpServerTool Create() => MeshToolSupport.Create<WallTool>("wall", Text, WithVerbosity(new JsonObject
    {
        ["type"] = "object",
        ["properties"] = new JsonObject
        {
            ["name"] = new JsonObject { ["description"] = "The mesh's name as define_mesh takes it; default mesh. An existing name replaces that mesh.", ["type"] = "string" },
            ["length"] = PositiveNumber("Along x, metres, above 0."),
            ["height"] = PositiveNumber("Along y, metres, above 0."),
            ["thickness"] = PositiveNumber("Along z, metres, above 0; the wall is centred on z = 0."),
            ["openings"] = new JsonObject
            {
                ["description"] = "At most 64 openings {x, y, width, height}, metres from the left end and the floor; y = 0 is a door.",
                ["type"] = "array",
                ["maxItems"] = Wall.MaxOpenings,
                ["items"] = new JsonObject
                {
                    ["type"] = "object",
                    ["properties"] = new JsonObject { ["x"] = new JsonObject { ["type"] = "number" }, ["y"] = new JsonObject { ["type"] = "number" }, ["width"] = PositiveNumber("Metres."), ["height"] = PositiveNumber("Metres.") },
                    ["required"] = new JsonArray("x", "y", "width", "height"),
                },
            },
            ["drop_targets"] = new JsonObject { ["description"] = "As define_mesh: true replaces a mesh that has morph targets and drops them.", ["type"] = "boolean" },
        },
        ["required"] = new JsonArray("length", "height", "thickness"),
    }));

    private static JsonObject PositiveNumber(string text) => new() { ["description"] = text, ["type"] = "number", ["exclusiveMinimum"] = 0 };

    public CallToolResult Run(RequestContext<CallToolRequestParams> context, JsonElement? name = null, JsonElement? length = null, JsonElement? height = null,
        JsonElement? thickness = null, JsonElement? openings = null, JsonElement? drop_targets = null, JsonElement? verbosity = null)
    {
        var errors = UnknownArguments("wall", context, "name", "length", "height", "thickness", "openings", "drop_targets", "verbosity");
        var level = ReadVerbosity(verbosity, errors);
        var dropTargets = OptionalBool("drop_targets", drop_targets, errors);
        var meshName = OptionalString("name", name, errors);
        if (meshName is not null && Model.NameProblem(meshName) is { } nameProblem) errors.Add($"name: {nameProblem}");
        meshName ??= Model.DefaultName;

        var l = Number("length", length, errors);
        var h = Number("height", height, errors);
        var t = Number("thickness", thickness, errors);
        var list = new List<WallOpening>();
        var parsed = true;
        if (!Absent(openings))
        {
            if (openings!.Value.ValueKind != JsonValueKind.Array) errors.Add($"openings: expected an array, got {Describe(openings.Value)}");
            else if (openings.Value.GetArrayLength() > Wall.MaxOpenings) errors.Add($"openings: {openings.Value.GetArrayLength()} openings; at most {Wall.MaxOpenings}");
            else
                foreach (var (item, i) in openings.Value.EnumerateArray().Select((e, i) => (e, i)))
                {
                    var at = $"openings[{i}]";
                    if (item.ValueKind != JsonValueKind.Object) { errors.Add($"{at}: expected an object {{x, y, width, height}}, got {Describe(item)}"); parsed = false; continue; }
                    foreach (var key in item.EnumerateObject().Select(p => p.Name).Where(k => k is not ("x" or "y" or "width" or "height")))
                        errors.Add($"{at}: unknown key '{key}'; it takes x, y, width, height");
                    var values = new[] { "x", "y", "width", "height" }.Select(k => Number($"{at}.{k}", item.TryGetProperty(k, out var v) ? v : null, errors)).ToArray();
                    if (values.Any(v => v is null)) { parsed = false; continue; }
                    list.Add(new(values[0]!.Value, values[1]!.Value, values[2]!.Value, values[3]!.Value));
                }
        }
        if (l is { } && h is { } && t is { } && parsed && errors.Count == 0) errors.AddRange(Wall.Problems(l.Value, h.Value, t.Value, list));
        if (errors.Count > 0) return Failed("wall", errors);

        var mesh = Wall.Build(l!.Value, h!.Value, t!.Value, list);
        // The refusals are define_mesh's, made under the store's write lock with the push; one push, so one undo step.
        if (store.Define(meshName, mesh, "wall", ReplaceRefusal("wall", meshName, dropTargets), out var refusal, tiling: true) is null)
            return Failed("wall", [refusal!]);
        var body = Report(mesh, level);
        body["deleted"] = Deleted(DeletedElements.None);
        body["split"] = Split([]);
        return Quiet(Ok(body), level);
    }
}
