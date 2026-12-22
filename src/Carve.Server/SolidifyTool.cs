using System.Text.Json;
using System.Text.Json.Nodes;
using Carve.Core;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using static Carve.Server.MeshToolSupport;

namespace Carve.Server;

/// <summary>The <c>solidify</c> tool (T-314): <see cref="MeshSolidify.Solidify"/> on the store's mesh, reported as every edit is; it decides no geometry.</summary>
public sealed class SolidifyTool(ModelStore store)
{
    /// <summary>The worked example's strip (the mudguard): radius 0.46 about z, 15 to 165 degrees in 8 quads, z -0.11 to 0.18, faces outward. <c>samples/mudguard.carve</c> is it solidified and coloured.</summary>
    public const string Strip =
        """{"vertices":[[0.4443,0.1191,-0.11],[0.4443,0.1191,0.18],[0.3825,0.2556,-0.11],[0.3825,0.2556,0.18],[0.28,0.3649,-0.11],[0.28,0.3649,0.18],[0.1479,0.4356,-0.11],[0.1479,0.4356,0.18],[0,0.46,-0.11],[0,0.46,0.18],[-0.1479,0.4356,-0.11],[-0.1479,0.4356,0.18],[-0.28,0.3649,-0.11],[-0.28,0.3649,0.18],[-0.3825,0.2556,-0.11],[-0.3825,0.2556,0.18],[-0.4443,0.1191,-0.11],[-0.4443,0.1191,0.18]],"faces":[[0,2,3,1],[2,4,5,3],[4,6,7,5],[6,8,9,7],[8,10,11,9],[10,12,13,11],[12,14,15,13],[14,16,17,15]]}""";

    public const string Example = """{"thickness":0.03,"offset":1}""";

    public const string Text =
        "Gives the whole mesh a wall: a second shell is made thickness metres from the first along every face's normal and each open edge is closed with a rim face, so a surface becomes a solid. "
        + "thickness is the wall in metres, finite and above 0. offset (-1 to 1, default -1) places the wall: -1 keeps the mesh where it is and grows the second shell inward (against the normals), 0 centres the wall on the mesh, 1 grows the original outward; the second shell is always the one with new ids. "
        + "Rules that change a call: it walls the whole mesh, there are no faces to pick; a closed mesh becomes hollow, two shells with a cavity and no rims, and check reports the inner shell as inside-out today, because it does not yet know one shell nested in another. "
        + "Corners are mitred: the wall is the same thickness on every face where at most three distinct planes meet at a corner, and approximate where more meet; a corner stands further out than thickness. "
        + "The second shell copies colours, materials, groups, UVs, weights and morph targets, its faces wound the other way; the rims are unmapped (no UVs; finish with project_uvs or unwrap) and the two long edges of each are hard (the short edges where two rims meet at a corner of the opening stay soft: mark them hard if the opening has corners). "
        + "Original vertices and faces keep their ids; vertices of the original may move. "
        + "Returns JSON {vertices, faces, edges, closed, bounds:{min,max}, warnings:[], created:{vertices:[],faces:[]}, deleted:{vertices:[],faces:[]}, split:[], moved, rims}: created lists the second shell's vertices (one per original vertex in use, in order) and faces (the shell's faces in face order, then the rims), rims is the rim faces, and moved and rims are {count, first} with the first 10 at summary, whole at full. "
        + "Bad input (a thickness not above 0, an offset outside -1 to 1, a mesh with no faces, a face with holes, an edge on three faces or on two that wind the same way, a vertex whose faces form more than one fan, a face with no area, planes too near parallel to meet at a corner, a thickness so large the wall folds: an edge would turn back on itself, a corner cross a side or the face turn over) is a tool error that lists every problem, and the mesh is unchanged. "
        + "One undo step undoes the whole solidify. Needs a mesh, from define_mesh or open, first; when the model has several meshes, mesh names the one to solidify. "
        + PartSpaceText
        + "Worked example, a mudguard: a strip (radius 0.46 about z, 15 to 165 degrees in 8 quads, z -0.11 to 0.18, faces outward) given a wall of 0.03 growing outward:\n"
        + "Strip: " + Strip + "\n"
        + ExampleMarker + Example + "\n"
        + """More: help {"tool":"solidify"} gives the placement rule, the ids and every refusal.""";

