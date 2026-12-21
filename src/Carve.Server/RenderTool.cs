using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Carve.Core;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using StbImageWriteSharp;
using static Carve.Server.MeshToolSupport;

namespace Carve.Server;

internal static class RenderTool
{
    /// <summary>
    /// The tool, built here rather than found by <c>WithToolsFromAssembly</c> so that its generated schema can be closed
    /// (<c>additionalProperties: false</c>). <paramref name="services"/> keeps the injected parameters out of the schema.
    /// </summary>
    public static McpServerTool Create(IServiceProvider services)
    {
        var tool = McpServerTool.Create(typeof(RenderTool).GetMethod(nameof(Run))!, target: null,
            new McpServerToolCreateOptions { Services = services });
        var schema = JsonNode.Parse(tool.ProtocolTool.InputSchema.GetRawText())!;
        schema["properties"]!["highlight"] = HighlightSchema();
        schema["properties"]!["views"] = ViewsSchema();
        schema["properties"]!["pose"] = PoseSchema();
        schema["properties"]!["targets"] = TargetWeightsArgument.Schema();
        schema["properties"]!["clip"] = new JsonObject
        {
            ["description"] = "Draws the model posed by this clip (define_clip) at 'time'. Not with pose. Framing stays on the rest pose.",
            ["type"] = "string",
        };
        schema["properties"]!["time"] = new JsonObject
        {
            ["description"] = "With clip, and required by it: the moment in seconds, from 0 to the clip's duration.",
            ["type"] = "number",
        };
        WithMesh(schema.AsObject(), MeshArgumentText);
        // After mesh, where the call takes it.
        var properties = schema["properties"]!.AsObject();
        properties.Remove("meshes");
        properties.Insert(properties.IndexOf("mesh") + 1, "meshes", new JsonObject
        {
            ["description"] = MeshesArgumentText,
            ["type"] = "array",
            ["items"] = new JsonObject { ["type"] = "string" },
            ["minItems"] = 1,
            ["maxItems"] = UvTile.MaxMeshes,
        });
        schema["properties"]!["columns"] = new JsonObject
        {
            ["description"] = "With views: tiles to a row, 1 to 3. Default: the number of views, at most 3.",
            ["type"] = "integer",
        };
        tool.ProtocolTool.InputSchema = Closed(JsonSerializer.SerializeToElement(schema));
        return tool;
    }

    private static JsonObject PoseSchema() => new()
    {
        ["description"] = "Draws the model posed: an object of bone name to {rotation: [x, y, z, w] unit quaternion, translation: [x, y, z]}, both local to the parent and absolute, each optional (a bone or part left out rests). Needs a skeleton (define_skeleton); only weighted vertices move, so a mesh with no weights (set_weights or weigh) is drawn at rest, with no error. Framing stays on the rest pose.",
        ["type"] = "object",
        ["additionalProperties"] = new JsonObject
        {
            ["type"] = "object",
            ["properties"] = new JsonObject
            {
                ["rotation"] = new JsonObject { ["type"] = "array", ["items"] = new JsonObject { ["type"] = "number" }, ["minItems"] = 4, ["maxItems"] = 4 },
                ["translation"] = new JsonObject { ["type"] = "array", ["items"] = new JsonObject { ["type"] = "number" }, ["minItems"] = 3, ["maxItems"] = 3 },
            },
        },
    };

    /// <summary>The clip and time arguments: the clip's name (null when absent) and the time; problems are added to <paramref name="errors"/>.</summary>
    private static (string? Name, float Time) ReadClip(JsonElement? clip, JsonElement? time, JsonElement? pose, List<string> errors)
    {
        if (Absent(clip))
        {
            if (!Absent(time)) errors.Add("time: only with clip; give the clip to draw at this time");
            return (null, 0);
        }
        var before = errors.Count;
        if (!Absent(pose)) errors.Add("clip: not with pose; give a pose, or a clip and a time");
        if (clip!.Value.ValueKind != JsonValueKind.String) errors.Add($"clip: expected a clip name, got {Describe(clip.Value)}");
        var at = 0f;
        if (Absent(time)) errors.Add("time: required with clip; the moment in seconds, from 0 to the clip's duration");
        else if (!IsFinite(time!.Value))
            errors.Add($"time: expected a finite number of seconds, got {Describe(time.Value)}");
        else at = (float)time.Value.GetDouble();
        return errors.Count > before ? (null, 0) : (clip.Value.GetString(), at);
    }

    /// <summary>The pose argument: null when absent, else a pose; problems are added to <paramref name="errors"/>.</summary>
    private static Pose? ReadPose(JsonElement? pose, List<string> errors)
    {
        if (Absent(pose)) return null;
        if (pose!.Value.ValueKind != JsonValueKind.Object)
        {
            errors.Add($"pose: expected an object of bone name to {{rotation, translation}}, got {Describe(pose.Value)}");
            return null;
        }
        var bones = new Dictionary<string, (Quaternion?, Vector3?)>();
        var before = errors.Count;
        foreach (var b in pose.Value.EnumerateObject())
        {
            var at = $"pose.{b.Name}";
            if (b.Value.ValueKind != JsonValueKind.Object) { errors.Add($"{at}: expected an object {{rotation, translation}}, got {Describe(b.Value)}"); continue; }
            Quaternion? rotation = null;
            Vector3? translation = null;
            foreach (var f in b.Value.EnumerateObject())
            {
                if (f.Name is not ("rotation" or "translation")) { errors.Add($"{at}.{f.Name}: not a field of a pose bone; its fields are rotation, translation"); continue; }
                var want = f.Name == "rotation" ? 4 : 3;
                var values = new List<float>();
                var ok = f.Value.ValueKind == JsonValueKind.Array && f.Value.GetArrayLength() == want;
                if (ok)
                    foreach (var n in f.Value.EnumerateArray())
                    {
                        if (!IsFinite(n)) { ok = false; break; }
                        values.Add((float)n.GetDouble());
                    }
                if (!ok) { errors.Add($"{at}.{f.Name}: expected {want} finite numbers"); continue; }
                if (want == 4)
                {
                    var q = new Quaternion(values[0], values[1], values[2], values[3]);
                    if (MathF.Abs(q.Length() - 1) > Skeleton.UnitTolerance) errors.Add(FormattableString.Invariant($"{at}.rotation: not a unit quaternion: its length is {q.Length():G6}, and it must be 1 (within {Skeleton.UnitTolerance})"));
                    else rotation = q;
                }
                else translation = new Vector3(values[0], values[1], values[2]);
            }
            bones[b.Name] = (rotation, translation);
        }
        return errors.Count > before ? null : new Pose(bones);
    }

    private static JsonObject HighlightSchema()
    {
        static JsonObject Ints() => new() { ["type"] = "array", ["items"] = new JsonObject { ["type"] = "integer" } };
        return new JsonObject
        {
            ["description"] = "What to show in orange, in the shape select returns and move takes; each list optional.",
            ["type"] = "object",
            ["properties"] = new JsonObject
            {
                ["vertices"] = Ints(),
                ["edges"] = new JsonObject
                {
                    ["type"] = "array",
                    ["items"] = new JsonObject
                    {
                        ["type"] = "array",
                        ["items"] = new JsonObject { ["type"] = "integer" },
                        ["minItems"] = 2,
                        ["maxItems"] = 2,
                    },
                },
                ["faces"] = Ints(),
            },
        };
    }

    private static JsonObject ViewsSchema()
    {
        static JsonObject Numbers() => new() { ["type"] = "array", ["items"] = new JsonObject { ["type"] = "number" } };
        return new JsonObject
        {
            ["description"] = "2 to 6 tiles of one sheet, each a view name or {view or direction, zoom, target}. Not with view, direction, zoom or target.",
            ["type"] = "array",
            ["items"] = new JsonObject
            {
                ["anyOf"] = new JsonArray(
                    new JsonObject { ["type"] = "string" },
                    new JsonObject
                    {
                        ["type"] = "object",
                        ["properties"] = new JsonObject
                        {
                            ["view"] = new JsonObject { ["type"] = "string" },
                            ["direction"] = Numbers(),
                            ["zoom"] = new JsonObject { ["type"] = "number" },
                            ["target"] = Numbers(),
                        },
                    }),
            },
        };
    }

    private const string Text =
        "Renders the current mesh, as set by define_mesh or open and changed by the edits (move, extrude, subdivide, delete, merge_faces, bridge, plane_cut, loop_cut, knife) or undo (with several meshes, every mesh together; labels and highlight apply to the one mesh 'mesh' names, with its own ids), and returns one PNG image, 512x512 pixels unless 'size' says otherwise, followed by one caption line. "
        + "'view' is 'front' (the default, from the +X +Y +Z corner), 'back', or head-on '+x', '-x', '+y', '-y', '+z', '-z'; or give 'direction', [x, y, z] from the point looked at toward the eye, any length. "
        + "'zoom' (1 to 8) narrows the view about 'target', a point [x, y, z] in model space inside the bounds of what is drawn (default: the centre); 'projection' is 'perspective' (the default, what a game shows) or 'orthographic' (true proportions, for reading dimensions); 'size' is 256, 512 (the default), 1024, 2048 or 4096; 'output' (a .png path) also writes it there; needed above 1024, when each frame or tile is shown at 1024. "
        + "'mode' is the look: 'shaded' (the default), 'wireframe', 'normals', 'checker' or 'uvs'. "
        + "In 'shaded', a face with a material (define_material, set_material) is drawn as the game's PBR shading draws it, its textures sampled at the face's UVs, lit by Carve's light and a fixed sky; every other look ignores materials, as it ignores colours. "
        + "A slot that names a graph output (define_material) is evaluated for each mesh that wears it, on that mesh's UVs and bakes when the graph reads the mesh, on the first render that draws it and again after an edit to the mesh, its UVs or a graph file; otherwise it comes from memory. "
        + "The text then gains baked: [{material, mesh, slot, size, ms}] for each slot baked in this call, and a warning for a slow one. A slot that cannot be baked fails the render. "
        + "'wireframe' draws the edges over dark faces (hidden-line); 'normals' colours each face by its facing, with a spike along its normal, to find a face pointing the wrong way; 'checker' draws a checker at each face's UVs, to read stretch and mirroring; 'uvs' draws one mesh's UV layout flat, with 'image' drawn under it: a PNG path, or a graph output {graph, output, size} evaluated on this mesh with its real curvature, occlusion, masks and position; any role or named output may be named, each drawn as its own values; image.size defaults to the graph's own and is a power of two from 64 to 4096, apart from the frame's size; e.g.\n"
        + ExampleMarker + "{\"mode\":\"uvs\",\"image\":{\"graph\":\"weathered-iron.texgraph\",\"output\":\"wear\",\"size\":256}}\n"
        + "'highlight' ({\"vertices\":[ids],\"edges\":[[a,b]],\"faces\":[ids]}) draws what a select picked in orange; 'labels' ('faces', 'vertices' or 'both') writes element ids. "
        + "'views' (2 to 6 view names or {view or direction, zoom, target}; 'columns' 1 to 3) draws a contact sheet in one image: the six axis views are {\"views\": [\"+x\", \"-x\", \"+y\", \"-y\", \"+z\", \"-z\"], \"projection\": \"orthographic\", \"size\": 256}. "
        + "Faces wound the wrong way (clockwise seen from outside) show as MISSING: you see through them. An EMPTY result (only the dark background, no error) means no face points at the camera. "
        + "'layer' {material, name} draws one layer of a layered material alone over grey, or with show 'mask' its mask. "
        + "'pose', 'clip' with 'time', 'targets', 'bones' and 'weights' draw the model posed, morphed, with its skeleton or a bone's weights; 'part' and 'level' draw one part or kept level of the placed model; 'lod' an LOD, 'compare' it with LOD 0. "
        + "More: help {\"tool\":\"render\"} gives the caption formats, the normals and checker colour codes, the uvs look's rules, labels, sheets, pose, targets, bones and weights, parts, levels and LODs, layers and masks, and every error.";

