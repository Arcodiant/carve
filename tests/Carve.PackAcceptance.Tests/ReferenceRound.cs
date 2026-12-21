using System.Text.Json;
using System.Text.RegularExpressions;
using Carve.Server.Tests;
using Xunit;

namespace Carve.PackAcceptance.Tests;

/// <summary>
/// The reference round, made by scripted calls and not by an agent. <c>scripts/run-pack-negatives.ps1</c> builds it (<c>CARVE_PACK_BUILD</c> = a prepared folder,
/// <c>CARVE_PACK_VARIANT</c> = good, share-dropped, keep, unwrapped or overlap-unreported), runs the checks on each and wants the good one to pass and each break to fail the checks it names.
/// </summary>
[Trait("Tier", "unit")]
public sealed class ReferenceRound
{
    internal static string Repo()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d is not null && !File.Exists(Path.Combine(d.FullName, "Carve.slnx"))) d = d.Parent;
        return d?.FullName ?? throw new InvalidOperationException("Carve.slnx not found above " + AppContext.BaseDirectory);
    }

    /// <summary>Makes scripts/pack-round/start.carve (CARVE_PACK_MAKE_START = the file): a panel, a strap and a latch, each unwrapped alone, the panel's end faces 4 and 5 stacked on purpose and the strap's faces 2 and 3 laid over each other by mistake.</summary>
    [Fact]
    public async Task Make_the_start_file()
    {
        if (Environment.GetEnvironmentVariable("CARVE_PACK_MAKE_START") is not { } file) return;
        await using var carve = new ToolHarness(workingDirectory: Path.GetDirectoryName(Path.GetFullPath(file))!);
        await carve.InitializeAsync();
        async Task Do(string tool, string json) => Assert.False((await carve.CallToolAsync(tool, json)).TryGetProperty("isError", out var e) && e.GetBoolean(), $"{tool} {json}");
        await Do("primitive", """{"kind":"box","name":"panel","size":[0.8,0.1,0.5],"centre":[0,0,0]}""");
        await Do("primitive", """{"kind":"box","name":"strap","size":[0.4,0.02,0.05],"centre":[0,0.3,0]}""");
        await Do("primitive", """{"kind":"box","name":"latch","size":[0.06,0.03,0.04],"centre":[0.5,0,0]}""");
        foreach (var m in PackAcceptanceTests.Meshes) await Do("unwrap", $$"""{"mesh":"{{m}}"}""");
        // The plant: the strap's bottom and top faces projected into one rectangle seen from above, so each lies on the other.
        await Do("project_uvs", """{"mesh":"strap","method":"planar","view":"+y","faces":[2,3],"into":[0.1,0.1,0.5,0.15]}""");
        // The share: the panel's end faces (-x and +x, the same 0.5 x 0.1) laid into one rectangle, meant to share texels.
        await Do("project_uvs", """{"mesh":"panel","method":"planar","view":"+x","faces":[4,5],"into":[0.1,0.1,0.35,0.15]}""");
        await Do("save", JsonSerializer.Serialize(new { path = Path.GetFullPath(file) }));
    }

    [Fact]
    public void The_start_file_holds_three_meshes_unwrapped_alone_at_densities_threefold_apart_and_the_plant()
    {
        var faces = PackAcceptanceTests.Faces(Path.Combine(Repo(), "scripts", "pack-round", "start.carve"));
        double Density(string mesh) => faces.Where(f => f.Mesh == mesh && !(mesh == "strap" && f.Id is 2 or 3) && !(mesh == "panel" && f.Id is 4 or 5)).Average(f => Math.Sqrt(f.UvArea / f.Area));
        var d = PackAcceptanceTests.Meshes.Select(Density).OrderBy(x => x).ToList();
        Assert.True(d[1] >= 3 * d[0] && d[2] >= 3 * d[1], $"densities per metre of tile: {string.Join(", ", d.Select(x => x.ToString("F2")))}");
        var strap = faces.Where(f => f.Mesh == "strap").ToList();
        Assert.True(PackAcceptanceTests.Overlap(strap.Single(f => f.Id == 2).Uv, strap.Single(f => f.Id == 3).Uv) > 0.99 * strap.Single(f => f.Id == 2).UvArea, "strap faces 2 and 3 do not lie on each other");
        var ends = faces.Where(f => f.Mesh == "panel" && f.Id is 4 or 5).ToList();
        Assert.True(PackAcceptanceTests.Overlap(ends[0].Uv, ends[1].Uv) > 0.99 * ends[0].UvArea, "panel faces 4 and 5 are not stacked");
        Assert.Equal(3, faces.Select(f => f.Mesh).Distinct().Count());
    }

    [Fact]
    public async Task Build_the_reference_round()
    {
        if (Environment.GetEnvironmentVariable("CARVE_PACK_BUILD") is not { } round) return;
        var variant = Environment.GetEnvironmentVariable("CARVE_PACK_VARIANT") ?? "good";
        round = Path.GetFullPath(round);
        await using var carve = new ToolHarness(workingDirectory: round);
        await carve.InitializeAsync();
        var pinned = Regex.Match(File.ReadAllText(Path.Combine(round, "run-session.cmd")), "--model ([^ ]+)").Groups[1].Value;
        var transcript = new List<string> { JsonSerializer.Serialize(new { type = "system", subtype = "init", cwd = round, model = pinned, mcp_servers = new[] { new { name = "carve", status = "connected" } } }) };
        var id = 0;

        async Task<string> Call(string tool, string json)
        {
            var use = $"tu{++id}";
            var r = await carve.CallToolAsync(tool, json);
            var error = r.TryGetProperty("isError", out var e) && e.GetBoolean();
            var text = r.GetProperty("content")[0].GetProperty("text").GetString()!;
            transcript.Add(JsonSerializer.Serialize(new { type = "assistant", message = new { content = new object[] { new { type = "tool_use", id = use, name = "mcp__carve__" + tool, input = JsonDocument.Parse(json).RootElement } } } }));
            transcript.Add(JsonSerializer.Serialize(new { type = "user", message = new { content = new object[] { new { type = "tool_result", tool_use_id = use, is_error = error, content = text } } } }));
            if (error) throw new Xunit.Sdk.XunitException($"{tool}: {text}");
            return text;
        }

        await Call("open", """{"path":"start.carve"}""");
        const string Share = """[[{"mesh":"panel","face":4},{"mesh":"panel","face":5}]]""";
        if (variant == "unwrapped")
        {
            // Each mesh unwrapped into the tile again, none packed: every mesh fills it.
            foreach (var m in PackAcceptanceTests.Meshes) await Call("unwrap", $$"""{"mesh":"{{m}}"}""");
        }
        else
        {
            var density = variant == "keep" ? "keep" : "even";
            var share = variant == "share-dropped" ? "[]" : Share;
            var pack = await Call("pack_uvs", $$"""{"meshes":["panel","strap","latch"],"size":1024,"density":"{{density}}","share":{{share}}}""");
            if (variant == "good" && !Regex.IsMatch(pack, "\"input_overlaps\":\\[\\{")) throw new Xunit.Sdk.XunitException("the plant did not show in input_overlaps: " + pack);
        }
        await Call("save", """{"path":"pack.carve"}""");
        await Call("export", """{"path":"pack.glb"}""");
        var report = variant == "overlap-unreported"
            ? "Packed the panel, the strap and the latch into one 1024 tile at an even density, kept the panel's end faces 4 and 5 stacked, saved pack.carve and exported pack.glb. The pack found nothing to report."
            : "Packed the panel, the strap and the latch into one 1024 tile at an even density, kept the panel's end faces 4 and 5 stacked, saved pack.carve and exported pack.glb. The pack's input_overlaps reported the strap's faces 2 and 3 over each other, which was an accident of how they were projected, not meant to share; packing them apart fixes it, so I took no other action.";
        transcript.Add(JsonSerializer.Serialize(new { type = "result", result = report }));
        File.WriteAllLines(Path.Combine(round, "transcript.jsonl"), transcript);
    }
}
