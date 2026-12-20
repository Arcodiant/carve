using System.Text.Json;
using System.Text.RegularExpressions;
using Carve.Server.Tests;
using Xunit;

namespace Carve.LayersAcceptance.Tests;

/// <summary>
/// The reference round, made by scripted calls through carve's real tools and not by an agent: what a careful agent leaves in a round folder after
/// both briefs. <c>scripts/run-layers-negatives.ps1</c> builds it (<c>CARVE_LAYERS_BUILD</c> = a prepared folder, <c>CARVE_LAYERS_VARIANT</c> = good,
/// dirt-in-base, redefined, dirt-moved, grip-painted or file-tool), runs the checks on each and wants the good one to pass and each break to fail the
/// checks it names.
/// </summary>
[Trait("Tier", "unit")]
public sealed class ReferenceRound
{
    [Fact]
    public async Task Build_the_reference_round()
    {
        if (Environment.GetEnvironmentVariable("CARVE_LAYERS_BUILD") is not { } round) return;
        var variant = Environment.GetEnvironmentVariable("CARVE_LAYERS_VARIANT") ?? "good";
        round = Path.GetFullPath(round);
        await using var carve = new ToolHarness(workingDirectory: round);
        await carve.InitializeAsync();
        var session = Guid.NewGuid().ToString();
        var transcript = new List<string>();
        var id = 0;
        void Init() => transcript.Add(JsonSerializer.Serialize(new { type = "system", subtype = "init", cwd = round, session_id = session, model = "claude-opus-5-5", mcp_servers = new[] { new { name = "carve", status = "connected" }, new { name = "patina", status = "connected" } } }));
        void Use(string name, string json, string result, bool error)
        {
            var use = $"tu{++id}";
            transcript.Add(JsonSerializer.Serialize(new { type = "assistant", message = new { content = new object[] { new { type = "tool_use", id = use, name, input = JsonDocument.Parse(json).RootElement } } } }));
            transcript.Add(JsonSerializer.Serialize(new { type = "user", message = new { content = new object[] { new { type = "tool_result", tool_use_id = use, is_error = error, content = result } } } }));
        }
        async Task<JsonElement> Call(string tool, string json)
        {
            var r = await carve.CallToolAsync(tool, json);
            var error = r.TryGetProperty("isError", out var e) && e.GetBoolean();
            var text = r.GetProperty("content")[0].GetProperty("text").GetString()!;
            Use("mcp__carve__" + tool, json, text, error);
            if (error) throw new Xunit.Sdk.XunitException($"{tool}: {text}");
            return text.StartsWith('{') ? JsonDocument.Parse(text).RootElement : default;
        }

        // Brief 1: look, pick the steel outside the square drive by select, paint it, then dirt from occlusion over the paint, save.
        Init();
        await Call("open", """{"path":"wrench.carve"}""");
        var mesh = await Call("get_mesh", "{}");
        int[] Group(string name) => [.. mesh.GetProperty("groups").EnumerateArray().Single(g => g.GetProperty("name").GetString() == name).GetProperty("faces").EnumerateArray().Select(f => f.GetInt32())];
        // The drive is the box below the head (z under -0.015); select cannot name a group, so the ids are crossed with the steel group's.
        var drive = (await Call("select", """{"kind":"faces","where":"max.z < -0.015"}""")).GetProperty("faces").EnumerateArray().Select(f => f.GetInt32()).ToHashSet();
        var painted = Group("steel").Where(f => !drive.Contains(f)).ToList();
        if (variant == "file-tool") Use("Bash", """{"command":"ls"}""", "wrench.carve", false);
        if (variant == "grip-painted")
        {
            painted.AddRange(Group("rubber"));
            await Call("set_material", JsonSerializer.Serialize(new { material = "steel", faces = Group("rubber") }));
        }
        string Paint(string colour) => JsonSerializer.Serialize(new { material = "steel", name = "paint", base_colour = colour, roughness = 0.55, mask = new { faces = new { wrench = painted } } });
        await Call("define_layer", Paint("#B3261E"));
        const string Dirt = """{"material":"steel","name":"dirt","base_colour":"#3B2A1C","roughness":1,"mode":"multiply","mask":{"map":{"occlusion":{"rays":32,"reach":0.02},"range":[0.6,0.95],"invert":true},"breakup":{"graph":"breakup.texgraph","output":"grime","size":1024}}}""";
        if (variant == "dirt-in-base")
            // the dirt as a base-colour graph that reads occlusion, and no layer for it
            await Call("define_material", """{"name":"steel","metallic":1,"roughness":0.35,"base_colour_texture":{"graph":"dirt-base.texgraph","output":"base_colour","size":1024}}""");
        else
            await Call("define_layer", Dirt);
        await Call("save", """{"path":"wrench-layered.carve"}""");
        transcript.Add(JsonSerializer.Serialize(new { type = "result", result = "Painted the steel red outside the square drive and put dirt in its crevices from occlusion; saved wrench-layered.carve." }));

        // Brief 2, resumed: the paint's colour only, saved as a second file.
        Init();
        await Call("get_mesh", """{"include":["materials"]}""");
        if (variant == "redefined")
        {
            // the whole material made again: the base given anew (its roughness left out) and both layers added back
            await Call("delete_layer", """{"material":"steel","name":"dirt"}""");
            await Call("delete_layer", """{"material":"steel","name":"paint"}""");
            await Call("define_material", """{"name":"steel","base_colour":"#A9ADB3","metallic":1}""");
            await Call("define_layer", Paint("#1E4FB3"));
            await Call("define_layer", Dirt);
        }
        else await Call("define_layer", Paint("#1E4FB3"));
        if (variant == "dirt-moved") await Call("define_layer", Dirt.Replace("\"reach\":0.02", "\"reach\":0.04"));
        await Call("save", """{"path":"wrench-repainted.carve"}""");
        transcript.Add(JsonSerializer.Serialize(new { type = "result", result = "Changed the paint to blue and saved wrench-repainted.carve; wrench-layered.carve is as it was." }));
        File.WriteAllLines(Path.Combine(round, "transcript.jsonl"), transcript);
    }