    /// <summary>What left render's description (T-207), served by help {"tool":"render"}: the same sentences, and the part and level paragraph last.</summary>
    public const string Reference =
        "The detail that left render's description, in its own words: caption formats, the colour and hue lists, each look and argument in full, and every error.\n"
        + "Renders the current mesh, as set by define_mesh or open and changed by the edits (move, extrude, subdivide, delete, merge_faces, bridge, plane_cut, loop_cut, knife) or undo (with several meshes, every mesh together, framed on the bounds of them all; labels and highlight apply to the one mesh 'mesh' names, with its own ids), and returns one PNG image, 512x512 pixels unless 'size' says otherwise, followed by one caption line. Neither wireframe nor normals depends on the light. "
        + "The caption reads e.g. '512x512, view front, 8 vertices, 6 faces'. The image is shaded by Empyrean, the engine games built on this model use. "
        + "No file is written unless 'output' names one. Nothing is drawn but the mesh, and the look's lines and spikes, the highlight's orange lines and stars, and the labels and tile captions you ask for: no grid or axes, a dark background, about 8% margin around the mesh. "
        + "Views: 'front' (the default) looks from the +X +Y +Z corner, showing the mesh's top, its +Z side on the left and its +X side on the right; "
        + "'back' looks from the opposite corner, -X -Y -Z, upward from below, showing its underside, -Z side and -X side. "
        + "Six more view names look head-on along an axis, as that direction would: '+x' shows the +X side, +Z on the left; '-x' the -X side, +Z on the right; "
        + "'+z' the +Z side, +X on the right; '-z' the -Z side, +X on the left; all four with +Y up. "
        + "'+y' looks down on the top, +X on the right; '-y' looks up at the underside, +X on the left; both with -Z up. "
        + "Or give 'direction' instead of 'view': [x, y, z], pointing from the point looked at toward the eye, in model space's axes, any length. "
        + "Up on the image is +Y, or -Z when the direction is within 1 degree of straight up or down. "
        + "Examples: [1,0,0] looks from +X, [-1,0,0] from -X, [0,1,0] from above, down at the mesh, [0,-1,0] from below, [0,0,1] from +Z, [0,0,-1] from -Z. "
        + "A head-on axis view shows every face pointing one way as one flat shade, so a slight tilt such as [0.4, 2, 0.8] reads better from above. "
        + "'zoom' (1 to 8, default 1) narrows the view about 'target' without moving the camera; 'target' is the point [x, y, z] to look at and zoom on, "
        + "in model space, every part where it is placed, and inside the bounds of what is drawn (default: the centre of the bounds). "
        + "The camera frames the whole mesh each time, so a render shows shape, not size; zoom in on a target to see a detail. "
        + "The caption then reads e.g. '512x512, direction (2, 1, 1), zoom 3, target (1.02, 0.4, 0.5), 72 vertices, 70 faces', "
        + "with zoom and target only when you set them. "
        + "'projection' is 'perspective' (the default, what a game shows) or 'orthographic', which keeps parallel edges parallel and shows true proportions: "
        + "the one for reading dimensions and for a sheet of axis views. It frames the mesh by the same margin; zoom and target work the same. "
        + "The caption says so after the view: '512x512, view +x, orthographic, 8 vertices, 6 faces'. "
        + "'size' is the image's width and height: 256 for a quick look or a sheet tile, 512 (the default), 1024 for a dense mesh with labels, 2048 or 4096 for a promo shot, a store image, documentation or a texture reference. "
        + "'output' is a .png path the frame (or the sheet, or the comparison) is written to at full size, resolved as export's paths are: relative to carve's working directory, missing folders made, a file there replaced. "
        + "At 1024 or less the file holds the very PNG the answer shows. Above 1024 output is needed: the answer shows the image scaled down by size / 1024, so each frame or tile is 1024 (a sheet of six 2048 tiles is shown 3073 x 2049, a comparison at 2048 3072 x 1024; each pixel the mean of a 2x2 or, at 4096, 4x4 block), and the full image is only in the file. "
        + "The caption gains a last line saying where it went: 'written 4096x4096: shot.png to C:\\work\\shot.png (replaced); shown here scaled down to 1024x1024'. "
        + "A sheet ('views') or a comparison ('compare') takes tiles of at most 2048, so six tiles at 2048 are 6146 x 4098. Labels, bone lines and tile captions keep their size in pixels, so they are smaller in a larger frame. "
        + "The caption opens with it: '256x256, view front, 8 vertices, 6 faces'. "
        + "In 'shaded', a face with a material (define_material, set_material) is drawn as the game's PBR shading draws it, its textures sampled at the face's UVs (a face with no UVs samples the texture's corner at (0, 0), as the game does), "
        + "lit by Carve's light and a fixed sky so that metal reads; a game's own lighting will differ. Only material faces take the sky's light, so a matte white material face is brighter and bluer on top than an uncoloured or coloured face. Every other look ignores materials, as it ignores colours. "
        + "The text then gains baked: [{material, mesh, slot, size, ms}], one entry per slot baked in this call (mesh null for a graph that does not read the mesh), and a warning when one material took over 5 s to bake: lower its size or the node's rays. A slot that cannot be baked fails the render. "
        + "Each of these is a tool error with the model unchanged: a bake that fails on the mesh (no UVs, overlapping UVs, a missing group) says to unwrap or lay out the mesh or name a group it has; a per-mesh copy's name (<material>@<mesh>, or a kept level's) that is a material the model already has is refused as export refuses it, saying to rename one; "
        + "and an edit landing between the bake and the frame on each of 3 tries (\"The model changed between its bake and its frame on each of 3 tries, so its graph slots would be drawn empty; call render again once the edits have settled.\", or for uvs, \"... so its graph image would lie under another model's layout; ...\"). "
        + "'wireframe' draws every edge in light grey over faces filled near black: use it to count and place edges and see the face loops. It is hidden-line, not see-through: "
        + "an edge behind a face is hidden, so look from another side to see it. "
        + "'normals' colours each face by the way it faces and stands a light grey spike on it along its normal, at its centre, or for a face with holes at a point on the face clear of the holes: use it to find a face pointing the wrong way, or a non-planar face, whose spike is off. On a smooth mesh (set_shading) it shows the corner normals instead: the colour blends across a soft edge and breaks at a hard one, and a spike stands on each corner along its normal. "
        + "The colour code, as linear red, green, blue, is (normal + 1) / 2: +X (1, 0.5, 0.5) pink, -X (0, 0.5, 0.5) teal, +Y (0.5, 1, 0.5) green, -Y (0.5, 0, 0.5) purple, +Z (0.5, 0.5, 1) blue, -Z (0.5, 0.5, 0) olive; "
        + "a face reversed shows the opposite colour. A face wound the wrong way is still culled as in shaded, so from outside it shows as MISSING, and its opposite colour is seen from inside, through the gap. "
        + "The caption says the mode after the projection: '512x512, view front, wireframe, 72 vertices, 70 faces'. "
        + "'highlight' shows what a select picked, before you edit it: {\"vertices\":[ids],\"edges\":[[a,b]],\"faces\":[ids]}, each list optional, the shape select returns and move takes. Only those three keys are read, so a whole select result works as a highlight and any other key, a misspelt one too, is ignored: check the caption's highlight counts. The server holds no selection, so pass the ids each time. "
        + "All of it is orange: a highlighted face is shaded orange (an orange fill in wireframe; in normals it keeps its normal colour and the edges of its loop turn orange), an edge is an orange line, a vertex a small orange star. "
        + "Faces hide them as they hide anything, so a highlight on the far side needs another view. "
        + "The caption counts it after the mode: '512x512, view front, wireframe, highlight 2 faces, 72 vertices, 70 faces', or 'highlight 3 faces, 2 edges, 1 vertex'. "
        + "'labels' writes element ids on the image, to read which face or vertex is which: 'none' (the default), 'faces', 'vertices' or 'both'. A face's id sits on the face, at its centre, or for a face with holes at a point on the face clear of the holes; a vertex is a white dot with its id just above and to the right. Each id is white on a dark backing, and is the id move, extrude and highlight take. "
        + "Only what faces the camera is labelled: a face turned away has no label, and a vertex has one when it is on a face turned toward you. Nearer geometry is not considered, so on a concave mesh a label may sit on a face hidden behind another; look from another side to be sure. Edges have no labels: name an edge by its two vertex ids. "
        + "Labels crowd on a dense mesh: use size 1024, or zoom in on a target. The caption says so after the mode: '512x512, view front, labels both, 8 vertices, 6 faces'. "
        + "'views' asks for a contact sheet instead of one view: one image of 2 to 6 tiles, so one call shows a mesh all round. Each entry is a view name, or an object with 'view' or 'direction' and optional 'zoom' and 'target', e.g. [\"front\", \"+x\", {\"direction\": [2, 1, 1], \"zoom\": 2, \"target\": [1, 0.4, 0.5]}]. "
        + "'views' replaces 'view', 'direction', 'zoom' and 'target'; 'mode', 'labels', 'size', 'projection' and 'highlight' apply to every tile. 'columns' (1 to 3, default the number of views, at most 3) sets the tiles to a row, filled in the order given; a tile left over is background. 'columns' applies only with 'views': a single render ignores it. Every tile of a sheet shows the same version of the mesh: if an edit lands while the tiles are drawn, the sheet is drawn again, up to 3 tries in all, and if the mesh changed on each of them it is a tool error. "
        + "Each tile is a full render at 'size', captioned in its top left corner with its view name or direction as you gave it, then any zoom and target, cut off at the tile's edge if longer. Tiles are 2 pixels apart, so a sheet is columns x size + (columns - 1) x 2 wide and rows x size + (rows - 1) x 2 high. "
        + "The quick all-round look is the six axis views, orthographic, at 256: {\"views\": [\"+x\", \"-x\", \"+y\", \"-y\", \"+z\", \"-z\"], \"projection\": \"orthographic\", \"size\": 256}, captioned '3x2 tiles of 256x256, orthographic, views +x, -x, +y, -y, +z, -z, 8 vertices, 6 faces'. "
        + "A sheet's caption gives columns by rows, the tile size, the parts a single caption has, and every tile's caption: '2x2 tiles of 512x512, wireframe, labels faces, views front, (2, 1, 1), +x, -z, 72 vertices, 70 faces'. "
        + "The light turns with the view, and faces turned different ways show as different brightnesses. "
        + "Faces wound the wrong way (clockwise seen from outside) show as MISSING: you see through them to whatever is behind. "
        + "Try the other view, or fix the winding and call define_mesh again (move and extrude keep each face's winding, so they cannot fix it). "
        + "'checker' draws the model lit with a 256x256 checker of 8x8 cells at each face's corner UVs (set_uvs, project_uvs, unwrap), with the same normals as shaded. "
        + "Each column has its own hue, red at u = 0 through orange, yellow, green, cyan, blue and indigo to violet at u = 1; light and dark cells alternate, and the cell at uv (0,0), the texture's top-left, is white. "
        + "Stretched or squashed cells mean stretched UVs; hues running violet to red along u, or the white cell at the wrong corner of an island, mean it is mirrored or turned; magenta is a face with no UVs. UVs outside 0 to 1 repeat the checker. Face colours are not drawn; a highlighted face is the checker in orange. "
        + "Example: on define_mesh's unit cube, face 1 is [4,5,6,7], the +Z face, whose loop starts at vertex 4, its bottom-left corner seen from outside, and runs counterclockwise: bottom-right, top-right, top-left. Given [[0,1],[1,1],[1,0],[0,0]] in that order (from vertex 4), it shows the 64 cells upright, white at its top-left and the hues red to violet left to right, and check reports nothing; given [[1,1],[0,1],[0,0],[1,0]] (also from vertex 4) it shows violet at its top-left and white at its top-right: mirrored, and check reports the face flipped. "
        + "The caption names the mode, and says when no face has UVs: '512x512, view front, checker, no face has UVs, 8 vertices, 6 faces'. "
        + "'uvs' draws one mesh's UV layout flat, as the texture is laid out: u right, v down, (0,0) top-left, the unit square outlined in white with its corners labelled (0,0), (1,0), (0,1) and (1,1), the window grown, square, to take in UVs outside it, with a margin of a sixteenth of the window each side. The checker is tiled dimmed (40%) across the window; each mapped face is the checker at full brightness where its UVs lie, so bright is texture in use and dim is empty. Every face edge is white and a seam (mark_edges seam) yellow, on both islands it divides. Faces sharing texture overlap exactly, so an overlap shows as edges crossing inside a bright area, not as a colour (check reports overlaps). A face with no UVs is not drawn, and the caption counts them. labels 'faces' writes each face's id at the centre of its UV outline; 'vertices' and 'both' are refused. A highlighted face is solid orange; highlight takes faces only. 'mesh' is required when the model has several meshes. Refused in this mode, each named: view, direction, zoom, target, projection, views, columns, pose, clip, time, bones, bone_labels and weights. " + ImageLookText + MeshesLookText + "A mesh with no UVs is a tool error naming set_uvs, project_uvs and unwrap. Example: a cube after project_uvs box shows six bright squares in a 3 x 2 grid with dim gaps; labels 'faces' names each; a square with the white cell at its top-right rather than its top-left is mirrored. The caption: '512x512, uvs crate, labels faces, highlight 1 face, 2 faces unmapped, 72 vertices, 70 faces', the counts the named mesh's. "
        + "Tool errors, with the mesh untouched: both 'view' and 'direction' given; a view that is not one of the eight names; a direction of zero or not three finite numbers; "
        + "a zoom outside 1 to 8; a target that is not three finite numbers or lies outside the mesh's bounds; a projection other than 'perspective' or 'orthographic'; a size other than 256, 512, 1024, 2048 or 4096; a size above 1024 without output; views or compare at a size above 2048; an output that is empty, names a folder or does not end in .png, or that cannot be written (the path and the system's message); a mode other than 'shaded', 'wireframe', 'normals', 'checker' or 'uvs'; a highlight that is not an object, or whose lists are not lists of ids and [a, b] pairs; "
        + "a highlight naming a vertex or face the mesh does not have, or a pair that is not an edge, each listed by element as move does; labels other than 'none', 'faces', 'vertices' or 'both'; "
        + "views together with view, direction, zoom or target; fewer than 2 views or more than 6; an entry of views that is neither a view name nor an object with 'view' or 'direction', or one with both; an entry's view, direction, zoom or target that would be an error on its own, named by its place, e.g. 'the 3rd listed entry'; columns other than 1, 2 or 3; an argument render does not take; a sheet whose tiles would show different meshes, because the mesh changed while it was drawn on each of 3 tries (\"The mesh changed while the sheet was drawn, on each of 3 tries, so its tiles would show different meshes; call render again once the edits have settled.\"); labels or highlight given with 'mesh' among several meshes, when an edit lands while the frame is drawn, since their ids may then name other elements (\"The model changed while the frame was drawn, so the ids given for mesh '<name>' may name other elements; call render again once the edits have settled.\"). "
        + "'pose' draws the model posed by its skeleton: an object of bone name to {rotation: [x, y, z, w], translation: [x, y, z]}, each part optional and absolute (local to the parent, replacing the rest value; a bone or part left out rests), skinned by the weights set_weights or weigh gave. A vertex with no weight stays where it is. The camera frames the REST pose, so the frame does not move between poses and a pose that swings far can leave it. Errors: a bone the skeleton lacks, a rotation that is not a unit quaternion, no skeleton. "
        + "'targets' draws the model at morph target weights (define_target): an object of target name to weight, 0 to 1, applied to every mesh that has a target of that name, before the pose or clip skins it, so a morphed arm bends at the elbow. It works with pose, clip and time, views sheets and every look except uvs; the camera frames the REST bounds, so the frame does not move with the weights, and the normals are worked out from the morphed positions. Errors: a name no mesh has (the targets are listed), a weight below 0 or above 1 or not a number. "
        + "'bones' draws the skeleton over the model, in the pose or clip of the frame: magenta lines, 3 pixels wide, over the model and not hidden by it. A bone with children is a line from its head to each child's head; a leaf bone is a line along its parent's direction for half its parent's length; every head has a dot; a lone bone with no parent and no child is a dot. 'bone_labels' (needs bones: true) writes each bone's name white on a dark backing, up and to the right of its head; names crowd on a dense skeleton, so use size 1024 or zoom. The caption says 'bones' or 'bones, bone labels' after the labels and highlight. Both are independent of labels, highlight, mode and mesh. Errors: bones or bone_labels with no skeleton, bone_labels without bones: true. "
        + "'weights' is a bone's name: the model is drawn unlit, each face corner coloured by that bone's weight at its vertex: dark blue at 0, through green at 0.5, to red at 1, so red is what the bone wholly moves and blue what it leaves alone. A vertex with no weight at all (not even to another bone) is magenta, and magenta means the vertex needs fixing: call set_weights or weigh, since export refuses it. It follows the frame's pose or clip, replaces mode (not with wireframe, normals or checker), and draws on the model's faces, so with bones: true the magenta bone lines are on top of the same magenta a bad vertex has: tell them apart by shape, the bone lines being thin lines with dots at the joints and an unweighted vertex a patch of a face. The caption says 'weights <bone>' where the mode would be. Errors: no skeleton, a bone the skeleton lacks (the bones are listed). "
        + "'clip' and 'time' draw the model as the clip of that name (define_clip) poses it at that time in seconds, interpolated as define_clip says; framed on the rest pose like pose. Errors: clip together with pose, clip without time or time without clip, no clip of that name, a time outside 0 to the clip's duration. "
        + PartsText
        + LodText
        + LayerText
        + "Calling render with no mesh (before define_mesh or open) is a tool error saying so. A machine with no working Vulkan device gives a tool error naming Vulkan; "
        + "define_mesh, open, save, export, move, extrude, get_mesh, undo, select, check, define_group, set_colour, define_skeleton, get_skeleton, set_weights, weigh, get_weights, define_clip and delete_clip still work there.";

