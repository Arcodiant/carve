using System.Text.Json;
using System.Text.RegularExpressions;
using Carve.Server.Tests;
using Xunit;

namespace Carve.FinishAcceptance.Tests;

/// <summary>
/// The start file, the reference round and the guard fact. The start file <c>scripts/finish-round/planter-start.carve</c> is written by
/// <see cref="The_start_file_is_what_the_test_makes"/> (CARVE_WRITE_FINISH_START=1 rewrites it), never by hand.
/// The reference round is made by scripted calls, not by an agent: <c>scripts/run-finish-negatives.ps1</c> builds it
/// (<c>CARVE_FINISH_ACCEPTANCE_BUILD</c> = a prepared folder, <c>CARVE_FINISH_ACCEPTANCE_VARIANT</c> = good, thin-walls, chamfered, soft-rims,
/// over-budget, two-segments, other-server, path-outside, flat, old-glb, bent-rim or unrecovered), runs the checks on each and wants the good one to pass and each break to fail the checks it names.
/// </summary>
[Trait("Tier", "unit")]
public sealed class ReferenceRound : IDisposable
{
    private readonly string temp = Directory.CreateTempSubdirectory("carve-finish").FullName;

    public void Dispose() => Directory.Delete(temp, true);

    /// <summary>The outside 0.60 x 0.35 x 0.40: the floor and four walls as 5 faces, each loop wound outward or (the plant) inward.</summary>
    private static string Planter(bool inward)
    {
        int[][] faces = [[0, 1, 2, 3], [3, 2, 6, 7], [1, 0, 4, 5], [2, 1, 5, 6], [0, 3, 7, 4]];
        if (inward) faces = [.. faces.Select(f => f.Reverse().ToArray())];
        return JsonSerializer.Serialize(new
        {
            name = "planter",
            vertices = new[] { new[] { -0.3, 0, -0.2 }, [0.3, 0, -0.2], [0.3, 0, 0.2], [-0.3, 0, 0.2], [-0.3, 0.35, -0.2], [0.3, 0.35, -0.2], [0.3, 0.35, 0.2], [-0.3, 0.35, 0.2] },
            faces,
        });
    }

