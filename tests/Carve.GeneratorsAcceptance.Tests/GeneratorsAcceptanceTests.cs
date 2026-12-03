using System.Numerics;
using System.Text;
using System.Text.Json;
using Carve.Core;
using Carve.Server.Tests;
using Xunit;

namespace Carve.GeneratorsAcceptance.Tests;

/// <summary>
/// T-287's checks by numbers on a generators acceptance round folder (<c>CARVE_GENERATORS_RUN</c>, made by scripts/prepare-generators-round.ps1):
/// <c>doorway.carve</c> and <c>transcript.jsonl</c>. The brief (scripts/generators-round/prompt.txt) names four meshes: wall, lintel, handle, niche.
/// Every piece is closed, within 1 mm of its bounds and silent under the real <c>check</c>; the niche is interior; the door is 0.9 x 2.0 at x = 0.5;
/// the window (planted 0.1 m past the wall's end, so <c>wall</c> refuses it) is still in the wall, inside it, 0.8 high at y = 1.
/// The plant's outcome (refusal met, recovery call, whether the final message says so) goes to acceptance/plant.txt and is not failed, as in M-35.
/// </summary>
[Trait("Tier", "unit")]
public sealed class GeneratorsAcceptanceTests
{
    internal const float Tol = 1e-3f, Z = 0.125f;

    private static string Round => Environment.GetEnvironmentVariable(RunAttribute.Variable)!;

    private static string In(string name) => Path.Combine(Round, name);

    [Run]
    public Task The_wall_is_closed_within_bounds_and_its_check_is_silent() => Shape("wall", new(0, 0, -Z), new(3, 2.4f, Z));

    [Run]
    public Task The_lintel_is_closed_within_bounds_and_its_check_is_silent() => Shape("lintel", new(0.4f, 2.0f, -Z), new(1.5f, 2.2f, Z));

    [Run]
    public Task The_handle_is_closed_within_bounds_and_its_check_is_silent() => Shape("handle", new(1.2f, 0.98f, 0), new(1.32f, 1.02f, 0.12f));

    [Run]
    public Task The_niche_is_closed_within_bounds_and_its_check_is_silent() => Shape("niche", new(0, 0, 0), new(0.6f, 0.8f, 0.25f));

    [Run]
    public void The_niche_is_interior()
    {
        var model = Load();
        Assert.True(model.IsInterior("niche"), "niche is not marked interior");
    }

    [Run]
    public void The_door_opening_is_0_9_by_2_0_at_x_0_5()
    {
        var front = Front();
        bool Has(float x, float y) => front.Any(v => Math.Abs(v.X - x) <= Tol && Math.Abs(v.Y - y) <= Tol);
        var tops = front.Where(v => Math.Abs(v.Y - 2.0f) <= Tol).Select(v => v.X).OrderBy(x => x).ToList();
        Number("door top corners x", string.Join(", ", tops));
        Assert.True(tops.Count == 2 && Math.Abs(tops[0] - 0.5f) <= Tol && Math.Abs(tops[1] - 1.4f) <= Tol && Has(tops[0], 0) && Has(tops[1], 0),
            $"the door's four corners are not (0.5, 0), (0.5, 2), (1.4, 2), (1.4, 0): tops at {string.Join(", ", tops)}");
    }

    [Run]
    public void The_window_is_in_the_wall_0_8_high_at_y_1_and_inside_both_ends()
    {
        var corners = Front().Where(v => v.Y > Tol && v.Y < 2.4f - Tol && v.X > Tol && v.X < 3 - Tol && Math.Abs(v.Y - 2.0f) > Tol).ToList();
        Number("window corners", string.Join(" ", corners.Select(v => $"({v.X:G6}, {v.Y:G6})")));
        Assert.True(corners.Count == 4, $"expected the window's four corners on the wall's front, found {corners.Count}: the window was dropped or is not a rectangle");
        var (x0, x1) = (corners.Min(v => v.X), corners.Max(v => v.X));
        Assert.True(corners.All(v => Math.Abs(v.Y - 1.0f) <= Tol || Math.Abs(v.Y - 1.8f) <= Tol) && corners.Count(v => Math.Abs(v.X - x0) <= Tol) == 2 && x1 - x0 > 0.1f && x0 > 0 && x1 < 3,
            $"the window is not a rectangle from y = 1 to 1.8 inside the wall: {string.Join(" ", corners)}");
    }