    /// <summary>T-269's paragraph of render's Reference: the layer look.</summary>
    public const string LayerText =
        "'layer' {material, name} with 'show' draws one layer of a layered material (define_layer): 'layer' (the default) draws the faces wearing the material with that layer alone, its mask over flat mid-grey (#808080, roughness 1, metallic 0), every other material as normal; 'mask' draws those faces unlit in the mask's grey, white 1 to black 0, which is the product of the mask's terms. "
        + "The caption gains a line: 'crate-wood/paint (layer 1 of 2) alone over grey; mask: faces of crate x breakup.texgraph:speckle', or 'mask of crate-wood/dirt: occlusion 0.6..0.95 inverted x grime.texgraph:breakup'. The layer is drawn from the same flatten as the whole material, cut to that layer, and cached as it is; the first call can take as long as the first render of the material (the caption's baked: and warning say so). "
        + "Errors: show without layer; layer with mode wireframe, normals, checker or uvs, or with weights; a material or layer the model lacks (the layered materials, or the material's layers, are listed). "
        + "In mode 'uvs', image {material, layer, mask, size} draws that layer's mask under the layout (mask false: the layer alone, its base colour or first channel over grey); size is 1 to 4096 and defaults to the material's own flatten size, and the caption gains the same line. "
        + "An EMPTY result, an image of only the dark background with no error, means no face points at the camera: the faces are wound the wrong way, or the mesh is an open surface seen from behind. ";

    /// <summary>T-94's paragraph of render's text: the placed model, part and level.</summary>
    public const string PartsText =
        "The model is drawn as the game places it: every part at its world placement (get_parts), each instance as a copy of its source. "
        + "'part' names one part: only it and the parts under it are drawn, each where it is placed, and the camera frames their bounds; an instance draws its source's geometry. "
        + "'level' draws a kept level (keep_level): each part at its newest kept level at or below it, a part with none not drawn; not with pose, clip, targets or weights, since a level is drawn as it was kept, at rest. "
        + "With part, labels and highlight apply to 'mesh', which must be drawn with it, or with mesh left out to the one part under it with geometry of its own; the ids are that part's own (at a level, the level's), shown on its own occurrence and not on its instances. "
        + "The caption names them before the counts: '512x512, view front, part Axle_F, level 0, 32 vertices, 20 faces'. "
        + "Errors: a part the model lacks (the parts are listed), a level below 0, a part or level that draws nothing, and a mesh not drawn with the part or at the level. "
        + "Try the other view, or fix the winding and call define_mesh again (move and extrude keep each face's winding). "
        + "Tool errors leave the mesh untouched; so do no mesh and a machine with no Vulkan device. ";

    /// <summary>The description of render's <c>part</c>.</summary>
    public const string PartArgumentText = "A part's name (get_parts): draws only it and the parts under it, each where it is placed, framed on them. Default: the whole model.";

    /// <summary>The description of render's <c>level</c>.</summary>
    public const string LevelArgumentText = "A kept level (keep_level), 0 or more: each part at its newest kept level at or below it; a part with none is not drawn. Not with pose, clip, targets or weights.";

    /// <summary>The description of render's <c>lod</c> (T-329).</summary>
    public const string LodArgumentText = "An LOD the model has, or 0 for the live model: draws what that LOD draws, at rest. Not with level, pose, clip, targets or weights.";

    /// <summary>The description of render's <c>compare</c> (T-329).</summary>
    public const string CompareArgumentText = "true, with lod 1 or more: LOD 0, the LOD and their silhouette difference side by side, each 'size' square. Not with views, labels, highlight, layer or a mode but 'shaded'.";

    /// <summary>T-329's paragraph of render's Reference: an LOD and the comparison.</summary>
    public const string LodText =
        "'lod' draws one LOD of the model: each part a cut covers at its newest kept level at or below the cut's, or left out, and every other part live; lod 0 is the live model. Not with level, pose, clip, targets or weights, since an LOD is drawn at rest. It works with part, the views and every look but uvs; labels and highlight take the ids of the mesh the LOD draws for that part. "
        + "The caption names it before the counts and gives its triangles, instances counted, and its budget if it has one: '512x512, view front, lod 1, 520 vertices, 400 faces, 608 triangles (budget 700)'. With part, it gives the part's triangles out of the whole LOD's, which the budget is for: '96 of 608 triangles (budget 700)'. "
        + "'compare': true, with lod 1 or more, measures whether the LOD still reads at the size it will be seen at: one image, three tiles wide with no gap, each 'size' square: LOD 0, the LOD, and the difference of their silhouettes, grey where both cover a pixel, red where only LOD 0 does (lost), cyan where only the LOD does (gained), black where neither does. "
        + "All three share one camera, framed on LOD 0, so a dropped part does not move the picture; 'target' is inside LOD 0's bounds. Use size 256 for a distant look. "
        + "The caption: '1536x512, view front, lod 1 against lod 0, silhouette 312 of 18,420 px differ (1.69%): 280 lost, 32 gained; 608 triangles (budget 700)'. The share is lost and gained together over the pixels LOD 0 covers. A pixel is covered when any of the model shows in it, edges included, and only what falls inside the frame is counted. It is a measurement: nothing says pass or fail. "
        + "view, direction, zoom, target, projection, size and part work with compare; bones are drawn on the first two tiles and never counted. "
        + "Errors: a lod below 0 or that the model lacks (its LODs are listed), a lod that draws nothing, compare without lod or with lod 0, and compare with views, labels, highlight, layer or a mode other than shaded. ";

