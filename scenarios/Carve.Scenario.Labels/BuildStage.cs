using Carve.Debug;
using Carve.Scenario.Uvs;
using static Carve.Scenario.Crate.CrateBuild;

namespace Carve.Scenario.Labels;

/// <summary>
/// Stage 1: the key and the screen built from a plain launch through the tools. The key is a <c>primitive</c> box 18 x 8 x 18 mm at x -0.10 whose top face gets UVs
/// 0..1 by <c>project_uvs</c> and the material <c>key-legend</c> (<c>legend.texgraph</c>'s <c>base_colour</c> and <c>roughness</c>, label A), its other faces
/// <c>key-plastic</c>; the screen is a box 160 x 90 x 10 mm at x 0.06, standing, its +z face UV 0..1 and <c>screen-label</c> (<c>screen.texgraph</c>'s
/// <c>base_colour</c> and its <c>glow</c> as the emissive texture, label SATURN), its other faces <c>bezel</c>. <c>check</c> is silent.
/// </summary>
internal sealed class BuildStage : ILabelsStage
{
    public const string KeyLegend = "key-legend", ScreenLabel = "screen-label";

    public async Task RunAsync(LabelsRun run)
    {
        var driver = run.Driver;
        foreach (var file in new[] { "graphs/legend.texgraph", "graphs/screen.texgraph", "fonts/IBMPlexSans-Bold.ttf", "fonts/OFL.txt" })
        {
            var to = run.InRun(file);
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            File.Copy(Path.Combine(run.Here, file), to, overwrite: true);
        }

        await CallJsonAsync(driver, "primitive", new { kind = "box", name = "key", size = new[] { 0.018, 0.008, 0.018 }, centre = new[] { -0.10, 0.004, 0.0 } });
        await CallJsonAsync(driver, "primitive", new { kind = "box", name = "screen", size = new[] { 0.16, 0.09, 0.01 }, centre = new[] { 0.06, 0.045, 0.0 } });
        var keyMesh = await Scene.ReadOneAsync(driver, "key");
        var screenMesh = await Scene.ReadOneAsync(driver, "screen");
        int Facing(SceneMesh m, System.Numerics.Vector3 n) => Enumerable.Range(0, m.Faces.Length).Single(f => System.Numerics.Vector3.Dot(System.Numerics.Vector3.Normalize(m.Normal(f)), n) > 0.99f);
        int top = Facing(keyMesh, World.KeyNormal), front = Facing(screenMesh, World.ScreenNormal);
        await CallJsonAsync(driver, "project_uvs", new { mesh = "key", method = "planar", view = "+y", faces = new[] { top }, into = new[] { 0, 0, 1, 1 } });
        await CallJsonAsync(driver, "project_uvs", new { mesh = "screen", method = "planar", view = "front", faces = new[] { front }, into = new[] { 0, 0, 1, 1 } });

        object G(string graph, string output, int size, string label) => new { graph = run.InRun(Path.Combine("graphs", graph)), output, size, parameters = new { label } };
        var made = new[]
        {
            new { name = "key-plastic", args = (object)new { name = "key-plastic", base_colour = "#d8d4c8" } },
            new { name = "bezel", args = (object)new { name = "bezel", base_colour = "#202428" } },
            new { name = KeyLegend, args = (object)new { name = KeyLegend, base_colour_texture = G("legend.texgraph", "base_colour", 256, "A"), metallic_roughness_texture = G("legend.texgraph", "roughness", 256, "A") } },
            new { name = ScreenLabel, args = (object)new { name = ScreenLabel, base_colour_texture = G("screen.texgraph", "base_colour", 512, "SATURN"), emissive_texture = G("screen.texgraph", "glow", 512, "SATURN") } },
        };
        foreach (var m in made)
        {
            var defined = await CallJsonAsync(driver, "define_material", m.args);
            if (defined.TryGetProperty("warnings", out var w) && w.GetArrayLength() != 0) run.Note($"define_material {m.name}: warnings {w}");
        }

        int[] Others(SceneMesh m, int except) => [.. Enumerable.Range(0, m.Faces.Length).Where(f => f != except)];
        await CallJsonAsync(driver, "set_material", new { mesh = "key", material = KeyLegend, faces = new[] { top } });
        await CallJsonAsync(driver, "set_material", new { mesh = "key", material = "key-plastic", faces = Others(keyMesh, top) });
        await CallJsonAsync(driver, "set_material", new { mesh = "screen", material = ScreenLabel, faces = new[] { front } });
        await CallJsonAsync(driver, "set_material", new { mesh = "screen", material = "bezel", faces = Others(screenMesh, front) });

        foreach (var mesh in new[] { "key", "screen" })
        {
            var check = await CallJsonAsync(driver, "check", new { mesh });
            if (check.GetProperty("warnings").GetArrayLength() != 0) run.Note($"check {mesh}: warnings {check.GetProperty("warnings")}");
        }

        run.Log.Add($"built: key top face {top}, screen front face {front}");
    }
}
