using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Carve.Core;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using static Carve.Server.MeshToolSupport;

namespace Carve.Server;

/// <summary>T-357: bulge, an edit that bends or dishes a selection with its rim fixed (<see cref="Bulge"/>, T-356).</summary>
public sealed class BulgeTool(ModelStore store)
{
    public const string Example = """{"group":"top","depth":0.1}""";

    public const string Text =
        "Bends or dishes a selection of faces as one edit that one undo takes back: the rim of the selection stays exactly where it is, the vertices inside move along one axis (by default the patch's own normal, the faces' normals weighted by area) so the patch domes outward or dishes inward. "
        + "Give faces or group (a face group from define_group), one of them. Each connected patch is bulged on its own, with its own axis and the same depth (with rim_angle, each its own: the depth that angle gives it). "
        + "Give depth (metres, not 0; positive moves along the axis, negative against it) or rim_angle (degrees, not 0, under 90 either way; the slope of the surface where it leaves the rim, read on the ideal surface not on the mesh's rim triangles; refused on a patch whose outline has an inward corner or a hole, give depth there), exactly one. "
        + "profile is dome (the default: on a round outline a spherical cap, and on any outline the same membrane shape) or smooth (a bump that meets the rim flat; rim_angle is refused with it, give depth). "
        + "Depth is exact at the deepest vertex. axis [x, y, z] (any length above 0) replaces every patch's normal; it is needed where a patch's normals cancel. depth is along axis as given, whichever way the faces face: axis [0,-1,0] with depth 0.004 moves as axis [0,1,0] with depth -0.004. "
        + "Tessellate the patch first (tessellate, with max_edge about a tenth of the patch's width): a vertex has to lie off the rim to move, and a patch under 4 edges across gets a warning that says so. "
        + "Faces of 4 or more corners go non-planar when their corners move, and a warning names them: tessellate them too. "
        + "Only positions change: ids, faces, UVs, seams, groups, colours, materials and weights are kept, and the rim and every vertex off the selection are unmoved to the bit. "
        + "Returns JSON with the usual edit fields, moved (the vertices moved: {count, first} with the first 10, the whole list at verbosity full) and patches, one {depth, rim_angle, axis, vertices} for each patch in order of its lowest face (past 10 patches at summary, {count, first}). "
        + "Every error is a tool error naming the argument, and changes nothing. "
        + "Needs a mesh, from define_mesh or open, first; when the model has several meshes, mesh names the one to bulge. "
        + PartSpaceText
        + "Worked example on define_mesh's unit cube, after define_group name top faces [3] and tessellate max_edge 0.25 faces [3], the top domed 0.1 up:\n"
        + ExampleMarker + Example + "\n"
        + """More: help {"tool":"bulge"} gives the formulas, the result fields and every error.""";