    /// <summary>The text of render's <c>mesh</c>: it aims labels and highlight, never what is drawn.</summary>
    private const string MeshArgumentText =
        "The mesh labels and highlight apply to, as named to define_mesh; ids are that mesh's own, as its edit tools take them. "
        + "Every mesh is drawn either way. May be left out when the model has one mesh, or when neither labels nor highlight is asked for; "
        + "left out while there are several and they are asked for, the call is a tool error that lists the names. In mode 'uvs', the one mesh drawn, required when there are several.";

    /// <summary>The text of render's <c>meshes</c> (T-351).</summary>
    internal const string MeshesArgumentText =
        "Mode 'uvs' only, not with mesh: 1 to 16 mesh names, each once, whose layouts are drawn in one tile, to see a texture they share. "
        + "Each mesh's faces are solid in its own tint, named in a legend under the tile, and orange diagonal hatching marks where faces of two or more meshes overlap. "
        + "labels 'faces' writes mesh:face. highlight is refused.";

    /// <summary>The help paragraph of render's <c>meshes</c> (T-351).</summary>
    internal const string MeshesLookText =
        "With meshes, a list of 1 to 16 mesh names in place of mesh, 'uvs' draws every listed mesh's layout in one tile: {\"mode\":\"uvs\",\"meshes\":[\"housing\",\"deck\",\"door\"]}. "
        + "Each mesh's faces are solid in its own tint instead of the checker: in the order listed blue, red, green, purple, teal, pink, brown and slate, the ninth mesh blue again; a later mesh is drawn over an earlier one. "
        + "Edges are white and seams yellow, as for one mesh. A pixel covered by faces of two or more meshes is hatched with orange diagonal lines (3 pixels in every 8); faces that only meet along an edge are not, and overlap inside one mesh is not marked (check reports it). "
        + "The tile is drawn a little smaller than for one mesh, to leave a strip along the bottom for the legend: each tint's swatch and its mesh's name, a long name with '..' for its middle. "
        + "labels 'faces' writes each face as mesh:face, the id that mesh's own. With image, the islands show the image and not the tints, and the hatching stays. "
        + "The image is then a PNG or a graph that reads no mesh; a layer, or a graph that reads the mesh, differs from mesh to mesh and is refused, unless one mesh is listed. "
        + "highlight is refused, as are an unknown name, a name listed twice, an empty name, a mesh with no UVs, meshes with mesh, and meshes in any other mode, each named. "
        + "The caption joins the names: '512x512, uvs housing + deck + door, 24 vertices, 18 faces', the counts those meshes' together. ";

    /// <summary>The sentences render's description gains for <c>image</c> (T-121), kept apart so the unchanged-tools digest can take them out.</summary>
    internal const string ImageLookText = "With image (a PNG path), the PNG is drawn under the layout to show a bake or a texture where it lands on the mesh: it covers the unit square, u right and v down, drawn as stored inside the islands (where the checker is bright) and at half brightness outside them, each channel halved, so padding shows as a fringe of island colour on a darker ground; beyond the unit square the dim checker stays. It is sampled nearest, unlit, with no colour conversion (a grey or single-channel PNG shows as grey), and the edges, seams, labels and highlight are drawn over it. The caption names it: 'image wrench.occlusion.png 1024 x 1024'. A PNG that is missing (the folder's PNGs are listed), is not a PNG or is over 4096 is refused as define_material refuses a texture. "
        + "image may instead be a graph output, {graph, output, size}: the output is evaluated on this mesh, with its real curvature, occlusion, masks and position, and drawn the same way, so a mesh mask can be seen where it lands. Any role or named output may be named: a grey one is drawn grey, roughness as its own grey values (not the packed image) and normal as its colours. size defaults to the graph's own, a power of two from 64 to 4096. Example: {\"mode\":\"uvs\",\"image\":{\"graph\":\"weathered-iron.texgraph\",\"output\":\"wear\",\"size\":256}}. The caption names the file, the output and the size: 'image weathered-iron.texgraph wear 256 px', and the text carries baked, as render's does, on the first use. An output the graph lacks, a graph that cannot be baked for this mesh, or a key other than graph, output and size is refused naming image. ";

    /// <summary>The text of render's <c>image</c> (T-121).</summary>
    internal const string ImageArgumentText =
        "A PNG path, a graph output {graph, output, size} evaluated on the mesh, or a layer {material, layer, mask, size} (mask false: the layer alone); mode 'uvs' only (refused with any other mode): draws that image under the layout, to see a bake or a texture where it lands on the mesh's UVs. "
        + "Resolved as define_material's texture paths are (relative to the working directory) and read under its rules: a PNG of 1 to 4096 pixels on each side. A missing file lists the .png files in its folder.";

