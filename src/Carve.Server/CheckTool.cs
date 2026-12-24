using System.Text.Json;
using System.Text.Json.Nodes;
using Carve.Core;
using Carve.Graphs;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using static Carve.Server.MeshToolSupport;

namespace Carve.Server;

public sealed class CheckTool(ModelStore store)
{
    public const string Text =
        "Checks the current mesh's health: what is wrong by element id, what it measures, and what a game will make of it. Call it before you export or call a model done. "
        + "Takes the optional argument mesh (the name of the mesh to check, which may be left out while the model has one mesh), the optional targets and verbosity; any other argument is a tool error. It changes nothing: the mesh, its ids and undo are as they were. With no mesh yet it is a tool error saying to call define_mesh or open. "
        + "Returns JSON {ok, problems:[{check, element, message}], warnings:[\"element: message\"], notes:[], stats:{...}}, the stats as the example shows. "
        + "ok is true when there are no problems and no warnings; notes never make it false. "
        + "A model with relationships (relate) gets a warning for each broken one, after the rest: \"relation cab-seat: Cab is 0.05 m above Chassis along -y\". "
        + "A model with LODs or a collision level (define_lod, set_collision) gets warnings after those: an LOD over its budget, a cut naming a part the model lacks, a collision part that is not convex, has every face wound inward (inside out), has more than 256 points or spans no volume (never a refusal). "
        + """Problems, each with its fix: inside-out (a closed shell wound the wrong way round, so a game culls it and it is invisible: reverse every face loop of that shell and call define_mesh again), interior-outward (on a mesh marked interior, a closed shell wound outward, so from inside a game culls it: reverse every face loop of that shell and call define_mesh again), coincident-vertices (two vertices at exactly the same position, so they z-fight: call define_mesh again with one vertex), duplicate-face (two faces with the same vertices, which z-fight: call define_mesh again without the extra face). With morph targets it is also checked at weight 1 against the rest mesh: target-flips-face, target-collapses-face, target-opens-mesh. """
        + "The optional targets, an object of target name to weight 0 to 1 as render takes, checks the mesh morphed to those weights. "
        + "Warnings are the ones define_mesh and the edits report, plus the UV and material ones, the model's and the graph materials'. "
        + "To remove a vertex or a face, call delete, which keeps every id. "
        + "Notes: size in metres (1 unit = 1 m, in single precision as get_mesh's bounds, so 0.2 may read 0.19999999), the base (a prop stands on y = 0), the origin, more than one shell. "
        + "Worked example on define_mesh's unit cube:\n"
        + ExampleMarker + "{}\n"
        + """Output: {"ok":true,"problems":[],"warnings":[],"notes":["size 1 x 1 x 1 m","base at y = 0","origin inside the bounds"],"stats":{"vertices":8,"faces":6,"edges":12,"triangles":12,"shells":1,"closed":true,"bounds":{"min":[0,0,0],"max":[1,1,1]},"size":[1,1,1],"area":6,"volume":1}}""" + "\n"
        + """More: help {"tool":"check"} gives the thresholds, the target and UV rules, every warning in full, the notes and the stats; help {"topic":"warnings"} gives every warning, its fix and how warnings are grouped.""";

