using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Carve.Core;
using Carve.Core.Measuring;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using static Carve.Server.MeshToolSupport;

namespace Carve.Server;

/// <summary>The sentences the part tree (M-9, T-93) adds to existing tools' descriptions, each typed once here.</summary>
public static class PartTexts
{
    /// <summary>Every edit tool's and select's: what <c>mesh</c> names in a part tree, and the space its coordinates are in.</summary>
    public const string PartSpace =
        "In a part tree (define_part, get_parts), mesh names a part with geometry, and every coordinate here is in that part's own local space, before its translation, rotation and scale place it; an instance is refused, naming its source to use instead, and an empty part is refused as having no geometry. ";

    /// <summary>The same for the tools that take mesh but no coordinates (RV-71): mesh names a part with geometry.</summary>
    public const string PartTarget =
        "In a part tree (define_part, get_parts), mesh names a part with geometry; an instance is refused, naming its source to use instead, and an empty part is refused as having no geometry. ";

    /// <summary>define_mesh's.</summary>
    public const string DefineMesh =
        "In a part tree (define_part), name may be an existing part: an empty part gets this geometry and keeps its placement, a part with geometry has it replaced and keeps its placement and kept levels (keep_level), and an instance is refused, naming its source; a new name is a top-level part at the origin. ";

    /// <summary>check's.</summary>
    public const string Check =
        "Envelope warnings, after all of those and for the whole model, whichever mesh is checked, as get_parts gives them part by part: a part's geometry leaving its own envelope (define_part), or a child's envelope, placed in its parent, leaving the parent's, e.g. \"'Axle_F': its envelope, placed in 'Chassis', goes below the envelope of 'Chassis' on y by 0.3 m\"; move the part or widen the envelope with define_part. A model with no envelopes has none. ";
}

/// <summary>What the part tools share: reading their raw arguments and one part's entry as get_parts reports it.</summary>
internal static class PartToolSupport
{
    /// <summary>The arguments as sent, a JSON null kept as one (so <c>parent: null</c> differs from leaving parent out).</summary>
    public static IReadOnlyDictionary<string, JsonElement> Arguments(RequestContext<CallToolRequestParams> context) =>
        context.Params?.Arguments is { } given ? given.ToDictionary(p => p.Key, p => p.Value) : new Dictionary<string, JsonElement>();

    /// <summary>Exactly <paramref name="count"/> finite numbers, or null with the problem added.</summary>
    public static float[]? Numbers(string name, JsonElement value, int count, string shape, List<string> errors)
    {
        if (value.ValueKind != JsonValueKind.Array || value.GetArrayLength() != count)
        {
            errors.Add($"{name}: expected {count} numbers {shape}, got {(value.ValueKind == JsonValueKind.Array ? value.GetArrayLength() + " element(s)" : Describe(value))}");
            return null;
        }
        var c = new float[count];
        var ok = true;
        for (var k = 0; k < count; k++)
        {
            var x = value[k];
            if (!IsFinite(x))
            {
                errors.Add($"{name}[{k}]: expected a finite number, got {Describe(x)}");
                ok = false;
            }
            else c[k] = (float)x.GetDouble();
        }
        return ok ? c : null;
    }

    public static Vector3? Vector(string name, JsonElement value, List<string> errors) =>
        Numbers(name, value, 3, "[x, y, z]", errors) is { } c ? new Vector3(c[0], c[1], c[2]) : null;

    public static Vector2? UvOffset(JsonElement value, List<string> errors) =>
        Numbers("uv_offset", value, 2, "[u, v]", errors) is { } c ? new Vector2(c[0], c[1]) : null;

    /// <summary>A true or false, or null with the problem added.</summary>
    public static bool? Flag(string name, JsonElement value, List<string> errors)
    {
        if (value.ValueKind is JsonValueKind.True or JsonValueKind.False) return value.GetBoolean();
        errors.Add($"{name}: expected true or false, got {Describe(value)}");
        return null;
    }

