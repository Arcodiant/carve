using System.Text.Json;
using System.Text.Json.Nodes;
using Carve.Core;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using static Carve.Server.MeshToolSupport;

namespace Carve.Server;

/// <summary>The <c>bevel</c> tool (T-256): <see cref="MeshBevel.Bevel"/> on the store's mesh, reported as every edit is; it decides no geometry.</summary>
public sealed class BevelTool(ModelStore store)
{
    /// <summary>The worked example's block (1.0 x 0.6 x 0.6, front at +z), the M-39 agreed block; <c>samples/bevelled-block.carve</c> is it bevelled.</summary>
    public const string Block =
        """{"vertices":[[-0.5,0,0.3],[0.5,0,0.3],[0.5,0.6,0.3],[-0.5,0.6,0.3],[-0.5,0,-0.3],[0.5,0,-0.3],[0.5,0.6,-0.3],[-0.5,0.6,-0.3]],"faces":[[0,1,2,3],[5,4,7,6],[1,5,6,2],[4,0,3,7],[3,2,6,7],[4,5,1,0]]}""";

    public const string Example = """{"edges":[[3,2],[2,6],[6,7],[1,2]],"width":0.1}""";

    public const string Example3 = """{"edges":[[3,2],[2,6],[6,7],[1,2]],"width":0.1,"segments":3}""";

    public const string Text =
        "Rounds edges: each listed edge between two faces is replaced by a strip of segments quads (a flat chamfer at 1, an arc at more) width metres in along each of its two faces. "
        + "edges is a list of [a, b] vertex id pairs, as mark_edges takes them, each an edge of two faces; width is the distance in metres, finite and above 0; segments is a whole number 1 to 8, default 1. "
        + "Any vertex works, whatever its edge count: where listed edges meet, a corner is made (a mitre, a triangle or quad patch, or n-gon rings; a corner of 4 or more points may be non-planar, and check says so), a lone edge ends flat. "
        + "A concave edge is filleted (it adds material). "
        + "No vertex moves: each end vertex of a listed edge is deleted and new ones are appended. "
        + "The new faces are unmapped (no UVs), so finish with project_uvs or unwrap; the neighbouring faces keep their UVs. "
        + "Rims inherit the edge's mark at every segment count: a hard edge gives hard rims, a soft one soft, a seam seamed; so mark an edge hard before rounding it on a smooth mesh to keep its two neighbours flat. The new edges where a strip ends on an unbevelled face or meets another strip in a mitre come out soft at every segment count, and at 2 or more segments the lines between a round's strips and its corner faces lie inside one round surface and come out soft too, whatever the marks; an unlisted edge keeps its mark, so on a smooth mesh mark the sharp ones hard after the bevel (help has the recipe). "
        + "A face value (colour, material, group) is kept on a new face only where the faces it joins agree, else it is left unset. "
        + "Returns JSON {vertices, faces, edges, closed, bounds:{min,max}, warnings:[], created:{vertices:[],faces:[]}, deleted:{vertices:[],faces:[]}, split:[], chamfers:[{edge,faces}], corners:[{vertex,faces}]}: chamfers has each listed edge's segments strip faces in order from the rim on its first face, edge as [low, high]; corners has the faces of each vertex where a corner was made; the lists are {count, first} with the first 10 at summary, whole at full. "
        + "Bad input (a pair that is not an edge, one listed twice, an edge on one face or on more than two, an edge on a hole's loop, a face corner of 180 degrees or more at a bevelled vertex, a mitre whose chamfers reach the unlisted edge at different distances, a corner polygon that crosses itself, a width that is not above 0 or too wide to fit, segments outside 1 to 8, an argument bevel does not take) is a tool error that lists every problem, and the mesh is unchanged. "
        + "One undo step undoes the whole bevel. Needs a mesh, from define_mesh or open, first; when the model has several meshes, mesh names the one to bevel. "
        + PartSpaceText
        + "Worked example on this block (define_mesh {vertices, faces}; x -0.5..0.5, y 0..0.6, z -0.3..0.3): the top-front, top-right, top-back and front-right vertical edges at 0.1, then the same with segments 3 for a round:\n"
        + "Block: " + Block + "\n"
        + ExampleMarker + Example + "\n"
        + ExampleMarker + Example3 + "\n"
        + """More: help {"tool":"bevel"} gives each corner case, every refusal, the angle recipe and why the new faces are unmapped.""";

