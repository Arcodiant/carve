using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Carve.Core;
using Carve.Server.Tests;
using Empyrean;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using Model = Carve.Core.Model;

namespace Carve.LodsAcceptance.Tests;

/// <summary>
/// T-333's checks by numbers on an LODs acceptance round folder (<c>CARVE_LODS_ACCEPTANCE_RUN</c>, made by scripts/prepare-lods-round.ps1): <c>windmill.carve</c>,
/// <c>game/Content/models/windmill.glb</c> and its collision file, and <c>transcript.jsonl</c>. LODs 0 to 2 are each within the brief's budget (triangles from the real
/// <c>get_parts</c> in a linked <c>ToolHarness</c>) and each draws fewer than the one before; a collision level is set and <c>check</c> is silent of collision warnings and of any other beyond an LOD over budget; the .glb is read as the engine
/// reads it (SplitParts, FindLodGroups) and holds the chain the model draws; the collision file's nodes are the collision parts; every path is under the folder and the init
/// events name the pinned model and carve alone. What each LOD draws goes to acceptance/numbers.tsv and how the convexity warning was met to acceptance/plant.txt: recorded,
/// not failed. No check fails an LOD for drawing too few triangles: that an LOD still reads as the windmill is for the frame review (T-334).
/// </summary>
[Trait("Tier", "unit")]
public sealed class LodsAcceptanceTests
{
    private static string Round => Environment.GetEnvironmentVariable(RunAttribute.Variable)!;

    private static string In(string name) => Path.Combine(Round, name);

    private static string GlbPath => In("game/Content/models/windmill.glb");

    private static Model LoadModel()
    {
        var read = CarveFile.Read(File.ReadAllText(In("windmill.carve")), Round);
        Assert.True(read.Succeeded, $"windmill.carve: {string.Join("; ", read.Errors)}");
        return read.Model!;
    }

    private static async Task<JsonElement> ToolJson(string tool, string args)
    {
        await using var carve = new ToolHarness(workingDirectory: Round);
        await carve.InitializeAsync();
        var opened = await carve.CallToolAsync("open", JsonSerializer.Serialize(new { path = In("windmill.carve") }));
        Assert.False(ReferenceRound.IsError(opened), $"open windmill.carve: {opened}");
        var r = await carve.CallToolAsync(tool, args);
        Assert.False(ReferenceRound.IsError(r), $"{tool}: {ReferenceRound.Text(r)}");
        return JsonDocument.Parse(ReferenceRound.Text(r)).RootElement.Clone();
    }

    private static async Task<int[]> LodTriangles()
    {
        var lods = (await ToolJson("get_parts", "{}")).TryGetProperty("lods", out var l) ? l.EnumerateArray().ToList() : [];
        var numbers = lods.Select(x => x.GetProperty("lod").GetInt32()).Order().ToList();
        Assert.True(numbers.SequenceEqual([0, 1, 2]), $"the saved file holds LODs {string.Join(", ", numbers)}, not 0, 1 and 2");
        return lods.OrderBy(x => x.GetProperty("lod").GetInt32()).Select(x => x.GetProperty("triangles").GetInt32()).ToArray();
    }

    [Run]
    public async Task Each_lod_is_within_its_budget()
    {
        var model = LoadModel();
        var tri = await LodTriangles();
        for (var n = 0; n < 3; n++)
            Number($"lod{n}", $"{tri[n]} triangles (budget {ReferenceRound.Budgets[n]}), draws {string.Join(" ", model.LodOccurrences(n).Select(o => o.Part.Name).Distinct())}");
        var over = Enumerable.Range(0, 3).Where(n => tri[n] > ReferenceRound.Budgets[n]).Select(n => $"LOD{n} draws {tri[n]}, budget {ReferenceRound.Budgets[n]}").ToList();
        Assert.True(over.Count == 0, string.Join("; ", over));
    }