    /// <summary>One part as get_parts reports it.</summary>
    public static object Entry(Model model, Part part, IReadOnlyList<EnvelopeWarning> warnings)
    {
        var mesh = model.Shown(part);
        var report = mesh is null ? null : MeshReport.Create(mesh);
        var levels = model.FindPart(part.InstanceOf ?? part.Name)?.Levels.Select(l => l.Number).ToArray() ?? [];
        object? local = null, world = null;
        if (mesh is not null && mesh.LiveVertices.Any())
        {
            local = Box(mesh.LiveVertices.Select(v => mesh.Vertices[v]));
            var placed = model.WorldTransform(part.Name)!.Value;
            world = Box(mesh.LiveVertices.Select(v => Vector3.Transform(mesh.Vertices[v], placed)));
        }
        var q = part.Rotation;
        return new
        {
            name = part.Name,
            parent = part.Parent,
            translation = Array(part.Translation),
            rotation = new[] { q.X, q.Y, q.Z, q.W },
            scale = Array(part.Scale),
            envelope = part.Envelope is { } e ? new { min = Array(e.Min), max = Array(e.Max) } : null,
            instance_of = part.InstanceOf,
            moves = part.Moves,
            keep = part.Keep,
            uv_offset = Array2(part.UvOffset),
            geometry = model.Find(part.Name) is not null,
            vertices = report?.VertexCount ?? 0,
            faces = report?.FaceCount ?? 0,
            levels,
            local_bounds = local,
            world_bounds = world,
            warnings = warnings.Where(w => w.Part == part.Name).Select(w => w.Message).ToArray(),
        };
    }

    private static object Box(IEnumerable<Vector3> points)
    {
        var min = new Vector3(float.PositiveInfinity);
        var max = new Vector3(float.NegativeInfinity);
        foreach (var p in points)
        {
            min = Vector3.Min(min, p);
            max = Vector3.Max(max, p);
        }
        return new { min = Array(min), max = Array(max) };
    }

    /// <summary>A Core problem's field as the tool's argument: a part's <c>name</c> is the argument <c>part</c>.</summary>
    public static string Argument(string field) => field == "name" ? "part" : field;
}

public sealed class DefinePartTool(ModelStore store)
{
    public const string Example =
        """{"part":"Wheel_FR","parent":"Axle_F","translation":[0,0,-0.72],"rotation":[0,1,0,0],"instance_of":"Wheel_FL","moves":true}""";

    public const string Text =
        "Places a part of the model's part tree, or changes one. Every named mesh is a part (a top-level part at the origin until placed); define_part also makes parts with no geometry of their own: "
        + "an empty part (a pivot or a group, such as an axle) or an instance, which shows the geometry and kept levels of the part it is instance_of, so editing that part changes every instance. "
        + "part is the name, unique across every part and mesh. A new name makes a part: an instance when instance_of is given, otherwise an empty part (define_mesh name=<part> later gives it geometry and keeps its placement). "
        + "An existing name changes only the arguments given and keeps the rest, its geometry and kept levels included. "
        + "parent is the part this one hangs under, or null to make it top-level; a part's transform is relative to its parent, so moving or turning a parent carries its whole subtree. "
        + "translation [x, y, z] is where the part's origin, its pivot, sits in its parent's space, in metres, Y up. rotation is a unit quaternion [x, y, z, w], as define_skeleton takes it (length 1 within 1e-4), turning about that pivot; [0, 1, 0, 0] is half a turn about +Y. "
        + "scale [x, y, z] is per axis, each > 0: a mirroring scale is refused, because the game's split load refuses a mirrored node. They apply scale first, then rotation, then translation. "
        + "envelope {min: [x, y, z], max: [x, y, z]} is the box the part and its whole subtree are meant to stay inside, in the part's own space, or null to clear it; leaving it is a warning in get_parts and check, never a refusal. "
        + "moves true marks a part that moves in a game, so the export keeps it as its own node; moves false merges it into its nearest moving ancestor. "
        + "keep true gives the part its own node in the default export without implying motion; uv_offset [u, v] shifts the UVs the part shows, so instances share one mesh and lay their texture on end to end. "
        + "Edits (move, extrude and the rest) take mesh=<part> and work in the part's own space, so placement never changes vertex or face ids. "
        + "Refused, as a tool error naming the argument, with the model unchanged: a parent that is not a part or would make the part its own ancestor, a rotation that is not a unit quaternion, a scale component not > 0, an envelope whose min is above its max, "
        + "instance_of on a part that owns geometry, naming a part with none or an instance, or changing an existing part's instance_of, and an argument define_part does not take. "
        + "There is no removing or renaming a part; undo removes a part just made. One step for undo. "
        + "Returns JSON {created, part}, created true for a new part and part its entry as get_parts gives it. "
        + "Worked example on the rover, the front right wheel as an instance of the front left one, turned half a turn so its hub faces outward:\n"
        + ExampleMarker + Example + "\n"
        + """More: help {"tool":"define_part"} gives keep and uv_offset in full, with a worked example of two tiles.""";

