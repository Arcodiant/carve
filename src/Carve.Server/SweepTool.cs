using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Carve.Core;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using static Carve.Server.MeshToolSupport;

namespace Carve.Server;

/// <summary>T-286: sweep, a flat outline carried along a path by Core's <see cref="Sweep"/>, closed, wound outward or inward (an interior mesh), UVs in metres.</summary>
public sealed class SweepTool(ModelStore store)
{
    public const string Example = """{"name":"frame","outline":[[0,0],[0.06,0],[0.06,0.02],[0.02,0.02],[0.02,0.06],[0,0.06]],"path":[[0,0,0],[1.2,0,0],[1.2,0.8,0],[0,0.8,0]],"closed":true,"up":[0,0,1]}""";

    public const string Text =
        "Defines one mesh of the model: a sweep, sweep(name, outline, path, closed, up, inward, ...), a flat outline carried along a path: a window frame round its opening, a cornice, a pipe. Closed, wound outward. "
        + "outline is at least 3 points [x, y] of a simple polygon in its own plane (any winding). path is 2 to 1,024 points [x, y, z] (3 or more when closed), metres. "
        + "Along the path the outline's x axis is the side vector (tangent x up) and its y axis is side x tangent; up is [x, y, z], default [0, 1, 0], fixed for the whole path (no rotation-minimising frame). "
        + "At each corner the outline is mitred: set on the bisecting plane and stretched across it, so the piece keeps its thickness. "
        + "An open path is capped at both ends with single faces (a cap may be concave); closed: true joins the last point to the first, with no caps. "
        + "inward: true winds it inward and marks the mesh interior (see define_mesh's interior), for seeing it from inside; check accepts it. "
        + "Naming, parts (define_part), the refusal to replace a mesh with morph targets unless drop_targets: true, and one step for undo are define_mesh's; a failed call changes nothing. "
        + "UVs are part-local metres, never mirrored: u is the distance round the outline, v the distance along the path's centreline; every edge is a seam. "
        + "It marks the mesh tiling, so check does not warn of UV overlap; unwrap before bake. "
        + "Returns what define_mesh returns: JSON {vertices, faces, edges, closed, bounds:{min,max}, warnings:[], deleted:{vertices:[], faces:[]}, split:[]}. "
        + "Errors name the argument (path[2]: ...) and change nothing: an outline that is degenerate, repeats a point or crosses itself; too few path points, a repeated point, a segment parallel to up, a corner turning more than 135 degrees, a segment too short for its corners' mitres or whose pitched corners twist its side faces, more than 1,024 points in the path or the outline, outline points x path points over 200,000, points or segments equal to within a millionth of the path's size. "
        + "One example (an L-section picture frame round a 1.2 x 0.8 rectangle):\n"
        + ExampleMarker + Example + "\n"
        + """More: help {"tool":"sweep"} gives the face, vertex and UV layout.""";

    public const string Reference =
        "sweep: ids and UVs.\n"
        + "Vertices: ring r is the outline's points in order, set at path point r, so a vertex's id is r times the outline's point count plus its index.\n"
        + "Faces: the sides, segment by segment (a closed path's last segment runs from its last point to its first), and within a segment each outline edge in order, the quad from ring a to ring b; then, on an open path, the start cap and the end cap, each one face. Every face is wound outward (inward with inward: true, the same order reversed).\n"
        + "Frame: tangent t of a segment, side s = t x up, the outline's y axis = s x t; the outline point (x, y) is at the path point + x s + y (s x t). A corner's ring lies in the plane bisecting the two tangents; a corner turning more than 135 degrees is refused (the stretch across the mitre is 1 / cos(half the turn), 2.6 at 135).\n"
        + "UVs in metres, u right and v down seen from outside (glTF's axes), so a face's UV area has the opposite sign to its winding and none is mirrored: a side's u is the distance round the outline (run in the direction that is not mirrored) and v the distance along the path's centreline from its first point; a cap's UVs are the outline's own metres, upright seen from outside: (x, -y) on a cap facing back along the path (the start) and (-x, -y) on one facing forward (the end, as prism's z = 0 cap). Caps share the metre range with the sides; the mesh is marked tiling, so check does not warn of it.\n"
        + "Planar sides: a side quad that check would call non-planar (a corner that turns and pitches) is two consecutive triangles, split from the quad's first corner (ring a, point j) to its third (ring b, point j + 1), so the faces after it have higher ids; a planar quad stays one face. A segment too short for the mitres at its two ends would fold the mesh and is refused, naming path[i] and the length it needs: at each end the mitre slides the outline's points along the segment by their reach from the path x tan(half the turn), and the two ends' slides must add up to less than the length (a square 0.2 wide centred on the path: 0.2 at 90 degrees, 0.48 at 135). That is exact on a planar bend; on a corner that both turns and pitches, a short segment is refused if its mitres could fold it, sometimes even where the result would not fold. Where the corners pitch, the two rings can also twist across each other with every point still ahead: each segment's side faces are tested as the sweep would place them, and a segment with one that would cross itself is refused, naming path[i] (it needs a longer segment or gentler corners).\n"
        + ExampleMarker + Example;