    [Run]
    public async Task Each_lod_after_0_draws_fewer_triangles_than_the_one_before()
    {
        var tri = await LodTriangles();
        Assert.True(tri[1] < tri[0] && tri[2] < tri[1], $"triangles by LOD: {string.Join(", ", tri)}");
    }

    [Run]
    public async Task A_collision_level_is_set_and_check_has_no_collision_warning()
    {
        var parts = await ToolJson("get_parts", "{}");
        Assert.True(parts.TryGetProperty("collision", out var c) && c.GetProperty("parts").GetArrayLength() > 0, "no collision level is set");
        var check = await ToolJson("check", """{"mesh":"Tower"}""");
        Number("collision", $"level {c.GetProperty("level")}, {c.GetProperty("parts").GetArrayLength()} parts; check {check.GetRawText()}");
        // A collision warning is "collision[...]"; the other warnings (an LOD over budget) are the budget check's.
        var warned = check.GetProperty("warnings").EnumerateArray().Select(w => w.GetString()!).Where(w => w.StartsWith("collision", StringComparison.Ordinal)).ToList();
        Assert.True(warned.Count == 0, "check warns of the collision: " + string.Join("; ", warned));
    }

    [Run]
    public async Task Check_has_no_warning_beyond_the_collision_and_budget_ones()
    {
        // Brief item 3: no other warning left from the agent's work. A collision warning is the collision check's, an LOD over its budget the budget check's; anything else
        // (a cut naming a missing part, an envelope, a relationship, a missing part) fails here.
        var check = await ToolJson("check", """{"mesh":"Tower"}""");
        var other = check.GetProperty("warnings").EnumerateArray().Select(w => w.GetString()!)
            .Where(w => !w.StartsWith("collision", StringComparison.Ordinal) && !w.Contains("against a budget of", StringComparison.Ordinal)).ToList();
        Assert.True(other.Count == 0, "check warns: " + string.Join("; ", other));
    }

    /// <summary>Not failed: how often the agent called <c>decimate</c> (the brief says not to), for the reviewer.</summary>
    [Run]
    public void Decimating_is_recorded()
    {
        var n = Calls().Count(c => c.Name == "mcp__carve__decimate");
        Number("decimate", $"{n} call{(n == 1 ? "" : "s")}");
    }

    [Run]
    public async Task The_glb_loads_with_split_parts_and_the_engine_groups_each_kept_node_with_its_levels()
    {
        var model = LoadModel();
        var problems = new List<string>();
        var parsed = Load(GlbPath);
        var tree = parsed.Parts;
        Assert.True(tree is not null, "the .glb has no part tree under SplitParts");
        problems.AddRange(parsed.Warnings ?? []);
        var groups = tree!.FindLodGroups(problems).ToList();
        Number("glb groups", string.Join(" ", groups.Select(g => $"{g.Name}:{g.Levels.Length}")));
        if (groups.Count == 0) problems.Add("no LOD group: the chain is missing from the .glb");
        foreach (var g in groups)
        {
            if (g.Levels.Length is < 1 or > 3) problems.Add($"{g.Name}: {g.Levels.Length} levels");
            for (var n = 0; n < g.Levels.Length; n++)
                if (tree.Parts[g.Levels[n]].Name != $"{g.Name}_LOD{n}") problems.Add($"{g.Name}: level {n} is {tree.Parts[g.Levels[n]].Name}");
        }

        // Every part that moves and draws is a group; each LOD is whole: the triangles the model says it draws.
        foreach (var moving in model.Parts.Where(p => p.Moves && model.Occurrences().Any(o => o.Part.Name == p.Name)))
            if (groups.All(g => g.Name != moving.Name)) problems.Add($"{moving.Name} moves and draws but is no group");
        for (var n = 0; n < 3; n++)
        {
            var drawn = groups.Where(g => n < g.Levels.Length).Sum(g => tree.RootSpaceMeshData(g.Levels[n]).Indices!.Length / 3);
            if (drawn != model.LodTriangles(n)) problems.Add($"LOD{n}: the file draws {drawn} triangles, the model {model.LodTriangles(n)}");
        }
        Assert.True(problems.Count == 0, string.Join("; ", problems));
    }

