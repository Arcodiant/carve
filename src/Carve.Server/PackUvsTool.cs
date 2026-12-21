using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Carve.Core;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using static Carve.Server.MeshToolSupport;

namespace Carve.Server;

/// <summary>pack_uvs: packs the UV islands several meshes already have into one shared tile, moved, scaled and turned, never re-flattened (T-352, M-44).</summary>
public sealed class PackUvsTool(ModelStore store)
{
    public const string Text =
        "Packs the UV islands of several meshes into one shared texture tile: pack_uvs(meshes, size, gutter, into, density, rotate, share). Use it after the meshes have UVs (unwrap, project_uvs or set_uvs); it never flattens again, it only moves, scales and turns each island by a quarter, never mirrors, so seams and shapes stay and every island lands at one texel density. "
        + "meshes: mesh or part names, required. A part packs the mesh it shows and an instance its source's mesh; each mesh is packed once, so instances share its islands by construction. Islands are cut by the UVs alone: faces whose corners share UVs stay one island. Every live face needs UVs (one error per unmapped face). "
        + "size is the tile's side in texels, 16 to 8192, default 1024. gutter is the whole texels kept between islands and to into's edge, default 4, at least 0 and under a quarter of size. into is [u0, v0, u1, v1], the UV rectangle the tile fills, default [0, 0, 1, 1]. "
        + "density is \"even\" (default: real 3D size, the largest common scale that fits), \"keep\" (each island's scale relative to the others as it is now, the largest common factor that fits) or a number of texels per metre, used exactly: if islands do not fit the call fails and names them, with the largest density that does. "
        + "rotate (default true) lets islands turn a quarter to lie wider than tall; give false for a tall, narrow into, which may pack better unturned. "
        + "share is a list of groups, each [{\"mesh\":\"a\",\"face\":0}, {\"mesh\":\"b\",\"face\":0}, ...]: the island each face is in. A group keeps its islands as they lie relative to each other, so deliberately stacked islands (mirrored halves, copies) stay stacked, and moves as one. An island is in one group, and a group names at least 2 islands. Islands that overlap in the input and are not in a group are separated and reported. "
        + "A mesh marked tiling is accepted and its mark cleared, so bake accepts it. A part showing a packed mesh whose uv_offset is not whole units is refused, since it would sample other islands of the tile; whole units are allowed. One call is one undo step over every mesh, and a call that fails changes nothing. "
        + "Returns JSON {meshes: [names], islands: count, occupancy, density (texels per metre), size, gutter, shared: [[{mesh, lowest_face}]], input_overlaps: [{a: {mesh, lowest_face}, b: {...}}], largest: the five largest islands}; verbosity full adds all, every island, and silent answers {\"ok\":true}. "
        + "Errors, each a tool error that changes nothing and names the element: an empty or unknown meshes entry, an unmapped face, an island with no UV extent, a size, gutter, into, density or share outside its range, a fractional uv_offset, a fixed density that does not fit (with not_fitted), an unknown argument. "
        + "Worked example, two unit cubes a and b (define_mesh), each given project_uvs {\"method\":\"box\"}; pack both into one 512 tile, the first faces of the two kept together:\n"
        + ExampleMarker + """{"meshes":["a","b"],"size":512,"gutter":2,"share":[[{"mesh":"a","face":0},{"mesh":"b","face":0}]]}""" + "\n"
        + """More: help {"tool":"pack_uvs"} gives the result's fields and every error.""";

