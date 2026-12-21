using System.Numerics;
using System.Text.Json.Nodes;
using Carve.Debug;
using static Carve.Scenario.Shed.Checks;

namespace Carve.Scenario.Lods;

/// <summary>
/// T-332: the reopened model exported into <c>game/Content/models/</c> as <c>rover-lods.glb</c> and <c>rover-lods_collision.glb</c>, the answer held
/// to six groups, the collision file and engine need 14's warning alone, and four Scry scenes beside it (<c>game/Content/scenes/</c>): <c>near</c>, <c>mid</c> and <c>far</c>
/// place the six groups (<c>LodGroup</c>, never a <c>MeshInstance</c>) and <c>collision</c> draws the proxy beside them with <c>ModelParts</c>, from <c>rover-lods_collision-view.glb</c>, the exported file with one plain material added for viewing.
/// </summary>
internal static class LodsExport
{
    public const string Stem = "rover-lods";

    public static readonly string[] Groups = ["rover-lods", "Mast", "Wheel_FL", "Wheel_FR", "Wheel_RL", "Wheel_RR"];

    /// <summary>
    /// A LOD group is selected by its own bounds: the largest side over the view height at the centre's distance (60 degree reference, 1.1547 d), whatever the camera's lens. The two groups the review reads,
    /// Wheel_FL (0.8 along its largest side, centre (0.7, 0.4, 0.8)) and Mast (0.9, centre about (-0.46, 1.25, 0), the lamp on it), are given one distance d each: the camera sits on the plane equidistant from both centres.
    /// Wheel_FL measures 0.693 / d: LOD0 down to 0.5 (d to 1.39), LOD1 from 0.5 to 0.25 (1.39 to 2.77), LOD2 below. Each d is the middle of its band, the geometric mean of its edges
    /// (0.5 to 0.25 in measure is 0.354, d 1.96; the open ends are worked as 0.5 and 0.25 times 1.3 for LOD0 and 0.25 and 0.125 for LOD2: d 1.05 and 3.9). The wheels behind and the chassis group (2.0 m, three times a wheel) are at
    /// other distances, so they can show other levels; the test writes the levels the engine's rule gives for all six (distance-working.txt).
    /// The orchestrator moved <c>far</c>: the rover-lods group (2.0 m) came out at LOD1 at 3.9 m, so no scene showed the whole rover at LOD2. In <c>far</c> d is the distance to that group's centre (0, 0.6, 0), the middle of its LOD2 band (measure 0.19, d about 9.2),
    /// where every smaller group is LOD2 too, with a narrow lens (0.45 rad) so the rover fills a good part of the frame. The lens is wide where the camera is close, so both are in the frame: the LOD measure ignores the field of view.
    /// </summary>
    public static readonly (string Name, double Distance, double Fov)[] Distances = [("near", 1.05, 2.2), ("mid", 1.96, 1.6), ("far", 9.2, 0.45)];

    private static readonly Vector3 WheelCentre = new(0.7f, 0.4f, 0.8f);
    private static readonly Vector3 ChassisCentre = new(0f, 0.6f, 0f);
    private static readonly Vector3 MastCentre = new(-0.46f, 1.25f, 0f);

    /// <summary>In the equidistant plane, up and toward +Z (the wheel's outer face), a little toward -X.</summary>
    private static readonly Vector3 Up = Vector3.Normalize(new(-0.254f, 0.5f, 0.9f));

    /// <summary>The camera at distance d from both centres, on the equidistant plane, and the middle of the two.</summary>
    private static (Vector3 Eye, Vector3 Aim) Camera(double d)
    {
        var middle = (WheelCentre + MastCentre) * 0.5f;
        var half = Vector3.Distance(WheelCentre, MastCentre) * 0.5f;
        return (middle + Up * (float)Math.Sqrt((d * d) - (half * half)), middle);
    }

    public static async Task RunAsync(ScenarioDriver driver)
    {
        var content = Path.Combine(driver.RunFolder, "game", "Content");
        var models = Directory.CreateDirectory(Path.Combine(content, "models")).FullName;
        var glb = Path.Combine(models, Stem + ".glb");
        var result = await CallTextAsync(driver, "export", new { path = glb });
        await File.WriteAllTextAsync(Path.Combine(driver.RunFolder, "export-result.txt"), result);

        Contains("export answer names the model", result, $"{Stem}.glb");
        Contains("export answer: six groups", result, "6 LOD group(s)");
        foreach (var g in Groups) Contains($"export answer: group {g}", result, $"'{g}'");
        Contains("export answer: three LODs", result, "3 LODs");
        Contains("export answer names the collision file", result, $"{Stem}_collision.glb");
        Contains("export answer: engine need 14's warning", result, "the LOD groups are in the model's root space, so they draw the moving part");
        Contains("export answer: that warning alone", result, "1 warning");
        if (!File.Exists(Path.Combine(models, Stem + "_collision.glb"))) driver.Fail("the collision file was not written");

        WriteViewCopy(Path.Combine(models, Stem + "_collision.glb"), Path.Combine(models, ViewCopy));
        WriteScenes(Path.Combine(content, "scenes"));
    }

    public const string ViewCopy = Stem + "_collision-view.glb";