    /// <summary>Opens the two-tile worked example in <see cref="Reference"/>; a test runs each call after it as written.</summary>
    public const string TilesMarker = "Worked example (two 1 m tiles, the second shifted one metre along u):";

    public const string TileMesh = """{"name":"tile","vertices":[[0,0,0],[1,0,0],[1,1,0],[0,1,0]],"faces":[[0,1,2,3]]}""";
    public const string TileUvs = """{"mesh":"tile","faces":[{"face":0,"uv":[[0,0],[1,0],[1,1],[0,1]]}]}""";
    public const string TileSecond = """{"part":"tile_b","instance_of":"tile","translation":[1,0,0],"uv_offset":[1,0]}""";
    public const string TileRender = """{"mode":"checker","view":"front"}""";

    /// <summary>What <c>help {"tool":"define_part"}</c> answers (M-36, T-289): keep and uv_offset in full.</summary>
    public const string Reference =
        "keep (boolean, default false): in the default export a part with keep true gets its own node, as moves does, but says nothing about motion; export mode scene gives every part a node. Left out on an existing part, it keeps its value. "
        + "uv_offset [u, v] (default [0, 0]) is added to the UV of every corner of the geometry the part shows, in metres, as the part is drawn (render's checker and uvs looks, check); the stored mesh is not changed, so instances share one mesh and its UVs. "
        + "UVs are part-local, in metres, never mirrored. It is allowed on an owner and on an instance (an instance shows its source's UVs, shifted by its own offset) and refused on an empty part, which has no UVs. get_parts reports both, as keep and uv_offset. "
        + "An offset of whole units lays the same texture cell again but runs the UVs on across the pair; a fractional offset shifts the texture. A file holding either is Carve file version 13. "
        + TilesMarker + " each line is a call; the checker then runs on across the pair, the second tile showing u from 1 to 2:\n"
        + "1. define_mesh " + TileMesh + "\n"
        + "2. set_uvs " + TileUvs + "\n"
        + "3. define_part " + TileSecond + "\n"
        + "4. render " + TileRender;

    public static McpServerTool Create() => MeshToolSupport.Create<DefinePartTool>("define_part", Text, WithVerbosity(Schema()));

    private static JsonObject Vec(string description, int count) => new()
    {
        ["description"] = description,
        ["type"] = "array",
        ["items"] = new JsonObject { ["type"] = "number" },
        ["minItems"] = count,
        ["maxItems"] = count,
    };