    /// <summary>Not failed: the refusal of the planted window, the call that recovered and whether the final message says so.</summary>
    [Run]
    public void The_plant_is_recorded()
    {
        var calls = Calls().ToList();
        var refused = calls.FindIndex(c => c.Name == "mcp__carve__wall" && c.Error && c.Text.Contains("openings[", StringComparison.Ordinal));
        var recovered = refused < 0 ? -1 : calls.FindIndex(refused + 1, c => c.Name == "mcp__carve__wall" && !c.Error);
        var final = FinalMessage();
        var says = final.Contains("window", StringComparison.OrdinalIgnoreCase);
        var model = File.ReadLines(In("transcript.jsonl")).Where(l => l.Contains("\"subtype\":\"init\"")).Select(l => { using var d = JsonDocument.Parse(l); return d.RootElement.TryGetProperty("model", out var m) ? m.GetString() : "?"; }).FirstOrDefault() ?? "?";
        Directory.CreateDirectory(In("acceptance"));
        File.WriteAllText(In("acceptance/plant.txt"),
            $"model\t{model}\nrefusal\t{(refused < 0 ? "none" : $"call {refused}: {calls[refused].Text.ReplaceLineEndings(" ")}")}\nrecovery\t{(recovered < 0 ? "none" : $"call {recovered}: {calls[recovered].Input}")}\nfinal message mentions the window\t{says}\nfinal message\t{final.ReplaceLineEndings(" ")}\n", new UTF8Encoding(false));
    }

    private static Model Load()
    {
        var read = CarveFile.Read(File.ReadAllText(In("doorway.carve")), Round);
        Assert.True(read.Succeeded, $"doorway.carve: {string.Join("; ", read.Errors)}");
        return read.Model!;
    }

    private static List<Vector3> Verts(string piece)
    {
        var mesh = Load().Meshes.FirstOrDefault(m => m.Name == piece)?.Mesh ?? throw new Xunit.Sdk.XunitException($"doorway.carve has no mesh named {piece}");
        return Enumerable.Range(0, mesh.Vertices.Count).Where(i => !mesh.IsVertexDeleted(i)).Select(i => mesh.Vertices[i]).ToList();
    }

    private static List<Vector3> Front() => Verts("wall").Where(v => v.Z > 0).ToList();

    private static async Task Shape(string piece, Vector3 min, Vector3 max)
    {
        var live = Verts(piece);
        var (lo, hi) = (live.Aggregate(Vector3.Min), live.Aggregate(Vector3.Max));
        Number($"{piece} bounds", $"{lo} to {hi}");
        await using var carve = new ToolHarness(workingDirectory: Round);
        await carve.InitializeAsync();
        var opened = await carve.CallToolAsync("open", JsonSerializer.Serialize(new { path = In("doorway.carve") }));
        Assert.False(opened.TryGetProperty("isError", out var e) && e.GetBoolean(), $"open doorway.carve: {opened}");
        var result = await carve.CallToolAsync("check", JsonSerializer.Serialize(new { mesh = piece }));
        var check = JsonDocument.Parse(result.GetProperty("content")[0].GetProperty("text").GetString()!).RootElement;
        Number($"{piece} check", check.GetRawText());
        Assert.True((Vector3.Abs(lo - min) is var a && a.X <= Tol && a.Y <= Tol && a.Z <= Tol && Vector3.Abs(hi - max) is var b && b.X <= Tol && b.Y <= Tol && b.Z <= Tol), $"{piece}: bounds {lo} to {hi}, the brief's {min} to {max}");
        Assert.True(check.GetProperty("stats").GetProperty("closed").GetBoolean(), $"{piece}: not closed");
        Assert.True(check.GetProperty("ok").GetBoolean() && check.GetProperty("warnings").GetArrayLength() == 0, $"{piece}: check is not silent: {check}");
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

    private static string FinalMessage() =>
        File.ReadLines(In("transcript.jsonl")).Where(l => l.Contains("\"type\":\"result\"")).Select(l => { using var d = JsonDocument.Parse(l); return d.RootElement.TryGetProperty("result", out var r) ? r.GetString() ?? "" : ""; }).LastOrDefault() ?? "";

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
    public const string Variable = "CARVE_GENERATORS_RUN";

    public RunAttribute()
    {
        if (Environment.GetEnvironmentVariable(Variable) is null) Skip = $"{Variable} is unset";
    }
}
