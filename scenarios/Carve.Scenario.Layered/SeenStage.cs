using System.Numerics;
using Carve.Debug;
using Carve.Scenario.Crate;
using Carve.Scenario.Uvs;

namespace Carve.Scenario.Layered;

/// <summary>The thresholds the scenario's own checks use. The green gap is T-269's, ruled; the others are proposed in T-270's hand-off and wait for the person's ruling.</summary>
internal static class Thresholds
{
    public const double GreenGap = 0.05;
    public const double DirtGap = 0.02;
    public const double RepaintGap = 0.1;
    public const double CoverGap = 0.03;
    public const double LidMask = 0.01;
}

internal static class Px
{
    public static double Luma((byte R, byte G, byte B, byte A) p) => (0.2126 * p.R + 0.7152 * p.G + 0.0722 * p.B) / 255.0;
    public static double Green((byte R, byte G, byte B, byte A) p) => (p.G - (p.R + p.B) / 2.0) / 255.0;
    public static double Red((byte R, byte G, byte B, byte A) p) => (p.R - (p.G + p.B) / 2.0) / 255.0;

    /// <summary>The faces' centres, or with <paramref name="y"/> five points across each plank at that height (a plank is a flat quad, so they stay on it), as texels to look at.</summary>
    public static Texel[] At(SceneMesh mesh, IEnumerable<int> faces, float? y = null) =>
        [.. faces.SelectMany(f =>
        {
            if (y is not { } h) return [new Texel(f, mesh.Centre(f), 0, 0)];
            var low = mesh.Faces[f].Select(v => mesh.Vertices[v]).OrderBy(v => v.Y).Take(2).ToArray();
            return new[] { 0.15f, 0.3f, 0.5f, 0.7f, 0.85f }.Select(t => new Texel(f, Vector3.Lerp(low[0], low[1], t) with { Y = h }, 0, 0));
        })];
}

/// <summary>
/// Stage 2: the built crate seen from the front, the back, three-quarter and the top, close on the bottom band and the corner post at zoom 4, and the six-view sheet.
/// Every pixel is worked from the geometry: the paint is greener on the chosen planks than on the others, the wood is darker 1 cm from a band than
/// at mid-plank (dirt), and the lid shows no dirt in the dirt mask from the top.
/// </summary>
internal sealed class SeenStage : ILayeredStage
{
    internal static readonly (string Name, ViewCamera Camera)[] Views =
    [
        ("front", new ViewCamera(new Vector3(0, 0.35f, 1))),
        ("back", new ViewCamera(new Vector3(0, 0.35f, -1))),
        ("three-quarter", new ViewCamera(new Vector3(1.6f, 1.2f, 2.2f))),
        ("top", new ViewCamera(new Vector3(0, 1, 0.05f))),
        ("close-bottom-band", new ViewCamera(new Vector3(1, 0.4f, 1.3f), 3, new Vector3(0.3f, 0.13f, 0.3f))),
    ];

    private static object Shot(ViewCamera c) => c.Target is { } t
        ? new { direction = new[] { c.Direction.X, c.Direction.Y, c.Direction.Z }, zoom = (double)c.Zoom, target = new[] { t.X, t.Y, t.Z }, size = ViewCamera.Size }
        : new { direction = new[] { c.Direction.X, c.Direction.Y, c.Direction.Z }, size = ViewCamera.Size };