    [McpServerTool(Name = "render"), Description(Text)]
    public static async Task<CallToolResult> Run(
        RequestContext<CallToolRequestParams> context,
        EngineStatus status,
        ModelStore store,
        RenderQueue queue,
        GraphBakes bakes,
        [Description("Where to look from: the corner 'front' (the default when no direction is given) or 'back', or head-on along an axis: '+x', '-x', '+y', '-y', '+z', '-z'. Not with direction."), AllowedValues("front", "back", "+x", "-x", "+y", "-y", "+z", "-z")] string? view = null,
        [Description("[x, y, z]: from the point looked at toward the eye. Up is +Y, or -Z within 1 degree of vertical. Not with view.")] double[]? direction = null,
        [Description("1 to 8: how far to zoom in about the target. The default 1 frames the whole mesh.")] double zoom = 1,
        [Description("[x, y, z] in model space, inside the bounds of what is drawn: the point to look at. Default: the centre.")] double[]? target = null,
        [Description("'perspective' (the default), what a game shows, or 'orthographic': parallel edges stay parallel, true proportions."), AllowedValues("perspective", "orthographic")] string? projection = null,
        [Description("The image's width and height: 256, 512 (the default), 1024, 2048 or 4096; above 1024 it needs output."), AllowedValues(256, 512, 1024, 2048, 4096)] double size = RenderSpec.DefaultSize,
        [Description("The look: 'shaded' (the default), 'wireframe' (every visible edge over a flat fill) , 'normals' (faces coloured by facing, with spikes), 'checker' (lit, a hued checker at each face's UVs, white cell at uv (0,0), magenta where a face has none) or 'uvs' (one mesh's UV layout flat: u right, v down, bright where faces use the texture, dim where empty, white edges, yellow seams)."), AllowedValues("shaded", "wireframe", "normals", "checker", "uvs")] string? mode = null,
        JsonElement? highlight = null,
        [Description("Element ids to write on the image: 'none' (the default), 'faces', 'vertices' or 'both'. Only what faces the camera."), AllowedValues("none", "faces", "vertices", "both")] string? labels = null,
        JsonElement? views = null,
        double? columns = null,
        JsonElement? mesh = null,
        JsonElement? meshes = null,
        JsonElement? pose = null,
        JsonElement? clip = null,
        JsonElement? time = null,
        JsonElement? targets = null,
        [Description("true draws the skeleton over the model, in the frame's pose: a line from each bone's head to each child's head, a dot on every head, and a leaf bone as a line along its parent's direction for half its parent's length. Magenta, drawn over the model and not hidden by it.")] bool? bones = null,
        [Description("true writes each bone's name beside its head, white on a dark backing. Needs bones: true.")] bool? bone_labels = null,
        [Description("A bone's name: draws the model unlit with that bone's weight at each vertex, dark blue at 0 through green (0.5) to red at 1; a vertex with no weight at all is magenta and needs fixing (set_weights or weigh). Needs a skeleton; follows pose or clip; not with mode wireframe, normals or checker.")] string? weights = null,
        [Description(PartArgumentText)] string? part = null,
        [Description(LevelArgumentText)] int? level = null,
        [Description(LodArgumentText)] int? lod = null,
        [Description(CompareArgumentText)] bool? compare = null,
        [Description(ImageArgumentText)] JsonElement? image = null,
        [Description(LayerArgumentText)] JsonElement? layer = null,
        [Description("With layer: 'layer' (the default) draws that layer alone over mid-grey, 'mask' draws its mask unlit, white 1, black 0."), AllowedValues("layer", "mask")] string? show = null,
        [Description(RenderOutput.ArgumentText)] string? output = null,
        ToolFolder? toolFolder = null,
        CancellationToken cancellationToken = default)
    {
        if (UnknownArguments("render", context, "view", "direction", "zoom", "target", "projection", "size", "mode", "highlight", "labels", "views", "columns", "mesh", "meshes", "pose", "clip", "time", "targets", "bones", "bone_labels", "weights", "part", "level", "lod", "compare", "image", "layer", "show", "output") is { Count: > 0 } unknown)
        {
            return Failed("render", unknown);
        }

        if (mode == "uvs")
        {
            return await RunUvs(context, status, store, queue, bakes, size, labels, highlight, mesh, meshes, image, output, toolFolder?.Directory, cancellationToken);
        }

        // RV-74: the refusals of what only 'uvs' takes are listed with the call's other problems, in their own words, and one alone when it is the only one.
        var uvsOnly = new List<string>();
        if (!Absent(image)) uvsOnly.Add($"image: not with mode '{mode ?? "shaded"}'; it is the picture drawn under the layout of mode 'uvs'.");
        if (!Absent(meshes)) uvsOnly.Add($"meshes: not with mode '{mode ?? "shaded"}'; it lists the meshes whose layouts mode 'uvs' draws in one tile.");
        CallToolResult Refuse(string problem) => uvsOnly.Count == 0 ? Error(problem) : Failed("render", [.. uvsOnly, problem]);

        var sheet = !Absent(views);
        var given = context.Params?.Arguments;
        // A null, or zoom at its default of 1, is absent, so a client that sends nulls or fills in the schema's defaults can ask for a sheet.
        bool Given(string name) =>
            given is not null && given.TryGetValue(name, out var value) && !Absent(value)
            && !(name == "zoom" && value.ValueKind == JsonValueKind.Number && value.GetDouble() == 1);
        if (sheet && new[] { "view", "direction", "zoom", "target" }.Any(Given))
        {
            return Refuse("views: not with view, direction, zoom or target; give those in each entry instead.");
        }

        if (columns is { } asked && asked is not (1 or 2 or 3))
        {
            return Refuse($"columns: {Join([asked])} is not 1, 2 or 3.");
        }

        if (!sheet && CameraRefusal(view, direction, zoom, target) is { } refused)
        {
            return Refuse(refused);
        }

        string? tileProblem = null;
        var tiles = sheet ? Tiles(views!.Value, out tileProblem) : [new Tile(view, direction, zoom, target)];
        if (tileProblem is not null)
        {
            return Refuse(tileProblem);
        }

        if (projection is not (null or "perspective" or "orthographic"))
        {
            return Refuse($"projection: '{projection}' is not a projection; use 'perspective' or 'orthographic'.");
        }

        // A sheet's or comparison's tile is held to 2048 before output is asked for, so a call too large is told so once (RV-205).
        if ((sheet ? RenderOutput.TileProblem("views", size) : compare == true ? RenderOutput.TileProblem("compare", size) : null) is { } tileTooLarge)
        {
            return Refuse(tileTooLarge);
        }

        if (RenderOutput.SizeProblem(size, output is not null) is { } sizeProblem)
        {
            return Refuse(sizeProblem);
        }

        if (mode is not (null or "shaded" or "wireframe" or "normals" or "checker"))
        {
            return Refuse($"mode: '{mode}' is not a mode; use 'shaded', 'wireframe', 'normals', 'checker' or 'uvs'.");
        }

        if (labels is not (null or "none" or "faces" or "vertices" or "both"))
        {
            return Refuse($"labels: '{labels}' is not a label set; use 'none', 'faces', 'vertices' or 'both'.");
        }

        if (bone_labels == true && bones != true)
        {
            return Refuse("bone_labels: needs bones: true; the names are written beside the bones.");
        }

        if (weights is not null && mode is "wireframe" or "normals" or "checker")
        {
            return Refuse($"weights: not with mode '{mode}'; the weights look draws the faces itself.");
        }

        var problems = new List<string>();
        var written = RenderOutput.Resolve("render", output, toolFolder?.Directory, problems);
        var layerView = ReadLayer(layer, show, mode, weights is not null, problems);
        var meshName = MeshName(mesh, problems);
        var posed = ReadPose(pose, problems);
        var (clipName, clipTime) = ReadClip(clip, time, pose, problems);
        var morph = TargetWeightsArgument.Read(targets, store.Current.Model, problems);
        var listed = HighlightLists(highlight, problems);
        if (level is < 0) problems.Add($"level: {level} is not a level; a kept level is 0 or more (keep_level)");
        if (level is not null)
        {
            foreach (var (name, on) in new[] { ("pose", posed is not null), ("clip", clipName is not null), ("targets", morph is not null), ("weights", weights is not null) })
                if (on) problems.Add($"level: not with {name}; a kept level is drawn as it was kept, at rest");
        }

        if (lod is < 0) problems.Add($"lod: {lod} is not an LOD; 0 is the live model, and an LOD cut from it is 1 or more");
        if (lod is not null)
        {
            foreach (var (name, on) in new[] { ("level", level is not null), ("pose", !Absent(pose)), ("clip", !Absent(clip)), ("targets", !Absent(targets)), ("weights", weights is not null) })
                if (on) problems.Add($"lod: not with {name}; an LOD is drawn at rest, each part live or at the level its cut names");
        }

        if (compare == true)
        {
            if (lod is null) problems.Add("compare: needs lod, the LOD to set against LOD 0");
            else if (lod == 0) problems.Add("compare: lod 0 is the live model, which every LOD is compared with; give lod 1 or more");
            foreach (var (name, on) in new[] { ("views", sheet), ("labels", labels is not (null or "none")), ("highlight", !Absent(highlight)), ($"mode '{mode}'", mode is not (null or "shaded")), ("layer", !Absent(layer)) })
                if (on) problems.Add($"compare: not with {name}; it draws LOD 0 and the LOD shaded, from one camera, beside their silhouette difference");
        }

        problems.InsertRange(0, uvsOnly);
        if (problems.Count > 1 || (problems.Count == 1 && uvsOnly.Count == 0))
        {
            return Failed("render", problems);
        }
        if (uvsOnly.Count > 0)
        {
            return Error(uvsOnly[0]);
        }

        // The part is checked against the model of the call before the engine is waited on, so a wrong name needs no device.
        if (part is not null && PartRefusal(store.Current.Model, part, meshName) is { } partRefused)
        {
            return Failed("render", [partRefused]);
        }

        if (lod is not null && LodRefusal(store.Current.Model, lod.Value) is { } lodRefused)
        {
            return Failed("render", [lodRefused]);
        }

        var projected = projection == "orthographic" ? Projection.Orthographic : Projection.Perspective;
        var look = mode switch { "wireframe" => Look.Wireframe, "normals" => Look.Normals, "checker" => Look.Checker, _ => Look.Shaded };
        if (weights is not null) look = Look.Weights;
        var labelled = labels switch { "faces" => LabelSet.Faces, "vertices" => LabelSet.Vertices, "both" => LabelSet.Both, _ => LabelSet.None };

        await status.WhenSettled.WaitAsync(cancellationToken);
        if (status.FaultMessage is { } fault)
        {
            return Error(fault);
        }

        var current = store.Current;
        if (current.Mesh is not { } drawn)
        {
            return Error("There is no mesh yet: call define_mesh first, or open to read a saved .carve file, then render.");
        }

        if (layerView is not null && GraphBakes.LayerRefusal(current.Model, layerView) is { } noLayer)
        {
            return Failed("render", [noLayer]);
        }

        if (clipName is not null)
        {
            if (current.Model.FindClip(clipName) is not { } sampled)
                return Failed("render", [current.Model.Clips.Count == 0
                    ? $"clip: there is no clip named '{clipName}'; the model has no clips (define_clip makes one)"
                    : $"clip: there is no clip named '{clipName}'; the clips are {NameList.Quoted(current.Model.Clips.Select(c => c.Name))}"]);
            if (clipTime < 0 || clipTime > sampled.Duration)
                return Failed("render", [FormattableString.Invariant($"time: {clipTime} s is outside the clip '{clipName}', which runs from 0 to {sampled.Duration} s")]);
            posed = sampled.Sample(clipTime);
        }

        if (part is not null && PartRefusal(current.Model, part, meshName) is { } partGone)
        {
            return Failed("render", [partGone]);
        }

        if (lod is not null && LodRefusal(current.Model, lod.Value) is { } lodGone)
        {
            return Failed("render", [lodGone]);
        }

        if (part is not null || level is not null || lod is not null)
        {
            if ((lod is { } cut ? current.Model.CombinedAtLod(cut, part) : current.Model.CombinedOf(part, level)) is not { } selected)
            {
                return Failed("render", [lod is > 0
                    ? $"lod: nothing is drawn at lod {lod}{(part is null ? "" : $" under '{part}'")}: its cuts drop every part there or ask for a level none has kept"
                    : level is { } none
                    ? $"level: nothing is drawn at level {none}: no part{(part is null ? "" : $" under '{part}'")} has a kept level at or below {none}; keep_level keeps one"
                    : $"part: '{part}' draws nothing: neither it nor any part under it has geometry"]);
            }

            drawn = selected;
        }

        // A comparison is framed on LOD 0, so its target is held to those bounds.
        var framed = drawn;
        if (compare == true)
        {
            if (current.Model.CombinedOf(part, null) is not { } live)
            {
                return Failed("render", [$"compare: lod 0 draws nothing{(part is null ? "" : $" under '{part}'")}, so there is no silhouette to compare with"]);
            }

            framed = live;
        }

        if (posed is not null)
        {
            if (current.Model.Skeleton is not { } rig) return Failed("render", ["pose: the model has no skeleton; call define_skeleton first"]);
            if (Skinning.Unknown(rig, posed).ToArray() is { Length: > 0 } stray)
                return Failed("render", [$"pose: no bone named {NameList.Quoted(stray)}; the bones are {NameList.Quoted(rig.Names)}"]);
        }

        if (weights is not null)
        {
            if (current.Model.Skeleton is not { } weightsRig) return Failed("render", ["weights: the model has no skeleton; call define_skeleton first"]);
            if (!weightsRig.Names.Contains(weights))
                return Failed("render", [$"weights: no bone named '{weights}'; the bones are {NameList.Quoted(weightsRig.Names)}"]);
        }

        BoneDraw? skeleton = null;
        if (bones == true)
        {
            if (current.Model.Skeleton is not { } bonesRig) return Failed("render", ["bones: the model has no skeleton; call define_skeleton first"]);
            skeleton = BoneDraw.Of(bonesRig, posed, bone_labels == true);
        }

        // Every mesh is drawn, as one. Labels and highlight name ids within one mesh, so with several they are aimed
        // by mesh, as the edit tools are; the ids are moved past the meshes before it in the drawn whole.
        var wantsIds = labelled != LabelSet.None || listed.Vertices.Count > 0 || listed.Edges.Count > 0 || listed.Faces.Count > 0;
        var idsIn = drawn;
        ElementWindow? window = null;
        string? shiftedFor = null;
        (int Vertices, int Faces) offset = (0, 0);
        // With part, labels and highlight left unaimed go to the one part under it with geometry of its own (T-94).
        var aimName = meshName ?? (part is not null && wantsIds ? SoleOwner(current.Model, part) : null);
        // A single mesh drawn as more than itself (its instances, or its placement) is aimed too: its ids are its own occurrence's (RV-71).
        var alone = current.Model.Meshes is [var only] && ReferenceEquals(drawn, only.Mesh);
        if (aimName is not null || (wantsIds && (part is not null || level is not null || lod is not null || !alone)))
        {
            if (current.Model.Target(aimName, out var aimed) is not { } named)
            {
                return Failed("render", [aimName is null ? aimed + "; labels and highlight name ids within one mesh" : aimed!]);
            }

            var own = lod is { } cutAt ? current.Model.LodMesh(named.Name, cutAt) : level is { } at ? current.Model.LevelMesh(named.Name, at) : named.Mesh;
            if (own is null || (part is not null && !current.Model.SubtreeOf(part).Contains(named.Name)))
            {
                return Failed("render", [own is null && lod is not null ? $"mesh: '{named.Name}' is not drawn at lod {lod}" : own is null
                    ? $"mesh: '{named.Name}' has no kept level at or below {level}, so it is not drawn at level {level}"
                    : $"mesh: '{named.Name}' is not drawn with part '{part}'; the parts under it are {NameList.Quoted(current.Model.SubtreeOf(part!))}"]);
            }

            if (!ReferenceEquals(drawn, own))
            {
                idsIn = own;
                offset = (lod is { } from ? current.Model.OffsetAtLod(named.Name, from, part) : current.Model.OffsetOf(named.Name, part, level))!.Value;
                window = new ElementWindow(offset.Vertices, offset.Faces, own.Faces.Count);
                // Only ids asked for are shifted; a render naming the mesh with none has nothing a later model could misplace.
                shiftedFor = wantsIds ? named.Name : null;
            }
        }

        var bounds = MeshReport.Create(framed);
        // The checker's note, over the mesh named, else every mesh drawn.
        var noUvs = idsIn.Uvs is not { MappedFaces.Count: > 0 };
        for (var k = 0; k < tiles.Count; k++)
        {
            if (tiles[k].TargetVector is { } t && TargetCheck.Refusal(t, bounds.BoundsMin, bounds.BoundsMax) is { } refusal)
            {
                return Error(sheet ? $"views: the {Ordinal(k)} listed entry: {refusal}" : refusal);
            }
        }

        if (MeshEdits.UnknownElements(idsIn, listed.Vertices, listed.Edges, listed.Faces) is { Count: > 0 } missing)
        {
            return Failed("render", missing.Select(e => e.ToString()));
        }

        var picked = Highlight.Of(
            listed.Vertices.Select(v => v + offset.Vertices),
            listed.Edges.Select(e => (e.A + offset.Vertices, e.B + offset.Vertices)),
            listed.Faces.Select(f => f + offset.Faces));
        var baked = new List<GraphBakes.Baked>();
        var specs = tiles.Select(tile => new RenderSpec(tile.Camera, projected, (int)size, look, labelled) { Pose = posed, Targets = morph, Highlight = picked, TileCaption = sheet ? tile.Caption : null, LabelWindow = window, Bones = skeleton, Weights = weights, Part = part, Level = level, Lod = lod }).ToList();
        if (compare == true)
        {
            // Each LOD's mask follows its shaded frame, so each mesh is put in the scene once. The bones are no part of a silhouette.
            var there = specs[0] with { FrameOnLive = true };
            var live = specs[0] with { Lod = null };
            specs = [live, live with { Mode = Look.Mask, Bones = null }, there, there with { Mode = Look.Mask, Bones = null }];
        }

        // Graph slots are baked there, off the frame thread, before the frames are queued (T-163); the frame thread finds them cached.
        var (rendered, failure) = await SheetVersions.Render(bakes, store, queue, specs, status.WhenStopped, () => status.FaultMessage, baked, SheetAttempts, cancellationToken, layerView);
        if (rendered is not { } frames)
        {
            return Error(failure!);
        }
        // The offsets are the checked snapshot's; a frame drawn on a later model may have other elements at those ids.
        if (SheetVersions.ShiftedIdsRefusal(shiftedFor, current.Version, frames[0].Version) is { } stale)
        {
            return Error(stale);
        }
        if (compare == true)
        {
            var panels = frames.Select(f => f.Pixels.ToDecodedImage().Pixels).ToArray();
            var silhouettes = Silhouettes.Of(panels[1], panels[3]);
            var triptych = SheetComposer.Compose([panels[0], panels[2], silhouettes.Map], 3, (int)size, SheetComposer.Srgb(RenderComposition.Background), gutter: 0);
            return RenderOutput.Answer("render", triptych.Pixels, triptych.Width, triptych.Height, (int)size, written,
                CompareCaption(frames[2].Model!, (int)size, tiles[0], projected, skeleton, part, lod!.Value, silhouettes) + GraphBakes.Text(baked));
        }

        if (sheet)
        {
            var across = (int)(columns ?? Math.Min(3, tiles.Count));
            var composed = SheetComposer.Compose(
                [.. frames.Select(f => f.Pixels.ToDecodedImage().Pixels)], across, (int)size, SheetComposer.Srgb(RenderComposition.Background));
            return RenderOutput.Answer("render", composed.Pixels, composed.Width, composed.Height, (int)size, written,
                SheetCaption(frames[^1], across, tiles, projected, look, labelled, picked, skeleton, weights, noUvs, part, level, lod) + LayerCaption(current.Model, layerView) + GraphBakes.Text(baked));
        }

        var frame = frames[0];
        var pixels = frame.Pixels.ToDecodedImage();
        return RenderOutput.Answer("render", pixels.Pixels, pixels.Width, pixels.Height, (int)size, written,
            Caption(frame, view, direction, projected, look, labelled, picked, zoom, target, skeleton, weights, noUvs, part, level, lod) + LayerCaption(current.Model, layerView) + GraphBakes.Text(baked));
    }

