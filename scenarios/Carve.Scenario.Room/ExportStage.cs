using System.Text.Json.Nodes;
using Carve.Debug;
using Carve.Scenario.Orcward;
using static Carve.Scenario.Shed.Checks;

namespace Carve.Scenario.Room;

/// <summary>
/// The room exported in scene mode into <c>game/Content/models/stone-room.glb</c>, three Scry scenes beside it (<c>game/Content/scenes/</c>, each drawing the
/// room through <c>ModelParts</c>), and <c>render_glb</c> against <c>render</c> from two directions under D-6's frame rule, with a control that must fail.
/// </summary>
internal sealed class ExportStage : IRoomStage
{
    public async Task RunAsync(ScenarioDriver driver)
    {
        var content = Path.Combine(driver.RunFolder, "game", "Content");
        var models = Directory.CreateDirectory(Path.Combine(content, "models")).FullName;
        var glb = Path.Combine(models, "stone-room.glb");
        var result = await CallTextAsync(driver, "export", new { path = glb, mode = "scene" });
        await File.WriteAllTextAsync(Path.Combine(driver.RunFolder, "export-scene-result.txt"), result);
        if (result.Contains("warning", StringComparison.OrdinalIgnoreCase) || !result.Contains("stone-room.glb") || !result.Contains("a node for each part"))
            driver.Fail($"export scene: expected a clean report of stone-room.glb with a node for each part, got: {result}");

        WriteScenes(Path.Combine(content, "scenes"));
        await CompareAsync(driver, glb);
    }

    // Eye height 1.6 m. Yaw is degrees to the left of -z, pitch degrees up (Scry's Transform3D orientation).
    private static readonly (string Name, double[] At, double Yaw, double Pitch, double Fov)[] Scenes =
    [
        ("inside-window", [3.0, 1.6, 3.0], 18.4, 2.0, 1.0472),
        ("inside-door", [3.0, 1.6, 3.8], 11.0, -3.0, 1.5),
        ("outside", [-4.5, 4.0, -4.5], -49.0, -14.0, 0.9),
    ];

    private static void WriteScenes(string folder)
    {
        Directory.CreateDirectory(folder);
        foreach (var (name, at, yaw, pitch, fov) in Scenes)
        {
            var scene = new JsonObject
            {
                ["entities"] = new JsonArray(
                    Entity("camera", new JsonObject
                    {
                        ["Camera"] = new JsonObject { ["Mode"] = "Mode3D" },
                        ["PerspectiveProjection"] = new JsonObject { ["FieldOfViewY"] = fov, ["NearZ"] = 0.05, ["FarZ"] = 100 },
                        ["Transform3D"] = new JsonObject { ["Position"] = Vec(at), ["Orientation"] = new JsonObject { ["Yaw"] = yaw, ["Pitch"] = pitch } },
                    }),
                    Entity("ambient", new JsonObject { ["AmbientLight"] = new JsonObject { ["Color"] = Vec([1, 1, 1]), ["Intensity"] = 0.5 } }),
                    Entity("sun", new JsonObject
                    {
                        ["DirectionalLight"] = new JsonObject { ["Color"] = Vec([1, 0.96, 0.9]), ["Intensity"] = 2.0, ["CastsShadow"] = true },
                        ["Transform3D"] = new JsonObject { ["Orientation"] = new JsonObject { ["Pitch"] = -50, ["Yaw"] = 30 } },
                    }),
                    // Never a MeshInstance: it would draw every primitive in the first material (D-1, row 10).
                    Entity("room", new JsonObject { ["ModelParts"] = new JsonObject { ["Model"] = "models/stone-room.glb" } }, "ModelParts")),
            };
            File.WriteAllText(Path.Combine(folder, name + ".json"), scene.ToJsonString(new() { WriteIndented = true }));
        }
    }

    private static JsonObject Vec(double[] v) => new() { ["X"] = v[0], ["Y"] = v[1], ["Z"] = v[2] };

    private static JsonObject Entity(string key, JsonObject components, string? initialiser = null)
    {
        var entity = new JsonObject { ["key"] = key, ["components"] = components };
        if (initialiser is not null) entity["initialisers"] = new JsonArray(initialiser);
        return entity;
    }

    private static async Task CompareAsync(ScenarioDriver driver, string glb)
    {
        var rows = new List<Comparison.Result>();
        void Record(string name, string kind, ScenarioFrame viaRender, ScenarioFrame viaGlb)
        {
            rows.Add(Comparison.Measure(name, kind, viaRender, viaGlb));
            Comparison.WriteTriptych(Path.Combine(driver.RunFolder, "compare", $"{kind}-{name}.png"), viaRender, viaGlb);
        }

        // The window is in the north wall (seen from -z) and the door in the west (from -x).
        ScenarioFrame? north = null;
        foreach (var view in new[] { "-z", "-x" })
        {
            var args = new { view, projection = "orthographic" };
            var rendered = await driver.CaptureAsync($"room-render{view}", args);
            var viaGlb = await driver.CaptureToolAsync("render_glb", $"room-glb{view}", new { path = glb, view, projection = "orthographic" });
            Record($"room{view}", "good", rendered, viaGlb);
            if (view == "-z") north = viaGlb;
        }

        // The control: the file from the north against the model from the west must not pass the rule.
        Record("glb-north-against-render-west", "control", await driver.CaptureAsync("control-render-west", new { view = "-x", projection = "orthographic" }), north!);

        var tsv = new System.Text.StringBuilder();
        tsv.AppendJoin('\t', "name", "kind", "differing", "total", "largest_patch", "fails").Append('\n');
        foreach (var r in rows) tsv.AppendJoin('\t', r.Name, r.Kind, r.Differing, r.Total, r.LargestPatch, r.Fails).Append('\n');
        await File.WriteAllTextAsync(Path.Combine(driver.RunFolder, "differences.tsv"), tsv.ToString());
        foreach (var r in rows.Where(r => r.Kind == "good" && r.Fails)) driver.Fail($"{r.Name}: render_glb differs from render in {r.Differing} of {r.Total} pixels, largest patch {r.LargestPatch} (D-6's rule)");
        foreach (var r in rows.Where(r => r.Kind == "control" && !r.Fails)) driver.Fail($"the control {r.Name} passes the frame rule, so the rule cannot tell the views apart");
    }
}