    /// <summary>What left the description, in the same words: <c>help {"tool":"bulge"}</c> returns it.</summary>
    public const string Reference =
        "The axis: depth and rim_angle are measured along the axis used, positive along it. The default axis is the patch's normal, so positive is outward; a given axis is taken as given, so where the patch faces against it a positive depth dishes the patch (axis [0,-1,0] with depth 0.004 is axis [0,1,0] with depth -0.004), and two patches facing opposite ways under one axis both move along it. A patch folds only when its triangles face both ways across the axis. The shape: each patch (a connected set of the selected faces, joined across edges) is projected onto the plane across its axis, and a membrane is solved over its outline with its rim held at 0 (a Poisson problem, -laplacian u = 1, on the triangulated faces). Its normalised solution u in 0..1 (1 at the deepest point) sets the offset of every vertex off the rim, along the axis. "
        + "The rim of a patch is every vertex that is a corner of a face outside the patch, and both ends of an edge exactly one of its faces uses; those vertices do not move. Two patches meeting at a vertex both hold it. "
        + "dome: with R the patch's effective radius (2 sqrt(max u) of the unnormalised membrane, the radius of a round outline) and d the depth, Rs = (R^2 + d^2) / (2|d|) and the offset is sign(d) (sqrt(Rs^2 - R^2 (1 - u)) - (Rs - |d|)). On a round outline that is a spherical cap through the rim; on another outline it is the same function of the membrane, so it is smooth and its depth is exact. "
        + "smooth: the offset is d (3u^2 - 2u^3), which has no slope where u is 0 (the rim) and at its top. "
        + "rim_angle (dome only): the slope against the plane across the axis of the ideal surface where it leaves the rim, the steepest over the rim, atan(R^2 |d| g / (R^2 - d^2)) with g the steepest rim slope of u. With rim_angle given, the depth is solved for in closed form and reported. The angle is read on the surface, not on the mesh's rim triangles, so on a convex outline it does not change as the patch is tessellated finer. rim_angle is refused (give depth) on a patch whose outline, projected across its axis, has a hole (an inner rim), touches itself at a vertex, or turns inward by more than 1 degree at a vertex (a re-entrant corner, as in an L): there the membrane's rim slope has no finite value, and the angle would grow with each finer tessellation. depth is allowed on such a patch. The 1 degree is widened where the float grid is coarse: far from the origin (vertices are floats, so one at 1000 m is known to about 0.06 mm) a turn counts only past 2 s over the shorter of its two edges, s the float spacing at the largest coordinate, so a small inward corner on a fine outline far from the origin may go unread. "
        + "Returns JSON {mesh, vertices, faces, edges, closed, bounds:{min,max}, warnings:[], created:{vertices:{first, count:0}, faces:{first, count:0}}, deleted:{vertices:[], faces:[]}, moved:{count, first}, patches:[{depth, rim_angle, axis:[x,y,z], vertices}]}. depth is in metres, signed along the axis, at the deepest vertex (for a rim_angle call, the depth solved for); rim_angle is in degrees, signed like depth (0 for smooth); axis is the unit axis used; vertices counts every vertex of the patch, the rim included. "
        + "At summary moved is {count, first} and patches past 10 are {count, first} with the first 10; full lists every one; silent answers {\"ok\":true}. "
        + "Warnings: a patch whose longest edge is over a quarter of its width (under 4 edges across) says so and names tessellate with a max_edge of its width over 10; faces of 4 or more corners that went off their planes are named as check names them. "
        + "Errors, each a tool error naming the argument that changes nothing: faces and group both given or neither; faces empty (nothing to bulge); an unknown or deleted face, or an unknown group; depth and rim_angle both given or neither; depth or rim_angle zero; rim_angle at or past 90; rim_angle with profile smooth; profile other than dome or smooth; axis not three numbers or zero; a selection of over 200,000 vertices (select fewer faces); a closed patch, which has no rim (leave a face out); a patch with no vertex off its rim (tessellate it first, the error gives a max_edge); a patch whose normals cancel (give axis), whose triangles face both ways across the axis, so it folds over itself (give an axis the whole patch faces, or select less), or that lies along it; a patch too thin to solve; rim_angle on a patch whose outline has a hole, touches itself or has a re-entrant corner (give depth); rim_angle on a patch whose rim has no edge to leave by, so no slope can be read (give depth); a dome whose depth is past a hemisphere (the error names the largest depth the patch allows). "
        + "Worked example on define_mesh's unit cube, its top dished 0.1 into the cube with the sides unmoved, after define_group name top faces [3] and tessellate max_edge 0.25 faces [3]: "
        + """{"group":"top","depth":-0.1}.""";

    public static McpServerTool Create() => MeshToolSupport.Create<BulgeTool>("bulge", Text, WithVerbosity(WithMesh(new JsonObject
    {
        ["type"] = "object",
        ["properties"] = new JsonObject
        {
            ["faces"] = new JsonObject { ["description"] = "Face ids to bulge. Give faces or group.", ["type"] = "array", ["items"] = new JsonObject { ["type"] = "integer" } },
            ["group"] = new JsonObject { ["description"] = "A face group from define_group to bulge. Give faces or group.", ["type"] = "string" },
            ["depth"] = new JsonObject { ["description"] = "Metres moved at the deepest vertex along the axis; negative dishes; not 0. Give depth or rim_angle.", ["type"] = "number" },
            ["rim_angle"] = new JsonObject { ["description"] = "Degrees the surface leaves the rim at, signed like depth; not 0, under 90; dome only. Give depth or rim_angle.", ["type"] = "number" },
            ["profile"] = new JsonObject { ["description"] = "dome (default) or smooth (meets the rim flat; depth only).", ["type"] = "string", ["enum"] = new JsonArray("dome", "smooth") },
            ["axis"] = new JsonObject
            {
                ["description"] = "A fixed direction [x, y, z] to move along in place of each patch's normal.",
                ["type"] = "array",
                ["items"] = new JsonObject { ["type"] = "number" },
                ["minItems"] = 3,
                ["maxItems"] = 3,
            },
        },
    })));