    public static McpServerTool Create() => MeshToolSupport.Create<SweepTool>("sweep", Text, WithVerbosity(new JsonObject
    {
        ["type"] = "object",
        ["properties"] = new JsonObject
        {
            ["name"] = new JsonObject { ["description"] = "The mesh's name as define_mesh takes it; default mesh. An existing name replaces that mesh.", ["type"] = "string" },
            ["outline"] = new JsonObject
            {
                ["description"] = "At least 3 points [x, y], metres, in the outline's own plane: a simple polygon.",
                ["type"] = "array",
                ["minItems"] = 3,
                ["items"] = new JsonObject { ["type"] = "array", ["items"] = new JsonObject { ["type"] = "number" }, ["minItems"] = 2, ["maxItems"] = 2 },
            },
            ["path"] = new JsonObject
            {
                ["description"] = "2 to 1,024 points [x, y, z], metres (3 or more when closed); no two in a row equal, no segment parallel to up, no corner turning more than 135 degrees.",
                ["type"] = "array",
                ["minItems"] = 2,
                ["maxItems"] = Sweep.MaxPathPoints,
                ["items"] = Vec3Schema("A path point [x, y, z]."),
            },
            ["closed"] = new JsonObject { ["description"] = "Default false. true joins the last path point to the first, with no caps.", ["type"] = "boolean" },
            ["up"] = Vec3Schema("Default [0, 1, 0]. The side vector is tangent x up."),
            ["inward"] = new JsonObject { ["description"] = "Default false. true winds the mesh inward and marks it interior.", ["type"] = "boolean" },
            ["drop_targets"] = new JsonObject { ["description"] = "As define_mesh: true replaces a mesh that has morph targets and drops them.", ["type"] = "boolean" },
        },
        ["required"] = new JsonArray("outline", "path"),
    }));

    public CallToolResult Run(RequestContext<CallToolRequestParams> context, JsonElement? name = null, JsonElement? outline = null, JsonElement? path = null, JsonElement? closed = null,
        JsonElement? up = null, JsonElement? inward = null, JsonElement? drop_targets = null, JsonElement? verbosity = null)
    {
        var errors = UnknownArguments("sweep", context, "name", "outline", "path", "closed", "up", "inward", "drop_targets", "verbosity");
        var level = ReadVerbosity(verbosity, errors);
        var dropTargets = OptionalBool("drop_targets", drop_targets, errors);
        var isClosed = OptionalBool("closed", closed, errors);
        var isInward = OptionalBool("inward", inward, errors);
        var meshName = NameArgument(name, errors);

        var points = new List<Vector2>();
        var parsed = true;
        if (Absent(outline)) { errors.Add("outline: required but missing"); parsed = false; }
        else if (outline!.Value.ValueKind != JsonValueKind.Array) { errors.Add($"outline: expected an array of [x, y], got {Describe(outline.Value)}"); parsed = false; }
        else
            foreach (var (item, i) in outline.Value.EnumerateArray().Select((e, i) => (e, i)))
            {
                var at = $"outline[{i}]";
                if (item.ValueKind != JsonValueKind.Array || item.GetArrayLength() != 2) { errors.Add($"{at}: expected 2 numbers [x, y], got {Describe(item)}"); parsed = false; continue; }
                var xy = new[] { 0, 1 }.Select(k => Number($"{at}[{k}]", item[k], errors)).ToArray();
                if (xy.Any(v => v is null)) { parsed = false; continue; }
                points.Add(new(xy[0]!.Value, xy[1]!.Value));
            }

        var route = new List<Vector3>();
        if (Absent(path)) { errors.Add("path: required but missing"); parsed = false; }
        else if (path!.Value.ValueKind != JsonValueKind.Array) { errors.Add($"path: expected an array of [x, y, z], got {Describe(path.Value)}"); parsed = false; }
        else if (path.Value.GetArrayLength() > Sweep.MaxPathPoints) { errors.Add($"path: {path.Value.GetArrayLength()} points; at most {Sweep.MaxPathPoints}"); parsed = false; }
        else
            foreach (var (item, i) in path.Value.EnumerateArray().Select((e, i) => (e, i)))
            {
                if (Vec3($"path[{i}]", item, errors) is { } p) route.Add(p); else parsed = false;
            }

        var upVector = Absent(up) ? Vector3.UnitY : Vec3("up", up, errors);
        if (upVector is null) parsed = false;
        if (parsed && errors.Count == 0) errors.AddRange(Sweep.Problems(points, route, isClosed, upVector!.Value));
        if (errors.Count > 0) return Failed("sweep", errors);

        if (TryBuild("sweep", () => Sweep.Build(points, route, isClosed, upVector!.Value, isInward), out var refusal) is not { } mesh) return refusal!;
        return DefineGenerated(store, "sweep", meshName, mesh, dropTargets, level, isInward, tiling: true);
    }
}