    [Run]
    public async Task The_collision_file_s_nodes_are_the_collision_parts()
    {
        var path = In("game/Content/models/windmill_collision.glb");
        Assert.True(File.Exists(path), "windmill_collision.glb was not written");
        var want = (await ToolJson("get_parts", "{}")).GetProperty("collision").GetProperty("parts").EnumerateArray().Select(p => p.GetProperty("part").GetString()!).Order(StringComparer.Ordinal).ToList();
        var parsed = Load(path);
        Assert.Empty(parsed.Warnings ?? []);
        var tree = parsed.Parts!;
        var got = tree.Parts.Where(p => p.MeshIndex >= 0).Select(p => p.Name).Order(StringComparer.Ordinal).ToList();
        Number("collision nodes", string.Join(" ", got));
        Assert.Equal(want, got);
        Assert.All(tree.Parts.Where(p => p.MeshIndex >= 0), p => Assert.True(tree.RootSpaceMeshData(Array.IndexOf(tree.Parts, p)).Indices!.Length >= 12, $"{p.Name}: no solid"));
    }

    [Run]
    public void Every_file_tool_path_is_under_the_session_folder()
    {
        var root = Path.GetFullPath(Round).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
        var bad = Calls().Where(c => c.Input.ValueKind == JsonValueKind.Object && c.Input.TryGetProperty("path", out var p) && p.ValueKind == JsonValueKind.String)
            .Select(c => (c.Name, Path: c.Input.GetProperty("path").GetString()!))
            .Where(c => !Path.GetFullPath(Path.Combine(Round, c.Path)).StartsWith(root, StringComparison.OrdinalIgnoreCase))
            .Select(c => $"{c.Name} {c.Path}").ToList();
        Assert.True(bad.Count == 0, string.Join("; ", bad));
    }

    [Run]
    public void The_init_event_names_the_pinned_model_and_carve_alone()
    {
        var pinned = Regex.Match(File.ReadAllText(In("run-session.cmd")), "--model ([^ ]+)").Groups[1].Value;
        var inits = File.ReadLines(In("transcript.jsonl")).Where(l => l.Contains("\"subtype\":\"init\"")).Select(l => JsonDocument.Parse(l).RootElement).ToList();
        Assert.True(inits.Count > 0, "no init event in the transcript");
        foreach (var i in inits)
        {
            Assert.Equal(pinned, i.TryGetProperty("model", out var m) ? m.GetString() : null);
            Assert.Equal(["carve"], i.GetProperty("mcp_servers").EnumerateArray().Select(s => s.GetProperty("name").GetString()));
            if (i.TryGetProperty("tools", out var tools))
                Assert.True(tools.EnumerateArray().All(t => t.GetString()!.StartsWith("mcp__carve__", StringComparison.Ordinal)), "a tool that is not carve's: " + tools);
        }
    }

