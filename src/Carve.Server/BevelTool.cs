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

    public const string Text =
        "Chamfers edges: each listed edge between two faces is replaced by a flat strip (a chamfer face) width metres in along each of its two faces, one segment, no rounding. "
        + "edges is a list of [a, b] vertex id pairs, as mark_edges takes them, each an edge of two faces; width is the distance in metres, finite and above 0. "
        + "Rules that change a call: every end of a listed edge must be a vertex with exactly 3 edges (a box corner); two or three listed edges meeting there get a mitre or a triangle corner, one gets a plain end. "
        + "No vertex moves: each end vertex of a listed edge is deleted and new ones are appended. "
        + "The chamfers are unmapped (no UVs), so finish with project_uvs or unwrap; the neighbouring faces keep their UVs. "
        + "A hard edge gives a hard rim, a soft one a soft rim, a seam a seamed rim. "
        + "A face value (colour, material, group) is kept on a chamfer or corner face only where the faces it joins agree, else it is left unset. "
        + "Returns JSON {vertices, faces, edges, closed, bounds:{min,max}, warnings:[], created:{vertices:[],faces:[]}, deleted:{vertices:[],faces:[]}, split:[], chamfers:[{edge,face}], corners:[{vertex,face}]}: chamfers has one face per listed edge, edge as [low, high], and corners one triangle face per vertex where all 3 edges are listed; the lists are {count, first} with the first 10 at summary, whole at full. "
        + "Bad input (a pair that is not an edge, one listed twice, an edge on one face or on more than two, an edge on a hole's loop, a vertex without exactly 3 edges, a face corner of 180 degrees or more at a bevelled vertex, a mitre whose chamfers reach the unlisted edge at different distances, a width that is not above 0 or too wide to fit, an argument bevel does not take) is a tool error that lists every problem, and the mesh is unchanged. "
        + "One undo step undoes the whole bevel. Needs a mesh, from define_mesh or open, first; when the model has several meshes, mesh names the one to bevel. "
        + PartSpaceText
        + "Worked example on this block (define_mesh {vertices, faces}; x -0.5..0.5, y 0..0.6, z -0.3..0.3): the top-front, top-right, top-back and front-right vertical edges at 0.1:\n"
        + "Block: " + Block + "\n"
        + ExampleMarker + Example + "\n"
        + """More: help {"tool":"bevel"} gives each corner case, every refusal and why the chamfers are unmapped.""";

    public const string Reference =
        "bevel, in full.\n"
        + "Corners, at a vertex with 3 edges: 1 listed edge ends there flat: the two faces that meet at it, and the third face, each take new points, and no corner face is made. "
        + "2 listed edges (a mitre): their two chamfers meet along one new edge, and the face between them takes one inner point; the two chamfers must reach the unlisted edge at the same distance. "
        + "3 listed edges: a triangle corner face joins the three chamfers. Each face's corner at a bevelled vertex is replaced by new points on the offsets, so no vertex keeps its position and no face is deleted.\n"
        + "Layers: chamfers carry no UVs (their corner values lerp from nothing), so they are unmapped: the offset strip has no surface the old map could continue, and a guess would stretch; map them with project_uvs or unwrap. "
        + "The faces that touch the bevel keep their UVs, lerped to the new points. A rim is hard when its bevelled edge was hard and seamed when it was a seam; a corner triangle's edge is hard or seamed only where both rims it continues are. "
        + "Colours and materials are kept where the faces a chamfer joins agree; groups keep those they share. Weights and morph targets blend to the new points.\n"
        + "Refusals, each naming its element: width: {w} is not a width: give a finite distance above 0. "
        + "edges[k]: [a, b] is not an edge of the mesh; select with kind edges lists the real edges. edges[k]: [a, b] is listed already, at edges[j]. "
        + "edges[k]: [a, b] is on {n} face(s): bevel chamfers an edge between two faces. edges[k]: [a, b] is on a hole's loop of faces[f]: bevel does not chamfer a hole's edge. "
        + "vertices[v]: has {n} edges: bevel makes a corner only at a vertex with 3 edges. "
        + "faces[f]: its corner at vertices[v] is 180 degrees or more: bevel's offsets meet only in a convex corner. "
        + "vertices[v]: the chamfers reach edge [v, c] at {d1} and {d2} from it: a mitre needs one point there. "
        + "width: {w} is too large for edge [lo, hi]: its offsets cross or pass its end by {d}; widths below {max} fit.\n"
        + "Worked example on the block: define_mesh " + Block + "\n"
        + ExampleMarker + Example;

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
        },
        ["required"] = new JsonArray("edges", "width"),
    })));

    public CallToolResult Run(RequestContext<CallToolRequestParams> context,
        JsonElement? edges = null, JsonElement? width = null, JsonElement? mesh = null, JsonElement? verbosity = null)
    {
        var errors = UnknownArguments("bevel", context, "edges", "width", "mesh", "verbosity");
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

        if (errors.Count > 0) return Failed("bevel", errors);

        // The edges as the Core orders them: low id first, ascending, so chamfer faces line up with them.
        var ordered = pairs!.Select(p => (A: Math.Min(p.A, p.B), B: Math.Max(p.A, p.B))).Distinct().Order().ToList();
        var corners = ordered.SelectMany(e => new[] { e.A, e.B }).GroupBy(v => v).Where(g => g.Count() == 3).Select(g => g.Key).Order().ToList();
        return Edit(store, "bevel", name, m => MeshBevel.Bevel(m, pairs!, (float)w), (body, result) =>
        {
            // NewFaces: one chamfer per edge in ascending order, then the corner triangles by ascending vertex.
            body["chamfers"] = Folded(ordered.Select((e, i) => (object)new { edge = new[] { e.A, e.B }, face = result.NewFaces[i] }).ToList(), level);
            body["corners"] = Folded(corners.Select((v, i) => (object)new { vertex = v, face = result.NewFaces[ordered.Count + i] }).ToList(), level);
        }, level);
    }

    private static object Folded(List<object> entries, Verbosity level) =>
        level == Verbosity.Full ? entries : new { count = entries.Count, first = entries.Take(10) };
}