    /// <summary>What <c>help {"tool":"pack_uvs"}</c> answers: the result fields in full and every refusal.</summary>
    public const string Reference =
        "pack_uvs's result: meshes lists the packed meshes' names in the order given, each once; islands is how many islands there are (the lowest face of an island is its identity, with its mesh); size and gutter are as used. "
        + "density is the common texels per metre (under keep, the mean over the whole surface); each island's own is in all, since keep and the smaller islands of a share group differ from it. "
        + "occupancy is the share of into the islands cover (a share group's overlapping texels once). shared lists each share group, in the order given, as its islands {mesh, lowest_face}. "
        + "input_overlaps lists the pairs of islands, not in one group, that overlapped before the pack and are separated now, each {a, b} as {mesh, lowest_face}; a tiling mesh's are left out. "
        + "largest is the five largest islands by UV area, ties by mesh order and lowest face, each {mesh, lowest_face, faces, rect: [u0, v0, u1, v1], turned (a quarter turn), density}; verbosity full adds all, every island in the form of largest. "
        + "A tall, narrow into can pack at a higher density with rotate: false, since a turned island lies wider than tall whatever into's shape. "
        + "Errors: meshes empty; a name that is no mesh or part ('meshes['x']: ...', empty parts have no geometry); meshes['deck'].faces[7]: no UVs (one per unmapped face; the first 20 are listed, then a count); an island whose UVs lie on one point or line; size outside 16 to 8192; gutter not 0 up to under a quarter of size; into not four finite numbers or with no area; density other than even, keep or a number above 0; a share group naming a mesh not in meshes, a face that is not a face or is deleted, an island already in another group or fewer than 2 islands; parts['door_b'].uv_offset: [0.5, 0] would sample other islands of the shared tile; use whole units or none. "
        + "A fixed density that does not fit gives the density error (with the largest that fits, when one does) and not_fitted: the islands that did not fit, as {mesh, lowest_face}, the first 20; nothing is changed. "
        + "check still warns of an intended overlap inside one mesh, and a uv_offset set after a pack is not warned of.";

    private const int Listed = 20;

    public static McpServerTool Create() => MeshToolSupport.Create<PackUvsTool>("pack_uvs", Text, WithVerbosity(new JsonObject
    {
        ["type"] = "object",
        ["properties"] = new JsonObject
        {
            ["meshes"] = new JsonObject { ["description"] = "Mesh or part names to pack, each once; an instance packs its source's mesh.", ["type"] = "array", ["items"] = new JsonObject { ["type"] = "string" } },
            ["size"] = new JsonObject { ["description"] = "The tile's side in texels, 16 to 8192; default 1024.", ["type"] = "integer" },
            ["gutter"] = new JsonObject { ["description"] = "Whole texels between islands and to into's edge; default 4.", ["type"] = "integer" },
            ["into"] = new JsonObject { ["description"] = "[u0, v0, u1, v1], the UV rectangle the tile fills; default [0, 0, 1, 1].", ["type"] = "array", ["items"] = new JsonObject { ["type"] = "number" }, ["minItems"] = 4, ["maxItems"] = 4 },
            ["density"] = new JsonObject { ["description"] = "\"even\" (default), \"keep\", or texels per metre as a number.", ["anyOf"] = new JsonArray(new JsonObject { ["type"] = "string", ["enum"] = new JsonArray("even", "keep") }, new JsonObject { ["type"] = "number" }) },
            ["rotate"] = new JsonObject { ["description"] = "Allow quarter turns; default true.", ["type"] = "boolean" },
            ["share"] = new JsonObject
            {
                ["description"] = "Groups of islands kept in place relative to each other: [[{\"mesh\":\"a\",\"face\":0}, {\"mesh\":\"b\",\"face\":0}], ...]; a face names its island.",
                ["type"] = "array",
                ["items"] = new JsonObject { ["type"] = "array", ["items"] = new JsonObject { ["type"] = "object", ["properties"] = new JsonObject { ["mesh"] = new JsonObject { ["type"] = "string" }, ["face"] = new JsonObject { ["type"] = "integer" } }, ["required"] = new JsonArray("mesh", "face") } },
            },
        },
        ["required"] = new JsonArray("meshes"),
    }));

    private static int? Whole(string name, JsonElement? value, List<string> errors)
    {
        if (Absent(value)) return null;
        if (value!.Value.ValueKind == JsonValueKind.Number && value.Value.TryGetInt32(out var n)) return n;
        errors.Add($"{name}: expected a whole number, got {Describe(value.Value)}");
        return null;
    }

    private static object Id(string mesh, int face) => new { mesh, lowest_face = face };

