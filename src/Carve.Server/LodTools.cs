using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Carve.Core;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using static Carve.Server.MeshToolSupport;

namespace Carve.Server;

/// <summary>What the LOD tools, get_parts and check say of the LODs and the collision mesh (T-328), worked once here.</summary>
internal static class LodReport
{
    /// <summary>Empyrean's hull limit (ConvexHullCollider.MaxHullPoints, Physics 0.129.0).</summary>
    public const int MaxHullPoints = 256;

    /// <summary>A cut as define_lod takes it and the file holds it.</summary>
    public static Dictionary<string, object> Cut(LodCut c)
    {
        var d = new Dictionary<string, object>();
        if (c.Part is { } part) d["part"] = part; else d["depth"] = c.Depth!.Value;
        if (c.Drop) d["drop"] = true; else d["level"] = c.Level!.Value;
        return d;
    }

    /// <summary>The mesh's distinct points: the vertices its faces use, compared exactly.</summary>
    public static Vector3[] Points(PolygonMesh mesh) =>
        [.. mesh.LiveFaces.SelectMany(f => mesh.Faces[f].Corners).Distinct().Select(i => mesh.Vertices[i]).Distinct()];

    /// <summary>
    /// The hull rules' tolerance: <see cref="PolygonMesh.PlanarityTolerance"/> of the points' bounding-box diagonal, as the
    /// planarity warning measures a face (the Core's existing tolerance, so no new number).
    /// </summary>
    private static float Limit(Vector3[] points) =>
        points.Length == 0 ? 0 : PolygonMesh.PlanarityTolerance * (points.Aggregate(points[0], Vector3.Max) - points.Aggregate(points[0], Vector3.Min)).Length();

    /// <summary>Whether no point lies in front of any face's plane by more than the limit: the mesh is its own hull.</summary>
    public static bool Convex(PolygonMesh mesh)
    {
        var points = Points(mesh);
        var limit = Limit(points);
        foreach (var f in mesh.LiveFaces)
        {
            var loop = mesh.Faces[f].Loop;
            var normal = Vector3.Zero;
            for (var i = 0; i < loop.Count; i++) normal += Vector3.Cross(mesh.Vertices[loop[i]], mesh.Vertices[loop[(i + 1) % loop.Count]]);
            if (normal.Length() < 1e-12f) continue;
            normal = Vector3.Normalize(normal);
            var origin = mesh.Vertices[loop[0]];
            if (points.Any(p => Vector3.Dot(normal, p - origin) > limit)) return false;
        }
        return true;
    }

    /// <summary>Whether the points span no volume: fewer than 4, or all within the limit of one plane.</summary>
    public static bool Flat(Vector3[] points)
    {
        if (points.Length < 4) return true;
        var limit = Limit(points);
        var a = points[0];
        var b = points.MaxBy(p => (p - a).LengthSquared());
        var c = points.MaxBy(p => Vector3.Cross(b - a, p - a).LengthSquared());
        var n = Vector3.Cross(b - a, c - a);
        if (n.Length() < 1e-12f) return true;
        n = Vector3.Normalize(n);
        return points.All(p => Math.Abs(Vector3.Dot(n, p - a)) <= limit);
    }

    /// <summary>The collision parts, each with its distinct points and whether its mesh is convex.</summary>
    public static IEnumerable<(string Part, int Points, bool Convex, bool Flat)> Collision(Model model) =>
        model.CollisionParts().Select(c =>
        {
            var points = Points(c.Mesh);
            return (c.Part.Name, points.Length, Convex(c.Mesh), Flat(points));
        });

    /// <summary>Whether <paramref name="triangles"/> is over the LOD's budget; null when it has none.</summary>
    public static bool? Over(Lod lod, int triangles) => lod.Budget is { } budget ? triangles > budget : null;

    /// <summary>The warning for an LOD over its budget, or null; check and export give the same words.</summary>
    public static string? OverBudget(Model model, Lod lod) =>
        lod.Budget is { } budget && model.LodTriangles(lod.Number) is var tris && tris > budget
            ? $"lods[{lod.Number}]: {tris} triangles against a budget of {budget}, {tris - budget} over; cut more with define_lod or raise the budget" : null;

    /// <summary>The warning for a collision level that gives no part a mesh; check and export give the same words.</summary>
    public static string NoCollision(int level) =>
        $"collision: no part has a kept level at or below {level}, so there is no collision mesh; keep_level one or choose another level";

