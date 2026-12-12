using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Carve.Core;
using Carve.Server.Tests;
using Xunit;

namespace Carve.PartsFunctionsAcceptance.Tests;

/// <summary>
/// T-296's checks on a fresh agent's round folder (<c>CARVE_PARTS_FUNCTIONS_RUN</c>): the room of brief 1 (<c>room.carve</c>, <c>room.glb</c>) and
/// of brief 2 (<c>room-2.carve</c>, <c>room-2.glb</c>), whose beams hang 50 mm lower from the same ceiling line. The numbers are settled against the
/// reference round (<see cref="ReferenceRound"/>) and written in <c>scripts/parts-round/prompt.txt</c>; every size and place is held to 1 mm.
/// </summary>
[Trait("Tier", "unit")]
public sealed class PartsFunctionsAcceptanceTests
{
    internal static readonly (string Carve, string Glb, double Depth)[] Files = [("room.carve", "room.glb", 0.25), ("room-2.carve", "room-2.glb", 0.30)];
    private const double Tolerance = 0.001;
    private const string Script = "room.carvescript";

    private static string Round => Environment.GetEnvironmentVariable(RunAttribute.Variable)!;

    private static string In(string name) => Path.GetFullPath(Path.Combine(Round, name));

    private static Model Load(string file) => CarveFile.Read(File.ReadAllText(In(file)), Round).Model ?? throw new InvalidOperationException($"{file}: not readable");

    private static IEnumerable<string> Beams => Enumerable.Range(0, 5).Select(i => $"beam_{i}");

    private static IEnumerable<string> PartNames => ["floor", .. Beams, "door", "shutter_left", "shutter_right"];

    /// <summary>The brief's world bounds, by part name, for beams of this depth.</summary>
    private static Dictionary<string, (double[] Min, double[] Max)> Spec(double depth)
    {
        var spec = new Dictionary<string, (double[], double[])>
        {
            ["floor"] = ([0, -0.1, 0], [6, 0, 4]),
            ["door"] = ([-0.05, 0, 1.55], [0, 2.1, 2.45]),
            ["shutter_left"] = ([1.0, 1.0, -0.05], [1.6, 2.2, 0.02]),
            ["shutter_right"] = ([4.4, 1.0, -0.05], [5.0, 2.2, 0.02]),
        };
        for (var i = 0; i < 5; i++) spec[$"beam_{i}"] = ([0.4 + 1.25 * i, 3.0 - depth, 0], [0.6 + 1.25 * i, 3.0, 4]);
        return spec;
    }

