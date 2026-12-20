using System.Numerics;
using System.Text.Json;
using Carve.Debug;
using Carve.Scenario.Crate;
using Carve.Scenario.Uvs;

namespace Carve.Scenario.Layered;

/// <summary>A texel of a layer's mask: its face, the point of the mesh it lies on, and the pixel of the 1024 <c>uvs</c> look that shows it.</summary>
internal readonly record struct Texel(int Face, Vector3 P, int Px, int Py);

/// <summary>One camera of <c>render</c> as the checks work it: a direction, a zoom about a target.</summary>
internal sealed record ViewCamera(Vector3 Direction, float Zoom = 1, Vector3? Target = null)
{
    public const int Size = 512;

    public object Args(string layer, string show) => Target is { } t
        ? new { direction = new[] { Direction.X, Direction.Y, Direction.Z }, zoom = (double)Zoom, target = new[] { t.X, t.Y, t.Z }, size = Size, layer = new { material = LayerViewsStage.Material, name = layer }, show }
        : new { direction = new[] { Direction.X, Direction.Y, Direction.Z }, size = Size, layer = new { material = LayerViewsStage.Material, name = layer }, show };

    /// <summary>The camera the checks predict from: this one, or under the <c>mirror</c> break the same mirrored top to bottom.</summary>
    public ViewCamera Predicted(Vector3 min, Vector3 max) => LayeredRun.Break != "mirror" ? this
        : this with { Direction = Direction with { Y = -Direction.Y }, Target = Target is { } t ? t with { Y = min.Y + max.Y - t.Y } : null };
}

/// <summary>
/// Stage 1: the layered crate (samples/crate-layered.carve, opened with its graphs beside it) with each layer alone over grey and each mask unlit,
/// from the front, the back and close (zoom 4) on the front-most face where the paint's mask changes, plus the <c>uvs</c> look of each mask.
/// Every pixel is worked from <c>get_mesh</c>'s geometry and UVs and the mask texels read through <c>render mode=uvs</c>: a mask frame must show
/// the texel's grey at each seen point, white where the mask is 1 and black where it is 0; the paint alone must be green where its mask is 1
/// and the grey it was laid on where it is 0; the dirt alone darker where its mask is 1 than where it is 0.
/// The mask values come from the product's own <c>uvs</c> mask frame, so this stage holds <c>render layer/show</c> to that frame (and to the geometry),
/// not the masks to an independent value: a wrong occlusion range, a breakup offset or an ignored <c>invert</c> shared by both draw paths passes here.
/// The flatten's and the masks' correctness is held independently by the Graphs tests (<c>LayerMaskBakeTests</c>) and by the Seen stage's dirt gap and lid.
/// </summary>
internal sealed class LayerViewsStage : ILayeredStage
{
    public const string Material = "crate-wood";
    private const int UvFrame = 1024;

    /// <summary>Where a mask counts as on, by layer: the paint's is a clean 0 or 1, the dirt's (an inverted occlusion range times grime) only reaches about a third on this crate.</summary>
    private static double On(string layer) => layer == "paint" ? 0.9 : 0.3;
    private static readonly string[] Layers = ["paint", "dirt"];
    private static readonly Vector3 Front = new(1.6f, 1.2f, 2.2f);

    private static (int X, int Y) UvPixel(Vector2 uv) => ((int)(UvFrame / 16.0 + uv.X * UvFrame * 7 / 8.0), (int)(UvFrame / 16.0 + uv.Y * UvFrame * 7 / 8.0));

    /// <summary>Texels well inside each mapped face (the centroid and the points a half and a quarter of the way to each corner), at least 3 px of the uvs look from its UV edges.</summary>
    private static Texel[] Texels(SceneMesh mesh)
    {
        var found = new List<Texel>();
        foreach (var (f, uv) in mesh.Uvs)
        {
            var loop = mesh.Faces[f];
            if (uv.Length != loop.Length) continue;
            var centre = uv.Aggregate(Vector2.Zero, (a, b) => a + b) / uv.Length;
            foreach (var c in uv.SelectMany(u => new[] { (u + centre) / 2, (u + 3 * centre) / 4 }).Append(centre))
            {
                if (Enumerable.Range(0, uv.Length).Any(k => Geo.DistanceToSegment(c, uv[k], uv[(k + 1) % uv.Length]) * UvFrame * 7 / 8.0 < 3)) continue;
                for (var k = 1; k < loop.Length - 1; k++)
                {
                    var (u, v, w) = Geo.Barycentric(new Vector3(c, 0), new Vector3(uv[0], 0), new Vector3(uv[k], 0), new Vector3(uv[k + 1], 0));
                    if (u < 0 || v < 0 || w < 0) continue;
                    var p = mesh.Vertices[loop[0]] * u + mesh.Vertices[loop[k]] * v + mesh.Vertices[loop[k + 1]] * w;
                    var (px, py) = UvPixel(c);
                    found.Add(new Texel(f, p, px, py));
                    break;
                }
            }
        }

        return [.. found];
    }