    public const string Reference =
        "bevel, in full.\n"
        + "Corners, by the listed edges at a vertex. 1 listed edge ends there flat (at 4 or more edges the unlisted edges take a point at exactly width along them). "
        + "2 listed edges (a mitre): their chamfers meet along one new edge, which needs both to reach the unlisted edge at the same distance; two edges passing straight through a vertex make no corner face. "
        + "3 listed edges at a 3-edge vertex (a box corner): a triangle at 1 segment; at 2 or more a patch of quads (on the sphere of the corner at a box corner, else blended from the three arcs), k=2 3 quads, k=3 6 quads and a triangle, k=4 12 quads. "
        + "Any other corner of 3 or more points (a 4-edge mouth corner, a pyramid apex) is one n-gon at 1 segment, and at 2 or more rings: a stack of floor(segments/2) polygons in each gap between two arcs, then a centre polygon. "
        + "A corner polygon of 4 or more points may be non-planar and is kept whole; check reports it. A concave edge rounds with the same arc, tangent to both faces, and adds material (a fillet).\n"
        + "The answer: created.faces lists every new face: each listed edge's segments strip quads in order, edges ascending by [low, high], the first on the rim in the face that runs low to high, then each corner vertex's faces by ascending vertex; chamfers[i].faces and corners[i].faces name them. "
        + "created.vertices: the one-segment points, then each arc's segments - 1 points, then the patch points.\n"
        + "Layers: new faces carry no UVs, so they are unmapped: the offset strip has no surface the old map could continue, and a guess would stretch; map them with project_uvs or unwrap. "
        + "The faces that touch the bevel keep their UVs, lerped to the new points. A rim is hard when its bevelled edge was hard and seamed when it was a seam, at every segment count; the edges between segments, inside a patch, between rings and, at 2 or more segments, between a strip and its corner faces are soft whatever the marks (one round surface; a seam there follows its faces' agreement as before: a hard cube rounded at 3 segments has 24 hard edges, its rims), the new edges where a strip ends on an unbevelled face or meets another strip in a mitre come out soft at every segment count (on the block with every edge hard, one edge rounded leaves 2 of them over 60 degrees soft at 1 segment, 4 at 2, 6 at 3); at 1 segment the sides of a corner polygon take what their faces' other sides agree on; an edge not listed keeps its mark. "
        + "A hard rim keeps its neighbours flat, and it creases where it meets another hard edge at a vertex (the renderer splits a corner there); a rim end with no other hard edge stays joined. "
        + "Colours and materials are kept where the faces a new face joins agree; groups keep those they share. Weights and morph targets blend to the new points.\n"
        + "Smoothing by angle, a recipe with no argument: select {\"kind\":\"edges\",\"where\":\"angle > 30\"}, then mark_edges {\"edges\":<that list>,\"hard\":true}, then set_shading smooth: the edges sharper than 30 degrees stay hard, the rest smooth. That is for a mesh with no rounds. After a bevel the threshold must sit above the angle between a round's segments, the edge's turn / segments (a square edge turns 90; an edge 45 degrees between its faces turns 135, so 2 segments leave 67.5), and below the sharpest edge left unbevelled, or the round's own edges turn hard and facet it (as angle > 30 does). angle > 60 holds after 3 or more segments on any edge (a turn is under 180, a third of it under 60), and after 2 only where every rounded edge is more than 60 degrees between its faces; else use more segments or a higher threshold.\n"
        + "Refusals, each naming its element: width: {w} is not a width: give a finite distance above 0. segments: {n} is not a segment count: give a whole number from 1 to 8. "
        + "edges[k]: [a, b] is not an edge of the mesh; select with kind edges lists the real edges. edges[k]: [a, b] is listed already, at edges[j]. "
        + "edges[k]: [a, b] is on {n} face(s): bevel chamfers an edge between two faces. edges[k]: [a, b] is on a hole's loop of faces[f]: bevel does not chamfer a hole's edge. "
        + "vertices[v]: its edge [v, c] is on {n} face(s), or its faces form more than one fan, or do not close in one disc: bevel makes a corner only where the faces round a vertex close in one disc. "
        + "vertices[v]: its corner polygon of {n} points crosses itself: bevel closes a corner only with a simple polygon (no width fixes it). "
        + "faces[f]: its corner at vertices[v] is 180 degrees or more: bevel's offsets meet only in a convex corner. "
        + "vertices[v]: the chamfers reach edge [v, c] at {d1} and {d2} from it: a mitre needs one point there. "
        + "width: {w} is too large for edge [lo, hi]: its offsets cross or pass its end by {d}; widths below {max} fit.\n"
        + "Worked example on the block: define_mesh " + Block + "\n"
        + ExampleMarker + Example + "\n"
        + ExampleMarker + Example3;