    public CallToolResult Run(RequestContext<CallToolRequestParams> context, JsonElement? meshes = null, JsonElement? size = null, JsonElement? gutter = null, JsonElement? into = null,
        JsonElement? density = null, JsonElement? rotate = null, JsonElement? share = null, JsonElement? verbosity = null)
    {
        var errors = UnknownArguments("pack_uvs", context, "meshes", "size", "gutter", "into", "density", "rotate", "share", "verbosity");
        var level = ReadVerbosity(verbosity, errors);

        var names = new List<string>();
        if (Absent(meshes)) errors.Add("meshes: required but missing");
        else if (meshes!.Value.ValueKind != JsonValueKind.Array) errors.Add($"meshes: expected an array of mesh or part names, got {Describe(meshes.Value)}");
        else
            foreach (var x in meshes.Value.EnumerateArray())
            {
                if (x.ValueKind == JsonValueKind.String) names.Add(x.GetString()!);
                else errors.Add($"meshes: expected a name, got {Describe(x)}");
            }

        var options = new UvPackOptions { Size = Whole("size", size, errors) ?? 1024, Gutter = Whole("gutter", gutter, errors) ?? 4 };
        if (!Absent(rotate))
        {
            if (rotate!.Value.ValueKind is JsonValueKind.True or JsonValueKind.False) options = options with { Rotate = rotate.Value.GetBoolean() };
            else errors.Add($"rotate: expected true or false, got {Describe(rotate.Value)}");
        }
        if (!Absent(into))
        {
            if (into!.Value.ValueKind != JsonValueKind.Array || into.Value.GetArrayLength() != 4)
                errors.Add("into: " + UvArguments.IntoShape(into.Value.ValueKind == JsonValueKind.Array ? into.Value.GetArrayLength().ToString(CultureInfo.InvariantCulture) : Describe(into.Value)));
            else
            {
                var n = new double[4];
                var ok = true;
                for (var k = 0; k < 4; k++)
                    if (IntoNumber($"into[{k}]", into.Value[k], errors) is { } f) n[k] = f; else ok = false;
                if (ok) options = options with { Into = (n[0], n[1], n[2], n[3]) };
            }
        }
        if (!Absent(density))
        {
            var d = density!.Value;
            if (d.ValueKind == JsonValueKind.Number) options = options with { Density = UvPackDensity.Fixed(d.GetDouble()) };
            else if (d.ValueKind == JsonValueKind.String && d.GetString() is "even") options = options with { Density = UvPackDensity.Even };
            else if (d.ValueKind == JsonValueKind.String && d.GetString() is "keep") options = options with { Density = UvPackDensity.Keep };
            else errors.Add($"density: {Describe(d)} is not a density; it must be 'even', 'keep' or a finite number of texels per metre greater than 0");
        }
        var groups = new List<List<(string Mesh, int Face)>>();
        if (!Absent(share))
        {
            if (share!.Value.ValueKind != JsonValueKind.Array) errors.Add($"share: expected an array of groups, got {Describe(share.Value)}");
            else
            {
                var g = 0;
                foreach (var group in share.Value.EnumerateArray())
                {
                    var members = new List<(string, int)>();
                    if (group.ValueKind != JsonValueKind.Array) errors.Add($"share[{g}]: expected an array of {{\"mesh\", \"face\"}} entries, got {Describe(group)}");
                    else
                    {
                        var m = 0;
                        foreach (var e in group.EnumerateArray())
                        {
                            if (e.ValueKind == JsonValueKind.Object && e.TryGetProperty("mesh", out var mn) && mn.ValueKind == JsonValueKind.String
                                && e.TryGetProperty("face", out var fn) && fn.ValueKind == JsonValueKind.Number && fn.TryGetInt32(out var face))
                                members.Add((mn.GetString()!, face));
                            else errors.Add($"share[{g}][{m}]: expected {{\"mesh\": a name, \"face\": a face id}}, got {Describe(e)}");
                            m++;
                        }
                    }
                    groups.Add(members);
                    g++;
                }
            }
        }
        if (errors.Count > 0) return Failed("pack_uvs", errors);

        UvPackResult? made = null;
        List<string> refused = [];
        var snapshot = store.Change("pack_uvs", model =>
        {
            // A name is a mesh, a part that shows one, or an instance of one: the mesh it shows.
            string? Resolve(string name) =>
                model.Find(name) is not null ? name
                : model.FindPart(name) is { InstanceOf: { } source } ? source
                : null;
            var mine = new List<string>();
            for (var i = 0; i < names.Count; i++)
            {
                if (Resolve(names[i]) is { } shown) { if (!mine.Contains(shown)) mine.Add(shown); }
                else refused.Add($"meshes['{names[i]}']: no mesh or part with geometry named '{names[i]}'; the model's meshes are {string.Join(", ", model.Meshes.Select(m => m.Name))}");
            }
            foreach (var part in model.Parts)
                if (mine.Contains(part.InstanceOf ?? part.Name) && (part.UvOffset.X != MathF.Floor(part.UvOffset.X) || part.UvOffset.Y != MathF.Floor(part.UvOffset.Y)))
                    refused.Add($"parts['{part.Name}'].uv_offset: [{part.UvOffset.X.ToString(CultureInfo.InvariantCulture)}, {part.UvOffset.Y.ToString(CultureInfo.InvariantCulture)}] would sample other islands of the shared tile; use whole units or none");
            if (refused.Count > 0) return (null, null);

            var run = options with { Share = [.. groups.Select(g => (IReadOnlyList<UvPackFace>)[.. g.Select(m => new UvPackFace(Resolve(m.Mesh) ?? m.Mesh, m.Face))])] };
            var (result, problems) = UvPack.Run([.. mine.Select(n => model.Meshes.First(m => m.Name == n))], run);
            made = result;
            refused.AddRange(problems.Select(e => $"{e.Element}: {e.Message}"));
            if (result is null || problems.Count > 0)
            {
                if (result is { NotFitted.Count: > 0 })
                    refused.Add("not_fitted: " + JsonSerializer.Serialize(result.NotFitted.Take(Listed).Select(i => Id(i.Mesh, i.LowestFace)))
                        + (result.NotFitted.Count > Listed ? $" and {result.NotFitted.Count - Listed} more" : ""));
                return (null, null);
            }
            var next = model;
            foreach (var m in result.Meshes) next = next.With(m.Name, m.Mesh);
            foreach (var cleared in result.TilingCleared) next = next.WithTiling(cleared, false);
            return (next, null);
        }, out _);
        if (refused.Count > 0)
        {
            if (refused.Count > Listed + 1)
            {
                var more = refused.Count - Listed;
                refused = [.. refused.Take(Listed), $"and {more} more problem(s) not listed"];
            }
            return Failed("pack_uvs", refused);
        }
        if (snapshot is null || made is null) return Error("pack_uvs: " + NoMesh);

        object Entry(UvPackIsland i) => new
        {
            mesh = i.Mesh,
            lowest_face = i.LowestFace,
            faces = i.FaceCount,
            rect = new[] { i.Rect.U0, i.Rect.V0, i.Rect.U1, i.Rect.V1 },
            turned = i.Turn != 0,
            density = i.Density,
        };
        var order = made.Islands.Select((island, k) => (island, k)).ToList();
        var body = new Dictionary<string, object?>
        {
            ["meshes"] = made.Meshes.Select(m => m.Name).ToList(),
            ["islands"] = made.Islands.Count,
            ["occupancy"] = made.Occupancy,
            ["density"] = made.Density,
            ["size"] = options.Size,
            ["gutter"] = options.Gutter,
            ["shared"] = made.Islands.Where(i => i.Group >= 0).GroupBy(i => i.Group).OrderBy(g => g.Key).Select(g => g.Select(i => Id(i.Mesh, i.LowestFace)).ToList()).ToList(),
            ["input_overlaps"] = made.InputOverlaps.Select(o => new { a = Id(o.A.Mesh, o.A.LowestFace), b = Id(o.B.Mesh, o.B.LowestFace) }).ToList(),
            ["largest"] = order.OrderByDescending(p => (p.island.Rect.U1 - p.island.Rect.U0) * (p.island.Rect.V1 - p.island.Rect.V0)).ThenBy(p => p.k).Take(5).Select(p => Entry(p.island)).ToList(),
        };
        if (level == Verbosity.Full) body["all"] = made.Islands.Select(Entry).ToList();
        return Quiet(Ok(body), level);
    }
}