    /// <summary>The texels of a set, with the frame's pixel at each, for those facing the camera and in its sight.</summary>
    internal static (Texel Texel, (byte R, byte G, byte B, byte A) Pixel)[] Seen(ScenarioFrame frame, Scene scene, SceneMesh mesh, ViewCamera camera, IEnumerable<Texel> texels)
    {
        var (min, max) = (mesh.BoundsMin, mesh.BoundsMax);
        var c = camera.Predicted(min, max);
        var project = CameraPixels.Perspective(min, max, c.Direction, ViewCamera.Size, c.Zoom, c.Target);
        var eye = CameraPixels.Eye(min, max, c.Direction, c.Target);
        return [.. texels.Where(t => Vector3.Dot(mesh.Normal(t.Face), eye - t.P) > 0 && Geo.InSight(scene, mesh, t.Face, eye, t.P))
            .Select(t => (t, CameraPixels.Holding(project(t.P))))
            .Where(e => e.Item2.X >= 0 && e.Item2.Y >= 0 && e.Item2.X < ViewCamera.Size && e.Item2.Y < ViewCamera.Size)
            .Select(e => (e.t, frame.Pixel(e.Item2.X, e.Item2.Y)))];
    }

    public async Task RunAsync(LayeredRun run)
    {
        var driver = run.Driver;
        var opened = await driver.CallAsync("open", new { path = Path.Combine(run.Here, "crate-layered.carve") });
        if (opened.IsError == true) { run.Note("open: the layered crate did not open"); return; }
        var mesh = await Scene.ReadOneAsync(driver, "crate");
        var scene = await Scene.ReadAsync(driver, "crate");
        var texels = Texels(mesh);
        run.Log.Add($"texels: {texels.Length} on {mesh.Uvs.Count} mapped faces");

        // The masks as the uvs look shows them: the texel each point lies in, 0 to 1.
        var masks = new Dictionary<string, double[]>();
        foreach (var layer in Layers)
        {
            var uvs = await driver.CaptureAsync($"layered-uvs-{layer}-mask", new { mode = "uvs", mesh = "crate", image = new { material = Material, layer, mask = true, size = UvFrame }, size = UvFrame });
            masks[layer] = [.. texels.Select(t => uvs.Pixel(t.Px, t.Py).R / 255.0)];
            run.Log.Add($"uvs {layer}: mean {masks[layer].Average():F3}, {masks[layer].Count(m => m > On(layer))} texels above {On(layer)}, {masks[layer].Count(m => m > 0.15)} above 0.15, {masks[layer].Count(m => m > 0.2)} above 0.2, {masks[layer].Max():F2} at most, {masks[layer].Count(m => m < 0.1)} below 0.1");
        }

        var index = texels.Select((t, i) => (t, i)).ToArray();
        var cameras = new List<(string Name, string? Only, ViewCamera Camera)> { ("front", null, new ViewCamera(new Vector3(0, 0.35f, 1))), ("back", null, new ViewCamera(new Vector3(0, 0.35f, -1))) };
        foreach (var layer in Layers)
        {
            // The close: the strongest cluster of the layer's mask (the sum of its values within 0.15 m), seen from the front or the back,
            // whichever holds more of it, so the close frames a band or island edge where the layer is dense, not one stray texel (zoom 4).
            var best = new[] { Front, -Front }.Select(dir =>
            {
                var eye = CameraPixels.Eye(mesh.BoundsMin, mesh.BoundsMax, dir);
                var on = index.Where(e => masks[layer][e.i] > On(layer) && Vector3.Dot(mesh.Normal(e.t.Face), eye - e.t.P) > 0 && Geo.InSight(scene, mesh, e.t.Face, eye, e.t.P)).ToArray();
                var cluster = on.MaxBy(e => on.Where(o => Vector3.Distance(o.t.P, e.t.P) < 0.15f).Sum(o => masks[layer][o.i]));
                return (dir, cluster, score: on.Where(o => Vector3.Distance(o.t.P, cluster.t.P) < 0.15f).Sum(o => masks[layer][o.i]));
            }).MaxBy(e => e.score);
            cameras.Add(($"close-{layer}", layer, new ViewCamera(best.dir, 4, best.cluster.t.P)));
            run.Log.Add($"close on {layer} from {best.dir}: mask sum {best.score:F1} about face {best.cluster.t.Face} at {best.cluster.t.P}");
        }

        var expected = LayeredRun.Break == "mask-swap" ? new Dictionary<string, double[]> { ["paint"] = masks["dirt"], ["dirt"] = masks["paint"] } : masks;
        foreach (var (view, only, camera) in cameras)
        foreach (var (layer, at) in Layers.Select((l, i) => (l, i)).Where(e => only is null || e.l == only))
        {
            // The break asks for the next layer's frames and still expects this layer's.
            var asked = LayeredRun.Break == "layer-off-by-one" ? Layers[(at + 1) % Layers.Length] : layer;
            var alone = await driver.CaptureAsync($"layered-{view}-{layer}-alone", camera.Args(asked, "layer"));
            var mask = await driver.CaptureAsync($"layered-{view}-{layer}-mask", camera.Args(asked, "mask"));
            Check(run, $"{view} {layer}", alone, mask, scene, mesh, camera, texels, expected[layer], layer);
        }
    }