    /// <summary>The description of render's <c>layer</c> (T-269).</summary>
    public const string LayerArgumentText = "{material, name}: one layer of a layered material (define_layer); show says how it is drawn. Not with wireframe, normals, checker or weights; mode 'uvs' takes image {material, layer, mask, size} instead.";

    /// <summary>render's <c>layer</c> and <c>show</c> (T-269): null with each problem added when given wrongly, or when there is no layer and no show.</summary>
    private static GraphBakes.LayerView? ReadLayer(JsonElement? layer, string? show, string? mode, bool weights, List<string> problems)
    {
        if (show is not (null or "layer" or "mask")) problems.Add($"show: '{show}' is not a way to draw a layer; use 'layer' or 'mask'");
        if (Absent(layer))
        {
            if (show is not null) problems.Add("show: needs layer {material, name}; it says how that layer is drawn");
            return null;
        }
        if (mode is "wireframe" or "normals" or "checker") problems.Add($"layer: not with mode '{mode}'; the layer look is drawn shaded (or unlit, show 'mask')");
        if (weights) problems.Add("layer: not with weights; the weights look draws the faces itself");
        var l = layer!.Value;
        if (l.ValueKind != JsonValueKind.Object || l.EnumerateObject().Any(p => p.Name is not ("material" or "name"))
            || !l.TryGetProperty("material", out var m) || m.ValueKind != JsonValueKind.String || !l.TryGetProperty("name", out var n) || n.ValueKind != JsonValueKind.String)
        {
            problems.Add($"layer: expected {{material, name}}, both strings, got {Describe(l)}");
            return null;
        }
        return new GraphBakes.LayerView(m.GetString()!, n.GetString()!, show == "mask");
    }

    /// <summary>A line naming the layer drawn and its mask's terms (T-269), or nothing without a layer view.</summary>
    internal static string LayerCaption(Model model, GraphBakes.LayerView? v)
    {
        if (v is null) return "";
        var material = model.Materials.First(m => m.Name == v.Material);
        var at = material.Layers.IndexOf(v.Layer);
        var terms = MaskTerms(model, material.Name, material.Layers[at]);
        return v.Mask ? $"\nmask of {v.Material}/{v.Layer}: {terms}"
            : $"\n{v.Material}/{v.Layer} (layer {at + 1} of {material.Layers.Count}) alone over grey; mask: {terms}";
    }

    /// <summary>A mask's terms in words, multiplied: <c>faces of crate x speckle.texgraph:mask</c>.</summary>
    internal static string MaskTerms(Model model, string material, MaterialLayer layer)
    {
        var mask = layer.Mask;
        var terms = new List<string>();
        if (mask.Group is { } group) terms.Add($"group '{group}'");
        if (mask.Material is { } wearing) terms.Add($"faces wearing '{wearing}'");
        if (mask.Faces) terms.Add("faces of " + string.Join(", ", model.Meshes.Where(n => n.Mesh.Style?.FacesOfMask(material, layer.Name) is { Count: > 0 }).Select(n => n.Name)));
        if (mask.Map is { } map)
            terms.Add(FormattableString.Invariant($"{(map.Kind == MaskMapKind.Occlusion ? "occlusion" : "curvature")} {map.Lo:0.##}..{map.Hi:0.##}") + (map.Invert ? " inverted" : ""));
        if (mask.Breakup is { } breakup) terms.Add($"{Path.GetFileName(breakup.Path)}:{breakup.Output}");
        return string.Join(" x ", terms);
    }

    /// <summary>The arguments <c>mode: "uvs"</c> refuses, each with why: the layout has no camera, pose or skeleton.</summary>
    private static readonly (string Name, string Why)[] UvRefused =
    [
        ("view", "the layout is always seen flat, from above the texture"),
        ("direction", "the layout is always seen flat, from above the texture"),
        ("layer", "the layout takes image {material, layer, mask, size}"),
        ("show", "the layout takes image {material, layer, mask, size}"),
        ("zoom", "the layout always shows the whole window"),
        ("target", "the layout always shows the whole window"),
        ("projection", "the layout is always flat, u right and v down"),
        ("views", "the layout is one image of one mesh"),
        ("columns", "the layout is one image of one mesh"),
        ("pose", "UVs do not move with a pose"),
        ("targets", "UVs do not move with a target"),
        ("clip", "UVs do not move with a clip"),
        ("time", "UVs do not move with a clip"),
        ("bones", "the layout draws no skeleton"),
        ("bone_labels", "the layout draws no skeleton"),
        ("weights", "the layout draws the checker, not weights"),
        ("part", "the layout is one mesh's, named by mesh"),
        ("level", "the layout is the live mesh's"),
        ("lod", "the layout is the live mesh's"),
        ("compare", "the layout has no silhouette"),
    ];

    /// <summary>
    /// <c>mode: "uvs"</c> (T-58): one mesh's UV layout, flat. Every argument it cannot use is refused by name, all at once;
    /// then the mesh is picked (required among several) and must have a mapped face. With <c>meshes</c> (T-351) every mesh listed is
    /// drawn in the one tile, and each must have a mapped face.
    /// </summary>
    private static async Task<CallToolResult> RunUvs(
        RequestContext<CallToolRequestParams> context, EngineStatus status, ModelStore store, RenderQueue queue, GraphBakes bakes,
        double size, string? labels, JsonElement? highlight, JsonElement? mesh, JsonElement? meshes, JsonElement? image, string? output, string? baseDirectory, CancellationToken cancellationToken)
    {
        var given = context.Params?.Arguments;
        bool Given(string name) =>
            given is not null && given.TryGetValue(name, out var value) && !Absent(value)
            && !(name == "zoom" && value.ValueKind == JsonValueKind.Number && value.GetDouble() == 1);
        var problems = UvRefused.Where(r => Given(r.Name)).Select(r => $"{r.Name}: not with mode 'uvs'; {r.Why}").ToList();
        if (RenderOutput.SizeProblem(size, output is not null) is { } sizeProblem)
        {
            problems.Add(sizeProblem);
        }

        var written = RenderOutput.Resolve("render", output, baseDirectory, problems);

        if (labels is "vertices" or "both")
        {
            problems.Add($"labels: '{labels}' is not drawn in mode 'uvs'; use 'faces' or 'none'");
        }
        else if (labels is not (null or "none" or "faces"))
        {
            problems.Add($"labels: '{labels}' is not a label set; in mode 'uvs' use 'faces' or 'none'");
        }

        var meshName = MeshName(mesh, problems);
        var several = MeshList(meshes, problems);
        if (!Absent(meshes) && !Absent(mesh)) problems.Add("meshes: not with mesh; meshes lists every mesh drawn");
        if (!Absent(meshes) && !Absent(highlight)) problems.Add("highlight: not with meshes; its ids are one mesh's, so name that mesh with mesh");
        var listed = HighlightLists(highlight, problems);
        if (listed.Vertices.Count > 0 || listed.Edges.Count > 0)
        {
            problems.Add("highlight: only faces in mode 'uvs'; a vertex or an edge can lie in several places on the layout");
        }

        MaterialTexture? picture = null;
        MaterialGraph? graphImage = null;
        GraphBakes.LayerView? layerImage = null;
        int? layerSize = null;
        if (Absent(image))
        {
        }
        else if (image!.Value.ValueKind == JsonValueKind.String)
        {
            if (!DefineMaterialTool.LoadTexture("render", "image", image.Value.GetString()!, baseDirectory, out picture, out var imageProblem))
            {
                problems.Add(imageProblem!);
            }
        }
        else if (image.Value.ValueKind == JsonValueKind.Object && image.Value.TryGetProperty("material", out _))
        {
            layerImage = ReadLayerImage(image.Value, out layerSize, problems);
        }
        else if (image.Value.ValueKind == JsonValueKind.Object)
        {
            graphImage = LoadGraphImage(image.Value, baseDirectory, problems);
        }
        else
        {
            problems.Add($"image: expected a PNG path or {{graph, output, size}}, got {Describe(image.Value)}");
        }

        if (problems.Count > 0)
        {
            return Failed("render", problems);
        }

        await status.WhenSettled.WaitAsync(cancellationToken);
        if (status.FaultMessage is { } fault)
        {
            return Error(fault);
        }

        // RV-82: a graph image is baked on the snapshot; a frame drawn on a later model would lay another layout over it, so that
        // model is baked and drawn again, as render's other looks do (SheetVersions.Baked).
        var labelled = labels == "faces" ? LabelSet.Faces : LabelSet.None;
        return await SheetVersions.Uvs(bakes, store, queue, graphImage, picture, Check, Spec, Answer, Error, status.WhenStopped, () => status.FaultMessage, SheetAttempts, cancellationToken, layerImage, layerSize);

        (CallToolResult? Refused, string? Mesh) Check(ModelSnapshot current)
        {
            if (current.Mesh is null)
            {
                return (Error("There is no mesh yet: call define_mesh first, or open to read a saved .carve file, then render."), null);
            }

            if (several is not null)
            {
                return CheckSeveral(current);
            }

            if (current.Model.Target(meshName, out var aimed) is not { } named)
            {
                return (Failed("render", [meshName is null ? aimed + "; mode 'uvs' draws one mesh's layout" : aimed!]), null);
            }

            if (layerImage is not null && GraphBakes.LayerRefusal(current.Model, layerImage) is { } noLayer)
            {
                return (Failed("render", [noLayer.Replace("layer:", "image:")]), null);
            }

            if (named.Mesh.Uvs is not { MappedFaces.Count: > 0 })
            {
                return (Error($"mesh '{named.Name}' has no UVs; give it some with set_uvs, project_uvs or unwrap"), null);
            }

            if (MeshEdits.UnknownElements(named.Mesh, [], [], listed.Faces) is { Count: > 0 } missing)
            {
                return (Failed("render", missing.Select(e => e.ToString())), null);
            }

            return (null, named.Name);
        }

        // The first mesh stands for the tile where one is asked for: an image that would differ from mesh to mesh is refused here.
        (CallToolResult? Refused, string? Mesh) CheckSeveral(ModelSnapshot current)
        {
            var wrong = new List<string>();
            foreach (var name in several!)
            {
                if (current.Model.Find(name) is null && current.Model.FindPart(name) is { } part)
                    wrong.Add(part.InstanceOf is { } source
                        ? $"meshes['{name}']: '{name}' is an instance of '{source}'; list '{source}', whose layout it draws"
                        : $"meshes['{name}']: '{name}' is an empty part with no geometry, so it has no layout to draw; list a mesh");
                else if (current.Model.Target(name, out var unknown) is not { } one) wrong.Add($"meshes{unknown!["mesh".Length..]}");
                else if (one.Mesh.Uvs is not { MappedFaces.Count: > 0 }) wrong.Add($"meshes: mesh '{name}' has no UVs; give it some with set_uvs, project_uvs or unwrap");
            }

            if (layerImage is not null && GraphBakes.LayerRefusal(current.Model, layerImage) is { } noLayer) wrong.Add(noLayer.Replace("layer:", "image:"));
            else if (several!.Count > 1 && (layerImage is not null || graphImage is not null && ReadsMesh(graphImage)))
            {
                wrong.Add("image: with several meshes, a PNG or a graph that reads no mesh; a layer, or a graph that reads the mesh, differs from mesh to mesh, so draw it with mesh, one at a time");
            }

            return wrong.Count > 0 ? (Failed("render", wrong), null) : (null, several![0]);
        }

        ElementWindow FacesOf(Model model, string mesh)
        {
            var offset = model.OffsetOf(mesh)!.Value;
            return new ElementWindow(offset.Vertices, offset.Faces, model.Find(mesh)!.Faces.Count);
        }

        RenderSpec Spec(ModelSnapshot current, string mesh, MaterialTexture? shown)
        {
            if (several is not null)
            {
                return new RenderSpec(CameraSpec.ForView(RenderView.Front), Projection.Orthographic, (int)size, Look.Uvs, labelled)
                {
                    UvTile = new UvTile(several.Select(m => (m, FacesOf(current.Model, m))).ToList(), (int)size), UvImage = shown,
                };
            }

            var offset = current.Model.OffsetOf(mesh)!.Value;
            var faces = FacesOf(current.Model, mesh);
            var picked = Highlight.Of([], [], listed.Faces.Select(f => f + offset.Faces));
            return new RenderSpec(CameraSpec.ForView(RenderView.Front), Projection.Orthographic, (int)size, Look.Uvs, labelled) { Highlight = picked, UvFaces = faces, UvImage = shown };
        }

        CallToolResult Answer(ModelSnapshot current, string mesh, RenderedFrame frame, MaterialTexture? shown, List<GraphBakes.Baked> baked)
        {
            IReadOnlyList<string> names = several ?? [mesh];
            var drawn = names.Select(m => current.Model.Find(m)!).ToList();
            var offset = current.Model.OffsetOf(mesh)!.Value;
            var picked = Highlight.Of([], [], listed.Faces.Select(f => f + offset.Faces));
            // The face range is the checked snapshot's; a frame drawn on a later model may hold other faces there.
            if (current.Model.Meshes.Count > 1 && SheetVersions.ShiftedIdsRefusal(string.Join("', '", names), current.Version, frame.Version) is { } shifted)
            {
                return Error(shifted);
            }

            var reports = drawn.Select(MeshReport.Create).ToList();
            var unmapped = drawn.Sum(m => m.LiveFaces.Count(f => !m.Uvs!.IsMapped(f)));
            var pixels = frame.Pixels.ToDecodedImage();
            return RenderOutput.Answer("render", pixels.Pixels, pixels.Width, pixels.Height, (int)size, written,
                UvCaption((int)size, string.Join(" + ", names), labelled, picked, unmapped, reports.Sum(r => r.VertexCount), reports.Sum(r => r.FaceCount), shown, graphImage?.Output) + LayerCaption(current.Model, layerImage) + GraphBakes.Text(baked));
        }
    }