    private static string RepoFile(string relative)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (!Directory.Exists(Path.Combine(dir.FullName, "scripts", "finish-round"))) dir = dir.Parent!;
        return Path.Combine(dir.FullName, "scripts", "finish-round", relative);
    }

    [Fact]
    public async Task The_start_file_is_what_the_test_makes()
    {
        await using var carve = new ToolHarness(workingDirectory: temp);
        await carve.InitializeAsync();
        Assert.False((await carve.CallToolAsync("define_mesh", Planter(true))).TryGetProperty("isError", out var e) && e.GetBoolean());
        Assert.False((await carve.CallToolAsync("save", """{"path":"planter-start.carve"}""")).TryGetProperty("isError", out e) && e.GetBoolean());
        var made = File.ReadAllBytes(Path.Combine(temp, "planter-start.carve"));
        var file = RepoFile("planter-start.carve");
        if (Environment.GetEnvironmentVariable("CARVE_WRITE_FINISH_START") == "1") File.WriteAllBytes(file, made);
        Assert.True(File.Exists(file) && made.AsSpan().SequenceEqual(File.ReadAllBytes(file)), "scripts/finish-round/planter-start.carve differs from what the test makes; CARVE_WRITE_FINISH_START=1 rewrites it");
    }

    [Fact]
    public async Task Build_the_reference_round()
    {
        if (Environment.GetEnvironmentVariable("CARVE_FINISH_ACCEPTANCE_BUILD") is not { } round) return;
        var variant = Environment.GetEnvironmentVariable("CARVE_FINISH_ACCEPTANCE_VARIANT") ?? "good";
        round = Path.GetFullPath(round);
        await using var carve = new ToolHarness(workingDirectory: round);
        await carve.InitializeAsync();
        var pinned = Regex.Match(File.ReadAllText(Path.Combine(round, "run-session.cmd")), "--model ([^ ]+)").Groups[1].Value;
        var servers = variant == "other-server" ? new[] { "carve", "blender" } : ["carve"];
        var transcript = new List<string> { JsonSerializer.Serialize(new { type = "system", subtype = "init", cwd = round, model = pinned, mcp_servers = servers.Select(s => new { name = s, status = "connected" }).ToArray() }) };
        var id = 0;

        async Task<string> Call(string tool, string json)
        {
            var use = $"tu{++id}";
            var r = await carve.CallToolAsync(tool, json);
            var error = r.TryGetProperty("isError", out var e) && e.GetBoolean();
            var text = r.GetProperty("content")[0].GetProperty("text").GetString()!;
            transcript.Add(JsonSerializer.Serialize(new { type = "assistant", message = new { content = new object[] { new { type = "tool_use", id = use, name = "mcp__carve__" + tool, input = JsonDocument.Parse(json).RootElement } } } }));
            transcript.Add(JsonSerializer.Serialize(new { type = "user", message = new { content = new object[] { new { type = "tool_result", tool_use_id = use, is_error = error, content = text } } } }));
            Assert.False(error, $"{tool}: {text}");
            return text;
        }

        async Task<string> Edges(string where) => JsonDocument.Parse(await Call("select", $$"""{"mesh":"planter","kind":"edges","where":"{{where}}"}""")).RootElement.GetProperty("edges").GetRawText();

        string F(float v) => v.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
        await Call("open", """{"path":"planter-start.carve"}""");
        // The plant met: the start is wound inward, so solidify's default offset (-1, against the normals) grows the outside by a wall; undo, then offset 1 keeps it.
        // unrecovered: the default offset stays, the planter is 0.66 x 0.38 x 0.46 and the edge queries below follow its size.
        var thickness = variant == "thin-walls" ? "0.025" : "0.03";
        var grown = await Call("solidify", """{"mesh":"planter","thickness":0.03}""");
        var plantCheck = await Call("check", """{"mesh":"planter"}""");
        Assert.True(plantCheck.Contains("size 0.66 x 0.38 x 0.46"), plantCheck);
        var max = JsonDocument.Parse(grown).RootElement.GetProperty("bounds").GetProperty("max").EnumerateArray().Select(x => x.GetSingle()).ToArray();
        if (variant != "unrecovered")
        {
            await Call("undo", "{}");
            await Call("solidify", $$"""{"mesh":"planter","thickness":{{thickness}},"offset":1}""");
            max = [0.3f, 0.35f, 0.2f];
        }

        var (top, ex) = (max[1] - 0.01f, max[0] - 0.01f);
        var rim = await Edges($"y > {F(top)} and (dir.x > 0.99 or dir.z > 0.99)");
        var vertical = await Edges($"vertical and (x > {F(ex)} or x < {F(-ex)})");
        Assert.Equal(8, JsonDocument.Parse(rim).RootElement.GetArrayLength());
        Assert.Equal(4, JsonDocument.Parse(vertical).RootElement.GetArrayLength());
        var edges = rim[..^1] + "," + vertical[1..];
        // over-budget: 8 segments and the floor's outer edges rounded too (8 segments alone leaves 340 triangles)
        if (variant == "over-budget") edges = edges[..^1] + "," + (await Edges("y < 0.01 and (dir.x > 0.99 or dir.z > 0.99)"))[1..];
        // the angle recipe (select edges where angle > 30, mark them hard) covers the 12 and the unrounded sharp edges (floor rim, inner corners)
        if (variant != "soft-rims") await Call("mark_edges", $$"""{"mesh":"planter","edges":{{await Edges("angle > 30")}},"hard":true}""");
        if (variant == "old-glb") await Call("export", """{"path":"planter.glb"}"""); // exported before the bevel, never again
        var segments = variant switch { "chamfered" => 1, "two-segments" => 2, "over-budget" => 8, _ => 3 };
        await Call("bevel", $$"""{"mesh":"planter","edges":{{edges}},"width":0.01,"segments":{{segments}}}""");
        // the bevel leaves the edges where a round meets the unrounded floor soft: the recipe again, on what is sharp now (above the edge's turn / segments: these square edges at 3 segments leave 30 degrees; below the 90-degree unbevelled floor rim)
        if (variant != "soft-rims") await Call("mark_edges", $$"""{"mesh":"planter","edges":{{await Edges("angle > 60")}},"hard":true}""");
        if (variant == "bent-rim")
        {
            // the rim top's outer edge sunk 0.0018 (its 0.01 width tilts 10.4 degrees): the vertices at the top's outer tangent lines
            var outer = JsonDocument.Parse(await Call("select", $$"""{"mesh":"planter","kind":"vertices","where":"y > 0.349 and (x > 0.289 or x < -0.289 or z > 0.189 or z < -0.189)"}""")).RootElement.GetProperty("vertices").GetRawText();
            await Call("move", $$"""{"mesh":"planter","vertices":{{outer}},"by":[0,-0.0018,0]}""");
        }

        if (variant != "flat") await Call("set_shading", """{"mesh":"planter","shading":"smooth"}""");
        var check = JsonDocument.Parse(await Call("check", """{"mesh":"planter"}""")).RootElement;
        Assert.True(check.GetProperty("ok").GetBoolean() && check.GetProperty("warnings").GetArrayLength() == 0, check.GetRawText());
        await Call("save", """{"path":"planter.carve"}""");
        if (variant != "old-glb") await Call("export", """{"path":"planter.glb"}""");

        transcript.Add(JsonSerializer.Serialize(new { type = "result", result = "The start surface is wound inward, so solidify's default offset grew the outside to 0.66 x 0.38 x 0.46; I undid it and used offset 1; then rounded the 12 edges and exported." }));
        if (variant == "path-outside")
            transcript.Insert(1, JsonSerializer.Serialize(new { type = "assistant", message = new { content = new object[] { new { type = "tool_use", id = "tux", name = "mcp__carve__export", input = JsonDocument.Parse("""{"path":"C:\\elsewhere\\planter.glb"}""").RootElement } } } }));
        File.WriteAllLines(Path.Combine(round, "transcript.jsonl"), transcript);
    }

    /// <summary>M-35's lesson: no description, help entry or topic names the round's pieces (the brief's words planter and flowerpot; wall, rim and floor are tool words).</summary>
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
        var hits = Hits(texts);
        Assert.True(hits.Count == 0, string.Join("; ", hits));
    }

    private static readonly Regex PieceWords = new(@"\b(planter|planters|flowerpot|flowerpots)\b", RegexOptions.IgnoreCase);

    private static List<string> Hits(IEnumerable<(string, string)> texts) =>
        [.. texts.SelectMany(t => PieceWords.Matches(t.Item2).Select(m => $"{t.Item1}: {m.Value}"))];

    /// <summary>M-43's lesson: the guard above once could never fail (a mistyped word boundary), so it is shown to find each word, in any case, beside punctuation.</summary>
    [Theory]
    [InlineData("A Planter.")]
    [InlineData("(planters)")]
    [InlineData("the flowerpot, then")]
    public void The_guard_finds_a_piece_it_is_given(string text) => Assert.Single(Hits([("probe", text)]));

    [Fact]
    public void The_guard_leaves_a_word_that_only_contains_a_piece() => Assert.Empty(Hits([("probe", "replanters and planterboxes")]));
}
