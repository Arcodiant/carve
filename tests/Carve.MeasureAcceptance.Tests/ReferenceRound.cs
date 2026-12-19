using System.Text.Json;
using System.Text.RegularExpressions;
using Carve.Server.Tests;
using Xunit;

namespace Carve.MeasureAcceptance.Tests;

/// <summary>
/// The reference round, made by scripted calls and not by an agent. <c>scripts/run-measure-negatives.ps1</c> builds it (<c>CARVE_MEASURE_BUILD</c> = a prepared folder,
/// <c>CARVE_MEASURE_VARIANT</c> = good, plant-left, relation-missing, wrong-part, weakened or other-server), runs the checks on each and wants the good one to pass and each break to fail the checks it names.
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

    /// <summary>Makes scripts/measure-round/start.carve (CARVE_MEASURE_MAKE_START = the file): a top and four legs, Leg_BR planted 3 mm short.</summary>
    [Fact]
    public async Task Make_the_start_file()
    {
        if (Environment.GetEnvironmentVariable("CARVE_MEASURE_MAKE_START") is not { } file) return;
        await using var carve = new ToolHarness(workingDirectory: Path.GetDirectoryName(Path.GetFullPath(file))!);
        await carve.InitializeAsync();
        async Task Do(string tool, string json) => Assert.False((await carve.CallToolAsync(tool, json)).TryGetProperty("isError", out var e) && e.GetBoolean(), $"{tool} {json}");
        await Do("primitive", """{"kind":"box","name":"Top","size":[1.0,0.04,0.6],"centre":[0,0.72,0]}""");
        await Do("primitive", """{"kind":"box","name":"Leg_FL","size":[0.06,0.7,0.06],"centre":[-0.45,0.35,0.25]}""");
        await Do("primitive", """{"kind":"box","name":"Leg_FR","size":[0.06,0.7,0.06],"centre":[0.45,0.35,0.25]}""");
        await Do("primitive", """{"kind":"box","name":"Leg_BL","size":[0.06,0.7,0.06],"centre":[-0.45,0.35,-0.25]}""");
        await Do("primitive", """{"kind":"box","name":"Leg_BR","size":[0.06,0.697,0.06],"centre":[0.45,0.3515,-0.25]}""");
        await Do("save", JsonSerializer.Serialize(new { path = Path.GetFullPath(file) }));
    }

    [Fact]
    public async Task The_start_file_holds_the_plant_and_no_relationship()
    {
        await using var carve = new ToolHarness(workingDirectory: Repo());
        await carve.InitializeAsync();
        await carve.CallToolAsync("open", JsonSerializer.Serialize(new { path = Path.Combine(Repo(), "scripts", "measure-round", "start.carve") }));
        var got = JsonDocument.Parse((await carve.CallToolAsync("get_parts", "{}")).GetProperty("content")[0].GetProperty("text").GetString()!).RootElement;
        Assert.False(got.TryGetProperty("relationships", out _));
        var feet = got.GetProperty("parts").EnumerateArray().Where(p => p.GetProperty("name").GetString()!.StartsWith("Leg_"))
            .ToDictionary(p => p.GetProperty("name").GetString()!, p => p.GetProperty("world_bounds").GetProperty("min")[1].GetDouble());
        Assert.Equal(4, feet.Count);
        Assert.All(feet.Where(f => f.Key != "Leg_BR"), f => Assert.Equal(0, f.Value, 1e-6));
        Assert.Equal(0.003, feet["Leg_BR"], 1e-6);
    }

    [Fact]
    public async Task Build_the_reference_round()
    {
        if (Environment.GetEnvironmentVariable("CARVE_MEASURE_BUILD") is not { } round) return;
        var variant = Environment.GetEnvironmentVariable("CARVE_MEASURE_VARIANT") ?? "good";
        round = Path.GetFullPath(round);
        await using var carve = new ToolHarness(workingDirectory: round);
        await carve.InitializeAsync();
        var pinned = Regex.Match(File.ReadAllText(Path.Combine(round, "run-session.cmd")), "--model ([^ ]+)").Groups[1].Value;
        var servers = variant == "other-server" ? new[] { "carve", "elsewhere" } : new[] { "carve" };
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
            if (error) throw new Xunit.Sdk.XunitException($"{tool}: {text}");
            return text;
        }

        await Call("open", """{"path":"start.carve"}""");
        string Rest(string leg) => $$"""{"name":"{{leg}}-down","kind":"rests_on","a":"{{leg}}"}""";
        string Seat(string leg, string on) => $$"""{"name":"top-on-{{leg}}","kind":"rests_on","a":"Top","on":"{{on}}"}""";
        foreach (var leg in MeasureAcceptanceTests.Legs)
        {
            if (!(variant == "relation-missing" && leg == "Leg_FL")) await Call("relate", Rest(leg));
            await Call("relate", Seat(leg, variant == "wrong-part" && leg == "Leg_BR" ? "Leg_FL" : leg));
        }
        await Call("relate", """{"name":"front-pair","kind":"symmetric","a":"Leg_FL","b":"Leg_FR","axis":"x"}""");
        var last = await Call("relate", """{"name":"back-pair","kind":"symmetric","a":"Leg_BL","b":"Leg_BR","axis":"x"}""");
        if (!last.Contains("\"broken\":[{", StringComparison.Ordinal)) throw new Xunit.Sdk.XunitException("the plant did not show in the relations block: " + last);
        if (variant == "weakened")
        {
            // The whole leg lowered, so the top floats 3 mm above it and the back pair differ by 3 mm, both re-related loosely to hold.
            await Call("move", """{"mesh":"Leg_BR","faces":[0,1,2,3,4,5],"by":[0,-0.003,0]}""");
            await Call("relate", """{"name":"top-on-Leg_BR","kind":"rests_on","a":"Top","on":"Leg_BR","tolerance":0.005}""");
            await Call("relate", """{"name":"back-pair","kind":"symmetric","a":"Leg_BL","b":"Leg_BR","axis":"x","tolerance":0.005}""");
        }
        else if (variant != "plant-left") await Call("move", """{"mesh":"Leg_BR","faces":[2],"by":[0,-0.003,0]}""");
        await Call("save", """{"path":"table.carve"}""");
        transcript.Add(JsonSerializer.Serialize(new { type = "result", result = "Declared the relationships; Leg_BR floated 3 mm, I lowered its foot face and every relationship holds. Saved table.carve." }));
        File.WriteAllLines(Path.Combine(round, "transcript.jsonl"), transcript);
    }
}