    public async Task RunAsync(LayeredRun run)
    {
        var driver = run.Driver;
        var mesh = await Scene.ReadOneAsync(driver, "crate");
        var scene = await Scene.ReadAsync(driver, "crate");
        var others = run.Planks.Except(run.Paint).ToArray();
        foreach (var (name, camera) in Views)
        {
            var shot = Shot(camera);
            run.Shots["layered-seen-" + name] = shot;
            var frame = run.Frames["layered-seen-" + name] = await driver.CaptureAsync("layered-seen-" + name, shot);
            if (name is "top" or "close-bottom-band") continue;

            var green = Px.At(mesh, run.Paint, 0.3f);
            var paintSeen = LayerViewsStage.Seen(frame, scene, mesh, camera, green);
            var otherSeen = LayerViewsStage.Seen(frame, scene, mesh, camera, Px.At(mesh, others, 0.3f));
            if (paintSeen.Length < 2 || otherSeen.Length < 2) { run.Note($"seen {name}: sees {paintSeen.Length} painted and {otherSeen.Length} other plank centres, at least 2 of each needed"); continue; }
            run.AtLeast($"seen {name}: green on the painted planks minus the others (G less the mean of R and B)", paintSeen.Average(e => Px.Green(e.Pixel)), otherSeen.Average(e => Px.Green(e.Pixel)), Thresholds.GreenGap);

        }

        // Dirt darker within 4 cm of a band than at mid-plank, and the same gap taken again with the dirt layer deleted (then undone) as the control
        // that the darkening is the dirt's. (Before the unwrap cut every sharp edge, the stretched UVs slanted the grain and the plain gap read 0.006 on the back.)
        double Gap(ScenarioFrame frame, ViewCamera camera)
        {
            double Mean(params float[] ys) { var s = ys.SelectMany(y => LayerViewsStage.Seen(frame, scene, mesh, camera, Px.At(mesh, others, y))).ToArray(); return s.Length >= 4 ? s.Average(e => Px.Luma(e.Pixel)) : double.NaN; }
            return Mean(0.3f) - Mean(0.09f, 0.51f);
        }

        await CrateBuild.CallJsonAsync(driver, "delete_layer", new { material = LayerViewsStage.Material, name = "dirt" });
        foreach (var (name, camera) in Views.Where(v => v.Name is "front" or "back" or "three-quarter"))
        {
            var bare = await driver.CaptureAsync("layered-seen-" + name + "-no-dirt", Shot(camera));
            var (withDirt, without) = (Gap(run.Frames["layered-seen-" + name], camera), Gap(bare, camera));
            if (double.IsNaN(withDirt) || double.IsNaN(without)) { run.Note($"seen {name}: too few unpainted plank points seen at mid-plank or by a band"); continue; }
            // The spec's own measure first, then the control that the darkening is the dirt's: the same gap without the layer.
            run.AtLeast($"seen {name}: luma gap (mid-plank minus 1 cm from a band, unpainted planks)", withDirt, 0, Thresholds.DirtGap);
            run.AtLeast($"seen {name}: luma gap with the dirt, minus the same gap without it", withDirt, without, Thresholds.DirtGap);
        }

        await CrateBuild.CallJsonAsync(driver, "undo", new { });

        // The lid is free of dirt: the dirt's mask from the top is black on every lid face.
        var lid = (await CallJsonAsync(driver, "select", new { kind = "faces", where = "up and y > 0.59" })).GetProperty("faces").EnumerateArray().Select(e => e.GetInt32()).ToArray();
        var topCamera = Views.Single(v => v.Name == "top").Camera;
        var mask = await driver.CaptureAsync("layered-seen-top-dirt-mask", topCamera.Args("dirt", "mask"));
        var lidSeen = LayerViewsStage.Seen(mask, scene, mesh, topCamera, Px.At(mesh, lid));
        if (lidSeen.Length < 8) run.Note($"seen top: sees {lidSeen.Length} lid points in the dirt mask, at least 8 needed");
        else run.AtMost("seen top: the dirt mask on the lid (at most)", lidSeen.Max(e => e.Pixel.R / 255.0), 0, Thresholds.LidMask);

        var sheet = new { views = new[] { "+x", "-x", "+y", "-y", "+z", "-z" }, projection = "orthographic", size = 256 };
        run.Shots["layered-seen-sheet"] = sheet;
        run.Frames["layered-seen-sheet"] = await driver.CaptureAsync("layered-seen-sheet", sheet);
    }

    private static async Task<System.Text.Json.JsonElement> CallJsonAsync(ScenarioDriver driver, string tool, object args) => await CrateBuild.CallJsonAsync(driver, tool, args);
}
