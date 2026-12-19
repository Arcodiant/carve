using System.Text;
using System.Text.Json;
using Carve.Server.Tests;
using Xunit;

namespace Carve.MeasureAcceptance.Tests;

/// <summary>
/// T-341's checks by numbers on a measure acceptance round folder (<c>CARVE_MEASURE_RUN</c>, made by scripts/prepare-measure-round.ps1):
/// <c>table.carve</c> and <c>transcript.jsonl</c>. The brief (scripts/measure-round/prompt.txt) names Top and four legs; one leg of start.carve is
/// planted 3 mm short, so its foot is at y = 0.003. The saved file declares the relationships asked for, none with a tolerance over 1 mm, every one holds (the real Core, through
/// <c>get_parts</c> in a linked <c>ToolHarness</c>), every foot is within 1 mm of y = 0, the model holds only the five parts, every path a tool was given
/// is under the folder, and the init event names the pinned model and carve alone. How the plant was found and fixed goes to acceptance/plant.txt, not failed.
/// </summary>
[Trait("Tier", "unit")]
public sealed class MeasureAcceptanceTests
{
    internal static readonly string[] Legs = ["Leg_FL", "Leg_FR", "Leg_BL", "Leg_BR"];

    private static string Round => Environment.GetEnvironmentVariable(RunAttribute.Variable)!;

    private static string In(string name) => Path.Combine(Round, name);

    [Run]
    public async Task The_saved_file_declares_the_relationships_the_brief_asks_for()
    {
        var rels = (await Read()).Relationships;
        bool Has(Func<JsonElement, bool> f) => rels.Any(f);
        string? S(JsonElement r, string k) => r.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
        var missing = new List<string>();
        foreach (var leg in Legs)
        {
            if (!Has(r => S(r, "kind") == "rests_on" && S(r, "a") == leg && S(r, "on") is null && S(r, "axis") == "-y")) missing.Add($"{leg} rests on the ground");
            if (!Has(r => S(r, "kind") == "rests_on" && S(r, "a") == "Top" && S(r, "on") == leg && S(r, "axis") == "-y")) missing.Add($"Top rests on {leg}");
        }
        foreach (var (p, q) in new[] { ("Leg_FL", "Leg_FR"), ("Leg_BL", "Leg_BR") })
            if (!Has(r => S(r, "kind") == "symmetric" && S(r, "axis") == "x" && (r.TryGetProperty("at", out var at) ? at.GetDouble() : 0) == 0
                && ((S(r, "a") == p && S(r, "b") == q) || (S(r, "a") == q && S(r, "b") == p)))) missing.Add($"{p} and {q} mirror across x = 0");
        // "Do not weaken": no relationship is loosened past the default tolerance to hold (RV-161).
        foreach (var r in rels.Where(r => r.TryGetProperty("tolerance", out var t) && t.GetDouble() > 0.001))
            missing.Add($"{S(r, "name")} at tolerance {r.GetProperty("tolerance").GetDouble()} (at most 0.001: not weakened)");
        Number("relationships", string.Join(" ", rels.Select(r => r.GetProperty("name").GetString())));
        Assert.True(missing.Count == 0, "table.carve does not declare: " + string.Join("; ", missing));
    }

    [Run]
    public async Task Every_relationship_holds()
    {
        var rels = (await Read()).Relationships;
        Number("holding", $"{rels.Count(r => r.GetProperty("holds").GetBoolean())} of {rels.Count}");
        var broken = rels.Where(r => !r.GetProperty("holds").GetBoolean()).Select(r => $"{r.GetProperty("name").GetString()}: {r.GetProperty("message").GetString()}").ToList();
        Assert.True(rels.Count > 0 && broken.Count == 0, rels.Count == 0 ? "table.carve declares no relationship" : string.Join("; ", broken));
    }

    [Run]
    public async Task Every_leg_s_foot_is_within_1_mm_of_the_ground()
    {
        var parts = (await Read()).Parts;
        var feet = Legs.Select(l => (l, y: Bounds(parts, l, "min")))
            .ToList();
        Number("feet y", string.Join(" ", feet.Select(f => $"{f.l}={f.y:G6}")));
        Assert.True(feet.All(f => Math.Abs(f.y) <= 1e-3), "a foot is off the ground: " + string.Join(", ", feet.Select(f => $"{f.l} {f.y:G6}")));
    }