    private static JsonObject Schema() => new()
    {
        ["type"] = "object",
        ["properties"] = new JsonObject
        {
            ["part"] = new JsonObject { ["description"] = "The part's name: an existing part to change, or a new name to make one.", ["type"] = "string" },
            ["parent"] = new JsonObject { ["description"] = "The part this one hangs under, or null for top-level. Left out, a new part is top-level and an existing one keeps its parent.", ["type"] = new JsonArray("string", "null") },
            ["translation"] = Vec("[x, y, z] in metres in the parent's space: where the part's origin (its pivot) sits. Default [0, 0, 0].", 3),
            ["rotation"] = Vec("A unit quaternion [x, y, z, w] in the parent's space, about the part's origin. Default [0, 0, 0, 1].", 4),
            ["scale"] = Vec("[x, y, z], each > 0. Default [1, 1, 1].", 3),
            ["envelope"] = new JsonObject
            {
                ["description"] = "{min, max} in the part's own space, covering its whole subtree, or null to clear it.",
                ["type"] = new JsonArray("object", "null"),
                ["properties"] = new JsonObject
                {
                    ["min"] = Vec("[x, y, z]", 3),
                    ["max"] = Vec("[x, y, z]", 3),
                },
                ["required"] = new JsonArray("min", "max"),
                ["additionalProperties"] = false,
            },
            ["instance_of"] = new JsonObject { ["description"] = "For a new part only: the part with geometry whose geometry and kept levels this one shows.", ["type"] = "string" },
            ["moves"] = new JsonObject { ["description"] = "Whether the part moves in a game, so the export keeps its own node. Default false.", ["type"] = "boolean" },
            ["keep"] = new JsonObject { ["description"] = "Whether the export keeps the part as its own node without implying motion. Default false.", ["type"] = "boolean" },
            ["uv_offset"] = Vec("[u, v] added to the UVs this part shows, in metres; the shared mesh is unchanged. Not on an empty. Default [0, 0].", 2),
        },
        ["required"] = new JsonArray("part"),
    };

    public CallToolResult Run(RequestContext<CallToolRequestParams> context, JsonElement? verbosity = null)
    {
        const string tool = "define_part";
        var errors = UnknownArguments(tool, context, "part", "parent", "translation", "rotation", "scale", "envelope", "instance_of", "moves", "keep", "uv_offset", "verbosity");
        var level = ReadVerbosity(verbosity, errors);
        var given = PartToolSupport.Arguments(context);
        string? name = null;
        if (!given.TryGetValue("part", out var p) || p.ValueKind == JsonValueKind.Null) errors.Add("part: required but missing");
        else if (p.ValueKind != JsonValueKind.String) errors.Add($"part: expected a string, got {Describe(p)}");
        else name = p.GetString();

        var setParent = given.TryGetValue("parent", out var parentArg);
        string? parent = null;
        if (setParent && parentArg.ValueKind == JsonValueKind.String) parent = parentArg.GetString();
        else if (setParent && parentArg.ValueKind != JsonValueKind.Null) errors.Add($"parent: expected a part name or null, got {Describe(parentArg)}");

        Vector3? translation = null, scale = null;
        Quaternion? rotation = null;
        if (given.TryGetValue("translation", out var t)) translation = PartToolSupport.Vector("translation", t, errors);
        if (given.TryGetValue("rotation", out var r) && PartToolSupport.Numbers("rotation", r, 4, "[x, y, z, w]", errors) is { } q)
            rotation = new Quaternion(q[0], q[1], q[2], q[3]);
        if (given.TryGetValue("scale", out var s)) scale = PartToolSupport.Vector("scale", s, errors);

        var setEnvelope = given.TryGetValue("envelope", out var e);
        PartEnvelope? envelope = null;
        if (setEnvelope && e.ValueKind == JsonValueKind.Object)
        {
            foreach (var key in e.EnumerateObject().Select(x => x.Name).Where(k => k is not ("min" or "max")))
                errors.Add($"envelope.{key}: an envelope takes only min and max");
            Vector3? min = e.TryGetProperty("min", out var mn) ? PartToolSupport.Vector("envelope.min", mn, errors) : Missing("envelope.min", errors);
            Vector3? max = e.TryGetProperty("max", out var mx) ? PartToolSupport.Vector("envelope.max", mx, errors) : Missing("envelope.max", errors);
            if (min is { } a && max is { } b) envelope = new PartEnvelope(a, b);
        }
        else if (setEnvelope && e.ValueKind != JsonValueKind.Null) errors.Add($"envelope: expected {{min, max}} or null, got {Describe(e)}");

        string? instanceOf = null;
        if (given.TryGetValue("instance_of", out var i))
        {
            if (i.ValueKind == JsonValueKind.String) instanceOf = i.GetString();
            else errors.Add($"instance_of: expected a part name, got {Describe(i)}");
        }
        var moves = given.TryGetValue("moves", out var m) ? PartToolSupport.Flag("moves", m, errors) : null;
        var keep = given.TryGetValue("keep", out var kp) ? PartToolSupport.Flag("keep", kp, errors) : null;
        var uvOffset = given.TryGetValue("uv_offset", out var uo) ? PartToolSupport.UvOffset(uo, errors) : null;
        if (errors.Count > 0) return Failed(tool, errors);

        var created = false;
        var snapshot = store.Change(tool, model =>
        {
            var existing = model.FindPart(name!);
            created = existing is null;
            var part = existing ?? new Part(name!) { InstanceOf = instanceOf };
            part = part with
            {
                // Core refuses a changed instance_of on an existing part (Model.PartProblems); the tool says how to make one.
                InstanceOf = instanceOf ?? part.InstanceOf,
                Parent = setParent ? parent : part.Parent,
                Translation = translation ?? part.Translation,
                Rotation = rotation ?? part.Rotation,
                Scale = scale ?? part.Scale,
                Envelope = setEnvelope ? envelope : part.Envelope,
                Moves = moves ?? part.Moves,
                Keep = keep ?? part.Keep,
                UvOffset = uvOffset ?? part.UvOffset,
            };
            if (model.PartProblems(part) is [var (field, problem), ..])
                return (null, $"{PartToolSupport.Argument(field)}: {problem}"
                    + (field == "instance_of" && existing is { InstanceOf: null } && instanceOf is not null ? "; give a new name to make an instance" : ""));
            return (model.WithPart(part), null);
        }, out var refusal);
        if (snapshot is null) return Failed(tool, [refusal!]);
        var now = snapshot.Model;
        return Quiet(Ok(new { created, part = PartToolSupport.Entry(now, now.FindPart(name!)!, now.EnvelopeWarnings()) }), level);
    }