    /// <summary>check's warnings for LODs and the collision mesh, never refusals.</summary>
    public static IEnumerable<string> Warnings(Model model)
    {
        foreach (var lod in model.Lods)
        {
            if (OverBudget(model, lod) is { } over) yield return over;
            for (var i = 0; i < lod.Cuts.Count; i++)
                if (lod.Cuts[i].Part is { } name && model.FindPart(name) is null)
                    yield return $"lods[{lod.Number}].cuts[{i}].part: no part named '{name}', so the cut covers nothing; define_lod again without it";
        }
        if (model.CollisionLevel is not { } level) yield break;
        var parts = Collision(model).ToArray();
        if (parts.Length == 0) yield return NoCollision(level);
        foreach (var (part, points, convex, flat) in parts)
        {
            if (flat) yield return $"collision['{part}']: {points} points that span no volume (a hull needs 4 or more, not all in one plane), so Empyrean makes no hull; give the part depth or leave it out of the collision level";
            else if (points > MaxHullPoints) yield return $"collision['{part}']: {points} points, over the hull limit of {MaxHullPoints}, so Empyrean makes no hull; keep a simpler level for it";
            if (!convex) yield return $"collision['{part}']: not convex, so its hull is bigger than the part; split it into convex parts or keep a simpler level";
        }
    }
}

public sealed class DefineLodTool(ModelStore store)
{
    public const string Text =
        "Defines an LOD, a cut through the part tree with a triangle budget, replacing the LOD of that number: define_lod(lod, budget?, cuts?). LOD 0 is the live model and takes a budget only. "
        + "LOD 1 or more takes cuts, each {part, level}, {part, drop: true}, {depth, level} or {depth, drop: true}: a part covers it and every part under it, a depth (a top-level part is 0) every part at that depth or deeper; "
        + "a covered part draws its newest kept level (keep_level) at or below level, and nothing when it has none; drop leaves it out; a part no cut covers draws live, and where cuts overlap the coarsest wins. "
        + "An LOD 1 or more with no cuts is accepted and draws the live model. LOD numbers run from 1 with no gap, so LOD n needs LOD n-1. "
        + "Refused, naming the argument, with the model unchanged: a negative or fractional lod, a budget below 1, cuts on LOD 0, a cut with both or neither of part and depth or of level and drop, a negative level or depth, drop: false, an unknown part, an LOD that skips a number, an argument not taken. One step for undo. "
        + "Returns JSON {lod, replaced, budget, triangles, over_budget, lods}: triangles the LOD draws, instances counted, against its budget (null when it has none), and the numbers of every LOD now defined. Going over budget is not refused; check and get_parts warn. "
        + "Worked example on the rover (samples/rover.carve), LOD 1 drawing the cab and the front axle at level 0:\n"
        + ExampleMarker + Example
        + "\nOutput: " + Output + "\n"
        + """More: help {"tool":"define_lod"} gives the rule in full and a worked example of three LODs.""";

    public const string Example = """{"lod":1,"budget":400,"cuts":[{"part":"Cab","level":0},{"part":"Axle_F","level":0}]}""";

    /// <summary>The answer to <see cref="Example"/> on the rover; a test checks the real one.</summary>
    public const string Output = """{"lod":1,"replaced":false,"budget":400,"triangles":368,"over_budget":false,"lods":[1]}""";

    public const string Reference =
        "A cut {part: P, level: L} covers P and every part under it; {depth: d, level: L} covers every part at depth d or deeper (top level is 0). A covered part draws its newest kept level at or below L (an instance shows its source's), or nothing when it has none. "
        + "{part: P, drop: true} leaves P and its subtree out. A part no cut covers draws live. Where cuts overlap the coarsest wins: a drop beats any level and a lower level beats a higher one. "
        + "An LOD 1 or more with no cuts is accepted and draws the live model. LOD 0 is the live model, defined or not; defining it gives it a budget, and defining it again without one clears it. "
        + "A cut keeps the name of a part that is later deleted (delete_mesh, or a run_script rerun dropping a part); check warns of it and the cut covers nothing. "
        + "Budgets count triangles drawn, instances counted. "
        + "Worked example on the rover, each line a call:\n"
        + "1. open {\"path\":\"samples/rover.carve\"}\n"
        + "2. define_lod {\"lod\":0,\"budget\":2000}\n"
        + "3. define_lod {\"lod\":1,\"budget\":400,\"cuts\":[{\"part\":\"Cab\",\"level\":0},{\"part\":\"Axle_F\",\"level\":0}]}\n"
        + "4. define_lod {\"lod\":2,\"cuts\":[{\"depth\":0,\"level\":0},{\"part\":\"Lamp\",\"drop\":true}]}\n"
        + "5. set_collision {\"level\":0}";

