using System.Text.Json;
using System.Text.Json.Nodes;
using Carve.Core;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using static Carve.Server.MeshToolSupport;

namespace Carve.Server;

/// <summary>The <c>mirror</c> tool: <see cref="MeshMirror.Mirror"/> on the store's mesh, reported as every edit is (T-211).</summary>
public sealed class MirrorTool(ModelStore store)
{
    public const string Text =
        "Mirrors faces of the current mesh across an axis plane, so one half of a shape becomes a whole: the faces are copied, the copies welded to the originals on the plane, and they face outward. "
        + "axis is \"x\", \"y\" or \"z\" (the plane is perpendicular to it); at is where the plane cuts that axis, default 0, in the mesh's own space; faces (optional) lists the faces to copy, default every live face. "
        + "Welding: a vertex of the copied faces within 0.00001 m of the plane is reused, keeping its id and position (listed in welded); every other vertex of them gets a new vertex at its reflection, "
        + "appended in ascending source-vertex order after the mesh's last id (tombstones included). Nothing is snapped onto the plane and off-plane vertices are never welded. "
        + "Faces: each copy is appended in ascending source-face order, its loop reversed from its first corner, [c0, c(n-1), ..., c1], and its holes too, so an agent can predict every new id. "
        + "A copy takes its source's colour, material and groups, its UVs follow their corners (reflected UVs wind the other way, so check reports them flipped, which is expected: run unwrap or project_uvs again to lay them out), and seams and hard edges are copied onto the mirrored edges. "
        + "Returns JSON {vertices, faces, edges, closed, bounds:{min,max}, warnings:[], created:{vertices:[ids],faces:[ids]}, welded:[ids], deleted:{vertices:[], faces:[]}, split:[]}. "
        + "Bad input (an unknown or deleted face id, an empty faces list, a bad axis, a non-finite at, a face lying wholly in the plane, so delete it first, a mesh with vertex weights or morph targets, an argument mirror does not take) "
        + "is a tool error that lists every problem; the mesh is left unchanged and nothing is added to undo. One mirror is one undo step. "
        + "Needs a mesh, from define_mesh or open, first; when the model has several meshes, mesh names the one to mirror. "
        + PartSpaceText
        + "Worked example on define_mesh's unit cube: delete the x = 0 face (delete {\"faces\":[4]}), then mirror it across x = 0, which gives a closed 2 x 1 x 1 box of 12 vertices and 10 faces, created:{vertices:[8,9,10,11],faces:[6,7,8,9,10]}, welded:[0,3,4,7]:\n"
        + ExampleMarker + """{"axis":"x"}""";

    public static McpServerTool Create() => MeshToolSupport.Create<MirrorTool>("mirror", Text, WithVerbosity(WithMesh(new JsonObject
    {
        ["type"] = "object",
        ["properties"] = new JsonObject
        {
            ["axis"] = new JsonObject
            {
                ["description"] = "The axis the plane is perpendicular to: \"x\", \"y\" or \"z\".",
                ["type"] = "string",
                ["enum"] = new JsonArray("x", "y", "z"),
            },
            ["at"] = new JsonObject
            {
                ["description"] = "Where the plane cuts the axis, in the mesh's own space. Default 0.",
                ["type"] = "number",
            },
            ["faces"] = new JsonObject
            {
                ["description"] = "Face ids to copy. Default: every live face.",
                ["type"] = "array",
                ["items"] = new JsonObject { ["type"] = "integer" },
            },
        },
        ["required"] = new JsonArray("axis"),
    })));

    public CallToolResult Run(RequestContext<CallToolRequestParams> context,
        JsonElement? axis = null, JsonElement? at = null, JsonElement? faces = null, JsonElement? mesh = null, JsonElement? verbosity = null)
    {
        var errors = UnknownArguments("mirror", context, "axis", "at", "faces", "mesh", "verbosity");
        var level = ReadVerbosity(verbosity, errors);
        var name = MeshName(mesh, errors);
        var axisName = RequiredString("axis", axis, errors);
        var index = axisName is null ? -1 : System.Array.IndexOf(MirrorPlane.AxisNames, axisName);
        if (axisName is not null && index < 0) errors.Add($"axis: expected \"x\", \"y\" or \"z\", got \"{axisName}\"");
        var place = Number("at", at, errors, required: false) ?? 0f;
        var ids = Ids("faces", faces, errors);
        if (errors.Count > 0) return Failed("mirror", errors);

        var plane = new MirrorPlane(index, place);
        IReadOnlyList<int> welded = [];
        return Edit(store, "mirror", name, m =>
        {
            welded = MeshMirror.Welded(m, ids, plane);
            return MeshMirror.Mirror(m, ids, plane);
        }, (body, _) => body["welded"] = welded, level);
    }
}