    /// <summary>What left the description (T-207), in the same words: <c>help {"tool":"check"}</c> gives it.</summary>
    public const string Reference =
        "Takes the optional argument mesh, the name of the mesh to check, which may be left out while the model has one mesh, the optional targets and verbosity; any other argument is a tool error. It changes nothing: the mesh, its ids and undo are as they were. With no mesh yet it is a tool error saying to call define_mesh or open. "
        + "Returns JSON {ok, problems:[{check, element, message}], warnings:[\"element: message\"], notes:[], stats:{vertices, faces, edges, triangles, shells, closed, bounds:{min,max}, size:[x,y,z], area, volume, uvs:{mapped, unmapped}}}; at verbosity silent only {\"ok\":true} or {\"ok\":false}, check's own ok, and at full every warning one per line. "
        + "A shell is a set of faces joined by shared edges; shells[k] counts from the shell with the lowest face id. "
        + "Problems, with what each means for a game and the fix. "
        + "inside-out: a closed shell wound the wrong way round, so a game culls its faces and it is invisible. It is reported when the shell's signed volume is below -1e-6 times the cube of its bounds' diagonal, so a flat two-sided sheet, whose volume is rounding noise of either sign, is not. Reverse every face loop of that shell and call define_mesh again. "
        + "interior-outward: on a mesh marked interior (define_mesh interior: true), a closed shell whose signed volume is above +1e-6 times the cube of its bounds' diagonal: it is wound outward, so from inside a game culls it and sees nothing; reverse every face loop of that shell and call define_mesh again. A shell wound inward is not inside-out on an interior mesh, and its volume stat stays negative; on a mesh that is not interior nothing changes. "
        + "coincident-vertices: two vertices at exactly the same position, compared as floats with no tolerance, so -0 and 0 are the same, as in select; the surfaces look joined but are not, so they z-fight and waste vertices; call define_mesh again with one vertex and every face using it. "
        + "duplicate-face: two faces with the same vertices in any order; they z-fight and waste triangles, and the doubled edges also show among the warnings below; call define_mesh again without the extra face. "
        + "A mesh with morph targets (define_target) is also checked at each target's weight 1 against the rest mesh, one problem for each target and rule that finds anything, naming the target as targets['Pinch'] and the first 10 ids, then a count: "
        + "target-flips-face: a face whose normal at weight 1 has a negative dot product with its rest normal, so it points the other way in the game; "
        + "target-collapses-face: a face with no area at weight 1 (below 1e-9 times the square of its bounds' diagonal) that has some at rest; "
        + "target-opens-mesh: two vertices at exactly the same position at rest, which coincident-vertices names, that are apart at weight 1, so the surface cracks. "
        + "The optional targets, an object of target name to weight 0 to 1 as render takes (a name no mesh has, or a weight outside 0 to 1, is a tool error), checks the mesh morphed to those weights: its stats and every other check are of that shape, while the target rules above still compare weight 1 with the rest mesh. "
        + "Warnings, the same ones define_mesh and the edits report, then the UV and material ones only check gives; a kind past 3 is one line: count, worst, 3 ids, select query. "
        + "\"edge belongs to only one face\": an open edge, a hole; collision built from the mesh breaks later. "
        + "\"edge is shared by N faces\": a non-manifold edge, which breaks collision the same way; call define_mesh again without the extra face. "
        + "\"two faces cross this edge in the same direction\": inconsistent winding, so a face points the wrong way and is culled; reverse that face's loop and call define_mesh again. An edge with this warning and a non-manifold one usually means a duplicate face, not a flipped one. "
        + "\"face is not planar\": a lifted corner, so the face folds along a diagonal the game chooses; move the vertex back onto the plane with move. On a smooth mesh (set_shading) it is a note, never a warning, so ok can be true. "
        + "\"no face uses this vertex\": a stray that a game loads for nothing; call define_mesh again without it. "
        + "UV warnings, only for a mesh that has UVs on some face (a mesh with none gets none, and no uvs in stats; uvs counts the faces with and without UVs), each by face id. "
        + "\"no UVs, so the face samples the texture's corner\": the face is unmapped; project_uvs or unwrap it, or set_uvs it. "
        + "\"material 'wood' has a texture but the face has no UVs, so it samples the texture's corner\": the face's material has a texture and the face is unmapped, so the texture is not laid out on it; this one warning replaces the one above for that face, and it is given even in a mesh with no UVs at all (which otherwise gets none). Give the faces UVs with project_uvs, unwrap or set_uvs. "
        + "\"UVs flipped, so the texture is mirrored on the face\": its UVs wind clockwise on screen (u right, v down), the shoelace sum over (u, v) is positive; set_uvs to turn it, or project_uvs it again. "
        + "\"UVs of zero area, so the face is one smeared texel\": its UV area is below 1e-9 times the square of its UV bounds' diagonal, as a zero-area face in space is; project_uvs or unwrap it, or set_uvs corners that span an area. A smeared face is not also called flipped. "
        + "\"UVs overlap faces[m], so the two faces show the same texels\": two faces' UV triangles share more than 1e-6 of UV area (about a fifteenth of a texel of the 256 checker), so painting one paints the other. Each pair is listed once, under the lower id; sharing an edge is not an overlap. A pair is not warned of when both faces have a material and the two materials differ, even when the two materials use the same PNG and so show the same texels; the same material, or a face with a colour only or nothing, is warned of as before. Mirrored halves sharing a texture area are deliberate and still warned of, so read the pair before moving anything; otherwise unwrap, which separates islands, or put a seam where islands collide and unwrap again. A mesh marked tiling (wall, prism and sweep mark theirs: metre UVs that repeat a texture) is not checked for overlap; unwrap clears the mark. "
        + "Material warning, by material (materials['wood']): \"occlusion is 0.5 but the material has no occlusion_texture, so it has no effect (glTF scales only the map)\": a material the mesh uses has an occlusion strength other than 1 and no occlusion map, and glTF scales only the map, so render and export ignore it; give an occlusion_texture with define_material or leave occlusion at 1. "
        + "Graph material warnings, by material (materials['iron'].base_colour_texture): each graph slot of a material the mesh uses that cannot be baked as the model is now, in the words render gives: a graph file that is missing (the .texgraph files in its folder are listed), a fault in the graph (every one, naming its node), an output the graph lacks or the slot cannot take; and for a graph that reads the mesh, no UVs, UVs that overlap, a mesh_mask naming a group or material the mesh lacks, and \"faces[2, 3] of 'barrel' are unmapped, so 'iron' bakes nothing onto them\". Fix the graph file or define_material again, or give the mesh UVs (unwrap, project_uvs, set_uvs) that do not overlap. check casts no rays and evaluates no graph, so it is quick. "
        + PartTexts.Check
        + "LOD and collision warnings, after the relationship ones: \"lods[1]: 412 triangles against a budget of 300, 112 over\" (LOD triangles count instances); \"lods[1].cuts[0].part: no part named 'Cab', so the cut covers nothing\" (a part deleted after the cut was defined); and for each part of the collision mesh \"collision['Cab']: not convex\" (a point lies in front of one of its faces' planes by more than 1e-4 of the part's bounding-box diagonal, PolygonMesh.PlanarityTolerance, and the same holds with the faces reversed; a part wound wholly inward is not that, it gets \"collision['Cab']: every face is wound inward (inside out); its hull is the part all the same, but the level draws inside out wherever it is shown\"), \"N points, over the hull limit of 256\", and \"N points that span no volume\" (under 4 distinct points, or all within that tolerance of one plane), which Empyrean cannot make a hull of; also \"collision: no part has a kept level at or below L\". "
        + "To remove a vertex or a face, call delete, which keeps every id and leaves the slot empty; define_mesh with the lists you want also removes, but the ids after it close up. "
        + "Notes. 1 unit = 1 m, so size is the model's size in metres. A prop stands on y = 0, so the base note says where this one stands. The origin is where a game places the model, so it belongs inside the bounds (on them counts). More than one shell is noted because a model is usually one, though a detached part may be meant. "
        + "A graph slot's text node that has no glyph for a character, or whose glyph is wider than its box, is a note too, never a warning, so ok stays true: \"materials['keys'].base_colour_texture: legend.texgraph: nodes['label'].params['text']: ...\"; a layer's graph channel or breakup is worded materials['keys'].layers['paint'].base_colour: .... "
        + "Stats. bounds and size are of the vertices faces use, closed is true when every edge has exactly two faces, triangles are what a game draws, area is the sum of the face areas in square metres, and volume is in cubic metres: the sum of the shells' signed volumes, null unless every shell is closed and consistently wound, and an inside-out shell's counts as negative. ";