    private static void Check(LayeredRun run, string what, ScenarioFrame alone, ScenarioFrame mask, Scene scene, SceneMesh mesh, ViewCamera camera, Texel[] texels, double[] values, string layer)
    {
        var at = texels.Select((t, i) => (t, i)).ToDictionary(e => e.t, e => values[e.i]);
        var seenMask = Seen(mask, scene, mesh, camera, texels).Select(e => (e.Pixel, M: at[e.Texel])).ToArray();
        var seenAlone = Seen(alone, scene, mesh, camera, texels).Select(e => (e.Pixel, M: at[e.Texel])).ToArray();
        var hiMask = seenMask.Where(e => e.M > On(layer)).Select(e => e.Pixel.R / 255.0).ToArray();
        var loMask = seenMask.Where(e => e.M < 0.1).Select(e => e.Pixel.R / 255.0).ToArray();
        run.Log.Add($"{what}: mask frame sees {seenMask.Length} texels, {hiMask.Length} at 1 and {loMask.Length} at 0");
        var need = what.StartsWith("close") ? (layer == "dirt" ? 3 : 1) : layer == "paint" ? 8 : 3; // the dirt's mask is speckle, a close holds one texel of it
        if (hiMask.Length < need || loMask.Length < 8) { run.Note($"{what}: mask frame sees {hiMask.Length} texels on and {loMask.Length} at 0, at least {need} and 8 needed"); return; }
        run.AtLeast($"{what}: mask frame, grey where the mask is on (above {On(layer)}) minus where it is 0", hiMask.Average(), loMask.Average(), layer == "paint" ? 0.6 : 0.2);
        var error = seenMask.Average(e => Math.Abs(e.Pixel.R / 255.0 - e.M));
        run.AtMost($"{what}: mask frame, mean distance from the texel's grey", error, 0, 0.12);

        var hi = seenAlone.Where(e => e.M > On(layer)).Select(e => e.Pixel).ToArray();
        var lo = seenAlone.Where(e => e.M < 0.1).Select(e => e.Pixel).ToArray();
        if (hi.Length < need || lo.Length < 8) { run.Note($"{what}: layer frame sees {hi.Length} texels on and {lo.Length} at 0, at least {need} and 8 needed"); return; }
        double Luma((byte R, byte G, byte B, byte A) p) => (0.2126 * p.R + 0.7152 * p.G + 0.0722 * p.B) / 255.0;
        double Green((byte R, byte G, byte B, byte A) p) => (p.G - (p.R + p.B) / 2.0) / 255.0;
        if (layer == "paint")
            run.AtLeast($"{what}: layer alone, green where the mask is 1 minus where it is 0 (G less the mean of R and B)", hi.Average(Green), lo.Average(Green), 0.05);
        else
        {
            // The person's decision (M-30, T-269): the dirt close must show visible dirt, so a share of what it sees is darker than the bare grey.
            if (what.StartsWith("close"))
            {
                var bare = lo.Average(Luma);
                var darkShare = seenAlone.Count(e => Luma(e.Pixel) < bare - 0.1) / (double)seenAlone.Length;
                run.AtLeast($"{what}: layer alone, share of seen texels darker than the bare grey by 0.1", darkShare, 0, 0.1);
            }
            run.AtMost($"{what}: layer alone, luma where the mask is 1 minus where it is 0 (dirt multiplies the grey darker)", hi.Average(Luma), lo.Average(Luma), -0.1);
        }
    }
}