    private static Vector3? Missing(string name, List<string> errors)
    {
        errors.Add($"{name}: required but missing");
        return null;
    }
}

public sealed class GetPartsTool(ModelStore store)
{
    /// <summary>One entry of get_parts on the rover, as the worked example gives it; a test finds it in the real result.</summary>
    public const string ExampleEntry =
        """{"name":"Wheel_FR","parent":"Axle_F","translation":[0,0,-0.72],"rotation":[0,1,0,0],"scale":[1,1,1],"envelope":null,"instance_of":"Wheel_FL","moves":true,"keep":false,"uv_offset":[0,0],"geometry":false,"vertices":16,"faces":10,"levels":[0],"local_bounds":{"min":[-0.4,-0.4,-0.1],"max":[0.4,0.4,0.1]},"world_bounds":{"min":[0.29999998,0,-0.82000005],"max":[1.1,0.8,-0.62]},"warnings":[]}""";

    public const string Text =
        "Reads the model's part tree; changes nothing. Takes no arguments. "
        + "Returns JSON {parts:[...]}, every part in pre-order (each top-level part in the order made, each followed by its children, and theirs), and an empty list for an empty model. Each part is "
        + "{name, parent, translation, rotation, scale, envelope, instance_of, moves, keep, uv_offset, geometry, vertices, faces, levels, local_bounds, world_bounds, warnings}: "
        + "parent null for a top-level part; translation, rotation [x, y, z, w] and scale as define_part takes them; envelope {min, max} in the part's own space, or null; instance_of the part whose geometry it shows, or null; "
        + "geometry true when the part owns geometry (an instance and an empty part do not); vertices and faces the counts of the geometry it shows (an instance's source's, 0 for an empty part); "
        + "levels the kept level numbers it shows, ascending (keep_level; an instance shows its source's); local_bounds {min, max} of that geometry's vertices in the part's own space, the space mesh=<part> edits work in, "
        + "and world_bounds {min, max} of the same vertices placed in the model by the part and every ancestor, both null for an empty part; "
        + "warnings the part's envelope warnings: its geometry leaving its own envelope, or its envelope, placed in its parent, leaving the parent's (warnings only, never refused; check gives the same ones). "
        + "world_bounds are placed in single precision, so 0.3 may read 0.29999998. "
        + "A model with relationships (relate) also gets relationships:[{name, kind, a, on|b, axis, axes, at, min, tolerance (as relate stores them), holds, measured, message, note?}] beside parts, in declaration order, measured on the live geometry; note says what was not tested (clear_of against an open part). "
        + "A model with LODs (define_lod) also gets lods:[{lod, budget, triangles, over_budget, cuts:[{part or depth, level or drop}]}], by number, triangles the LOD draws with instances counted and budget and over_budget null when it has none; one with a collision level (set_collision) gets collision:{level, parts:[{part, points, convex}]}, the parts the collision mesh takes with their distinct points. check warns of the same. "
        + "A model with LODs (define_lod) also gets lods:[{lod, budget, triangles, over_budget, cuts:[{part or depth, level or drop}]}], by number, triangles the LOD draws with instances counted and budget and over_budget null when it has none; one with a collision level (set_collision) gets collision:{level, parts:[{part, points, convex}]}, the parts the collision mesh takes with their distinct points. check warns of the same. "
        + "Worked example on the rover after keep_level 0, the entry of the front right wheel, an instance of Wheel_FL turned half a turn about +Y:\n"
        + "Output entry: " + ExampleEntry;

