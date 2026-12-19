using System.Text.Json;
using Carve.Debug;
using ModelContextProtocol.Protocol;

namespace Carve.Scenario.Measure;

/// <summary>What the stages share: failure notes, calls and the run folder's files.</summary>
internal static class Run
{
    public static readonly List<string> Failures = [];

    public static void Note(string message) => Failures.Add(message);

    public static void Equal<T>(string what, T expected, T actual)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual)) Note($"{what}: expected {expected}, got {actual}");
    }

    /// <summary>The product answers in single precision, so numbers are compared within 1e-5 m.</summary>
    public static void Near(string what, double? expected, double? actual, double within = 1e-5)
    {
        if (expected is null || actual is null) Equal(what, expected, actual);
        else if (Math.Abs(expected.Value - actual.Value) > within) Note($"{what}: expected {expected}, got {actual}");
    }

    public static void SameList(string what, IEnumerable<string> expected, IEnumerable<string> actual) =>
        Equal(what, string.Join(",", expected), string.Join(",", actual));

    public static string Text(CallToolResult r) => r.Content.OfType<TextContentBlock>().FirstOrDefault()?.Text ?? "";

    /// <summary>A call that must succeed; a tool error is noted and the run goes on. Returns the answer as JSON (empty on an error).</summary>
    public static async Task<JsonElement> Ok(ScenarioDriver d, string tool, object args)
    {
        var r = await d.CallAsync(tool, args);
        if (r.IsError is true)
        {
            Note($"{tool}: {Text(r)}");
            return JsonDocument.Parse("{}").RootElement.Clone();
        }

        try { return JsonDocument.Parse(Text(r)).RootElement.Clone(); }
        catch (JsonException) { return JsonSerializer.SerializeToElement(Text(r)); } // save_script and the like answer plain text
    }

    public static string Dir(ScenarioDriver d, string name)
    {
        var p = Path.Combine(d.RunFolder, name);
        Directory.CreateDirectory(p);
        return p;
    }

    /// <summary>The repo's samples folder, found above the scenario's binaries (as the Replay scenario does).</summary>
    public static string Sample(string name)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Carve.slnx"))) dir = dir.Parent;
        return Path.Combine(dir?.FullName ?? throw new InvalidOperationException("Carve.slnx not found above " + AppContext.BaseDirectory), "samples", name);
    }

    /// <summary>The relations block of an edit's answer: held, the broken names, the fixed names and the broken blocks.</summary>
    public static (int Held, string[] Broken, string[] Fixed, JsonElement[] BrokenBlocks) Relations(JsonElement answer)
    {
        if (!answer.TryGetProperty("relations", out var r)) { Note("the answer has no relations block"); return (-1, [], [], []); }
        var broken = r.GetProperty("broken").EnumerateArray().ToArray();
        return (r.GetProperty("held").GetInt32(), [.. broken.Select(b => b.GetProperty("name").GetString()!)],
            [.. r.GetProperty("fixed").EnumerateArray().Select(f => f.GetString()!)], broken);
    }

    /// <summary>The six relationships of T-339, as relate takes them (relate's worked example).</summary>
    public static readonly object[] Declared =
    [
        new { name = "cab-seat", kind = "rests_on", a = "Cab", on = "Chassis" },
        new { name = "mast-seat", kind = "rests_on", a = "Mast", on = "Chassis" },
        new { name = "wheel-down", kind = "rests_on", a = "Wheel_FL" },
        new { name = "cab-centre", kind = "centred_on", a = "Cab", on = "Chassis", axes = "z" },
        new { name = "wheel-clear", kind = "clear_of", a = "Wheel_FL", b = "Chassis", min = 0.01 },
        new { name = "front-pair", kind = "symmetric", a = "Wheel_FL", b = "Wheel_FR", axis = "z" },
    ];
}
