using System.Text.Json;
using System.Text.Json.Nodes;
using Carve.Core;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using static Carve.Server.MeshToolSupport;

namespace Carve.Server;

/// <summary>The <c>section</c> query (T-306): <see cref="PlaneCut.Section"/> on the store's mesh, measured; changes nothing.</summary>
public sealed class SectionTool(ModelStore store)
{
    public const string Text =
        "Cuts the current mesh with a plane through point with normal and measures the cut, as numbers: it changes nothing (the mesh and undo stay as they were). "
        + "The plane meets the mesh as plane_cut's would. Returns JSON {loops:[{points, length, closed, area}], area, length, axes:{u, v}, bounds:{min:[u, v], max:[u, v]}}: "
        + "each loop of the cut with its point count, its length and whether it closes; a closed loop's area is signed in the plane, positive counter-clockwise seen from the side the normal points to, "
        + "so on a closed mesh with outward normals a loop around solid is positive and a hole's loop negative, and area (their sum) is the cut's solid area. "
        + "An open mesh may give open polylines: closed false and no area. length is the loops' total length. "
        + "axes are the plane's own unit axes (u x v is the normal) and bounds the cut's extent along them, measured from point; bounds is null when the plane touches nothing, which is a success with no loops. "
        + "A face lying in the plane counts on the side its normal faces, so a plane through a face or a ledge gives the solid's outline there, whichever way the normal points. "
        + "Bad input (a zero or non-finite normal, a non-finite point, an argument section does not take) is a tool error. "
        + "Needs a mesh, from define_mesh or open, first; when the model has several meshes, mesh names the one to cut. "
        + PartSpaceText
        + "Worked example on define_mesh's unit cube, is the cut at half height closed and how large:\n"
        + ExampleMarker + """{"point":[0,0.5,0],"normal":[0,1,0]}""" + "\n"
        + "gives one closed loop of 4 points, length 4 and area 1.";

    public static McpServerTool Create() => MeshToolSupport.Create<SectionTool>("section", Text, WithMesh(new JsonObject
    {
        ["type"] = "object",
        ["properties"] = new JsonObject
        {
            ["point"] = new JsonObject
            {
                ["description"] = "A point on the plane, [x, y, z].",
                ["type"] = "array",
                ["items"] = new JsonObject { ["type"] = "number" },
                ["minItems"] = 3,
                ["maxItems"] = 3,
            },
            ["normal"] = new JsonObject
            {
                ["description"] = "The plane's normal, [x, y, z], any non-zero length.",
                ["type"] = "array",
                ["items"] = new JsonObject { ["type"] = "number" },
                ["minItems"] = 3,
                ["maxItems"] = 3,
            },
        },
        ["required"] = new JsonArray("point", "normal"),
    }));

    public CallToolResult Run(RequestContext<CallToolRequestParams> context, JsonElement? point = null, JsonElement? normal = null, JsonElement? mesh = null)
    {
        var errors = UnknownArguments("section", context, "point", "normal", "mesh");
        var name = MeshName(mesh, errors);
        var p = Vec3("point", point, errors);
        var n = Vec3("normal", normal, errors);
        if (errors.Count > 0) return Failed("section", errors);

        if (Target(store, "section", name, out var error) is not { } target) return error!;
        var r = PlaneCut.Section(target, p!.Value, n!.Value);
        if (r.Errors.Count > 0) return Failed("section", r.Errors.Select(e => e.ToString()));

        static float[] Pair(double u, double v) => [(float)u, (float)v];
        return Ok(new Dictionary<string, object?>
        {
            ["loops"] = r.Loops.Select(l =>
            {
                var loop = new Dictionary<string, object> { ["points"] = l.Points, ["length"] = (float)l.Length, ["closed"] = l.Closed };
                if (l.Area is { } area) loop["area"] = (float)area;
                return loop;
            }).ToArray(),
            ["area"] = (float)r.Area,
            ["length"] = (float)r.Length,
            ["axes"] = new { u = new[] { (float)r.U.X, (float)r.U.Y, (float)r.U.Z }, v = new[] { (float)r.V.X, (float)r.V.Y, (float)r.V.Z } },
            ["bounds"] = r.Bounds is { } b ? new { min = Pair(b.Min.U, b.Min.V), max = Pair(b.Max.U, b.Max.V) } : null,
        });
    }
}
