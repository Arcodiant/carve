using System.Text.Json;
using System.Text.Json.Nodes;
using Carve.Core;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using static Carve.Server.MeshToolSupport;

namespace Carve.Server;

/// <summary>T-277: decimate, an edit that thins the selected triangles by quadric error, moving nothing and keeping the selection's border.</summary>
public sealed class DecimateTool(ModelStore store)
{
    public const string Example = """{"tolerance":0.005,"group":"wear"}""";

    public const string Text =
        "Thins a densely displaced region to the triangles its shape needs, as one edit that one undo takes back: collapses edges by quadric error (Garland-Heckbert) until the next would cost more than tolerance (metres, above 0) or the selection is down to max_faces; give at least one. "
        + "Use it after displace on a region tessellate made dense: flat areas thin out and edges settle along features. "
        + "Give faces or group (a face group from define_group), not both; neither means every face. Every selected face must be a triangle (tessellate makes them). "
        + "Each collapse takes an edge's one end onto the other, so no vertex ever moves, and UVs, weights and morph targets stay as the vertices that remain have them. "
        + "The selection's border stays: a vertex on any face outside the selection, or on an open edge, is never removed, so neighbours stay closed and unchanged. "
        + "A collapse is skipped when it would turn a triangle over, make the mesh non-manifold, or cross a hard edge, a seam, a UV split, or a change of colour, material or group. "
        + "max_faces counts the selected faces left, so with tolerance too, whichever is reached first stops it; when every collapse left is refused before max_faces, a warning says so. The error is a bound on the distance to the planes of the triangles collapsed together, not a guarantee against the original surface. "
        + "Ties go first to the pair with the fewest neighbours between them, then to the lower vertex ids, so a call is repeatable. "
        + "Returns JSON {vertices, faces, edges, closed, bounds:{min,max}, warnings:[], decimated:{faces_before, faces_after, largest_error}, deleted:{vertices:{count, first}, faces:{count, first}}, split:[]}, faces_before and faces_after the selected faces, largest_error the greatest error of a collapse made (metres); the deleted id lists are the whole lists at full. "
        + "Errors, each a tool error that changes nothing: neither tolerance nor max_faces; tolerance not above 0 or not a number; max_faces not a whole number of at least 1; an unknown face or group; both faces and group; an empty faces []; a selected face that is not a triangle, named; an argument decimate does not take. "
        + "Needs a mesh, from define_mesh or open, first; when the model has several meshes, mesh names the one to decimate. "
        + PartSpaceText
        + "Worked example on a group wear tessellated and displaced:\n"
        + ExampleMarker + Example;

    public static McpServerTool Create() => MeshToolSupport.Create<DecimateTool>("decimate", Text, WithVerbosity(WithMesh(new JsonObject
    {
        ["type"] = "object",
        ["properties"] = new JsonObject
        {
            ["tolerance"] = new JsonObject { ["description"] = "Stop when the next collapse's error would pass this, in metres; above 0.", ["type"] = "number", ["exclusiveMinimum"] = 0 },
            ["max_faces"] = new JsonObject { ["description"] = "Stop when the selection is down to this many faces; at least 1.", ["type"] = "integer", ["minimum"] = 1 },
            ["faces"] = new JsonObject { ["description"] = "Face ids to decimate; each a triangle.", ["type"] = "array", ["items"] = new JsonObject { ["type"] = "integer" } },
            ["group"] = new JsonObject { ["description"] = "A face group from define_group to decimate.", ["type"] = "string" },
        },
    })));

    public CallToolResult Run(RequestContext<CallToolRequestParams> context, JsonElement? tolerance = null, JsonElement? max_faces = null,
        JsonElement? faces = null, JsonElement? group = null, JsonElement? mesh = null, JsonElement? verbosity = null)
    {
        const string tool = "decimate";
        var errors = UnknownArguments(tool, context, "tolerance", "max_faces", "faces", "group", "mesh", "verbosity");
        var level = ReadVerbosity(verbosity, errors);
        var name = MeshName(mesh, errors);
        double? limit = Number("tolerance", tolerance, errors, required: false);
        if (limit is { } x && !(x > 0)) errors.Add($"tolerance: {x} is not above 0");
        int? budget = null;
        if (!Absent(max_faces))
        {
            if (TryIndex(max_faces!.Value, out var n) && n >= 1) budget = n;
            else errors.Add($"max_faces: expected a whole number of at least 1, got {Describe(max_faces.Value)}");
        }
        if (limit is null && budget is null && errors.Count == 0) errors.Add("tolerance, max_faces: give at least one: nothing says when to stop");
        var f = Ids("faces", faces, errors);
        var groupName = OptionalString("group", group, errors);
        if (groupName is not null && f is not null) errors.Add("group: give group or faces, not both");
        if (errors.Count > 0) return Failed(tool, errors);

        string? noGroup = null;
        DecimateReport? report = null;
        var snapshot = store.Edit(tool, name, m =>
            Decimation.Decimate(m, limit, budget, FacesOrGroup(m, f, groupName, ref noGroup), out report), out var result, out var problem);
        if (problem is not null) return Failed(tool, [problem]);
        if (noGroup is not null) return Failed(tool, [noGroup]);
        if (snapshot is null) return Error($"{tool}: " + NoMesh);
        if (!result!.Succeeded) return Failed(tool, result.Errors.Select(e => e.ToString()));

        var body = Report(snapshot.Model.Find(name ?? snapshot.Model.Meshes[0].Name)!, level);
        if (report!.Warning is { } warning) body["warnings"] = ((string[])body["warnings"]!).Append(warning).ToArray();
        body["decimated"] = new { faces_before = report.FacesBefore, faces_after = report.FacesAfter, largest_error = report.LargestError };
        body["deleted"] = new { vertices = Moved(result.Deleted.Vertices, level), faces = Moved(result.Deleted.Faces, level) };
        body["split"] = Split(result.Split);
        return Quiet(Ok(body), level);
    }
}