    public static McpServerTool Create() => MeshToolSupport.Create<GetPartsTool>("get_parts", Text, null);

    public CallToolResult Run(RequestContext<CallToolRequestParams> context)
    {
        var errors = UnknownArguments("get_parts", context);
        if (errors.Count > 0) return Failed("get_parts", errors);
        var model = store.Current.Model;
        var warnings = model.EnvelopeWarnings();
        var parts = model.Parts.Select(p => PartToolSupport.Entry(model, p, warnings)).ToArray();
        // T-339: relationships beside parts only when the model declares some, so every other result is as it was.
        var body = new Dictionary<string, object> { ["parts"] = parts };
        if (model.Relationships.Count > 0) body["relationships"] = Relationships(model);
        // T-328: LODs and the collision mesh only when the model has them, so every other result is as it was.
        if (model.Lods.Count > 0)
            body["lods"] = model.Lods.Select(l =>
            {
                var tris = model.LodTriangles(l.Number);
                return new Dictionary<string, object?>
                {
                    ["lod"] = l.Number,
                    ["budget"] = l.Budget,
                    ["triangles"] = tris,
                    ["over_budget"] = l.Budget is { } b ? tris > b : null,
                    ["cuts"] = l.Cuts.Select(LodReport.Cut).ToArray(),
                };
            }).ToArray();
        if (model.CollisionLevel is { } level)
            body["collision"] = new { level, parts = LodReport.Collision(model).Select(c => new { part = c.Part, points = c.Points, convex = c.Convex }).ToArray() };
        return Ok(body);
    }

    /// <summary><c>get_parts</c>' entries: each relationship as relate declares it, then holds, measured, message and note when there is one.</summary>
    private static Dictionary<string, object>[] Relationships(Model model) =>
        [.. Relations.Evaluate(model).Zip(model.Relationships).Select(x =>
        {
            var entry = RelateTool.Body(x.Second);
            entry["holds"] = x.First.Holds;
            entry["measured"] = x.First.Measured;
            entry["message"] = x.First.Message;
            if (x.First.Note is { } note) entry["note"] = note;
            return entry;
        })];
}

public sealed class KeepLevelTool(ModelStore store)
{
    public const string Example = """{"level":0}""";

    public const string Text =
        "Keeps the live geometry of parts as a numbered level: a full snapshot, so a blockout (level 0) stays while the parts are refined, and level N later means each part's newest kept level at or below N. "
        + "level is a whole number, 0 or more. parts lists the parts to keep; left out, it is every part that owns geometry. "
        + "A level must be at least the part's newest kept level; the same number replaces that level with the live geometry, and a higher one adds a level. "
        + "Edits and define_mesh always change the live geometry, never a kept level. An instance shows its source's levels, and an empty part has none. "
        + "Refused, as a tool error naming each problem, with the model unchanged: an unknown part, an instance or an empty part (by name, an instance's refusal naming its source to keep a level of instead), a part named twice, a level below a part's newest kept level, a negative or fractional level, and an argument keep_level does not take. One step for undo. "
        + "Returns JSON {level, kept:[{part, levels}]}, one entry per part kept, in part-tree order, with every level number it now holds, ascending. "
        + "Worked example on the rover's blockout, keeping every part with geometry as level 0:\n"
        + ExampleMarker + Example
        + "\nOutput: {\"level\":0,\"kept\":[{\"part\":\"Chassis\",\"levels\":[0]},{\"part\":\"Cab\",\"levels\":[0]},{\"part\":\"Mast\",\"levels\":[0]},{\"part\":\"Lamp\",\"levels\":[0]},{\"part\":\"Wheel_FL\",\"levels\":[0]}]}";

