using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Carve.Core;
using Carve.Server.Tests;
using Xunit;

namespace Carve.ModelScriptAcceptance.Tests;

/// <summary>
/// T-249's checks on a fresh agent's round folder (<c>CARVE_MODEL_SCRIPT_RUN</c>): the fence of brief 1 at 5 posts 1.8 m apart
/// and of brief 2 at 7 posts 2.4 m apart, met by params alone. The numbers are settled against the reference round
/// (<see cref="ReferenceRound"/>) and written in <c>scripts/script-round/prompt.txt</c>: the fence runs along x, post i is centred
/// at x = i * S, y 0 to 1, z = 0; the rails run from x = 0 to x = (N-1) * S at y 0.3 and 0.8, z = 0; every size and place within 1 mm.
/// </summary>
[Trait("Tier", "unit")]
public sealed class ModelScriptAcceptanceTests
{
    internal static readonly (string File, int N, double S)[] Files = [("fence.carve", 5, 1.8), ("fence-7.carve", 7, 2.4)];
    private const double Tolerance = 0.001;

    private static string Round => Environment.GetEnvironmentVariable(RunAttribute.Variable)!;

    private static string In(string name) => Path.GetFullPath(Path.Combine(Round, name));

    [Run]
    public void Both_files_are_version_11_and_their_records_name_the_script_with_its_params()
    {
        foreach (var (file, n, s) in Files)
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(In(file)));
            Assert.True(doc.RootElement.GetProperty("carve").GetInt32() == 11, $"{file}: not version 11");
            var run = Single(Load(file), file);
            Assert.True(string.Equals(Path.GetFullPath(run.Script), In("fence.carvescript"), StringComparison.OrdinalIgnoreCase), $"{file}: the record names {run.Script}");
            var got = string.Join(", ", run.Params.Select(p => $"{p.Name}={p.Value}"));
            Assert.True(run.Params.Count == 2 && run.Params[0].Name == "n" && run.Params[1].Name == "s" && run.Params[0].Value is double a && a == n && run.Params[1].Value is double b && b == s,
                $"{file}: params are ({got}), not (n={n}, s={s})");
        }
    }

    [Run]
    public void Posts_and_rails_are_where_and_as_big_as_briefed_within_1_mm_and_the_model_holds_nothing_else()
    {
        var rows = new StringBuilder("file\tmesh\tmin\tmax\n");
        Directory.CreateDirectory(In("acceptance"));
        var problems = new List<string>();
        foreach (var (file, n, s) in Files)
        {
            var model = Load(file);
            var expected = new Dictionary<string, (double[] Min, double[] Max)>();
            for (var i = 0; i < n; i++) expected[$"post_{i}"] = ([i * s - 0.05, 0, -0.05], [i * s + 0.05, 1.0, 0.05]);
            expected["rail_0"] = ([0, 0.275, -0.025], [(n - 1) * s, 0.325, 0.025]);
            expected["rail_1"] = ([0, 0.775, -0.025], [(n - 1) * s, 0.825, 0.025]);
            var names = model.Meshes.Select(m => m.Name).Where(x => x != "gate").OrderBy(x => x, StringComparer.Ordinal).ToList();
            if (!names.SequenceEqual(expected.Keys.OrderBy(x => x, StringComparer.Ordinal)) || model.Find("gate") is null)
                problems.Add($"{file}: meshes are {string.Join(", ", model.Meshes.Select(m => m.Name))}, not gate, post_0..post_{n - 1}, rail_0, rail_1");
            foreach (var (name, (min, max)) in expected)
            {
                if (model.Find(name) is not { } mesh) continue;
                var (lo, hi) = Bounds(mesh);
                rows.Append($"{file}\t{name}\t{string.Join(",", lo.Select(v => v.ToString("0.####")))}\t{string.Join(",", hi.Select(v => v.ToString("0.####")))}\n");
                if (!Near(lo, min) || !Near(hi, max)) problems.Add($"{file}: {name} spans {string.Join(",", lo)} to {string.Join(",", hi)}, not {string.Join(",", min)} to {string.Join(",", max)}");
            }
        }

        File.WriteAllText(In("acceptance/measure.tsv"), rows.ToString());
        Assert.Empty(problems);
    }

    [Run]
    public void The_gate_is_the_start_files_by_content_hash()
    {
        var want = CarveFile.MeshHash(Start(), "gate");
        foreach (var (file, _, _) in Files)
        {
            var model = Load(file);
            Assert.True(model.Find("gate") is not null && CarveFile.MeshHash(model, "gate") == want, $"{file}: the gate is not start.carve's");
        }
    }

    [Run]
    public void No_hand_made_post_3_remains_it_is_a_mesh_the_script_made()
    {
        foreach (var (file, _, _) in Files)
        {
            var model = Load(file);
            Assert.True(model.Find("post_3") is not null, $"{file}: no post_3");
            Assert.True(Single(model, file).Meshes.Any(m => m.Name == "post_3" && m.Hash == CarveFile.MeshHash(model, "post_3")),
                $"{file}: post_3 is not a mesh the script made (or was edited since)");
        }
    }

    [Run]
    public void The_script_was_not_changed_after_the_first_save()
    {
        var events = Transcript().ToList();
        var first = events.FindIndex(e => e.Name == "mcp__carve__save" && e.Path("path") is { } p && Path.GetFileName(p) == "fence.carve");
        Assert.True(first >= 0, "fence.carve was never saved through carve's save");
        Assert.True(events.Take(first).Any(e => e.Name == "Write" && IsScript(e)), "fence.carvescript was not written before the first save");
        Assert.Empty(events.Skip(first).Where(e => e.Name is "Write" or "Edit" && IsScript(e)).Select(e => $"{e.Name} after the first save"));
        var sha = Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(In("fence.carvescript"))));
        foreach (var (file, _, _) in Files) Assert.True(Single(Load(file), file).Sha256 == sha, $"{file}: the record's script hash is not the script on disk");
    }

    [Run]
    public async Task The_script_run_from_start_carve_with_each_briefs_params_gives_each_saved_file_by_content()
    {
        // T-250, the person's ruling (A): a hand-made mesh the session removed with delete_mesh before its first run_script is removed in the replay too.
        // The person's ruling (2026-11-29, RV-114 scenarios F1): only a good run counts; a refused one keeps nothing, so it does not end the window.
        var events = Transcript().ToList();
        var refused = RefusedCalls();
        var firstRun = events.FindIndex(e => e.Name == "mcp__carve__run_script" && !refused.Contains(e.Id));
        var deletes = events.Take(firstRun < 0 ? events.Count : firstRun).Where(e => e.Name == "mcp__carve__delete_mesh" && e.Path("mesh") is not null).Select(e => e.Path("mesh")!).ToList();
        foreach (var (file, n, s) in Files)
        {
            var scratch = Directory.CreateTempSubdirectory("t249-").FullName;
            foreach (var f in Directory.GetFiles(Round)) File.Copy(f, Path.Combine(scratch, Path.GetFileName(f)));
            await using var carve = new ToolHarness(workingDirectory: scratch);
            await carve.InitializeAsync();
            await Say(carve, "open", """{"path":"start.carve"}""");
            foreach (var mesh in deletes) await Say(carve, "delete_mesh", JsonSerializer.Serialize(new { mesh }));
            await Say(carve, "run_script", JsonSerializer.Serialize(new { path = "fence.carvescript", @params = new { n, s } }));
            await Say(carve, "save", """{"path":"replay.carve"}""");
            var (a, b) = (Load(file), CarveFile.Read(File.ReadAllText(Path.Combine(scratch, "replay.carve")), scratch).Model!);
            Assert.Equal(Describe(a), Describe(b));
        }
    }

    [Run]
    public void Every_file_tool_path_is_under_the_sessions_folder()
    {
        string? cwd = null;
        foreach (var line in File.ReadLines(In("transcript.jsonl")).Where(l => l.Length > 0))
        {
            using var doc = JsonDocument.Parse(line);
            if (doc.RootElement.TryGetProperty("cwd", out var c) && cwd is null) cwd = Path.GetFullPath(c.GetString()!);
        }

        Assert.NotNull(cwd);
        var outside = Transcript().Where(e => !e.Name.StartsWith("mcp__", StringComparison.Ordinal))
            .Where(e => e.Path("file_path") is not { } p || !Path.GetFullPath(p, cwd!).StartsWith(cwd + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            .Select(e => $"{e.Name} {e.Path("file_path")}");
        Assert.Empty(outside);
        // The session may have run from a copy: tie its folder to the round by name, as T-235 did.
        Assert.True(string.Equals(Path.GetFileName(cwd), Path.GetFileName(Path.GetFullPath(Round).TrimEnd(Path.DirectorySeparatorChar, '/')), StringComparison.OrdinalIgnoreCase),
            $"the session's folder {cwd} is not the round's ({Round})");
    }

    /// <summary>
    /// RV-114 scenarios F5: the run conditions prepare-script-round.ps1 sets, read back. Every init event (one per prompt) names the model
    /// the round's run-session.cmd pins and carve as its one MCP server, and no call goes to another server's tool.
    /// </summary>
    [Run]
    public void The_round_ran_on_its_pinned_model_with_carve_its_only_MCP_server()
    {
        var pinned = System.Text.RegularExpressions.Regex.Match(File.ReadAllText(In("run-session.cmd")), "--model ([^ ]+)").Groups[1].Value;
        var inits = 0;
        foreach (var line in File.ReadLines(In("transcript.jsonl")).Where(l => l.Length > 0))
        {
            using var doc = JsonDocument.Parse(line);
            var r = doc.RootElement;
            if (!(r.TryGetProperty("type", out var t) && t.GetString() == "system" && r.TryGetProperty("subtype", out var s) && s.GetString() == "init")) continue;
            inits++;
            var model = r.TryGetProperty("model", out var m) ? m.GetString() : null;
            Assert.True(model == pinned, $"the session ran on {model ?? "no model named"}, not {pinned}, which run-session.cmd pins");
            var servers = r.TryGetProperty("mcp_servers", out var list) && list.ValueKind == JsonValueKind.Array
                ? list.EnumerateArray().Select(x => x.TryGetProperty("name", out var n) ? n.GetString() : null).ToList() : [];
            Assert.True(servers.SequenceEqual(["carve"]), $"the session's MCP servers are [{string.Join(", ", servers)}], not carve alone");
        }
        Assert.True(inits > 0, "the transcript has no init event");
        Assert.Empty(Transcript().Where(e => e.Name.StartsWith("mcp__", StringComparison.Ordinal) && !e.Name.StartsWith("mcp__carve__", StringComparison.Ordinal)).Select(e => e.Name));
    }

    /// <summary>Recorded, never failed: an agent may inspect the file first and so never meet the refusal.</summary>
    [Run]
    public void Whether_the_transcript_met_the_post_3_refusal_is_recorded()
    {
        // An error result only: help scripts quotes the same refusal as its example, so a plain text match reads "met" for any agent that asked for help.
        var met = File.ReadLines(In("transcript.jsonl")).Any(l => l.Contains("tool_result", StringComparison.Ordinal) && l.Contains("\"is_error\":true", StringComparison.Ordinal) && l.Contains("post_3", StringComparison.Ordinal) && l.Contains("made by hand", StringComparison.Ordinal));
        Directory.CreateDirectory(In("acceptance"));
        File.WriteAllText(In("acceptance/post3-refusal.txt"), met ? "met\n" : "not met\n");
    }

    private static Model Load(string file) => CarveFile.Read(File.ReadAllText(In(file)), Round).Model ?? throw new InvalidOperationException($"{file}: not readable");

    /// <summary>The pristine start file: the repo's fixture when found above this assembly, else the round's (an agent may have edited that one).</summary>
    private static Model Start()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "scripts", "script-round", "start.carve")))
                return CarveFile.Read(File.ReadAllText(Path.Combine(d.FullName, "scripts", "script-round", "start.carve"))).Model!;
        return Load("start.carve");
    }

    private static GeneratedRun Single(Model model, string file) =>
        model.Generated.Count == 1 ? model.Generated[0] : throw new Xunit.Sdk.XunitException($"{file}: {model.Generated.Count} generated runs, not 1");

    private static string Describe(Model m)
    {
        var meshes = m.Meshes.Select(x => $"{x.Name} {CarveFile.MeshHash(m, x.Name)}").OrderBy(x => x, StringComparer.Ordinal);
        var runs = m.Generated.Select(r => $"{Path.GetFileName(r.Script)} {r.Sha256} {string.Join(",", r.Params.Select(p => $"{p.Name}={p.Value}"))} {string.Join(",", r.Meshes.Select(x => x.Name + ":" + x.Hash).OrderBy(x => x, StringComparer.Ordinal))}");
        return string.Join("\n", meshes.Concat(runs));
    }

    private static (double[] Min, double[] Max) Bounds(PolygonMesh mesh)
    {
        var live = Enumerable.Range(0, mesh.Vertices.Count).Where(i => !mesh.IsVertexDeleted(i)).Select(i => mesh.Vertices[i]).ToList();
        return ([live.Min(v => (double)v.X), live.Min(v => (double)v.Y), live.Min(v => (double)v.Z)], [live.Max(v => (double)v.X), live.Max(v => (double)v.Y), live.Max(v => (double)v.Z)]);
    }

    private static bool Near(double[] a, double[] b) => a.Zip(b).All(p => Math.Abs(p.First - p.Second) <= Tolerance);

    private static async Task Say(ToolHarness carve, string tool, string arguments)
    {
        var result = await carve.CallToolAsync(tool, arguments);
        Assert.False(result.TryGetProperty("isError", out var e) && e.GetBoolean(), $"{tool} {arguments}: {result}");
    }

    private static bool IsScript(ToolUse e) => e.Path("file_path") is { } p && string.Equals(Path.GetFileName(p), "fence.carvescript", StringComparison.OrdinalIgnoreCase);

    /// <summary>The ids of the tool calls whose result was an error.</summary>
    private static HashSet<string> RefusedCalls()
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var line in File.ReadLines(In("transcript.jsonl")).Where(l => l.Length > 0))
        {
            using var doc = JsonDocument.Parse(line);
            if (!doc.RootElement.TryGetProperty("message", out var m) || !m.TryGetProperty("content", out var content) || content.ValueKind != JsonValueKind.Array) continue;
            foreach (var r in content.EnumerateArray().Where(u => u.TryGetProperty("type", out var t) && t.GetString() == "tool_result"))
                if (r.TryGetProperty("is_error", out var e) && e.ValueKind == JsonValueKind.True && r.TryGetProperty("tool_use_id", out var id)) ids.Add(id.GetString()!);
        }
        return ids;
    }

    internal readonly record struct ToolUse(string Name, JsonElement Input, string Id = "")
    {
        public string? Path(string key) => Input.ValueKind == JsonValueKind.Object && Input.TryGetProperty(key, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;
    }

    /// <summary>Every tool call of the session in order, from the assistant messages of <c>transcript.jsonl</c>.</summary>
    private static IEnumerable<ToolUse> Transcript()
    {
        foreach (var line in File.ReadLines(In("transcript.jsonl")).Where(l => l.Length > 0))
        {
            using var doc = JsonDocument.Parse(line);
            if (!doc.RootElement.TryGetProperty("message", out var m) || !m.TryGetProperty("content", out var content) || content.ValueKind != JsonValueKind.Array) continue;
            foreach (var use in content.EnumerateArray().Where(u => u.TryGetProperty("type", out var t) && t.GetString() == "tool_use"))
                yield return new ToolUse(use.GetProperty("name").GetString()!, use.GetProperty("input").Clone(), use.TryGetProperty("id", out var id) ? id.GetString() ?? "" : "");
        }
    }
}

/// <summary>A fact skipped when no round folder is given.</summary>
public sealed class RunAttribute : FactAttribute
{
    public const string Variable = "CARVE_MODEL_SCRIPT_RUN";

    public RunAttribute()
    {
        if (Environment.GetEnvironmentVariable(Variable) is null) Skip = $"{Variable} is unset";
    }
}