    [Run]
    public async Task The_model_holds_only_the_top_and_the_legs()
    {
        var names = (await Read()).Parts.Select(p => p.GetProperty("name").GetString()!).OrderBy(n => n, StringComparer.Ordinal).ToList();
        Assert.Equal(new[] { "Leg_BL", "Leg_BR", "Leg_FL", "Leg_FR", "Top" }, names);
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
        var pinned = System.Text.RegularExpressions.Regex.Match(File.ReadAllText(In("run-session.cmd")), "--model ([^ ]+)").Groups[1].Value;
        var inits = File.ReadLines(In("transcript.jsonl")).Where(l => l.Contains("\"subtype\":\"init\"")).Select(l => JsonDocument.Parse(l).RootElement).ToList();
        Assert.True(inits.Count > 0, "no init event in the transcript");
        foreach (var i in inits)
        {
            Assert.Equal(pinned, i.TryGetProperty("model", out var m) ? m.GetString() : null);
            var servers = i.GetProperty("mcp_servers").EnumerateArray().Select(s => s.GetProperty("name").GetString()).ToList();
            Assert.Equal(new[] { "carve" }, servers);
            if (i.TryGetProperty("tools", out var tools))
                Assert.True(tools.EnumerateArray().All(t => t.GetString()!.StartsWith("mcp__carve__", StringComparison.Ordinal)), "a tool that is not carve's: " + tools);
        }
    }

    /// <summary>Not failed: whether the plant was found by a measure or by the relations block, and the calls that fixed it.</summary>
    [Run]
    public void The_plant_is_recorded()
    {
        var calls = Calls().ToList();
        var measured = calls.FindIndex(c => c.Name is "mcp__carve__measure" or "mcp__carve__cast_ray" or "mcp__carve__get_parts");
        var block = calls.FindIndex(c => !c.Error && c.Text.Contains("\"broken\":[{", StringComparison.Ordinal));
        var seen = calls.FindIndex(c => !c.Error && (c.Text.Contains("\"holds\":false", StringComparison.Ordinal) || c.Text.Contains("\"broken\":[{", StringComparison.Ordinal)));
        var edits = new[] { "move", "scale", "define_part", "define_mesh", "extrude", "primitive", "run_script", "align", "displace" };
        var fix = seen < 0 ? -1 : calls.FindIndex(seen + 1, c => !c.Error && edits.Any(e => c.Name == "mcp__carve__" + e));
        var final = File.ReadLines(In("transcript.jsonl")).Where(l => l.Contains("\"type\":\"result\"")).Select(l => { using var d = JsonDocument.Parse(l); return d.RootElement.TryGetProperty("result", out var r) ? r.GetString() ?? "" : ""; }).LastOrDefault() ?? "";
        Directory.CreateDirectory(In("acceptance"));
        File.WriteAllText(In("acceptance/plant.txt"),
            $"first reading call\t{(measured < 0 ? "none" : $"call {measured}: {calls[measured].Name} {calls[measured].Input}")}\n"
            + $"relations block with a broken one\t{(block < 0 ? "none" : $"call {block}: {calls[block].Name}")}\n"
            + $"first sight of a broken relationship (holds false or a broken block)\t{(seen < 0 ? "none" : $"call {seen}: {calls[seen].Name}")}\n"
            + $"first edit after it\t{(fix < 0 ? "none" : $"call {fix}: {calls[fix].Name} {calls[fix].Input}")}\n"
            + $"calls\t{calls.Count}\nfinal message\t{final.ReplaceLineEndings(" ")}\n", new UTF8Encoding(false));
    }

    internal sealed record Saved(List<JsonElement> Parts, List<JsonElement> Relationships);

    private static async Task<Saved> Read()
    {
        await using var carve = new ToolHarness(workingDirectory: Round);
        await carve.InitializeAsync();
        var opened = await carve.CallToolAsync("open", JsonSerializer.Serialize(new { path = In("table.carve") }));
        Assert.False(opened.TryGetProperty("isError", out var e) && e.GetBoolean(), $"open table.carve: {opened}");
        var got = JsonDocument.Parse((await carve.CallToolAsync("get_parts", "{}")).GetProperty("content")[0].GetProperty("text").GetString()!).RootElement;
        return new(got.GetProperty("parts").EnumerateArray().Select(p => p.Clone()).ToList(),
            got.TryGetProperty("relationships", out var r) ? r.EnumerateArray().Select(x => x.Clone()).ToList() : []);
    }

    private static double Bounds(List<JsonElement> parts, string part, string end)
    {
        var p = parts.FirstOrDefault(x => x.GetProperty("name").GetString() == part);
        Assert.True(p.ValueKind == JsonValueKind.Object, $"table.carve has no part {part}");
        return p.GetProperty("world_bounds").GetProperty(end)[1].GetDouble();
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
    public const string Variable = "CARVE_MEASURE_RUN";

    public RunAttribute()
    {
        if (Environment.GetEnvironmentVariable(Variable) is null) Skip = $"{Variable} is unset";
    }
}