    public static McpServerTool Create() => MeshToolSupport.Create<DefineLodTool>("define_lod", Text, WithVerbosity(new JsonObject
    {
        ["type"] = "object",
        ["properties"] = new JsonObject
        {
            ["lod"] = new JsonObject { ["description"] = "The LOD number, 0 or more; LOD 0 is the live model. An existing one is replaced.", ["type"] = "integer" },
            ["budget"] = new JsonObject { ["description"] = "The most triangles it should draw, 1 or more; left out: none.", ["type"] = "integer" },
            ["cuts"] = new JsonObject
            {
                ["description"] = "LOD 1 or more: each {part or depth, and level or drop: true}.",
                ["type"] = "array",
                ["items"] = new JsonObject
                {
                    ["type"] = "object",
                    ["properties"] = new JsonObject
                    {
                        ["part"] = new JsonObject { ["type"] = "string", ["description"] = "A part; covers it and its subtree." },
                        ["depth"] = new JsonObject { ["type"] = "integer", ["description"] = "Covers every part at this depth or deeper; top level is 0." },
                        ["level"] = new JsonObject { ["type"] = "integer", ["description"] = "The kept level to draw, 0 or more." },
                        ["drop"] = new JsonObject { ["type"] = "boolean", ["description"] = "true leaves the covered parts out." },
                    },
                },
            },
        },
        ["required"] = new JsonArray("lod"),
    }));

    public CallToolResult Run(RequestContext<CallToolRequestParams> context, JsonElement? verbosity = null)
    {
        const string tool = "define_lod";
        var errors = UnknownArguments(tool, context, "lod", "budget", "cuts", "verbosity");
        var how = ReadVerbosity(verbosity, errors);
        var given = PartToolSupport.Arguments(context);
        int number = 0;
        if (!given.TryGetValue("lod", out var l) || l.ValueKind == JsonValueKind.Null) errors.Add("lod: required but missing");
        else if (!TryIndex(l, out number)) errors.Add($"lod: expected a whole number, got {Describe(l)}");
        int? budget = null;
        if (given.TryGetValue("budget", out var b) && b.ValueKind != JsonValueKind.Null)
        {
            if (!TryIndex(b, out var n)) errors.Add($"budget: expected a whole number, got {Describe(b)}");
            else budget = n;
        }
        var cuts = new List<LodCut>();
        if (given.TryGetValue("cuts", out var cs) && cs.ValueKind != JsonValueKind.Null)
        {
            if (cs.ValueKind != JsonValueKind.Array) errors.Add($"cuts: expected a list of cuts, got {Describe(cs)}");
            else
            {
                var k = 0;
                foreach (var x in cs.EnumerateArray()) cuts.Add(ReadCut(x, k++, errors));
            }
        }
        if (errors.Count > 0) return Failed(tool, errors);

        var lod = new Lod(number) { Budget = budget, Cuts = cuts };
        var problems = new List<string>();
        var replaced = false;
        var snapshot = store.Change(tool, model =>
        {
            var found = model.LodProblems(lod);
            if (found.Count > 0)
            {
                problems.AddRange(found.Select(p => $"{p.Field}: {p.Problem}"));
                return (null, null);
            }
            replaced = model.FindLod(number) is not null;
            return (model.WithLod(lod), null);
        }, out var refusal);
        if (snapshot is null) return Failed(tool, problems.Count > 0 ? problems : [refusal!]);
        var model = snapshot.Model;
        var triangles = model.LodTriangles(number);
        return Quiet(Ok(new
        {
            lod = number,
            replaced,
            budget,
            triangles,
            over_budget = LodReport.Over(lod, triangles),
            lods = model.Lods.Select(x => x.Number).ToArray(),
        }), how);
    }

    private static LodCut ReadCut(JsonElement x, int k, List<string> errors)
    {
        var at = $"cuts[{k}]";
        if (x.ValueKind != JsonValueKind.Object) { errors.Add($"{at}: expected {{part or depth, and level or drop}}, got {Describe(x)}"); return new LodCut(); }
        string? part = null;
        int? depth = null, level = null;
        var drop = false;
        foreach (var p in x.EnumerateObject())
        {
            var v = p.Value;
            switch (p.Name)
            {
                case "part":
                    if (v.ValueKind == JsonValueKind.String) part = v.GetString(); else errors.Add($"{at}.part: expected a part name, got {Describe(v)}");
                    break;
                case "depth":
                    if (TryIndex(v, out var d)) depth = d; else errors.Add($"{at}.depth: expected a whole number, got {Describe(v)}");
                    break;
                case "level":
                    if (TryIndex(v, out var lv)) level = lv; else errors.Add($"{at}.level: expected a whole number, got {Describe(v)}");
                    break;
                case "drop":
                    if (v.ValueKind == JsonValueKind.True) drop = true;
                    else errors.Add($"{at}.drop: only true is taken (leave drop out to keep a level), got {Describe(v)}");
                    break;
                default:
                    errors.Add($"{at}.{p.Name}: not a cut argument; a cut takes part or depth, and level or drop");
                    break;
            }
        }
        return new LodCut { Part = part, Depth = depth, Level = level, Drop = drop };
    }
}

public sealed class DeleteLodTool(ModelStore store)
{
    public const string Example = """{"lod":2}""";

