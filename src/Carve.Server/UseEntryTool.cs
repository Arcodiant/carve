using System.Text.Json;
using System.Text.Json.Nodes;
using Carve.Core;
using Carve.Graphs;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using static Carve.Server.MeshToolSupport;

namespace Carve.Server;

/// <summary>
/// use_entry (M-49, T-402): points faces of a mesh at an entry of their material's atlas by name. The name is stored
/// (<see cref="FaceStyle.Entries"/>, Carve file version 18) and resolved when drawn (<see cref="AtlasEntries"/>), so a
/// re-packed atlas re-points every face.
/// </summary>
public sealed class UseEntryTool(ModelStore store)
{
    public const string Text =
        "Points faces of a mesh, or a part, at an entry of their material's atlas, by name: use_entry(entry, and one of faces, group or part). "
        + "An atlas is a graph output fed by patina's atlas node, packing many named entries (a keycap legend each, say) into one texture; the faces' material must have a graph slot fed by one, set with define_material and set_material first. "
        + "When the mesh is drawn (render, check's UV checks) and exported, the UV box of all its faces that carry one entry is mapped onto that entry's cell, with no rotation and no mirror; every other face keeps its UVs, so the plastic around a label is untouched. "
        + "The stored UVs never change and get_mesh reports them; the entry is kept by name and looked up when drawn, so editing the atlas re-points every face. entry null clears the faces' entries. "
        + "part names an instance (or a source part), not faces: every atlas face of its source mesh shows the entry on that part alone, over any stored on the faces, so instances of one keycap carry different legends; each exports as its own glTF mesh. "
        + "Faces keep their entry through edits as they keep their material, and through undo, save and open. "
        + "Returns JSON {mesh, entry, faces:[ids], atlas:{graph, output}, cell:[u0, v0, u1, v1]} (v down, as UVs are); for null, {mesh, entry:null, faces}; for a part {part, entry, mesh (its source), faces, atlas, cell}. "
        + "Errors, each a tool error that changes nothing: an entry the atlas lacks (up to five nearest names listed), a face with no UVs, a face whose material has no slot fed by an atlas (the material named), a material whose atlas-fed slots disagree, faces of materials with different atlases, faces whose UVs have no width or no height, a face id the mesh lacks, an unknown group or mesh, both or neither of faces and group; for a part, an unknown or empty part, a source mesh with no atlas face, part with mesh, faces or group, and a fractional uv_offset on the part (whole units are fine). "
        + "check and open warn, never refuse, when a stored entry (or a part's) has since left its atlas; those faces draw with their own UVs. "
        + "Worked example: samples/key-top.carve's top group, projected planar from above, wearing a material whose base_colour_texture is samples/graphs/keycaps.texgraph's base_colour at 2048, shows the A legend:\n"
        + ExampleMarker + """{"entry":"A","group":"top"}""" + "\n"
        + """More: help {"tool":"use_entry"} gives the remap's numbers, the face-edit rules, the file form and every message's wording.""";

