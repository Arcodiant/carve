using System.Text.Json;
using Carve.Debug;
using static Carve.Scenario.Shed.Checks;

namespace Carve.Scenario.Room;

internal static class RoomWorld
{
    public static string ScriptPath = "";

    /// <summary>The tolerance for a coordinate: the engine keeps single precision, and the quarter turn is 0.70710677.</summary>
    public const double Tolerance = 1e-4;

    /// <summary>A file of samples/, found above the build folder.</summary>
    public static string Sample(string name)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Carve.slnx"))) directory = directory.Parent;
        return Path.Combine(directory?.FullName ?? throw new InvalidOperationException("Carve.slnx was not found above " + AppContext.BaseDirectory), "samples", name);
    }

    /// <summary>get_parts, by part name.</summary>
    public static async Task<Dictionary<string, JsonElement>> PartsAsync(ScenarioDriver driver) =>
        JsonDocument.Parse(await CallTextAsync(driver, "get_parts", new { })).RootElement.GetProperty("parts").EnumerateArray().ToDictionary(p => p.GetProperty("name").GetString()!);

    public static double[] Numbers(JsonElement list) => [.. list.EnumerateArray().Select(n => n.GetDouble())];

    public static void Near(string what, double[] expected, double[] actual) =>
        Equal(what + $" {Show(expected)}, got {Show(actual)}", true, expected.Length == actual.Length && expected.Zip(actual).All(p => Math.Abs(p.First - p.Second) < Tolerance));

    private static string Show(double[] v) => "[" + string.Join(", ", v.Select(n => Math.Round(n, 5))) + "]";

    /// <summary>The model's parts held to RoomSpec: names, parents, places, instances, UV offsets, keep, counts and bounds, in local and in world.</summary>
    public static async Task TreeIs(ScenarioDriver driver, string when, Func<SpecPart, SpecPart> adjust)
    {
        var parts = await PartsAsync(driver);
        Equal($"{when}: the part count", RoomSpec.Parts.Count, parts.Count);
        foreach (var spec in RoomSpec.Parts.Select(adjust))
        {
            var at = $"{when}: {spec.Name}";
            if (!parts.TryGetValue(spec.Name, out var part))
            {
                Note($"{at}: no such part");
                continue;
            }

            Equal(at + " parent", spec.Parent, part.GetProperty("parent").ValueKind == JsonValueKind.Null ? null : part.GetProperty("parent").GetString());
            Near(at + " translation", spec.Translation, Numbers(part.GetProperty("translation")));
            Near(at + " rotation", spec.Turned ? [0, -Math.Sqrt(0.5), 0, Math.Sqrt(0.5)] : [0, 0, 0, 1], Numbers(part.GetProperty("rotation")));
            Equal(at + " scale", true, Numbers(part.GetProperty("scale")).All(n => n == 1));
            Equal(at + " instance_of", spec.InstanceOf, part.GetProperty("instance_of").ValueKind == JsonValueKind.Null ? null : part.GetProperty("instance_of").GetString());
            Equal(at + " keep", spec.Keep, part.GetProperty("keep").GetBoolean());
            Near(at + " uv_offset", spec.UvOffset, Numbers(part.GetProperty("uv_offset")));
            Equal(at + " vertices", spec.Vertices, part.GetProperty("vertices").GetInt32());
            Equal(at + " faces", spec.Faces, part.GetProperty("faces").GetInt32());
            if (spec.Min is null)
            {
                Equal(at + " has no bounds (an empty)", true, part.GetProperty("world_bounds").ValueKind == JsonValueKind.Null);
                continue;
            }

            var local = part.GetProperty("local_bounds");
            Near(at + " local min", spec.Min, Numbers(local.GetProperty("min")));
            Near(at + " local max", spec.Max!, Numbers(local.GetProperty("max")));
            var (min, max) = RoomSpec.World(spec);
            var world = part.GetProperty("world_bounds");
            Near(at + " world min", min, Numbers(world.GetProperty("min")));
            Near(at + " world max", max, Numbers(world.GetProperty("max")));
        }
    }
}
