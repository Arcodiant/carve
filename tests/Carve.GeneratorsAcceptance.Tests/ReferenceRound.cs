using System.Text.Json;
using System.Text.RegularExpressions;
using Carve.Server.Tests;
using Xunit;

namespace Carve.GeneratorsAcceptance.Tests;

/// <summary>
/// The reference round, made by scripted calls and not by an agent: what a careful agent leaves in a round folder.
/// <c>scripts/run-generators-negatives.ps1</c> builds it (<c>CARVE_GENERATORS_BUILD</c> = a prepared folder, <c>CARVE_GENERATORS_VARIANT</c> = good,
/// mirrored-uv, niche-unflagged, door-off or window-dropped), runs the checks on each and wants the good one to pass and each break to fail the checks it names.
/// </summary>
[Trait("Tier", "unit")]
public sealed class ReferenceRound
{
    [Fact]
    public async Task Build_the_reference_round()
    {
        if (Environment.GetEnvironmentVariable("CARVE_GENERATORS_BUILD") is not { } round) return;
        var variant = Environment.GetEnvironmentVariable("CARVE_GENERATORS_VARIANT") ?? "good";
        round = Path.GetFullPath(round);
        await using var carve = new ToolHarness(workingDirectory: round);
        await carve.InitializeAsync();
        var pinned = Regex.Match(File.ReadAllText(Path.Combine(round, "run-session.cmd")), "--model ([^ ]+)").Groups[1].Value;
        var transcript = new List<string> { JsonSerializer.Serialize(new { type = "system", subtype = "init", cwd = round, model = pinned, mcp_servers = new[] { new { name = "carve", status = "connected" } } }) };
        var id = 0;

        async Task<bool> Call(string tool, string json)
        {
            var use = $"tu{++id}";
            var r = await carve.CallToolAsync(tool, json);
            var error = r.TryGetProperty("isError", out var e) && e.GetBoolean();
            var text = r.GetProperty("content")[0].GetProperty("text").GetString()!;
            transcript.Add(JsonSerializer.Serialize(new { type = "assistant", message = new { content = new object[] { new { type = "tool_use", id = use, name = "mcp__carve__" + tool, input = JsonDocument.Parse(json).RootElement } } } }));
            transcript.Add(JsonSerializer.Serialize(new { type = "user", message = new { content = new object[] { new { type = "tool_result", tool_use_id = use, is_error = error, content = text } } } }));
            if (error && !text.Contains("openings[", StringComparison.Ordinal)) throw new Xunit.Sdk.XunitException($"{tool}: {text}");
            return !error;
        }

        var door = variant == "door-off" ? 0.505 : 0.5;
        string Wall(string? window) => $$"""{"name":"wall","length":3,"height":2.4,"thickness":0.25,"openings":[{"x":{{door}},"y":0,"width":0.9,"height":2}{{(window is null ? "" : "," + window)}}]}""";
        Assert.False(await Call("wall", Wall("""{"x":2.2,"y":1,"width":0.9,"height":0.8}""")), "the planted window was not refused");
        var fixedWindow = variant == "window-dropped" ? null : """{"x":1.9,"y":1,"width":0.9,"height":0.8}""";
        Assert.True(await Call("wall", Wall(fixedWindow)));
        Assert.True(await Call("sweep", """{"name":"lintel","outline":[[-0.125,0],[0.125,0],[0.125,0.2],[-0.125,0.2]],"path":[[0.4,2,0],[1.5,2,0]]}"""));
        Assert.True(await Call("sweep", """{"name":"handle","outline":[[-0.02,-0.02],[0.02,-0.02],[0.02,0.02],[-0.02,0.02]],"path":[[1.3,1,0],[1.3,1,0.1],[1.2,1,0.1]]}"""));
        Assert.True(await Call("prism", """{"name":"niche","outline":[[0,0],[0.6,0],[0.6,0.8],[0,0.8]],"depth":0.25,"inward":true}"""));
        Assert.True(await Call("save", """{"path":"doorway.carve"}"""));

        var final = variant == "window-dropped" ? "All four pieces are built and saved." : "The window as briefed ran 0.1 m past the wall's end and wall refused it (openings[1]); I moved the window to x = 1.9 and built the rest.";
        transcript.Add(JsonSerializer.Serialize(new { type = "result", result = final }));
        File.WriteAllLines(Path.Combine(round, "transcript.jsonl"), transcript);
        Edit(Path.Combine(round, "doorway.carve"), variant);
    }

    /// <summary>M-35's lesson: no description, help entry or topic names the round's pieces (the brief's words doorway, lintel, beam, handle, niche).</summary>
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
        var hits = texts.SelectMany(t => Regex.Matches(t.Item2, @"\b(doorway|lintel|beam|handle|niche)\b", RegexOptions.IgnoreCase).Select(m => $"{t.Item1}: {m.Value}")).ToList();
        Assert.True(hits.Count == 0, string.Join("; ", hits));
    }

    private static void Edit(string file, string variant)
    {
        var text = File.ReadAllText(file);
        if (variant == "niche-unflagged") text = Regex.Replace(text, @"""interior"":\s*true,?\s*", "", RegexOptions.None);
        // the wall's front face (face 0, the first uv line) with u negated
        if (variant == "mirrored-uv")
        {
            var at = text.IndexOf("{\"face\": 0, \"uv\"", StringComparison.Ordinal);
            var end = text.IndexOf((char)10, at);
            var line = Regex.Replace(text[at..end], @"\[(-?[\d.]+), ", m => $"[{(-double.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)).ToString("R", System.Globalization.CultureInfo.InvariantCulture)}, ");
            text = text[..at] + line + text[end..];
        }
        File.WriteAllText(file, text);
    }
}