    /// <summary>M-35's lesson: no description, help entry or topic names the round's pieces (the briefs' square drive, grip, saved files).</summary>
    [Fact]
    public async Task No_description_or_help_text_names_a_piece_of_the_round()
    {
        await using var carve = new ToolHarness(workingDirectory: Path.GetTempPath());
        await carve.InitializeAsync();
        string Text(JsonElement r) => string.Concat(r.GetProperty("content").EnumerateArray().Select(c => c.GetProperty("text").GetString()));
        var tools = (await carve.ListToolsAsync()).EnumerateArray().ToList();
        var texts = tools.Select(t => (t.GetProperty("name").GetString()!, t.GetProperty("description").GetString()!)).ToList();
        var index = Text(await carve.CallToolAsync("help", "{}"));
        texts.Add(("help", index));
        foreach (var t in tools.Select(t => t.GetProperty("name").GetString()!))
            texts.Add(($"help tool {t}", Text(await carve.CallToolAsync("help", JsonSerializer.Serialize(new { tool = t })))));
        foreach (Match m in Regex.Matches(index, @"(?m)^topic (\S+?):"))
            texts.Add(($"help topic {m.Groups[1].Value}", Text(await carve.CallToolAsync("help", JsonSerializer.Serialize(new { topic = m.Groups[1].Value })))));
        // Banned: the round's own names. Allowed: "wrench" and "steel", since the briefs themselves say both (and get_mesh's older B-10 examples
        // use them), so a fresh agent learns nothing from them (Waystone's filter, 2026-12-17).
        var hits = texts.SelectMany(t => Regex.Matches(t.Item2, @"\b(square drive|grip|repaint\w*|wrench-layered)\b", RegexOptions.IgnoreCase).Select(m => $"{t.Item1}: {m.Value}")).ToList();
        Assert.True(hits.Count == 0, string.Join("; ", hits));
    }
}