    public const string Reference =
        "use_entry's remap: for each entry on a mesh, the box [u0, v0, u1, v1] of the stored UVs of every face of that mesh carrying the entry is mapped onto the entry's cell [c0, c1, c2, c3], u' = c0 + (u - u0) * (c2 - c0) / (u1 - u0) and v' = c1 + (v - v0) * (c3 - c1) / (v1 - v0): no rotation, no mirror, both frames u right and v down, so a legend upright in the atlas is upright where the UVs put the image's top. "
        + "The cell is the atlas layout's (patina's atlas node, at its own size) scaled to the slot's size, the same in UV at every size; a size that makes a cell or its padding fractional is refused, naming the smallest size allowed. "
        + "Faces carrying one entry share one box, so a dished, tessellated key top keeps its shape inside the cell. The faces' material decides the atlas: each slot of the material that an atlas node feeds must agree (one graph, one atlas node). "
        + "Parts: Part.entry is kept by name after uv_offset in the part record (version 18), written only when set, and get_parts gives entry on a part that has one. A part's entry overrides every atlas face of its source mesh's own entries, in one box per entry (the faces of one source share one remap); a source part with an entry and its instances with the same entry share one glTF mesh, an instance with another own its own, and instances with none share the source's. define_part refuses a fractional uv_offset on a part with an entry. Warning: \"part '<p>': faces[ids] of mesh '<m>' show entry '<e>', which ...\". "
        + "Edits: a face's entry is carried as its material is: a split face's pieces keep it, a new face takes the entry the faces it is made from agree on and none where they differ, and a deleted face's goes. "
        + "File: Carve file version 18 keeps a mesh's (or a kept level's) face_entries after face_masks, {\"<entry>\": [face ids]}, entries in ordinal order and ids ascending, written only when some face has an entry; a file without entries is written as before. "
        + "get_mesh lists face_entries (entry to face ids) only when the mesh has some, with the stored UVs. "
        + "Warnings: check and open add \"mesh '<m>': faces[ids] show entry '<e>', which their material's atlas no longer holds; they draw with their own UVs until use_entry points them at an entry it has\" (check among its warnings, open in material_warnings). "
        + "Errors: \"entry: '<e>' is not an entry of <graph>'s atlas '<node>'; the nearest are ...\" (five at most, by edit distance, then atlas order); \"faces[ids]: no UVs; unwrap or project_uvs first\"; \"faces[ids]: no material ...\"; \"material '<m>' has no graph slot fed by an atlas node ...\"; \"material '<m>': its atlas-fed slots disagree ...\"; \"faces: their materials' atlases differ ...\"; \"faces: their UVs have no width\" (or height).";

    public static McpServerTool Create() => MeshToolSupport.Create<UseEntryTool>("use_entry", Text, WithVerbosity(WithMesh(new JsonObject
    {
        ["type"] = "object",
        ["properties"] = new JsonObject
        {
            ["entry"] = new JsonObject { ["description"] = "The name of an entry of the faces' material's atlas, or null to clear.", ["type"] = new JsonArray("string", "null") },
            ["part"] = new JsonObject { ["description"] = "A part name (an instance, or the source itself): every atlas face of its source mesh shows the entry, on this part alone. Give this alone, without mesh, faces or group.", ["type"] = "string" },
            ["faces"] = FaceArguments.FacesSchema("Face ids to point at the entry. Give this or group, not both."),
            ["group"] = new JsonObject { ["description"] = "A group name from define_group. Give this or faces, not both.", ["type"] = "string" },
        },
        ["required"] = new JsonArray("entry"),
    })));