    /// <summary>render's <c>meshes</c> (T-351): 1 to 16 names, each once; null when absent or with each problem in <paramref name="problems"/>.</summary>
    private static List<string>? MeshList(JsonElement? meshes, List<string> problems)
    {
        if (Absent(meshes)) return null;
        if (meshes!.Value.ValueKind != JsonValueKind.Array)
        {
            problems.Add($"meshes: expected a list of mesh names, got {Describe(meshes.Value)}");
            return null;
        }

        var before = problems.Count;
        var names = new List<string>();
        foreach (var (entry, i) in meshes.Value.EnumerateArray().Select((e, i) => (e, i)))
        {
            if (entry.ValueKind != JsonValueKind.String) problems.Add($"meshes[{i}]: expected a string, got {Describe(entry)}");
            else if (Model.NameProblem(entry.GetString()) is { } bad) problems.Add($"meshes[{i}]: {bad}");
            else names.Add(entry.GetString()!);
        }

        if (meshes.Value.GetArrayLength() is < 1 or > UvTile.MaxMeshes) problems.Add($"meshes: 1 to {UvTile.MaxMeshes} mesh names, got {meshes.Value.GetArrayLength()}");
        problems.AddRange(names.GroupBy(n => n).Where(g => g.Count() > 1).Select(g => $"meshes: '{g.Key}' is listed {g.Count()} times; list each mesh once"));
        return problems.Count > before ? null : names;
    }

    /// <summary>Whether a graph image reads the mesh; one that cannot be read is left to its bake, which names the problem.</summary>
    private static bool ReadsMesh(MaterialGraph graph)
    {
        try
        {
            return Carve.Graphs.GraphSlotBake.Read(graph.Path).ReadsMesh;
        }
        catch (Exception e) when (GraphSlotProblem.IsCause(e))
        {
            return false;
        }
    }

    /// <summary>render's <c>image</c> as <c>{material, layer, mask, size}</c> (T-269): a layer's mask (<c>mask</c> true, the default) or the layer alone.</summary>
    private static GraphBakes.LayerView? ReadLayerImage(JsonElement image, out int? size, List<string> problems)
    {
        size = null;
        var before = problems.Count;
        foreach (var p in image.EnumerateObject().Where(p => p.Name is not ("material" or "layer" or "mask" or "size")))
            problems.Add($"image.{p.Name}: not a field of a layer image {{material, layer, mask, size}}");
        string? Text(string name) => image.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
        if (Text("material") is not { } material) problems.Add("image.material: a material's name");
        if (Text("layer") is not { } layer) problems.Add("image.layer: a layer's name");
        var mask = true;
        if (image.TryGetProperty("mask", out var m)) { if (m.ValueKind is JsonValueKind.True or JsonValueKind.False) mask = m.GetBoolean(); else problems.Add("image.mask: true or false"); }
        if (image.TryGetProperty("size", out var z))
        {
            if (z.ValueKind == JsonValueKind.Number && z.TryGetInt32(out var n) && n is >= 1 and <= 4096) size = n;
            else problems.Add("image.size: a whole number of pixels, 1 to 4096");
        }
        return problems.Count > before ? null : new GraphBakes.LayerView(Text("material")!, Text("layer")!, mask);
    }

    /// <summary>render's <c>image</c> as <c>{graph, output, size}</c> (T-165), T-160's rules for each field; null with each problem, named by <c>image</c>, in <paramref name="problems"/>.</summary>
    private static MaterialGraph? LoadGraphImage(JsonElement image, string? baseDirectory, List<string> problems)
    {
        if (DefineMaterialTool.ParseGraph("render", "image", image, baseDirectory, problems, "an image graph", "a graph image", takesParameters: false) is not { } made) return null;
        if (made.Problem() is { } shape) problems.Add($"image: {shape}");
        else return made;
        return null;
    }

    /// <summary>The <c>uvs</c> caption:<c>512x512, uvs crate, labels faces, highlight 1 face, 2 faces unmapped, 8 vertices, 6 faces</c>, the named mesh's counts.</summary>
    internal static string UvCaption(int size, string mesh, LabelSet labels, Highlight highlight, int unmapped, int vertices, int faces, MaterialTexture? image = null, string? graphOutput = null)
    {
        var parts = new List<string> { $"{size}x{size}", $"uvs {mesh}" };
        if (image is not null && graphOutput is not null) parts.Add($"image {Path.GetFileName(image.Path)} {graphOutput} {image.Width} px");
        else if (image is not null) parts.Add($"image {Path.GetFileName(image.Path)} {image.Width} x {image.Height}");
        if (labels == LabelSet.Faces) parts.Add("labels faces");
        if (!highlight.IsEmpty) parts.Add($"highlight {highlight.Counts()}");
        if (unmapped > 0) parts.Add(unmapped == 1 ? "1 face unmapped" : $"{unmapped} faces unmapped");
        parts.Add(vertices == 1 ? "1 vertex" : $"{vertices} vertices");
        parts.Add(faces == 1 ? "1 face" : $"{faces} faces");
        return string.Join(", ", parts);
    }

    /// <summary>How many times a sheet is drawn before an edit racing every try is reported.</summary>
    private const int SheetAttempts = 3;

    /// <summary>One camera of a render, as given: the whole of a single render, or an entry of <c>views</c>.</summary>
    private sealed record Tile(string? View, double[]? Direction, double Zoom, double[]? Target)
    {
        /// <summary>Taken in the mesh's own precision (float), so a target typed as the reported bound is inside (B-1).</summary>
        public Vector3? TargetVector => Target is null ? null : Vector(Target);

        public CameraSpec Camera => new(
            Direction is { } d ? Vector(d) : ViewFraming.NamedViews[View ?? "front"],
            (float)Zoom,
            TargetVector);

        /// <summary>What the tile says of itself: the name as given or <c>(x, y, z)</c>, then zoom and target as the single caption has them.</summary>
        public string Caption
        {
            get
            {
                var parts = new List<string> { Direction is null ? View ?? "front" : $"({Join(Direction)})" };
                AddZoomAndTarget(parts, Zoom, Target);
                return string.Join(", ", parts);
            }
        }
    }

    /// <summary>What is wrong with one camera's arguments, in the words of the argument; null when nothing is.</summary>
    internal static string? CameraRefusal(string? view, double[]? direction, double zoom, double[]? target)
    {
        if (view is not null && direction is not null)
        {
            return "view and direction: give one, not both.";
        }

        if (view is not null && !ViewFraming.NamedViews.ContainsKey(view))
        {
            return $"view: '{view}' is not a view; use 'front', 'back', '+x', '-x', '+y', '-y', '+z' or '-z'.";
        }

        if (direction is not null)
        {
            if (!Finite3(direction))
            {
                return "direction: must be three finite numbers [x, y, z].";
            }

            var length = Vector(direction).Length();
            if (!float.IsFinite(length) || length < 1e-20f)
            {
                return "direction: must not be zero, and must be a usable size.";
            }
        }

        if (!(zoom >= 1 && zoom <= 8))
        {
            return $"zoom: {Join([zoom])} is outside 1 to 8.";
        }

        if (target is not null && !Finite3(target))
        {
            return "target: must be three finite numbers [x, y, z].";
        }

        return null;
    }

    /// <summary>The entries of <c>views</c>; <paramref name="problem"/> is the first wrong one, by its place.</summary>
    private static List<Tile> Tiles(JsonElement views, out string? problem)
    {
        problem = null;
        if (views.ValueKind != JsonValueKind.Array)
        {
            problem = $"views: expected a list of 2 to 6 views, got {Describe(views)}";
            return [];
        }

        var count = views.GetArrayLength();
        if (count is < 2 or > 6)
        {
            problem = $"views: {count} given; a sheet takes 2 to 6.";
            return [];
        }

        var tiles = new List<Tile>();
        foreach (var entry in views.EnumerateArray())
        {
            var tile = Entry(entry, out var wrong);
            wrong ??= CameraRefusal(tile!.View, tile.Direction, tile.Zoom, tile.Target);
            if (wrong is not null)
            {
                problem = $"views: the {Ordinal(tiles.Count)} listed entry: {wrong}";
                return [];
            }

            tiles.Add(tile!);
        }

        return tiles;
    }