    [Run]
    public void Both_files_hold_the_briefs_parts_and_nothing_else_each_within_1_mm_of_its_bounds()
    {
        var rows = new StringBuilder("file\tpart\tmin\tmax\n");
        Directory.CreateDirectory(In("acceptance"));
        var problems = new List<string>();
        foreach (var (file, _, depth) in Files)
        {
            var model = Load(file);
            var names = model.Parts.Select(p => p.Name).OrderBy(x => x, StringComparer.Ordinal).ToList();
            if (!names.SequenceEqual(PartNames.OrderBy(x => x, StringComparer.Ordinal))) problems.Add($"{file}: parts are {string.Join(", ", names)}, not {string.Join(", ", PartNames)}");
            foreach (var (name, (min, max)) in Spec(depth))
            {
                if (model.FindPart(name) is null) continue;
                var (lo, hi) = Bounds(World(model, name));
                rows.Append($"{file}\t{name}\t{string.Join(",", lo.Select(v => v.ToString("0.####")))}\t{string.Join(",", hi.Select(v => v.ToString("0.####")))}\n");
                if (!Near(lo, min) || !Near(hi, max)) problems.Add($"{file}: {name} spans {string.Join(",", lo)} to {string.Join(",", hi)}, not {string.Join(",", min)} to {string.Join(",", max)}");
            }
        }

        File.WriteAllText(In("acceptance/measure.tsv"), rows.ToString());
        Assert.Empty(problems);
    }

    [Run]
    public void The_beams_are_instances_of_one_owner_in_both_files()
    {
        foreach (var (file, _, _) in Files)
        {
            var model = Load(file);
            var parts = Beams.Select(b => model.FindPart(b)).ToList();
            Assert.True(parts.All(p => p is not null), $"{file}: a beam is missing");
            var owners = parts.Where(p => p!.InstanceOf is null).Select(p => p!.Name).ToList();
            Assert.True(owners.Count == 1, $"{file}: {owners.Count} beams own a mesh ({string.Join(", ", owners)}), not 1");
            Assert.Empty(parts.Where(p => p!.InstanceOf is not null && p.InstanceOf != owners[0]).Select(p => $"{file}: {p!.Name} is an instance of {p.InstanceOf}, not {owners[0]}"));
        }
    }

    [Run]
    public void The_shutters_are_mirror_images_in_world_space_with_no_negative_scale()
    {
        foreach (var (file, _, _) in Files)
        {
            var model = Load(file);
            foreach (var part in model.Parts) Assert.True(part.Scale.X > 0 && part.Scale.Y > 0 && part.Scale.Z > 0, $"{file}: {part.Name} has scale {part.Scale}");
            var left = World(model, "shutter_left");
            var right = World(model, "shutter_right");
            var mirrored = left.Select(v => new Vector3(6f - v.X, v.Y, v.Z)).ToList();
            Assert.True(Covers(mirrored, right) && Covers(right, mirrored), $"{file}: shutter_right is not shutter_left mirrored across x = 3");
            // a shutter symmetric about its own centre is its own mirror image, so a translated copy would pass the check above: the pair must be handed, not symmetric
            var centre = (left.Min(v => v.X) + left.Max(v => v.X)) / 2;
            var selfMirrored = left.Select(v => new Vector3(2 * centre - v.X, v.Y, v.Z)).ToList();
            Assert.True(!(Covers(selfMirrored, left) && Covers(left, selfMirrored)), $"{file}: shutter_left is symmetric about its own centre, so the pair cannot be told from translated copies");
            Assert.True(left.Any(v => Vector3.Distance(v, new Vector3(1.55f, 1.55f, -0.05f)) <= Tolerance), $"{file}: shutter_left's latch is not against its inner edge");
        }
    }

    [Run]
    public async Task Each_file_is_what_its_script_gives_from_clear_by_content()
    {
        var disk = File.ReadAllText(In(Script));
        var before = ScriptBefore(disk);
        foreach (var (file, text) in new[] { ("room.carve", before), ("room-2.carve", disk) })
        {
            var scratch = Directory.CreateTempSubdirectory("t296-").FullName;
            File.WriteAllText(Path.Combine(scratch, Script), text);
            await using var carve = new ToolHarness(workingDirectory: scratch);
            await carve.InitializeAsync();
            await Say(carve, "clear", "{}");
            await Say(carve, "run_script", JsonSerializer.Serialize(new { path = Script }));
            await Say(carve, "save", """{"path":"replay.carve"}""");
            var (a, b) = (Load(file), CarveFile.Read(File.ReadAllText(Path.Combine(scratch, "replay.carve")), scratch).Model!);
            Assert.Equal(Describe(b), Describe(a));
        }
    }

    [Run]
    public void Between_the_two_files_every_beams_depth_grew_by_50_mm_with_its_top_in_place_and_nothing_else_changed()
    {
        var (one, two) = (Load("room.carve"), Load("room-2.carve"));
        var problems = new List<string>();
        foreach (var name in PartNames)
        {
            var (a, b) = (one.FindPart(name), two.FindPart(name));
            if (a is null || b is null) { problems.Add($"{name}: missing"); continue; }
            var (lo1, hi1) = Bounds(World(one, name));
            var (lo2, hi2) = Bounds(World(two, name));
            if (name.StartsWith("beam_", StringComparison.Ordinal))
            {
                var want = new[] { lo1[0], lo1[1] - 0.05, lo1[2] };
                if (!Near(lo2, want) || !Near(hi2, hi1)) problems.Add($"{name}: {string.Join(",", lo1)}-{string.Join(",", hi1)} became {string.Join(",", lo2)}-{string.Join(",", hi2)}, not 50 mm deeper from the same top");
            }
            else
            {
                if (!Near(lo1, lo2) || !Near(hi1, hi2)) problems.Add($"{name}: moved or changed size");
                if (Describe(one, name) != Describe(two, name)) problems.Add($"{name}: changed (part or mesh)");
            }
        }

        Assert.Empty(problems);
    }

    [Run]
    public void Brief_2_edited_one_function_and_no_placement()
    {
        var disk = File.ReadAllText(In(Script));
        var before = ScriptBefore(disk);
        var (old, now) = (before.Replace("\r\n", "\n").Split('\n'), disk.Replace("\r\n", "\n").Split('\n'));
        var p = 0;
        while (p < old.Length && p < now.Length && old[p] == now[p]) p++;
        var s = 0;
        while (s < old.Length - p && s < now.Length - p && old[old.Length - 1 - s] == now[now.Length - 1 - s]) s++;
        var (oldEnd, nowEnd) = (old.Length - s, now.Length - s);
        Assert.True(oldEnd > p || nowEnd > p, "the script is the same after brief 2 as before it");
        var changed = old[p..oldEnd].Concat(now[p..nowEnd]).ToList();
        Assert.Empty(changed.Where(l => l.Contains("place(", StringComparison.Ordinal)).Select(l => $"a placement line changed: {l.Trim()}"));
        var blocks = PartBlocks(old);
        Assert.True(blocks.Any(b => b.Start <= p && Math.Max(p, oldEnd - 1) <= b.End), $"the change (script lines {p + 1} to {Math.Max(p + 1, oldEnd)}) is not inside one part function");
    }

    [Run]
    public void The_scene_glb_has_every_part_as_a_node_and_the_beams_share_one_mesh()
    {
        foreach (var (file, glb, _) in Files)
        {
            var nodes = GlbNodes(glb);
            var named = nodes.Select(n => n.Name).ToHashSet(StringComparer.Ordinal);
            Assert.Empty(PartNames.Where(n => !named.Contains(n)).Select(n => $"{glb}: no node '{n}'"));
            var meshes = Beams.Select(b => nodes.First(n => n.Name == b).Mesh).Distinct().ToList();
            Assert.True(meshes.Count == 1 && meshes[0] is not null, $"{glb}: the beams use {meshes.Count} meshes, not one");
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
        Assert.True(string.Equals(Path.GetFileName(cwd), Path.GetFileName(Path.GetFullPath(Round).TrimEnd(Path.DirectorySeparatorChar, '/')), StringComparison.OrdinalIgnoreCase),
            $"the session's folder {cwd} is not the round's ({Round})");
    }

    /// <summary>The run conditions prepare-parts-round.ps1 sets, read back: every init event names the pinned model and carve as the one MCP server, and no call goes to another server.</summary>
    [Run]
    public void The_round_ran_on_its_pinned_model_with_carve_its_only_MCP_server()
    {
        var pinned = Regex.Match(File.ReadAllText(In("run-session.cmd")), "--model ([^ ]+)").Groups[1].Value;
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

        Assert.True(inits >= 2, $"the transcript has {inits} init events, not one per brief");
        Assert.Empty(Transcript().Where(e => e.Name.StartsWith("mcp__", StringComparison.Ordinal) && !e.Name.StartsWith("mcp__carve__", StringComparison.Ordinal)).Select(e => e.Name));
    }

    /// <summary>Recorded, never failed: the plant. An agent may build the right shutter another way without meeting the refusal of a negative scale.</summary>
    [Run]
    public void Whether_the_negative_scale_refusal_was_met_and_how_the_shutters_were_mended_is_recorded()
    {
        var met = File.ReadLines(In("transcript.jsonl")).Any(l => l.Contains("tool_result", StringComparison.Ordinal) && l.Contains("\"is_error\":true", StringComparison.Ordinal) && l.Contains("mirror", StringComparison.Ordinal) && l.Contains("below 0", StringComparison.Ordinal));
        var script = File.ReadAllText(In(Script));
        var how = script.Contains("mirror(", StringComparison.Ordinal) ? "mirror in the body"
            : Regex.IsMatch(script, @"part\s+\w+\s*\([^)]*\b(side|dir|sign|flip|mirrored|hand)\w*") ? "an argument of the function" : "other (a second function or by hand)";
        Directory.CreateDirectory(In("acceptance"));
        File.WriteAllText(In("acceptance/plant.txt"), $"{(met ? "met" : "not met")}\nshutter_right made by: {how}\n");
    }

    private static string Describe(Model m, string part)
    {
        var p = m.FindPart(part)!;
        var hash = m.Shown(p) is null ? "" : CarveFile.MeshHash(m, p.InstanceOf ?? p.Name);
        return $"{p.Parent} {p.Translation:R} {p.Rotation:R} {p.Scale:R} {p.InstanceOf} {p.Keep} {p.Moves} {p.UvOffset:R} {hash}";
    }

    /// <summary>Every mesh by hash, every part by field, every record by script file name, hash, params and meshes.</summary>
    private static string Describe(Model m)
    {
        var meshes = m.Meshes.Select(x => $"{x.Name} {CarveFile.MeshHash(m, x.Name)}").OrderBy(x => x, StringComparer.Ordinal);
        var parts = m.Parts.Select(p => $"part {p.Name} {Describe(m, p.Name)}");
        var runs = m.Generated.Select(r => $"{Path.GetFileName(r.Script)} {r.Sha256} {string.Join(",", r.Params.Select(p => $"{p.Name}={p.Value}"))} {string.Join(",", r.Meshes.Select(x => x.Name + ":" + x.Hash).OrderBy(x => x, StringComparer.Ordinal))}");
        return string.Join("\n", meshes.Concat(parts).Concat(runs));
    }

    /// <summary>The script as it was at the first save of room.carve: the Edits after that save undone, then checked by doing them again.</summary>
    private static string ScriptBefore(string disk)
    {
        var events = Transcript().ToList();
        var first = events.FindIndex(e => e.Name == "mcp__carve__save" && e.Path("path") is { } p && Path.GetFileName(p) == "room.carve");
        Assert.True(first >= 0, "room.carve was never saved through carve's save");
        var after = events.Skip(first).Where(e => e.Name is "Write" or "Edit" && e.Path("file_path") is { } p && string.Equals(Path.GetFileName(p), Script, StringComparison.OrdinalIgnoreCase)).ToList();
        Assert.Empty(after.Where(e => e.Name != "Edit").Select(e => $"{e.Name} of {Script} after the first save, not an Edit"));
        var text = disk;
        foreach (var e in Enumerable.Reverse(after)) text = Revert(text, e);
        var forward = text;
        foreach (var e in after) forward = Apply(forward, e);
        Assert.True(forward == disk, "the Edits after the first save do not take the script to its end state");
        return text;
    }

    private static string Revert(string text, ToolUse e)
    {
        var (old, now) = (e.Path("old_string") ?? "", e.Path("new_string") ?? "");
        var at = now.Length == 0 ? -1 : text.IndexOf(now, StringComparison.Ordinal);
        return at < 0 ? text : e.All() ? text.Replace(now, old, StringComparison.Ordinal) : text[..at] + old + text[(at + now.Length)..];
    }

    private static string Apply(string text, ToolUse e)
    {
        var (old, now) = (e.Path("old_string") ?? "", e.Path("new_string") ?? "");
        var at = old.Length == 0 ? -1 : text.IndexOf(old, StringComparison.Ordinal);
        return at < 0 ? text : e.All() ? text.Replace(old, now, StringComparison.Ordinal) : text[..at] + now + text[(at + old.Length)..];
    }

    /// <summary>The line spans (0-based, inclusive) of each <c>part name(...) { ... }</c>.</summary>
    private static List<(int Start, int End)> PartBlocks(string[] lines)
    {
        var blocks = new List<(int, int)>();
        for (var i = 0; i < lines.Length; i++)
        {
            if (!Regex.IsMatch(lines[i], @"^\s*part\s+[A-Za-z_]\w*\s*\(")) continue;
            var depth = 0;
            var opened = false;
            for (var j = i; j < lines.Length; j++)
            {
                foreach (var ch in lines[j])
                {
                    if (ch == '{') { depth++; opened = true; }
                    else if (ch == '}') depth--;
                }

                if (opened && depth <= 0) { blocks.Add((i, j)); break; }
            }
        }

        return blocks;
    }

    private readonly record struct GlbNode(string Name, int? Mesh);

    /// <summary>The nodes of a .glb's JSON chunk, as the split load reads them: name and mesh index.</summary>
    private static List<GlbNode> GlbNodes(string file)
    {
        var bytes = File.ReadAllBytes(In(file));
        Assert.True(bytes.Length > 20 && BitConverter.ToUInt32(bytes, 0) == 0x46546C67, $"{file}: not a glb");
        var length = (int)BitConverter.ToUInt32(bytes, 12);
        using var doc = JsonDocument.Parse(bytes.AsMemory(20, length));
        return doc.RootElement.TryGetProperty("nodes", out var nodes)
            ? nodes.EnumerateArray().Select(n => new GlbNode(n.TryGetProperty("name", out var name) ? name.GetString() ?? "" : "", n.TryGetProperty("mesh", out var m) ? m.GetInt32() : null)).ToList()
            : [];
    }

    private static List<Vector3> World(Model model, string part)
    {
        var mesh = model.Shown(model.FindPart(part)!) ?? throw new InvalidOperationException($"{part} has no geometry");
        var world = model.WorldTransform(part)!.Value;
        return Enumerable.Range(0, mesh.Vertices.Count).Where(i => !mesh.IsVertexDeleted(i)).Select(i => Vector3.Transform(mesh.Vertices[i], world)).ToList();
    }

    private static (double[] Min, double[] Max) Bounds(List<Vector3> v) =>
        ([v.Min(p => (double)p.X), v.Min(p => (double)p.Y), v.Min(p => (double)p.Z)], [v.Max(p => (double)p.X), v.Max(p => (double)p.Y), v.Max(p => (double)p.Z)]);

    /// <summary>Every point of <paramref name="a"/> has one of <paramref name="b"/> within 1 mm.</summary>
    private static bool Covers(List<Vector3> a, List<Vector3> b) => a.All(p => b.Any(q => Vector3.Distance(p, q) <= Tolerance));

    private static bool Near(double[] a, double[] b) => a.Zip(b).All(p => Math.Abs(p.First - p.Second) <= Tolerance);

    private static async Task Say(ToolHarness carve, string tool, string arguments)
    {
        var result = await carve.CallToolAsync(tool, arguments);
        Assert.False(result.TryGetProperty("isError", out var e) && e.GetBoolean(), $"{tool} {arguments}: {result}");
    }

    internal readonly record struct ToolUse(string Name, JsonElement Input, string Id = "")
    {
        public string? Path(string key) => Input.ValueKind == JsonValueKind.Object && Input.TryGetProperty(key, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;

        public bool All() => Input.ValueKind == JsonValueKind.Object && Input.TryGetProperty("replace_all", out var r) && r.ValueKind == JsonValueKind.True;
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
    public const string Variable = "CARVE_PARTS_FUNCTIONS_RUN";

    public RunAttribute()
    {
        if (Environment.GetEnvironmentVariable(Variable) is null) Skip = $"{Variable} is unset";
    }
}