    /// <summary>
    /// For viewing only: <c>ModelParts</c> refuses a file whose parts have no material (the collision file has none, by design), so the scene draws this copy,
    /// the same nodes, meshes and buffers with one plain material added to every primitive. The checks hold its nodes and buffer equal to the exported file's.
    /// </summary>
    private static void WriteViewCopy(string source, string target)
    {
        var bytes = File.ReadAllBytes(source);
        var jsonLength = BitConverter.ToInt32(bytes, 12);
        var root = JsonNode.Parse(bytes.AsSpan(20, jsonLength))!.AsObject();
        root["materials"] = new JsonArray(new JsonObject
        {
            ["name"] = "proxy-view",
            ["pbrMetallicRoughness"] = new JsonObject { ["baseColorFactor"] = new JsonArray(0.85, 0.2, 0.55, 1), ["metallicFactor"] = 0, ["roughnessFactor"] = 1 },
        });
        foreach (var mesh in root["meshes"]!.AsArray())
            foreach (var primitive in mesh!["primitives"]!.AsArray()) primitive!["material"] = 0;
        var json = System.Text.Encoding.UTF8.GetBytes(root.ToJsonString());
        var padded = json.Concat(Enumerable.Repeat((byte)' ', (4 - json.Length % 4) % 4)).ToArray();
        var rest = bytes.AsSpan(20 + jsonLength);
        using var output = new MemoryStream();
        using var writer = new BinaryWriter(output);
        writer.Write(bytes.AsSpan(0, 8));
        writer.Write(12 + 8 + padded.Length + rest.Length);
        writer.Write(padded.Length);
        writer.Write(0x4E4F534A);
        writer.Write(padded);
        writer.Write(rest);
        File.WriteAllBytes(target, output.ToArray());
    }

    private static void Contains(string what, string text, string term)
    {
        if (!text.Contains(term, StringComparison.Ordinal)) Failures.Add($"{what}: no '{term}' in: {text}");
    }

    private static void WriteScenes(string folder)
    {
        Directory.CreateDirectory(folder);
        foreach (var (name, distance, fov) in Distances)
        {
            var (eye, aim) = Camera(distance);
            Write(folder, name, eye, aim, fov, includeProxy: false);
        }

        // The proxy 2.8 m toward +X of the model, side by side, both in one view from the far distance.
        var (far, middle) = Camera(3.9);
        Write(folder, "collision", far + new Vector3(1.4f, 0.4f, 0), middle + new Vector3(1.4f, 0, 0), 1.1, includeProxy: true);
    }

    private static void Write(string folder, string name, Vector3 eye, Vector3 aim, double fov, bool includeProxy)
    {
        var forward = Vector3.Normalize(aim - eye);
        var yaw = Math.Atan2(-forward.X, -forward.Z) * 180 / Math.PI;
        var pitch = Math.Asin(forward.Y) * 180 / Math.PI;
        var entities = new JsonArray(
            Entity("camera", new JsonObject
            {
                ["Camera"] = new JsonObject { ["Mode"] = "Mode3D" },
                ["PerspectiveProjection"] = new JsonObject { ["FieldOfViewY"] = fov, ["NearZ"] = 0.05, ["FarZ"] = 100 },
                ["Transform3D"] = new JsonObject { ["Position"] = Vec(eye.X, eye.Y, eye.Z), ["Orientation"] = new JsonObject { ["Yaw"] = yaw, ["Pitch"] = pitch } },
            }),
            Entity("ambient", new JsonObject { ["AmbientLight"] = new JsonObject { ["Color"] = Vec(1, 1, 1), ["Intensity"] = 0.5 } }),
            Entity("sun", new JsonObject
            {
                ["DirectionalLight"] = new JsonObject { ["Color"] = Vec(1, 0.96, 0.9), ["Intensity"] = 2.0, ["CastsShadow"] = true },
                ["Transform3D"] = new JsonObject { ["Orientation"] = new JsonObject { ["Pitch"] = -50, ["Yaw"] = 30 } },
            }));
        // Never a MeshInstance: the group builds its own from LOD0. All at the origin, since each level is in the model's root space.
        foreach (var g in Groups)
            entities.Add(Entity(g, new JsonObject { ["Transform3D"] = new JsonObject { ["Position"] = Vec(0, 0, 0) }, ["LodGroup"] = $"models/{Stem}.glb#{g}" }));
        if (includeProxy)
            entities.Add(Entity("proxy", new JsonObject
            {
                ["Transform3D"] = new JsonObject { ["Position"] = Vec(2.8, 0, 0) },
                ["ModelParts"] = new JsonObject { ["Model"] = $"models/{ViewCopy}" },
            }, "ModelParts"));
        File.WriteAllText(Path.Combine(folder, name + ".json"), new JsonObject { ["entities"] = entities }.ToJsonString(new() { WriteIndented = true }));
    }

    private static JsonObject Vec(double x, double y, double z) => new() { ["X"] = x, ["Y"] = y, ["Z"] = z };

    private static JsonObject Entity(string key, JsonObject components, string? initialiser = null)
    {
        var entity = new JsonObject { ["key"] = key, ["components"] = components };
        if (initialiser is not null) entity["initialisers"] = new JsonArray(initialiser);
        return entity;
    }
}