    public CallToolResult Run(RequestContext<CallToolRequestParams> context,
        JsonElement? entry = null, JsonElement? faces = null, JsonElement? group = null, JsonElement? mesh = null, JsonElement? part = null, JsonElement? verbosity = null)
    {
        var errors = UnknownArguments("use_entry", context, "entry", "faces", "group", "mesh", "part", "verbosity");
        var level = ReadVerbosity(verbosity, errors);
        var meshName = MeshName(mesh, errors);
        string? name = null;
        if (entry is not { } e) errors.Add("entry: give an entry name, or null to clear");
        else if (e.ValueKind == JsonValueKind.String) name = e.GetString() is { Length: > 0 } s ? s : null;
        else if (e.ValueKind != JsonValueKind.Null) errors.Add("entry: give an entry name, or null to clear");
        if (entry is { ValueKind: JsonValueKind.String } && name is null) errors.Add("entry: the name is empty; give an entry name, or null to clear");
        var f = Ids("faces", faces, errors);
        var groupName = OptionalString("group", group, errors);
        var partName = OptionalString("part", part, errors);
        if (partName is not null && (f is not null || groupName is not null || meshName is not null))
            errors.Add("part: give part alone; mesh, faces and group name faces of a mesh, and part names a whole part");
        else if (partName is not null) { }
        else if (f is not null && groupName is not null) errors.Add("faces, group: give faces or group, not both");
        else if (f is null && groupName is null && errors.Count == 0) errors.Add("faces, group: give one of faces or group");
        else if (f is { Count: 0 }) errors.Add("faces: nothing to point at an entry: list at least one face");
        if (errors.Count > 0) return Failed("use_entry", errors);

        if (partName is not null) return RunPart(partName, name, level);
        IReadOnlyList<int>? given = null;
        MaterialAtlas? atlas = null;
        var snapshot = store.Restyle("use_entry", meshName, (model, m) =>
        {
            var problems = new List<string>();
            var style = m.Style ?? FaceStyle.None;
            IReadOnlyList<int>? ids = f;
            if (groupName is not null)
            {
                ids = style.FacesOf(groupName);
                if (ids is null) problems.Add(NoGroup(style, groupName));
            }
            else FaceArguments.CheckIds(m, ids!, problems);
            if (problems.Count > 0) return (null, problems);
            given = ids!.Distinct().Order().ToArray();
            if (name is null) return (style.WithEntry(given, null), problems);
            atlas = Atlas(model, m, given, name, problems);
            return (problems.Count > 0 ? null : style.WithEntry(given, name), problems);
        }, out var refused, out var problem);
        if (problem is not null) return Failed("use_entry", [problem]);
        if (refused.Count > 0) return Failed("use_entry", refused);
        if (snapshot is null) return Error("use_entry: " + NoMesh);

        var shown = snapshot.Model.Target(meshName, out _)!.Name;
        return Quiet(atlas is null
            ? Ok(new { mesh = shown, entry = (string?)null, faces = given })
            : Ok(new { mesh = shown, entry = name, faces = given, atlas = new { graph = atlas.Graph, output = atlas.Output }, cell = atlas.Layout.Find(name!)!.Uv }), level);
    }

    /// <summary>use_entry on a part (T-403): its source mesh's atlas faces show <paramref name="name"/>, on this part alone.</summary>
    private CallToolResult RunPart(string partName, string? name, Verbosity level)
    {
        var problems = new List<string>();
        MaterialAtlas? atlas = null;
        IReadOnlyList<int> faces = [];
        string sourceName = "";
        var snapshot = store.Change("use_entry", model =>
        {
            if (model.FindPart(partName) is not { } part)
            {
                problems.Add($"part: no part named '{partName}'; the parts are {model.ListPartNames()}");
                return (null, "refused");
            }
            if (name is null) return (model.WithPart(part with { Entry = null }), null);
            sourceName = part.InstanceOf ?? part.Name;
            if (model.Find(sourceName) is not { } mesh)
            {
                problems.Add($"part: '{partName}' is an empty part with no geometry, so it has no atlas faces to point at an entry");
                return (null, "refused");
            }
            var style = mesh.Style ?? FaceStyle.None;
            var atlased = new List<int>();
            foreach (var material in style.Materials.Values.Distinct().Order(StringComparer.Ordinal))
            {
                var (found, fault) = model.FindMaterial(material) is { } defined ? MaterialAtlas.Of(defined) : (null, null);
                if (fault is not null) problems.Add(fault);
                else if (found is not null) atlased.AddRange(style.Materials.Where(p => p.Value == material).Select(p => p.Key));
            }
            if (problems.Count == 0 && atlased.Count == 0)
                problems.Add($"part: '{partName}' shows mesh '{sourceName}', which has no face whose material has a graph slot fed by an atlas node; set_material one first");
            if (problems.Count > 0) return (null, "refused");
            faces = [.. atlased.Order()];
            atlas = Atlas(model, mesh, faces, name, problems);
            if (problems.Count > 0) return (null, "refused");
            var next = model.WithPart(part with { Entry = name }, out var problem);
            if (next is null) problems.Add(problem!);
            return (next, problem is null ? null : "refused");
        }, out var refusal);
        if (snapshot is null) return Failed("use_entry", problems.Count > 0 ? problems : [refusal!]);
        return Quiet(atlas is null
            ? Ok(new { part = partName, entry = (string?)null })
            : Ok(new { part = partName, entry = name, mesh = sourceName, faces, atlas = new { graph = atlas.Graph, output = atlas.Output }, cell = atlas.Layout.Find(name!)!.Uv }), level);
    }