    public static McpServerTool Create() => MeshToolSupport.Create<KeepLevelTool>("keep_level", Text, WithVerbosity(new JsonObject
    {
        ["type"] = "object",
        ["properties"] = new JsonObject
        {
            ["level"] = new JsonObject { ["description"] = "The level number, a whole number 0 or more, at least each part's newest kept level.", ["type"] = "integer" },
            ["parts"] = new JsonObject
            {
                ["description"] = "The parts to keep, each owning geometry. Left out, every part that owns geometry.",
                ["type"] = "array",
                ["items"] = new JsonObject { ["type"] = "string" },
            },
        },
        ["required"] = new JsonArray("level"),
    }));

    public CallToolResult Run(RequestContext<CallToolRequestParams> context, JsonElement? verbosity = null)
    {
        const string tool = "keep_level";
        var errors = UnknownArguments(tool, context, "level", "parts", "verbosity");
        var how = ReadVerbosity(verbosity, errors);
        var given = PartToolSupport.Arguments(context);
        int level = 0;
        if (!given.TryGetValue("level", out var l) || l.ValueKind == JsonValueKind.Null) errors.Add("level: required but missing");
        else if (!TryIndex(l, out level)) errors.Add($"level: expected a whole number, got {Describe(l)}");
        else if (level < 0) errors.Add($"level: {level} is negative; a level number is 0 or more");
        List<string>? named = null;
        if (given.TryGetValue("parts", out var ps))
        {
            if (ps.ValueKind != JsonValueKind.Array) errors.Add($"parts: expected a list of part names, got {Describe(ps)}");
            else if (ps.GetArrayLength() == 0) errors.Add("parts: empty; name at least one part, or leave parts out to keep every part that owns geometry");
            else
            {
                named = [];
                var k = 0;
                foreach (var x in ps.EnumerateArray())
                {
                    if (x.ValueKind != JsonValueKind.String) errors.Add($"parts[{k}]: expected a part name, got {Describe(x)}");
                    else if (named.Contains(x.GetString()!)) errors.Add($"parts[{k}]: '{x.GetString()}' is named twice");
                    else named.Add(x.GetString()!);
                    k++;
                }
            }
        }
        if (errors.Count > 0) return Failed(tool, errors);

        string[] kept = [];
        var problems = new List<string>();
        var snapshot = store.Change(tool, model =>
        {
            if (model.IsEmpty && named is null) return (null, $"{tool}: {NoMesh}");
            var names = named ?? [.. model.Parts.Where(p => model.Find(p.Name) is not null).Select(p => p.Name)];
            var next = model;
            for (var k = 0; k < names.Count; k++)
            {
                var after = next.WithLevel(names[k], level, out var problem);
                if (after is null)
                    problems.Add(problem!.StartsWith("part: ", StringComparison.Ordinal) && named is not null ? $"parts[{k}]: " + problem["part: ".Length..] : problem!);
                else next = after;
            }
            if (problems.Count > 0) return (null, null);
            // Reported in part-tree order, whatever order parts was given in.
            kept = [.. next.Parts.Select(p => p.Name).Where(names.Contains)];
            return (next, null);
        }, out var refusal);
        if (snapshot is null) return refusal is { } bare && problems.Count == 0 ? Error(bare) : Failed(tool, problems.Count > 0 ? problems : [refusal!]);
        return Quiet(Ok(new
        {
            level,
            kept = kept.Select(n => new { part = n, levels = snapshot.Model.FindPart(n)!.Levels.Select(x => x.Number).ToArray() }).ToArray(),
        }), how);
    }
}