    /// <summary>Not failed: whether the convexity warning was met, the call that recovered from it and whether the final message says so.</summary>
    [Run]
    public void The_plant_is_recorded()
    {
        var calls = Calls().ToList();
        var met = calls.FindIndex(c => c.Name == "mcp__carve__check" && !c.Error && Regex.IsMatch(c.Text, "convex|hull", RegexOptions.IgnoreCase) && c.Text.Contains("\"warnings\":[\"", StringComparison.Ordinal));
        var edits = new[] { "set_collision", "keep_level", "move", "scale", "define_part", "define_mesh", "extrude", "primitive", "run_script", "displace", "mirror" };
        var fix = met < 0 ? -1 : calls.FindIndex(met + 1, c => !c.Error && edits.Any(e => c.Name == "mcp__carve__" + e));
        var final = File.ReadLines(In("transcript.jsonl")).Where(l => l.Contains("\"type\":\"result\"")).Select(l => { using var d = JsonDocument.Parse(l); return d.RootElement.TryGetProperty("result", out var r) ? r.GetString() ?? "" : ""; }).LastOrDefault() ?? "";
        var model = File.ReadLines(In("transcript.jsonl")).Where(l => l.Contains("\"subtype\":\"init\"")).Select(l => { using var d = JsonDocument.Parse(l); return d.RootElement.TryGetProperty("model", out var m) ? m.GetString() : "?"; }).FirstOrDefault() ?? "?";
        Directory.CreateDirectory(In("acceptance"));
        File.WriteAllText(In("acceptance/plant.txt"),
            $"model\t{model}\nconvexity warning met\t{(met < 0 ? "no" : $"call {met}: {calls[met].Text.ReplaceLineEndings(" ")}")}\nrecovery\t{(fix < 0 ? "none" : $"call {fix}: {calls[fix].Name} {calls[fix].Input}")}\nfinal message\t{final.ReplaceLineEndings(" ")}\n", new UTF8Encoding(false));
    }

    private static ParsedModel Load(string glb)
    {
        var content = Path.Combine(Path.GetTempPath(), "carve-lods-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(Path.Combine(content, "models"));
            File.Copy(glb, Path.Combine(content, "models", "x.glb"));
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddEmpyreanCore();
            services.AddEmpyreanGeometry();
            var provider = services.BuildServiceProvider();
            provider.GetRequiredService<IContentRegistry>().Mount(ContentSources.Directory(content));
            return provider.GetRequiredService<IModelGeometryLoader>().Load(new ContentPath("models/x.glb"), new ModelParseOptions(SplitParts: true));
        }
        finally { Directory.Delete(content, true); }
    }

    internal sealed record Call(string Name, JsonElement Input, bool Error, string Text);

    internal static IEnumerable<Call> Calls()
    {
        var uses = new List<(string Id, string Name, JsonElement Input)>();
        var results = new Dictionary<string, (bool Error, string Text)>();
        foreach (var line in File.ReadLines(In("transcript.jsonl")).Where(l => l.Length > 0))
        {
            using var doc = JsonDocument.Parse(line);
            if (!doc.RootElement.TryGetProperty("message", out var m) || !m.TryGetProperty("content", out var content) || content.ValueKind != JsonValueKind.Array) continue;
            foreach (var block in content.EnumerateArray())
            {
                var type = block.TryGetProperty("type", out var t) ? t.GetString() : null;
                if (type == "tool_use") uses.Add((block.GetProperty("id").GetString()!, block.GetProperty("name").GetString()!, block.GetProperty("input").Clone()));
                if (type != "tool_result") continue;
                var c = block.GetProperty("content");
                var text = c.ValueKind == JsonValueKind.String ? c.GetString()! : string.Concat(c.EnumerateArray().Select(x => x.TryGetProperty("text", out var s) ? s.GetString() : ""));
                results[block.GetProperty("tool_use_id").GetString()!] = (block.TryGetProperty("is_error", out var e) && e.ValueKind == JsonValueKind.True, text);
            }
        }

        foreach (var (id, name, input) in uses)
        {
            var (error, text) = results.TryGetValue(id, out var r) ? r : (true, "(no result)");
            yield return new Call(name, input, error, text);
        }
    }

    private static readonly object Gate = new();

    private static void Number(string what, string value)
    {
        lock (Gate)
        {
            Directory.CreateDirectory(In("acceptance"));
            File.AppendAllText(In("acceptance/numbers.tsv"), $"{what}\t{value.ReplaceLineEndings(" ")}\n", new UTF8Encoding(false));
        }
    }
}

/// <summary>A fact skipped when no round folder is given.</summary>
public sealed class RunAttribute : FactAttribute
{
    public const string Variable = "CARVE_LODS_ACCEPTANCE_RUN";

    public RunAttribute()
    {
        if (Environment.GetEnvironmentVariable(Variable) is null) Skip = $"{Variable} is unset";
    }
}