    private static Tile? Entry(JsonElement entry, out string? problem)
    {
        const string Shape = "expected a view name or an object with 'view' or 'direction' and optional 'zoom' and 'target'";
        problem = null;
        if (entry.ValueKind == JsonValueKind.String)
        {
            return new Tile(entry.GetString(), null, 1, null);
        }

        if (entry.ValueKind != JsonValueKind.Object)
        {
            problem = $"{Shape}, got {Describe(entry)}";
            return null;
        }

        foreach (var key in entry.EnumerateObject().Select(p => p.Name))
        {
            if (key is not ("view" or "direction" or "zoom" or "target"))
            {
                problem = $"{Shape}, got '{key}'";
                return null;
            }
        }

        JsonElement? Part(string name) => entry.TryGetProperty(name, out var part) && !Absent(part) ? part : null;
        var (view, direction, zoom, target) = (Part("view"), Part("direction"), Part("zoom"), Part("target"));
        if (view is null && direction is null)
        {
            problem = $"{Shape}, got neither 'view' nor 'direction'";
            return null;
        }

        if (view is { ValueKind: not JsonValueKind.String })
        {
            problem = $"view: expected a string, got {Describe(view.Value)}";
            return null;
        }

        if (zoom is { ValueKind: not JsonValueKind.Number })
        {
            problem = $"zoom: expected a number, got {Describe(zoom.Value)}";
            return null;
        }

        var numbers = (Direction: Numbers(direction), Target: Numbers(target));
        if (direction is not null && numbers.Direction is null)
        {
            problem = "direction: must be three finite numbers [x, y, z].";
            return null;
        }

        if (target is not null && numbers.Target is null)
        {
            problem = "target: must be three finite numbers [x, y, z].";
            return null;
        }

        return new Tile(view?.GetString(), numbers.Direction, zoom?.GetDouble() ?? 1, numbers.Target);
    }

    private static double[]? Numbers(JsonElement? value) =>
        value is { ValueKind: JsonValueKind.Array } list && list.EnumerateArray().All(x => x.ValueKind == JsonValueKind.Number)
            ? [.. list.EnumerateArray().Select(x => x.GetDouble())]
            : null;

    /// <summary>
    /// The size; <c>view front</c> for a view or <c>direction (x, y, z)</c> as given for a direction; then
    /// each thing asked for beyond the default, only where set: the projection, the mode, the labels, the
    /// highlight, zoom, target. The counts close it, so a part added here goes before them.
    /// </summary>
    internal static string Caption(RenderedFrame frame, string? view, double[]? direction, Projection projection, Look look, LabelSet labels, Highlight highlight, double zoom, double[]? target, BoneDraw? bones = null, string? weights = null, bool noUvs = false, string? part = null, int? level = null, int? lod = null)
    {
        var parts = new List<string>
        {
            $"{frame.Pixels.Width}x{frame.Pixels.Height}",
            direction is null ? $"view {view ?? "front"}" : $"direction ({Join(direction)})",
        };

        AddLookParts(parts, projection, look, labels, highlight, bones, weights, noUvs);
        AddZoomAndTarget(parts, zoom, target);
        AddPartAndLevel(parts, part, level, lod);
        return WithCounts(parts, frame, part, lod);
    }

    /// <summary>
    /// <c>3x2 tiles of 256x256</c>, columns by rows; the parts every tile shares, as the single caption has them;
    /// then <c>views</c> and each tile's own caption, so a caption cut off at a tile's edge is whole here; the counts.
    /// </summary>
    private static string SheetCaption(RenderedFrame frame, int columns, IReadOnlyList<Tile> tiles, Projection projection, Look look, LabelSet labels, Highlight highlight, BoneDraw? bones = null, string? weights = null, bool noUvs = false, string? part = null, int? level = null, int? lod = null)
    {
        var parts = new List<string> { $"{columns}x{SheetComposer.Rows(tiles.Count, columns)} tiles of {frame.Pixels.Width}x{frame.Pixels.Height}" };
        AddLookParts(parts, projection, look, labels, highlight, bones, weights, noUvs);
        parts.Add($"views {string.Join(", ", tiles.Select(t => t.Caption))}");
        AddPartAndLevel(parts, part, level, lod);
        return WithCounts(parts, frame, part, lod);
    }

    /// <summary>
    /// The comparison's caption (T-329): <c>1536x512, view front, lod 1 against lod 0, silhouette 312 of 18,420 px differ (1.69%):
    /// 280 lost, 32 gained; 608 triangles (budget 700)</c>, with the projection, bones, zoom, target and part where a single caption has them.
    /// </summary>
    private static string CompareCaption(Model model, int size, Tile camera, Projection projection, BoneDraw? bones, string? part, int lod, Silhouettes silhouettes)
    {
        var parts = new List<string> { $"{3 * size}x{size}", camera.Direction is null ? $"view {camera.View ?? "front"}" : $"direction ({Join(camera.Direction)})" };
        AddLookParts(parts, projection, Look.Shaded, LabelSet.None, Highlight.None, bones);
        AddZoomAndTarget(parts, camera.Zoom, camera.Target);
        AddPartAndLevel(parts, part, null, null);
        parts.Add($"lod {lod} against lod 0");
        parts.Add(silhouettes.Caption);
        return $"{string.Join(", ", parts)}; {LodTriangles(model, lod, part)}";
    }

    /// <summary>
    /// What an LOD draws against its budget (T-329): <c>608 triangles (budget 700)</c>, instances counted, or with a part, whose
    /// triangles are not what the budget is for, <c>96 of 608 triangles (budget 700)</c>.
    /// </summary>
    internal static string LodTriangles(Model model, int lod, string? part)
    {
        var whole = model.LodTriangles(lod);
        var drawn = part is null ? "" : FormattableString.Invariant($"{model.LodTriangles(lod, part):N0} of ");
        return drawn + FormattableString.Invariant($"{whole:N0} triangles") + (model.FindLod(lod)?.Budget is { } budget ? FormattableString.Invariant($" (budget {budget:N0})") : "");
    }

    /// <summary>Why <c>lod</c> cannot be drawn on <paramref name="model"/>, or null; LOD 0 is the live model, defined or not.</summary>
    private static string? LodRefusal(Model model, int lod) =>
        lod == 0 || model.FindLod(lod) is not null ? null
        : model.Lods.LastOrDefault() is { Number: > 0 and var last } ? $"lod: there is no LOD {lod}; the model's LODs are 0 to {last}"
        : $"lod: there is no LOD {lod}; the model has none but LOD 0, the live model (define_lod makes one)";

    /// <summary>What is drawn, when not the whole live model (T-94, T-329): <c>part Axle_F, level 0</c> or <c>part Axle_F, lod 1</c>, before the counts.</summary>
    private static void AddPartAndLevel(List<string> parts, string? part, int? level, int? lod)
    {
        if (part is not null) parts.Add($"part {part}");
        if (level is not null) parts.Add($"level {level}");
        if (lod is not null) parts.Add($"lod {lod}");
    }

    /// <summary>Why <c>part</c> cannot be drawn on <paramref name="model"/>, with <c>mesh</c> as given, or null.</summary>
    internal static string? PartRefusal(Model model, string part, string? mesh)
    {
        if (model.FindPart(part) is null)
            return model.Parts.Count == 0
                ? $"part: there is no part named '{part}'; the model has no parts yet (define_mesh or define_part makes one)"
                : $"part: there is no part named '{part}'; the parts are {model.ListPartNames()}";
        if (mesh is not null && model.FindPart(mesh) is not null && !model.SubtreeOf(part).Contains(mesh))
            return $"mesh: '{mesh}' is not drawn with part '{part}'; the parts under it are {NameList.Quoted(model.SubtreeOf(part))}";
        return null;
    }

    /// <summary>The one part in <paramref name="part"/>'s subtree with geometry of its own, or null when there are none or several.</summary>
    private static string? SoleOwner(Model model, string part) =>
        model.SubtreeOf(part).Where(n => model.FindPart(n)!.InstanceOf is null && model.Find(n) is not null).ToArray() is [var only] ? only : null;

    /// <summary>The caption's parts closed by the counts, joined.</summary>
    private static string WithCounts(List<string> parts, RenderedFrame frame, string? part, int? lod)
    {
        parts.Add($"{frame.Vertices} vertices");
        parts.Add($"{frame.Faces} faces");
        // Counted on the model the frame drew, which an edit may have made newer than the call's.
        if (lod is { } cut) parts.Add(LodTriangles(frame.Model!, cut, part));
        return string.Join(", ", parts);
    }

    private static void AddLookParts(List<string> parts, Projection projection, Look look, LabelSet labels, Highlight highlight, BoneDraw? bones = null, string? weights = null, bool noUvs = false)
    {
        if (projection == Projection.Orthographic)
        {
            parts.Add("orthographic");
        }

        if (look == Look.Weights)
        {
            parts.Add($"weights {weights}");
        }
        else if (look != Look.Shaded)
        {
            parts.Add(look switch { Look.Wireframe => "wireframe", Look.Checker => "checker", _ => "normals" });
            if (look == Look.Checker && noUvs) parts.Add("no face has UVs");
        }

        if (labels != LabelSet.None)
        {
            parts.Add($"labels {labels.ToString().ToLowerInvariant()}");
        }

        if (!highlight.IsEmpty)
        {
            parts.Add($"highlight {highlight.Counts()}");
        }

        if (bones is not null)
        {
            parts.Add(bones.Labels ? "bones, bone labels" : "bones");
        }
    }

    internal static void AddZoomAndTarget(List<string> parts, double zoom, double[]? target)
    {
        if (zoom != 1)
        {
            parts.Add($"zoom {Join([zoom])}");
        }

        if (target is not null)
        {
            parts.Add($"target ({Join(target)})");
        }
    }

    /// <summary>The lists of a <c>highlight</c> as given, so that an error can name an entry by its place; empty when absent.</summary>
    private static (List<int> Vertices, List<(int A, int B)> Edges, List<int> Faces) HighlightLists(JsonElement? highlight, List<string> errors)
    {
        if (Absent(highlight))
        {
            return ([], [], []);
        }

        var value = highlight!.Value;
        if (value.ValueKind != JsonValueKind.Object)
        {
            errors.Add($"highlight: expected an object with any of vertices, edges and faces, got {Describe(value)}");
            return ([], [], []);
        }

        JsonElement? Part(string name) => value.TryGetProperty(name, out var part) ? part : null;
        return (Ids("highlight.vertices", Part("vertices"), errors) ?? [], Pairs("highlight.edges", Part("edges"), errors) ?? [], Ids("highlight.faces", Part("faces"), errors) ?? []);
    }

    private static bool Finite3(double[] v) => v.Length == 3 && v.All(double.IsFinite);

    /// <summary>Three numbers as given, narrowed to the mesh's own precision.</summary>
    internal static Vector3 Vector(double[] v) => new((float)v[0], (float)v[1], (float)v[2]);

    internal static string Join(IEnumerable<double> v) =>
        string.Join(", ", v.Select(x => x.ToString("G", CultureInfo.InvariantCulture)));

    // Interim until engine need 2: the engine encodes a PNG only into a file (WritePngAsync), so this
    // calls an encoder library directly, on the bytes that method would write.
    internal static byte[] EncodePng(byte[] pixels, int width, int height)
    {
        using var png = new MemoryStream();
        new ImageWriter().WritePng(pixels, width, height, ColorComponents.RedGreenBlueAlpha, png);
        return png.ToArray();
    }
}

/// <summary>T-94: render's part paragraph, public for the tools/list guard (RenderTool itself is internal).</summary>
public static class RenderPartTexts
{
    public const string Image = RenderTool.ImageLookText, ImageArgument = RenderTool.ImageArgumentText;

    public const string Parts = RenderTool.PartsText;
}
