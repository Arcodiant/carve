using System.Text.RegularExpressions;
using System.Text.Json;
using System.Text.Json.Nodes;
using Carve.Server.Tests;
using Xunit;

namespace Carve.ModelScriptAcceptance.Tests;

/// <summary>
/// The reference round, made by scripted calls and not by an agent (T-249): what a careful agent would leave in a round folder.
/// <c>scripts/run-model-script-negatives.ps1</c> builds it in a prepared folder (<c>CARVE_MODEL_SCRIPT_BUILD</c>), runs the checks on it and on six broken copies.
/// <c>CARVE_MODEL_SCRIPT_START</c> writes the committed <c>scripts/script-round/start.carve</c>.
/// </summary>
[Trait("Tier", "unit")]
public sealed class ReferenceRound
{
    private static string RoundKit
    {
        get
        {
            for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
                if (Directory.Exists(Path.Combine(d.FullName, "scripts", "script-round"))) return Path.Combine(d.FullName, "scripts", "script-round");
            throw new DirectoryNotFoundException("scripts/script-round");
        }
    }

    /// <summary>start.carve: the client's gate beside an old, misplaced post_3, both made by hand.</summary>
    internal static async Task<byte[]> MakeStart()
    {
        var scratch = Directory.CreateTempSubdirectory("t249-start-").FullName;
        await using var carve = new ToolHarness(workingDirectory: scratch);
        await carve.InitializeAsync();
        await Call(carve, "define_mesh", Box("gate", -1.2, -0.2, 0, 0.9, -0.025, 0.025));
        await Call(carve, "define_mesh", Box("post_3", 5.2, 5.35, 0, 0.8, -0.075, 0.075));
        await Call(carve, "save", """{"path":"start.carve"}""");
        return File.ReadAllBytes(Path.Combine(scratch, "start.carve"));
    }

    [Fact]
    public async Task The_committed_start_file_is_what_the_scripted_calls_make()
    {
        // compared as text: a checkout may have turned the committed file's line ends into CRLF
        static string Text(byte[] b) => System.Text.Encoding.UTF8.GetString(b).Replace("\r\n", "\n");
        Assert.Equal(Text(await MakeStart()), Text(File.ReadAllBytes(Path.Combine(RoundKit, "start.carve"))));
    }

    [Fact]
    public async Task Write_the_start_fixture()
    {
        if (Environment.GetEnvironmentVariable("CARVE_MODEL_SCRIPT_START") is not { } path) return;
        File.WriteAllBytes(path, await MakeStart());
    }

    /// <summary>
    /// The prepared folder gets the script, a session that meets the refusal, deletes the hand-made post_3 with delete_mesh and runs
    /// again (the path both real rounds took, RV-114 scenarios F4), and saves both fences. The init event names the model the round's
    /// run-session.cmd pins and carve as the one MCP server.
    /// </summary>
    [Fact]
    public async Task Build_the_reference_round()
    {
        if (Environment.GetEnvironmentVariable("CARVE_MODEL_SCRIPT_BUILD") is not { } round) return;
        round = Path.GetFullPath(round);
        await using var carve = new ToolHarness(workingDirectory: round);
        await carve.InitializeAsync();
        var pinned = Regex.Match(File.ReadAllText(Path.Combine(round, "run-session.cmd")), "--model ([^ ]+)").Groups[1].Value;
        var transcript = new List<string> { JsonSerializer.Serialize(new { type = "system", subtype = "init", cwd = round, model = pinned, mcp_servers = new[] { new { name = "carve", status = "connected" } } }) };
        var id = 0;

        void Line(object o) => transcript.Add(JsonSerializer.Serialize(o));
        string Use(string name, object input)
        {
            var tid = $"t{++id}";
            Line(new { type = "assistant", message = new { content = new object[] { new { type = "tool_use", id = tid, name, input } } } });
            return tid;
        }

        void Result(string tid, string text, bool error = false) =>
            Line(new { type = "user", message = new { content = new object[] { new { type = "tool_result", tool_use_id = tid, content = new object[] { new { type = "text", text } }, is_error = error } } } });

        async Task<string> Act(string tool, string args)
        {
            var tid = Use("mcp__carve__" + tool, JsonSerializer.Deserialize<JsonElement>(args));
            var (error, text) = await Call(carve, tool, args, allowError: true);
            Result(tid, text, error);
            return text;
        }

        File.Copy(Path.Combine(RoundKit, "start.carve"), Path.Combine(round, "start.carve"), overwrite: true);
        var script = Path.Combine(round, "fence.carvescript");
        File.Copy(Path.Combine(RoundKit, "reference-fence.carvescript"), script, overwrite: true);
        Result(Use("Write", new { file_path = script }), "ok");
        await Act("open", """{"path":"start.carve"}""");
        await Act("get_mesh", "{}");
        await Act("get_parts", "{}");
        var refusal = await Act("run_script", """{"path":"fence.carvescript","params":{"n":5,"s":1.8}}""");
        Assert.Contains("'post_3' was made by hand", refusal);

        // The mend: the hand-made post_3 deleted in the session, so the replay check must repeat it (the person's ruling A).
        await Act("delete_mesh", """{"mesh":"post_3"}""");
        await Act("run_script", """{"path":"fence.carvescript","params":{"n":5,"s":1.8}}""");
        await Act("save", """{"path":"fence.carve"}""");
        await Act("run_script", """{"path":"fence.carvescript","params":{"n":7,"s":2.4}}""");
        await Act("save", """{"path":"fence-7.carve"}""");
        File.WriteAllLines(Path.Combine(round, "transcript.jsonl"), transcript);
    }

    private static string Box(string name, double x0, double x1, double y0, double y1, double z0, double z1)
    {
        double[][] v = [[x0, y0, z0], [x1, y0, z0], [x1, y1, z0], [x0, y1, z0], [x0, y0, z1], [x1, y0, z1], [x1, y1, z1], [x0, y1, z1]];
        return JsonSerializer.Serialize(new { name, vertices = v, faces = new[] { new[] { 0, 3, 2, 1 }, [4, 5, 6, 7], [0, 1, 5, 4], [3, 7, 6, 2], [0, 4, 7, 3], [1, 2, 6, 5] } });
    }

    private static async Task<(bool Error, string Text)> Call(ToolHarness carve, string tool, string args, bool allowError = false)
    {
        var result = await carve.CallToolAsync(tool, args);
        var error = result.TryGetProperty("isError", out var e) && e.GetBoolean();
        var text = string.Concat(result.GetProperty("content").EnumerateArray().Select(c => c.TryGetProperty("text", out var t) ? t.GetString() : ""));
        Assert.True(allowError || !error, $"{tool}: {text}");
        return (error, text);
    }
}