    public static McpServerTool Create() => MeshToolSupport.Create<CheckTool>("check", Text, WithVerbosity(WithMesh(new JsonObject
    {
        ["type"] = "object",
        ["properties"] = new JsonObject { ["targets"] = TargetWeightsArgument.Schema() },
    })));

    /// <summary>The warnings of the graph materials <paramref name="target"/> uses (T-166): what stops each slot baking, then what stops it on this mesh. No ray is cast and no graph evaluated.</summary>
    private static IEnumerable<string> GraphMaterialWarnings(Model model, PolygonMesh target)
    {
        var name = model.Meshes.FirstOrDefault(n => ReferenceEquals(n.Mesh, target))?.Name;
        foreach (var m in Model.MaterialsUsedBy(target).Select(model.FindMaterial).OfType<Material>().Where(GraphBakes.Bakes))
            foreach (var w in GraphSlotProblem.Slots(m).Concat(name is null ? [] : GraphSlotProblem.OnMesh(model, m, name)).Concat(LayerWarnings(model, m, name)))
                yield return w;
    }

    /// <summary>The graph notes (T-388) of the graph materials <paramref name="target"/> uses, each naming its material (RV-194): they are check's notes, and never make <c>ok</c> false.</summary>
    private static IEnumerable<string> GraphMaterialNotes(Model model, PolygonMesh target) =>
        Model.MaterialsUsedBy(target).Select(model.FindMaterial).OfType<Material>().Where(GraphBakes.Bakes)
            .SelectMany(m => GraphSlotProblem.Notes(m).Select(n => $"materials['{m.Name}'].{n}"));

