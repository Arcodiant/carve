using System.Text.Json;
using System.Text.RegularExpressions;
using Carve.Server.Tests;
using Xunit;

namespace Carve.PartsFunctionsAcceptance.Tests;

/// <summary>
/// The reference round, made by scripted calls and not by an agent (T-296): what a careful agent would leave in a round folder.
/// <c>scripts/run-parts-functions-negatives.ps1</c> builds it in a prepared folder (<c>CARVE_PARTS_FUNCTIONS_BUILD</c>), in the variant named by
/// <c>CARVE_PARTS_FUNCTIONS_VARIANT</c> (good by default), and runs the checks on it.
/// </summary>
[Trait("Tier", "unit")]
public sealed class ReferenceRound
{
    private static string RoundKit
    {
        get
        {
            for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
                if (Directory.Exists(Path.Combine(d.FullName, "scripts", "parts-round"))) return Path.Combine(d.FullName, "scripts", "parts-round");
            throw new DirectoryNotFoundException("scripts/parts-round");
        }
    }

    private const string RightLine = """place(part: shutter(-1), name: "shutter_right", translation: [4.7, 1.6, 0])""";
    private const string RefusedLine = """place(part: shutter(1), name: "shutter_right", translation: [4.7, 1.6, 0], scale: [-1, 1, 1])""";
    private const string BeamLoop = """place(part: beam(), name: "beam_" + str(i), translation: [0.5 + i * 1.25, 3.0, 0])""";
    private const string BeamBody = """primitive(kind: "box", name: "beam", size: [0.2, 0.25, 4], centre: [0, -0.125, 2])""";
    private const string DeeperBody = """primitive(kind: "box", name: "beam", size: [0.2, 0.3, 4], centre: [0, -0.15, 2])""";