    public static McpServerTool Create() => MeshToolSupport.Create<BevelTool>("bevel", Text, WithVerbosity(WithMesh(new JsonObject
    {
        ["type"] = "object",
        ["properties"] = new JsonObject
        {
            ["edges"] = new JsonObject
            {
                ["description"] = "The edges to chamfer, each a pair [a, b] of vertex ids (either order) that is an edge of two faces.",
                ["type"] = "array",
                ["items"] = new JsonObject
                {
                    ["type"] = "array",
                    ["items"] = new JsonObject { ["type"] = "integer" },
                    ["minItems"] = 2,
                    ["maxItems"] = 2,
                },
                ["minItems"] = 1,
            },
            ["width"] = new JsonObject
            {
                ["description"] = "How far in metres the chamfer reaches along each face from the edge: finite and above 0.",
                ["type"] = "number",
            },
            ["segments"] = new JsonObject
            {
                ["description"] = "How many quads each strip is cut into, a whole number 1 to 8 (default 1: a flat chamfer; more is a round).",
                ["type"] = "integer",
                ["minimum"] = 1,
                ["maximum"] = 8,
            },
        },
        ["required"] = new JsonArray("edges", "width"),
    })));

    public CallToolResult Run(RequestContext<CallToolRequestParams> context,
        JsonElement? edges = null, JsonElement? width = null, JsonElement? segments = null, JsonElement? mesh = null, JsonElement? verbosity = null)
    {
        var errors = UnknownArguments("bevel", context, "edges", "width", "segments", "mesh", "verbosity");
        var level = ReadVerbosity(verbosity, errors);
        var name = MeshName(mesh, errors);

        List<(int A, int B)>? pairs = null;
        if (Absent(edges)) errors.Add("edges: required but missing");
        else if (edges!.Value.ValueKind != JsonValueKind.Array) errors.Add($"edges: expected an array of [a, b] pairs, got {Describe(edges.Value)}");
        else
        {
            pairs = [];
            var k = 0;
            foreach (var item in edges.Value.EnumerateArray())
            {
                var before = errors.Count;
                var ids = Ids($"edges[{k}]", item, errors);
                if (errors.Count > before) { }
                else if (ids is not null && ids.Count != 2) errors.Add($"edges[{k}]: expected a pair [a, b] of vertex ids, got {ids.Count} entr{(ids.Count == 1 ? "y" : "ies")}");
                else if (ids is not null) pairs.Add((ids[0], ids[1]));
                k++;
            }
        }

        double w = 0;
        if (Absent(width)) errors.Add("width: required but missing");
        else if (width!.Value.ValueKind != JsonValueKind.Number || !width.Value.TryGetDouble(out w)) errors.Add($"width: expected a number, got {Describe(width.Value)}");

        var count = 1;
        if (!Absent(segments) && (segments!.Value.ValueKind != JsonValueKind.Number || !segments.Value.TryGetInt32(out count)))
            errors.Add($"segments: expected a whole number from 1 to 8, got {Describe(segments.Value)}");

        if (errors.Count > 0) return Failed("bevel", errors);

        // The edges as the Core orders them: low id first, ascending, so chamfer faces line up with them.
        var ordered = pairs!.Select(p => (A: Math.Min(p.A, p.B), B: Math.Max(p.A, p.B))).Distinct().Order().ToList();
        return Edit(store, "bevel", name, m => MeshBevel.Bevel(m, pairs!, (float)w, count), (body, result) =>
        {
            // NewFaces: each edge's strip of count quads in ascending edge order, then the corner faces by ascending vertex.
            var strips = ordered.Select((e, i) => (object)new { edge = new[] { e.A, e.B }, faces = result.NewFaces.Skip(i * count).Take(count) }).ToList();
            var after = ordered.Count * count;
            var cornerFaces = result.CornerVertices.Select((v, i) => (Vertex: v, Face: result.NewFaces[after + i]))
                .GroupBy(c => c.Vertex).Select(g => (object)new { vertex = g.Key, faces = g.Select(c => c.Face).ToList() }).ToList();
            body["chamfers"] = Folded(strips, level);
            body["corners"] = Folded(cornerFaces, level);
        }, level);
    }

    private static object Folded(List<object> entries, Verbosity level) =>
        level == Verbosity.Full ? entries : new { count = entries.Count, first = entries.Take(10) };
}
