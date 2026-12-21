using System.Numerics;
using System.Text.Json;
using Carve.Debug;
using Carve.Scenario.Shed;
using static Carve.Scenario.Shed.Checks;

namespace Carve.Scenario.Finish;

/// <summary>The stages in order, and what they share: the frames of one model in one state, and the samples beside the scenario.</summary>
internal static class FinishStages
{
    public static readonly Vector3 FrontRight = new(1f, 0.6f, 1f);
    public static readonly Vector3 BackLeft = new(-1f, 0.6f, -1f);

    public static async Task RunAsync(ScenarioDriver driver)
    {
        await CrateStage.RunAsync(driver);
        await RoverStage.RunAsync(driver);
    }

    /// <summary>
    /// B-38: the mesh smooth, then every edge matching <c>angle &gt; 60</c> marked hard too (the person's ruling), as <c>FinishSamplesTests</c> does;
    /// the mesh's hard edges as reported, with how many that marked beyond the bevels' own (a rule's count, not the product's answer).
    /// </summary>
    public static async Task<MeshShading> SmoothAndHardenAsync(ScenarioDriver driver, string? mesh, int newlyHard)
    {
        var name = mesh ?? "the crate";
        Dictionary<string, object> Args(params (string, object)[] more) => new[] { ("mesh", (object?)mesh) }.Concat(more.Select(m => (m.Item1, (object?)m.Item2))).Where(p => p.Item2 is not null).ToDictionary(p => p.Item1, p => p.Item2!);
        var smooth = MeshShading.Of(await CallJsonAsync(driver, "set_shading", Args(("shading", "smooth"))));
        var sharp = (await CallJsonAsync(driver, "select", Args(("kind", "edges"), ("where", "angle > 60")))).GetProperty("edges");
        if (sharp.GetArrayLength() == 0) { Equal($"{name}: edges over 60 degrees newly hard", newlyHard, 0); return smooth; }
        var all = MeshShading.Of(await CallJsonAsync(driver, "mark_edges", Args(("edges", sharp), ("hard", true))));
        Equal($"{name}: edges over 60 degrees newly hard", newlyHard, all.Hard.Count - smooth.Hard.Count);
        return all;
    }

    public static string Sample(string name) => Path.Combine(Path.GetDirectoryName(typeof(FinishStages).Assembly.Location)!, name);

    /// <summary>A saved model equals the sample by content (each is the one writer's text; line endings aside).</summary>
    public static async Task SavedIsSampleAsync(ScenarioDriver driver, string name)
    {
        var path = Path.Combine(driver.RunFolder, "work", name);
        await CallTextAsync(driver, "save", new { path });
        Equal($"the saved {name}, by content, is samples/{name}", true,
            File.ReadAllText(path).ReplaceLineEndings("\n") == File.ReadAllText(Sample(name)).ReplaceLineEndings("\n"));
    }

    private static Dictionary<string, object> Args(Vector3 direction, float zoom, Vector3? target, string? mode)
    {
        var args = new Dictionary<string, object> { ["direction"] = new[] { direction.X, direction.Y, direction.Z } };
        if (zoom != 1) args["zoom"] = zoom;
        if (target is { } t) args["target"] = new[] { t.X, t.Y, t.Z };
        if (mode is not null) args["mode"] = mode;
        return args;
    }

    /// <summary>
    /// The five frames of one model in one state: front-right and back-left along <paramref name="views"/>, and along the first of them a close
    /// on a corner (zoom 6), the normals look and the wireframe, each judged against <paramref name="world"/>. In the <c>after</c> state each shaded frame must also differ from
    /// the <c>before</c> one. Under the <c>before-as-after</c> break the after frames are the before ones.
    /// </summary>
    public static async Task<Dictionary<string, ScenarioFrame>> ShootAsync(ScenarioDriver driver, string model, string state, FinishWorld world, (Vector3 FrontRight, Vector3 BackLeft) views, Vector3 corner, Dictionary<string, ScenarioFrame>? before)
    {
        var frames = new Dictionary<string, ScenarioFrame>();
        var shots = new (string Name, Vector3 Direction, float Zoom, Vector3? Target, string? Mode)[]
        {
            ("front-right", views.FrontRight, 1, null, null),
            ("back-left", views.BackLeft, 1, null, null),
            ("corner", views.FrontRight, 6, corner, null),
            ("normals", views.FrontRight, 1, null, "normals"),
            ("wire", views.FrontRight, 1, null, "wireframe"),
        };
        foreach (var (name, direction, zoom, target, mode) in shots)
        {
            var frame = await driver.CaptureAsync($"{model}-{state}-{name}", Args(direction, zoom, target, mode));
            frames[name] = frame;
            var judged = state == "after" && FinishBreak.Value == "before-as-after" ? before![name] : frame;
            Equal($"{frame.Name}: size", (512, 512), (frame.Width, frame.Height));
            var camera = new Camera(world.Min, world.Max, direction, 512, false, null, zoom, target);
            var what = frame.Name;
            switch (mode)
            {
                case "normals": FinishJudge.Normals(judged, world, camera, what); break;
                case "wireframe": FinishJudge.Wire(judged, world, camera, what); break;
                default: FinishJudge.Shaded(judged, world, camera, what, name == "corner" ? 10000 : 2000, state == "after"); break;
            }

            if (state == "after" && mode is null)
            {
                var changed = FinishJudge.Changed(before![name], judged);
                Console.Error.WriteLine($"finish: {what}: {changed} pixels differ from before");
                if (changed < 150) Note($"{what}: only {changed} pixels differ from the before frame, fewer than 150");
            }
        }

        return frames;
    }
}