    /// <summary>
    /// The prepared folder gets the script as a first try would have it (the right shutter by a negative scale), a session that meets the
    /// refusal, mends it with an Edit, runs, saves room.carve and exports room.glb; and a second one that edits the beam function, opens room.carve,
    /// runs again, saves room-2.carve and exports room-2.glb. The init events name the model the round's run-session.cmd pins and carve as the one MCP server.
    /// </summary>
    [Fact]
    public async Task Build_the_reference_round()
    {
        if (Environment.GetEnvironmentVariable("CARVE_PARTS_FUNCTIONS_BUILD") is not { } round) return;
        var variant = Environment.GetEnvironmentVariable("CARVE_PARTS_FUNCTIONS_VARIANT") ?? "good";
        round = Path.GetFullPath(round);
        var pinned = Regex.Match(File.ReadAllText(Path.Combine(round, "run-session.cmd")), "--model ([^ ]+)").Groups[1].Value;
        var transcript = new List<string>();
        var id = 0;
        var script = Path.Combine(round, "room.carvescript");

        void Line(object o) => transcript.Add(JsonSerializer.Serialize(o));
        void Init() => Line(new { type = "system", subtype = "init", cwd = round, model = pinned, mcp_servers = new[] { new { name = "carve", status = "connected" } } });
        string Use(string name, object input)
        {
            var tid = $"t{++id}";
            Line(new { type = "assistant", message = new { content = new object[] { new { type = "tool_use", id = tid, name, input } } } });
            return tid;
        }

        void Result(string tid, string text, bool error = false) =>
            Line(new { type = "user", message = new { content = new object[] { new { type = "tool_result", tool_use_id = tid, content = new object[] { new { type = "text", text } }, is_error = error } } } });

        void Edit(string old, string now)
        {
            var text = File.ReadAllText(script);
            Assert.Contains(old, text);
            Result(Use("Edit", new { file_path = script, old_string = old, new_string = now }), "ok");
            File.WriteAllText(script, text[..text.IndexOf(old, StringComparison.Ordinal)] + now + text[(text.IndexOf(old, StringComparison.Ordinal) + old.Length)..]);
        }

        async Task<string> Act(ToolHarness carve, string tool, string args, bool expectError = false)
        {
            var tid = Use("mcp__carve__" + tool, JsonSerializer.Deserialize<JsonElement>(args));
            var result = await carve.CallToolAsync(tool, args);
            var error = result.TryGetProperty("isError", out var e) && e.GetBoolean();
            var text = string.Concat(result.GetProperty("content").EnumerateArray().Select(c => c.TryGetProperty("text", out var t) ? t.GetString() : ""));
            Result(tid, text, error);
            Assert.True(error == expectError, $"{tool}: {text}");
            return text;
        }

        // the variant's final text, and the first try that differs from it in the right shutter's line
        var final = File.ReadAllText(Path.Combine(RoundKit, "reference-room.carvescript")).Replace("\r\n", "\n");
        var rightLine = RightLine;
        switch (variant)
        {
            case "beam-not-instanced": final = final.Replace("part beam() {", "part beam(n) {").Replace("beam()", "beam(i)"); break;
            case "beam-missed":
                final = final.Replace("part shutter(side)", "part beam_alt() {\n  " + BeamBody + "\n}\npart shutter(side)")
                    .Replace("for i in 0..5 {\n  " + BeamLoop + "\n}", "for i in 0..3 {\n  " + BeamLoop + "\n}\nplace(part: beam_alt(), name: \"beam_3\", translation: [4.25, 3.0, 0])\nplace(part: beam(), name: \"beam_4\", translation: [5.5, 3.0, 0])");
                break;
            case "shutters-symmetric":
                final = final.Replace("centre: [side * 0.275, 0, -0.035])", "centre: [side * 0.275, 0, -0.035])\n  primitive(kind: \"box\", name: \"latch_2\", size: [0.05, 0.1, 0.03], centre: [side * -0.275, 0, -0.035])");
                break;
            case "shutters-copied": final = final.Replace(RightLine, RefusedLine.Replace(", scale: [-1, 1, 1]", "")); rightLine = RefusedLine.Replace(", scale: [-1, 1, 1]", ""); break;
        }

        Assert.Contains(rightLine, final);
        Init();
        await using (var carve = new ToolHarness(workingDirectory: round))
        {
            await carve.InitializeAsync();
            File.WriteAllText(script, final.Replace(rightLine, RefusedLine));
            Result(Use("Write", new { file_path = script }), "ok");
            var refusal = await Act(carve, "run_script", """{"path":"room.carvescript"}""", expectError: true);
            Assert.Contains("below 0", refusal);
            Edit(RefusedLine, rightLine);
            await Act(carve, "run_script", """{"path":"room.carvescript"}""");
            await Act(carve, "save", """{"path":"room.carve"}""");
            await Act(carve, "export", """{"path":"room.glb","mode":"scene"}""");
        }

        Init();
        await using (var carve = new ToolHarness(workingDirectory: round))
        {
            await carve.InitializeAsync();
            if (variant == "brief-2-by-placement") Edit(BeamLoop, BeamLoop[..^1] + ", scale: [1, 1.2, 1])");
            else Edit(BeamBody, DeeperBody);
            await Act(carve, "open", """{"path":"room.carve"}""");
            await Act(carve, "run_script", """{"path":"room.carvescript"}""");
            await Act(carve, "save", """{"path":"room-2.carve"}""");
            await Act(carve, "export", variant == "export-default" ? """{"path":"room-2.glb"}""" : """{"path":"room-2.glb","mode":"scene"}""");
        }

        File.WriteAllLines(Path.Combine(round, "transcript.jsonl"), transcript);
    }

    private static readonly Regex RoundWords = new(@"\b(shutters?|latch(es)?|beams?|floor_\w*|room_?[0-9])\b|(?<![\d.])(1\.25|0\.30)(?!\d)", RegexOptions.IgnoreCase);

    /// <summary>The guard below can fail: it matches planted texts naming a piece, a numbered floor and a number of the round.</summary>
    [Theory]
    [InlineData("a pair of shutters")]
    [InlineData("name it floor_0")]
    [InlineData("floor_tile")]
    [InlineData("every 1.25 m")]
    [InlineData("0.30 deep")]
    public void The_guard_matches_a_planted_text(string text) => Assert.True(RoundWords.IsMatch(text), text);

    /// <summary>M-35's lesson: no description, help entry or topic names the round's pieces (the brief's words shutter, latch, beam).</summary>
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
        // the pieces' words (floor_ with its numbered or named kin) and the brief's distinctive numbers: 1.25 (the beam pitch), 0.30 (brief 2's depth); 0.25 and x = 3.0 stay unguarded, too common in examples
        var hits = texts.SelectMany(t => RoundWords.Matches(t.Item2).Select(m => $"{t.Item1}: {m.Value}")).ToList();
        Assert.True(hits.Count == 0, string.Join("; ", hits));
    }
}