    public const string Reference =
        "solidify, in full.\n"
        + "Placement: along each face's own normal the wall spans (offset-1)/2*thickness (the second shell) to (offset+1)/2*thickness (the original shell). "
        + "A vertex moves by the sum of its faces' unit normals' mitre, found so that each face stays its share from its original plane: exactly where at most three distinct planes meet (one plane, along its normal; two, along their meeting line; three, to their point), only approximately where more do (by least squares). "
        + "So a corner stands share / cos(half the angle between the faces) out. At offset -1 nothing of the original moves; at 1 the second shell sits exactly on the original. "
        + "A closed mesh is not special: at offset 0 the original shell stands thickness/2 out and the second thickness/2 in, at 1 the cavity is at the old surface. "
        + "A closed mesh comes out hollow, as two shells, and check currently reports the inner shell as inside-out because it does not understand one shell nested inside another.\n"
        + "Ids: original vertices and faces keep their ids. created.vertices is the second shell, one vertex per vertex a live face uses, in vertex order; created.faces is the second shell's faces in face order, then one rim per open edge in ascending (low, high) vertex order, [a, a', b', b] with a to b as the face runs it. "
        + "With n live faces, created.faces[0..n) are the shell and the rest are the rims, which rims lists. A closed mesh has no rims. moved lists the original vertices that moved (none at offset -1). deleted is always empty.\n"
        + "Layers: the second shell's vertices carry their source's weights and morph deltas (a one-term blend); its faces copy colour, material, groups and UVs (the UVs reversed with the loop). The rims are unmapped, and each rim's two long edges, along the shells, are hard; the short edges between rims, through the wall, are soft; the shells' own edges keep what they had.\n"
        + "Refusals, each naming its element: thickness: {t} is not a thickness: give a finite distance above 0. offset: {o} is not an offset: give a number from -1 (inward) to 1 (outward). "
        + "faces: the mesh has no faces to give a wall. faces[n]: has holes: solidify does not wall a face with holes. "
        + "edges[a-b]: is on {k} faces[ that wind the same way along it]: solidify walls an edge on one face or on two that agree. faces[n]: has no area, so no side to thicken. "
        + "vertices[n]: its {k} faces form more than one fan round it: solidify walls a vertex only where its faces join edge to edge. "
        + "vertices[n]: its faces' planes are too near parallel to meet at a corner of the wall, which would run far off: no thickness fits here. "
        + "faces[n]: a thickness of {t} folds the wall here (an edge of it would turn back on itself, a corner of it would cross a side not next to it, the face would turn over, or its copy, faces[m], crosses itself): the largest thickness that fits is {x} (or: no thickness that fits was found, but a thinner wall may fit). "
        + "faces[n] is always a face of the input. {x} is the solved limit, named only once solidify has built it: exact to 4 figures where each face moves in its own plane; where a corner meets more than three planes or a face is not flat, the wall can fold sooner and a thinner wall need not build, so no thickness is named where the solved limit does not build, nor where it is not under the thickness asked (it is not tried then, though it may build).\n"
        + "Worked example on the strip: define_mesh " + Strip + "\n"
        + ExampleMarker + Example;

    public static McpServerTool Create() => MeshToolSupport.Create<SolidifyTool>("solidify", Text, WithVerbosity(WithMesh(new JsonObject
    {
        ["type"] = "object",
        ["properties"] = new JsonObject
        {
            ["thickness"] = new JsonObject
            {
                ["description"] = "The wall in metres: finite and above 0.",
                ["type"] = "number",
            },
            ["offset"] = new JsonObject
            {
                ["description"] = "Where the wall stands, -1 to 1: -1 inward (the default), 0 centred on the mesh, 1 outward.",
                ["type"] = "number",
                ["default"] = -1,
            },
        },
        ["required"] = new JsonArray("thickness"),
    })));

    public CallToolResult Run(RequestContext<CallToolRequestParams> context,
        JsonElement? thickness = null, JsonElement? offset = null, JsonElement? mesh = null, JsonElement? verbosity = null)
    {
        var errors = UnknownArguments("solidify", context, "thickness", "offset", "mesh", "verbosity");
        var level = ReadVerbosity(verbosity, errors);
        var name = MeshName(mesh, errors);
        var t = Number("thickness", thickness, errors);
        var o = Number("offset", offset, errors, required: false);
        if (errors.Count > 0) return Failed("solidify", errors);

        var live = 0;
        return Edit(store, "solidify", name, m => { live = m.LiveFaceCount; return MeshSolidify.Solidify(m, t!.Value, o ?? -1f); }, (body, result) =>
        {
            body["moved"] = Moved(result.MovedVertices, level);
            body["rims"] = Folded(result.NewFaces.Skip(live).Cast<object>().ToList(), level);
        }, level);
    }

    private static object Folded(List<object> entries, Verbosity level) =>
        level == Verbosity.Full ? entries : new { count = entries.Count, first = entries.Take(10) };
}