    /// <summary>
    /// What stops <paramref name="m"/>'s layer stack flattening (T-268), as a graph slot's are warned of: each layer's graph that
    /// cannot be read as its channel, a base PNG a layer touches that cannot be decoded (RV-165), and on <paramref name="mesh"/> a mask's group or material it lacks and a UV layout refused at the flatten size.
    /// </summary>
    private static IEnumerable<string> LayerWarnings(Model model, Material m, string? mesh)
    {
        if (m.Layers.Count == 0) yield break;
        foreach (var (slot, problem) in LayerFlatten.PngProblems(m))
            yield return $"materials['{m.Name}'].{slot}: {problem}, so render and export refuse '{m.Name}' once a layer touches it; define the material again with a PNG that can be read";
        var source = mesh is null ? null : new MeshBakeSource(model, mesh);
        foreach (var layer in m.Layers)
        {
            var at = $"materials['{m.Name}'].layers['{layer.Name}']";
            foreach (var (field, graph, slot) in layer.Channels.Where(c => c.Channel?.Graph is not null).Select(c => (c.Field, c.Channel!.Graph!, LayerFlatten.GraphSlotOfChannel(c.Field)))
                         .Concat(layer.Mask.Breakup is { } b ? [("mask.breakup", b, GraphSlotBake.Occlusion)] : []))
            {
                string? problem = null;
                try { GraphSlotBake.Validate(graph, slot); }
                catch (Exception e) when (GraphSlotProblem.IsCause(e)) { problem = $"{at}.{field}: {GraphSlotProblem.Cause(e)}"; }
                if (problem is not null) yield return problem;
            }
            if (source is null) continue;
            if (layer.Mask.Group is { } g && !source.Groups.Contains(g))
                yield return $"{at}.mask.group: mesh '{mesh}' has no group '{g}', so render and export refuse '{m.Name}' on it; define_group it";
            if (layer.Mask.Material is { } worn && !source.Materials.Contains(worn))
                yield return $"{at}.mask.material: mesh '{mesh}' has no face wearing '{worn}', so render and export refuse '{m.Name}' on it";
        }
        if (source is null) yield break;
        string? layout = null;
        try { source.Layout(LayerFlatten.SizeOf(m)); }
        catch (MeshMapsException e) { layout = $"materials['{m.Name}'].layers: {GraphSlotProblem.Cause(e)}; render and export refuse '{m.Name}' on it until the UVs are right"; }
        if (layout is not null) yield return layout;
    }

    public CallToolResult Run(RequestContext<CallToolRequestParams> context, JsonElement? mesh = null, JsonElement? targets = null, JsonElement? verbosity = null)
    {
        var errors = UnknownArguments("check", context, "mesh", "targets", "verbosity");
        var level = ReadVerbosity(verbosity, errors);
        var name = MeshName(mesh, errors);
        // One snapshot for the whole call: the mesh, its materials and the envelopes all come from the same model (RV-71).
        var model = store.Current.Model;
        var weights = TargetWeightsArgument.Read(targets, model, errors);
        if (errors.Count > 0) return Failed("check", errors);
        if (Target(model, "check", name, out var error) is not { } target) return error!;

        // The mesh is checked at the weights given; its targets are checked at weight 1 against the mesh at rest either way.
        // T-402: the UV checks see the UVs drawn, each atlas entry's faces mapped onto its cell.
        var health = MeshHealth.Create(AtlasEntries.Shown(weights is null ? target : target.Morphed(weights.ByName), model), model.Materials, target,
            model.Meshes.Any(n => n.Interior && ReferenceEquals(n.Mesh, target)),
            model.Meshes.Any(n => n.Tiling && ReferenceEquals(n.Mesh, target)));
        var stats = health.Stats;
        // In this order; uvs is left out for a mesh with none, so its output is what it always was.
        var shown = new Dictionary<string, object?>
        {
            ["vertices"] = stats.Vertices,
            ["faces"] = stats.Faces,
            ["edges"] = stats.Edges,
            ["triangles"] = stats.Triangles,
            ["shells"] = stats.Shells,
            ["closed"] = stats.Closed,
            ["bounds"] = new { min = Array(stats.BoundsMin), max = Array(stats.BoundsMax) },
            ["size"] = Array(stats.Size),
            ["area"] = stats.Area,
            ["volume"] = stats.Volume,
        };
        var envelope = model.EnvelopeWarnings().Select(w => w.Message).Concat(GraphMaterialWarnings(model, target))
            .Concat(AtlasEntries.Warnings(model, model.Meshes.FirstOrDefault(n => ReferenceEquals(n.Mesh, target))?.Name)).Concat(RelationsReport.Warnings(model)).Concat(LodReport.Warnings(model)).ToArray(); // T-339: each broken relationship, after the envelopes; T-328: then the LODs and the collision mesh
        if (stats.Uvs is { } uvs) shown["uvs"] = new { mapped = uvs.Mapped, unmapped = uvs.Unmapped };
        var ok = health.Ok && envelope.Length == 0;
        // Silent answers check's own ok, not true: true over a broken mesh would mislead (M-23's ruling 3).
        if (level == Verbosity.Silent) return Ok(new { ok });
        return Ok(new
        {
            ok,
            problems = health.Problems.Select(p => new { check = p.Check, element = p.Element, message = p.Message }).ToArray(),
            // The model's envelope warnings (T-91) come after the mesh's own; a model with no envelopes has none, so its output is as before.
            warnings = WarningLines(health.Warnings, level).Concat(envelope).ToArray(),
            notes = health.Notes.Concat(GraphMaterialNotes(model, target)).ToArray(),
            stats = shown,
        });
    }
}
