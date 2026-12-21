using Carve.Debug;
using static Carve.Scenario.Crate.CrateBuild;

namespace Carve.Scenario.Labels;

/// <summary>
/// Stage 2: the four frames at A and SATURN (front, three-quarter, close on the key top, grazing on the screen). The first render bakes the four slots and says so
/// in its <c>baked:</c> line; the three after it bake nothing. Each frame is judged by <see cref="Look.Frame"/>.
/// </summary>
internal sealed class SeenStage : ILabelsStage
{
    public async Task RunAsync(LabelsRun run)
    {
        var world = await World.ReadAsync(run.Driver);
        run.World = world;
        foreach (var cam in Cameras.All)
        {
            var frame = run.Seen[cam.Name] = await run.Driver.CaptureAsync("labels-" + cam.Name + "-a-saturn", cam.Args);
            Baked.Check(run, $"{cam.Name} at A/SATURN", frame, cam.Name == "front" ? [BuildStage.KeyLegend, BuildStage.ScreenLabel] : []);
            Look.Frame(run, "A/SATURN " + cam.Name, frame, cam, LabelState.A, world);
        }
    }
}

/// <summary>Reads render's <c>baked:</c> line: the materials it names, once each.</summary>
internal static class Baked
{
    public static void Check(LabelsRun run, string what, ScenarioFrame frame, string[] expected)
    {
        var line = frame.Caption?.Split('\n').FirstOrDefault(l => l.StartsWith("baked: ", StringComparison.Ordinal));
        string[] materials = line is null ? [] : [.. System.Text.Json.JsonDocument.Parse(line["baked: ".Length..]).RootElement.EnumerateArray().Select(e => e.GetProperty("material").GetString()!).Distinct().Order(StringComparer.Ordinal)];
        run.Log.Add($"{what}: {line ?? "nothing baked"}");
        if (!materials.SequenceEqual(expected.Order(StringComparer.Ordinal))) run.Note($"{what}: expected baked [{string.Join(", ", expected)}], render said [{string.Join(", ", materials)}]");
    }
}
