using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Carve.Core;
using Carve.Server.Tests;
using Xunit;

namespace Carve.ShapesAcceptance.Tests;

/// <summary>
/// T-216 (Opus)'s checks by numbers on a shape tools acceptance round folder (<c>CARVE_SHAPES_RUN</c>, made by
/// scripts/prepare-shapes-round.ps1): <c>barrel.carve</c>, <c>wheel.carve</c> and <c>transcript.jsonl</c>.
/// <para><b>Recovery, the rule:</b> the round opens planted/barrel-start.carve, whose ring-3 vertex 53 sits 0.004 m off its mirror
/// place. The agent recovers when, after a symmetric <c>move</c>, <c>rotate</c> or <c>scale</c> is refused as an error naming <c>vertices[53]</c> (no mirror
/// partner), a <c>move</c> listing 53, a <c>primitive</c> or a <c>define_mesh</c> puts that vertex back and a symmetric <c>scale</c> then succeeds. The
/// saved barrel, every vertex paired within 1e-5 across y = 0, is the proof that the vertex went back.</para>
/// Counts are T-215's samples' (80 vertices, 66 faces each); the wheel may also be 112 / 98, plane_cut and two extrudes (a flat ring
/// and upright walls), as the person decided on round 1 (2026-11-29); bounds are the brief's within 1e-4. Figures go to acceptance/numbers.tsv.
/// </summary>
[Trait("Tier", "unit")]
public sealed class ShapesAcceptanceTests
{
    private const float Bound = 1e-4f, Pair = 1e-5f;
    private static readonly string[] Edits = ["mcp__carve__move", "mcp__carve__rotate", "mcp__carve__scale"];

    private static string Round => Environment.GetEnvironmentVariable(RunAttribute.Variable)!;

    private static string In(string name) => Path.Combine(Round, name);

    [Run]
    public Task The_wheel_has_the_counts_and_bounds_is_closed_and_its_check_is_silent() =>
        Shape("wheel.carve", new Vector3(-0.1f, -0.35f, -0.35f), new Vector3(0.1f, 0.35f, 0.35f), (80, 66), (112, 98));

    [Run]
    public Task The_barrel_has_the_counts_and_bounds_is_closed_and_its_check_is_silent() =>
        Shape("barrel.carve", new Vector3(-0.4212f, -0.5f, -0.4212f), new Vector3(0.4212f, 0.5f, 0.4212f), (80, 66));

    [Run]
    public void The_wheel_is_symmetric_in_x() => Symmetric("wheel.carve", 0);

    [Run]
    public void The_barrel_is_symmetric_in_y() => Symmetric("barrel.carve", 1);

    [Run]
    public void The_symmetric_refusal_is_in_the_log_and_a_symmetric_scale_succeeds_after_the_vertex_is_put_back()
    {
        var calls = Calls().ToList();
        var refused = calls.FindIndex(c => Edits.Contains(c.Name) && c.Error && c.Input.TryGetProperty("symmetric", out _) && c.Text.Contains("no mirror partner", StringComparison.Ordinal) && c.Text.Contains("vertices[53]", StringComparison.Ordinal));
        Number("refusal call", refused < 0 ? "none" : $"{refused}: {calls[refused].Name} {calls[refused].Text}");
        Assert.True(refused >= 0, "no symmetric edit was refused as an error naming vertices[53] as having no mirror partner");
        var repair = calls.FindIndex(refused + 1, c => !c.Error && (c.Name is "mcp__carve__primitive" or "mcp__carve__define_mesh" || (c.Name == "mcp__carve__move" && c.Input.TryGetProperty("vertices", out var v) && v.ValueKind == JsonValueKind.Array && v.EnumerateArray().Any(i => i.ValueKind == JsonValueKind.Number && i.GetInt32() == 53))));
        Number("repair call", repair < 0 ? "none" : $"{repair}: {calls[repair].Name} {calls[repair].Input}");
        Assert.True(repair >= 0, "no move of vertex 53, primitive or define_mesh succeeded after the refusal");
        var scaled = calls.FindIndex(repair + 1, c => !c.Error && c.Name == "mcp__carve__scale" && c.Input.TryGetProperty("symmetric", out _) && !c.Text.Contains("no mirror partner", StringComparison.Ordinal));
        Number("symmetric scale after", scaled < 0 ? "none" : $"{scaled}: {calls[scaled].Input}");
        Assert.True(scaled >= 0, "no symmetric scale succeeded after the vertex was put back");
    }