    public const string Text =
        "Removes the highest LOD: delete_lod(lod). Removing a middle one is refused, naming the highest, since LOD numbers run from 1 with no gap; so is a number that is not defined, or the model having none. "
        + "One step for undo, one script statement. Returns JSON {removed, lods}: the number removed and the numbers of the LODs left. "
        + "Worked example after define_lod made LODs 1 and 2:\n"
        + ExampleMarker + Example + "\nOutput: {\"removed\":2,\"lods\":[1]}";

    public static McpServerTool Create() => MeshToolSupport.Create<DeleteLodTool>("delete_lod", Text, WithVerbosity(new JsonObject
    {
        ["type"] = "object",
        ["properties"] = new JsonObject { ["lod"] = new JsonObject { ["description"] = "The highest LOD's number.", ["type"] = "integer" } },
        ["required"] = new JsonArray("lod"),
    }));

    public CallToolResult Run(RequestContext<CallToolRequestParams> context, JsonElement? verbosity = null)
    {
        const string tool = "delete_lod";
        var errors = UnknownArguments(tool, context, "lod", "verbosity");
        var how = ReadVerbosity(verbosity, errors);
        var given = PartToolSupport.Arguments(context);
        int number = 0;
        if (!given.TryGetValue("lod", out var l) || l.ValueKind == JsonValueKind.Null) errors.Add("lod: required but missing");
        else if (!TryIndex(l, out number)) errors.Add($"lod: expected a whole number, got {Describe(l)}");
        if (errors.Count > 0) return Failed(tool, errors);
        string? problem = null;
        var snapshot = store.Change(tool, model => (model.WithoutLod(number, out problem), problem), out var refusal);
        if (snapshot is null) return Failed(tool, [refusal ?? problem!]);
        return Quiet(Ok(new { removed = number, lods = snapshot.Model.Lods.Select(x => x.Number).ToArray() }), how);
    }
}

public sealed class SetCollisionTool(ModelStore store)
{
    public const string Example = """{"level":0}""";

    public const string Text =
        "Marks the kept level (keep_level) the collision mesh is made from: set_collision(level), and level: null clears it. "
        + "The collision mesh is each part's newest kept level at or below level, placed in the model at rest, one entry per part (an instance its own); a part with none is left out. "
        + "Refused, with the model unchanged: a missing level (give null to clear), a negative or fractional one, an argument not taken. One step for undo, one script statement. "
        + "Returns JSON {level, parts:[{part, points}]}: the parts the collision mesh takes and each one's distinct points (a hull takes 4 to 256, not all in one plane; check warns of a part that is not convex or breaks that). "
        + "Worked example on the rover's blockout:\n"
        + ExampleMarker + Example + "\nOutput: " + Output;

    /// <summary>The answer to <see cref="Example"/> after define_lod's example on the rover; a test checks the real one.</summary>
    public const string Output =
        """{"level":0,"parts":[{"part":"Chassis","points":8},{"part":"Cab","points":8},{"part":"Mast","points":8},{"part":"Lamp","points":8},{"part":"Wheel_FL","points":16},{"part":"Wheel_FR","points":16},{"part":"Wheel_RL","points":16},{"part":"Wheel_RR","points":16}]}""";

    public static McpServerTool Create() => MeshToolSupport.Create<SetCollisionTool>("set_collision", Text, WithVerbosity(new JsonObject
    {
        ["type"] = "object",
        ["properties"] = new JsonObject { ["level"] = new JsonObject { ["description"] = "The kept level number, 0 or more; null clears the collision level.", ["type"] = new JsonArray("integer", "null") } },
        ["required"] = new JsonArray("level"),
    }));

    public CallToolResult Run(RequestContext<CallToolRequestParams> context, JsonElement? verbosity = null)
    {
        const string tool = "set_collision";
        var errors = UnknownArguments(tool, context, "level", "verbosity");
        var how = ReadVerbosity(verbosity, errors);
        var given = PartToolSupport.Arguments(context);
        int? level = null;
        if (!given.TryGetValue("level", out var l)) errors.Add("level: required but missing; give a level number, or null to clear");
        else if (l.ValueKind != JsonValueKind.Null)
        {
            if (!TryIndex(l, out var n)) errors.Add($"level: expected a whole number or null, got {Describe(l)}");
            else level = n;
        }
        if (errors.Count > 0) return Failed(tool, errors);
        string? problem = null;
        var snapshot = store.Change(tool, model => (model.WithCollisionLevel(level, out problem), problem), out var refusal);
        if (snapshot is null) return Failed(tool, [refusal ?? problem!]);
        return Quiet(Ok(new { level, parts = LodReport.Collision(snapshot.Model).Select(c => new { part = c.Part, points = c.Points }).ToArray() }), how);
    }
}