    /// <summary>The one atlas <paramref name="faces"/> point into, with every refusal the spec names added to <paramref name="problems"/>.</summary>
    private static MaterialAtlas? Atlas(Model model, PolygonMesh mesh, IReadOnlyList<int> faces, string entry, List<string> problems)
    {
        var bare = faces.Where(i => mesh.Uvs?.Of(i) is null).ToArray();
        if (bare.Length > 0) problems.Add($"faces[{string.Join(", ", bare)}]: no UVs; unwrap or project_uvs first");
        var style = mesh.Style ?? FaceStyle.None;
        var unmade = faces.Where(i => !style.Materials.ContainsKey(i)).ToArray();
        if (unmade.Length > 0) problems.Add($"faces[{string.Join(", ", unmade)}]: no material; give them one with an atlas-fed graph slot by set_material first");
        MaterialAtlas? found = null;
        foreach (var material in faces.Where(style.Materials.ContainsKey).Select(i => style.Materials[i]).Distinct().Order(StringComparer.Ordinal))
        {
            var (atlas, fault) = model.FindMaterial(material) is { } defined ? MaterialAtlas.Of(defined) : (null, null);
            if (fault is not null) { problems.Add(fault); continue; }
            if (atlas is null) { problems.Add($"material '{material}' has no graph slot fed by an atlas node; point its slot at a graph output an atlas node feeds"); continue; }
            if (found is null) found = atlas;
            else if (found.Graph != atlas.Graph || found.Node != atlas.Node || !SameLayout(found, atlas))
                problems.Add($"faces: their materials' atlases differ ({Path.GetFileName(found.Graph)} node '{found.Node}' and {Path.GetFileName(atlas.Graph)} node '{atlas.Node}'); point faces of one atlas at a time");
        }
        if (problems.Count > 0 || found is null) return null;
        if (found.Layout.Find(entry) is null)
        {
            problems.Add($"entry: '{entry}' is not an entry of {Path.GetFileName(found.Graph)}'s atlas '{found.Node}'; the nearest are {string.Join(", ", Nearest(found.Layout.Entries.Select(x => x.Name), entry).Select(n => $"'{n}'"))}");
            return null;
        }
        // The faces that would carry the entry: those already carrying it and these.
        var all = style.Entries.Where(p => p.Value == entry).Select(p => p.Key).Concat(faces).Distinct();
        if (FaceEntries.Box(mesh.Uvs!, all) is { } box && (box.U1 <= box.U0 || box.V1 <= box.V0))
            problems.Add($"faces: their UVs have no {(box.U1 <= box.U0 ? "width" : "height")}, so there is no box to map onto the entry's cell; give them UVs with area first");
        return problems.Count > 0 ? null : found;
    }

    private static bool SameLayout(MaterialAtlas a, MaterialAtlas b) =>
        a.Layout.Entries.Select(x => (x.Name, string.Join(",", x.Uv))).SequenceEqual(b.Layout.Entries.Select(x => (x.Name, string.Join(",", x.Uv))));

    /// <summary>Up to five names nearest <paramref name="name"/> by ordinal edit distance, ties in atlas order.</summary>
    internal static IEnumerable<string> Nearest(IEnumerable<string> names, string name) =>
        names.Select((n, i) => (n, i, d: Distance(n, name))).OrderBy(x => x.d).ThenBy(x => x.i).Take(5).Select(x => x.n);

    private static int Distance(string a, string b)
    {
        var row = Enumerable.Range(0, b.Length + 1).ToArray();
        for (var i = 1; i <= a.Length; i++)
        {
            var diagonal = row[0];
            row[0] = i;
            for (var j = 1; j <= b.Length; j++)
            {
                var up = row[j];
                row[j] = Math.Min(Math.Min(row[j] + 1, row[j - 1] + 1), diagonal + (a[i - 1] == b[j - 1] ? 0 : 1));
                diagonal = up;
            }
        }
        return row[b.Length];
    }
}