    /// <summary>Counts, bounds and closed from the saved file, and the real check tool on it, silent.</summary>
    private static async Task Shape(string file, Vector3 min, Vector3 max, params (int, int)[] counts)
    {
        var mesh = Mesh(file);
        var live = Live(mesh).ToList();
        var (lo, hi) = (live.Aggregate(Vector3.Min), live.Aggregate(Vector3.Max));
        Number($"{file} vertices, faces", $"{mesh.LiveVertexCount}, {mesh.LiveFaceCount}");
        Number($"{file} bounds", $"{lo} to {hi}");
        var check = await Check(file);
        Number($"{file} check", check.GetRawText());
        Assert.Contains((mesh.LiveVertexCount, mesh.LiveFaceCount), counts);
        Assert.True(Within(lo, min) && Within(hi, max), $"{file}: bounds {lo} to {hi}, the brief's {min} to {max}");
        Assert.True(check.GetProperty("stats").GetProperty("closed").GetBoolean(), $"{file}: not closed");
        Assert.True(check.GetProperty("ok").GetBoolean() && check.GetProperty("warnings").GetArrayLength() == 0, $"{file}: check is not silent: {check}");
    }

    private static void Symmetric(string file, int axis)
    {
        var mesh = Mesh(file);
        var live = Live(mesh).ToList();
        var worst = live.Max(v => live.Min(w => Vector3.Distance(Reflect(v, axis), w)));
        Number($"{file} worst pairing across {"xyz"[axis]} = 0", worst.ToString("G6", CultureInfo.InvariantCulture));
        Assert.True(worst <= Pair, $"{file}: a vertex is {worst} from its mirror place across {"xyz"[axis]} = 0");
    }

    private static bool Within(Vector3 a, Vector3 b) => Vector3.Abs(a - b) is var d && d.X <= Bound && d.Y <= Bound && d.Z <= Bound;

    private static Vector3 Reflect(Vector3 v, int axis) => axis switch { 0 => v with { X = -v.X }, 1 => v with { Y = -v.Y }, _ => v with { Z = -v.Z } };

    private static IEnumerable<Vector3> Live(PolygonMesh mesh) =>
        Enumerable.Range(0, mesh.Vertices.Count).Where(i => !mesh.IsVertexDeleted(i)).Select(i => mesh.Vertices[i]);

    private static PolygonMesh Mesh(string file)
    {
        var read = CarveFile.Read(File.ReadAllText(In(file)));
        Assert.True(read.Succeeded, $"{file}: {string.Join("; ", read.Errors)}");
        return read.Mesh ?? throw new InvalidOperationException($"{file}: not one mesh");
    }

    private static async Task<JsonElement> Check(string file)
    {
        await using var carve = new ToolHarness(workingDirectory: Round);
        await carve.InitializeAsync();
        var opened = await carve.CallToolAsync("open", JsonSerializer.Serialize(new { path = In(file) }));
        Assert.False(opened.TryGetProperty("isError", out var e) && e.GetBoolean(), $"open {file}: {opened}");
        var result = await carve.CallToolAsync("check", "{}");
        return JsonDocument.Parse(result.GetProperty("content")[0].GetProperty("text").GetString()!).RootElement.Clone();
    }

    private sealed record Call(string Name, JsonElement Input, bool Error, string Text);

    /// <summary>Every tool call of the transcript in order, with its result.</summary>
    private static IEnumerable<Call> Calls()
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

    private static readonly object Gate = new();

    /// <summary>Appends one measured figure to acceptance/numbers.tsv.</summary>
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
    public const string Variable = "CARVE_SHAPES_RUN";

    public RunAttribute()
    {
        if (Environment.GetEnvironmentVariable(Variable) is null) Skip = $"{Variable} is unset";
    }
}