    public CallToolResult Run(RequestContext<CallToolRequestParams> context, JsonElement? faces = null, JsonElement? group = null,
        JsonElement? depth = null, JsonElement? rim_angle = null, JsonElement? profile = null, JsonElement? axis = null,
        JsonElement? mesh = null, JsonElement? verbosity = null)
    {
        const string tool = "bulge";
        var errors = UnknownArguments(tool, context, "faces", "group", "depth", "rim_angle", "profile", "axis", "mesh", "verbosity");
        var level = ReadVerbosity(verbosity, errors);
        var name = MeshName(mesh, errors);
        var f = Ids("faces", faces, errors);
        var groupName = OptionalString("group", group, errors);
        if (groupName is not null && f is not null) errors.Add("group: give group or faces, not both");
        else if (groupName is null && f is null && errors.Count == 0) errors.Add("faces: give faces or group");
        var d = Double("depth", depth, errors);
        var angle = Double("rim_angle", rim_angle, errors);
        var kind = BulgeProfile.Dome;
        if (OptionalString("profile", profile, errors) is { } p)
        {
            if (p == "smooth") kind = BulgeProfile.Smooth;
            else if (p != "dome") errors.Add($"profile: {JsonSerializer.Serialize(p)} is not dome or smooth");
        }
        Vector3? direction = Absent(axis) ? null : Vec3("axis", axis, errors);
        if (errors.Count > 0) return Failed(tool, errors);

        BulgeReport? report = null;
        var before = (Vertices: 0, Faces: 0);
        string? noGroup = null;
        var snapshot = store.Edit(tool, name, m =>
        {
            before = (m.Vertices.Count, m.Faces.Count);
            var selected = FacesOrGroup(m, f, groupName, ref noGroup);
            return Bulge.Apply(m, selected ?? [], new BulgeShape(kind, d, angle), direction, out report);
        }, out var result, out var problem);
        if (problem is not null) return Failed(tool, [problem]);
        if (noGroup is not null) return Failed(tool, [noGroup]);
        if (snapshot is null) return Error($"{tool}: " + NoMesh);
        if (!result!.Succeeded) return Failed(tool, result.Errors.Select(e => e.ToString()));

        var edited = snapshot.Model.Find(name ?? snapshot.Model.Meshes[0].Name)!;
        var body = Report(edited, level);
        body["warnings"] = WarningLines(MeshReport.Create(edited).Warnings, level).Concat(report!.Warnings).ToArray();
        body["created"] = new
        {
            vertices = new { first = before.Vertices, count = result.NewVertices.Count },
            faces = new { first = before.Faces, count = result.NewFaces.Count },
        };
        body["deleted"] = Deleted(result.Deleted);
        body["moved"] = Moved(result.MovedVertices, level);
        var patches = report.Patches.Select(x => new
        {
            depth = Significant(x.Depth),
            rim_angle = Significant(x.RimAngle),
            axis = new[] { Component(x.Axis.X), Component(x.Axis.Y), Component(x.Axis.Z) },
            vertices = x.Vertices,
        }).ToList();
        body["patches"] = level == Verbosity.Full || patches.Count <= 10 ? patches : new { count = patches.Count, first = patches.Take(10).ToList() };
        return Quiet(Ok(body), level);
    }

    /// <summary>A reported number to 6 significant digits, so a millimetre depth keeps its precision and a tiny one is not 0.</summary>
    internal static double Significant(double x) =>
        double.Parse(x.ToString("G6", System.Globalization.CultureInfo.InvariantCulture), System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>An axis component to 6 decimals (it is a unit vector's), so float noise of 1e-18 reports as 0, never as a tiny or negative-zero component.</summary>
    internal static double Component(double x) => Math.Round(x, 6) + 0.0;

    /// <summary>An optional number, read as a double (a depth in metres keeps its precision); null when absent.</summary>
    private static double? Double(string name, JsonElement? value, List<string> errors)
    {
        if (Absent(value)) return null;
        if (value!.Value.ValueKind == JsonValueKind.Number && value.Value.TryGetDouble(out var x)) return x;
        errors.Add($"{name}: expected a number, got {Describe(value.Value)}");
        return null;
    }
}
