using System.Numerics;
using Carve.Debug;
using Carve.Scenario.Crate;
using Carve.Scenario.Materials;
using Carve.Scenario.Uvs;
using StbImageSharp;

namespace Carve.Scenario.Labels;

/// <summary>One camera of <c>render</c> as the checks work it: a direction, a zoom about a target.</summary>
internal sealed record Cam(string Name, Vector3 Direction, float Zoom = 1, Vector3? Target = null, int KeySites = 0, int ScreenSites = 0)
{
    public const int Size = 512;

    public object Args => Target is { } t
        ? new { direction = new[] { Direction.X, Direction.Y, Direction.Z }, zoom = (double)Zoom, target = new[] { t.X, t.Y, t.Z }, size = Size }
        : new { direction = new[] { Direction.X, Direction.Y, Direction.Z }, size = Size };
}

/// <summary>The four frames: front, three-quarter, close on the key top (zoom 8), grazing on the screen. The sites each must show are the least number of each class.</summary>
internal static class Cameras
{
    public static readonly Cam[] All =
    [
        new("front", new Vector3(0, 0.2f, 1), ScreenSites: 8),
        new("three-quarter", new Vector3(0.7f, 0.7f, 1.2f), ScreenSites: 8),
        new("close-key", new Vector3(0.15f, 1, 0.35f), 8, new Vector3(-0.10f, 0.008f, 0), KeySites: 8),
        new("grazing-screen", new Vector3(1.5f, 0.25f, 0.5f), 2, new Vector3(0.06f, 0.045f, 0.005f), ScreenSites: 8),
    ];
}

/// <summary>A committed PNG's texels, as decoded RGBA.</summary>
internal sealed class Tex(int size, byte[] rgba)
{
    public int Size { get; } = size;

    public static Tex Load(string path)
    {
        var image = ImageResult.FromMemory(File.ReadAllBytes(path), ColorComponents.RedGreenBlueAlpha);
        if (image.Width != image.Height) throw new InvalidOperationException($"{path}: {image.Width} x {image.Height}, not square");
        return new Tex(image.Width, image.Data);
    }

    /// <summary>A channel (0 red, 1 green, 2 blue) of the texel at (x, y), wrapping as the sampler does.</summary>
    public int At(int x, int y, int channel) => rgba[((((y % Size) + Size) % Size * Size) + (((x % Size) + Size) % Size)) * 4 + channel];
}

/// <summary>Which texels a label state is expected to show: the folder of the legend's and the screen's committed PNGs.</summary>
internal sealed record LabelState(string Name, string Legend, string Screen)
{
    public static readonly LabelState A = new("A/SATURN", "graphs/legend", "graphs/screen");
    public static readonly LabelState B = new("B/TITAN", "graphs/legend/variants/b", "graphs/screen/variants/titan");
}

internal enum Ink { Plastic, Ink }

internal enum Glow { Glass, Glowing }

/// <summary>The built model as <c>get_mesh</c> gives it: every face with its UVs, the two label faces' ids (the screen's offset by 100) and the bounds render frames.</summary>
internal sealed class World
{
    public const int ScreenBase = 100;
    public static readonly Vector3 KeyNormal = Vector3.UnitY, ScreenNormal = Vector3.UnitZ;

    public required FaceGeo[] Faces { get; init; }

    public required int KeyTop { get; init; }

    public required int ScreenFront { get; init; }

    public required Vector3 Min { get; init; }

    public required Vector3 Max { get; init; }

    public static async Task<World> ReadAsync(ScenarioDriver driver)
    {
        var scene = await Scene.ReadAsync(driver, "key", "screen");
        FaceGeo[] Of(SceneMesh m, int offset) => [.. Enumerable.Range(0, m.Faces.Length).Select(f => new FaceGeo(f + offset, m.Faces[f].Select(v => m.Vertices[v]).ToArray(), m.Uvs.TryGetValue(f, out var uv) ? uv : null))];
        int Facing(SceneMesh m, Vector3 n) => Enumerable.Range(0, m.Faces.Length).Single(f => Vector3.Dot(Vector3.Normalize(m.Normal(f)), n) > 0.99f);
        return new World { Faces = [.. Of(scene["key"], 0), .. Of(scene["screen"], ScreenBase)], KeyTop = Facing(scene["key"], KeyNormal), ScreenFront = ScreenBase + Facing(scene["screen"], ScreenNormal), Min = scene.Min, Max = scene.Max };
    }

    public Shot ShotOf(Cam cam)
    {
        var direction = LabelsRun.Break == "mirror" ? cam.Direction with { X = -cam.Direction.X } : cam.Direction;
        return new Shot(Faces, Min, Max, direction, Cam.Size, cam.Zoom, cam.Target);
    }
}

/// <summary>What the checks read of a frame, worked from the geometry (a ray test and the UV at the pixel) and the committed texels.</summary>
internal static class Look
{
    /// <summary>Luma of an 8 bit pixel, in the 0 to 255 scale (Rec. 709, as the frame rule's).</summary>
    public static double Luma((byte R, byte G, byte B, byte A) p) => (0.2126 * p.R) + (0.7152 * p.G) + (0.0722 * p.B);

    /// <summary>The prediction, in luma, of a flat colour lit as carve lights it (T-82's rule, the sky's included) on a face of this normal seen from this direction.</summary>
    public static double Predicted(string hex, Vector3 normal, Vector3 direction)
    {
        var lit = ColourRule.Lit(hex, normal, direction);
        return (0.2126 * ColourRule.Encode(lit[0])) + (0.7152 * ColourRule.Encode(lit[1])) + (0.0722 * ColourRule.Encode(lit[2]));
    }

    /// <summary>The class every texel of the footprint (the square of half-width <paramref name="half"/> about <paramref name="at"/>) has, else null.</summary>
    public static T? Class<T>(Tex t, Vector2 at, float half, Func<Tex, int, int, T?> classify) where T : struct
    {
        T? first = null;
        for (var y = (int)MathF.Floor(at.Y - half); y <= (int)MathF.Floor(at.Y + half); y++)
        for (var x = (int)MathF.Floor(at.X - half); x <= (int)MathF.Floor(at.X + half); x++)
        {
            var c = classify(t, x, y);
            if (c is null) return null;
            if (first is null) first = c;
            else if (!EqualityComparer<T>.Default.Equals(first.Value, c.Value)) return null;
        }

        return first;
    }

    /// <summary>The legend's texel: plastic (#d8d4c8, red 216) or ink (#202020, red 32); the antialiased edge between is none.</summary>
    public static Ink? InkOf(Tex t, int x, int y) => t.At(x, y, 0) switch { <= 70 => Ink.Ink, >= 190 => Ink.Plastic, _ => null };

    /// <summary>The screen's glow texel: the green of the text (64, 255, 112) or none (0, 0, 0).</summary>
    public static Glow? GlowOf(Tex t, int x, int y) => t.At(x, y, 1) switch { >= 200 => Glow.Glowing, <= 2 => Glow.Glass, _ => null };

    public static Vector2 InTexels(Hit hit, Tex t) => hit.Texel * (t.Size / (float)Shot.TextureSize);

    public static float HalfIn(Hit hit, Tex t) => hit.Half * (t.Size / (float)Shot.TextureSize);

    private static readonly Dictionary<string, Tex> Cache = [];

    public static Tex Texels(LabelsRun run, string folder, string file) =>
        Cache.TryGetValue(folder + "/" + file, out var t) ? t : Cache[folder + "/" + file] = Tex.Load(Path.Combine(run.Here, folder, file));

    /// <summary>
    /// A frame at a label state, checked at every pixel the geometry says is clear of an edge on the key's top or the screen's front: the ink is dark where the
    /// texels put ink and plastic where they put plastic (each by the rule's prediction within the windows below, and the ink at least
    /// <see cref="InkMargin"/> darker than the plastic), the glow is <see cref="GlowMargin"/> brighter than the glass beside it and the glass is the lit glass,
    /// and a flipped or mirrored texture would put another class under at least 3 sites. Each shaded frame holds a luma spread of at least 25 over the label faces' sites (RV-194).
    /// </summary>
    public static void Frame(LabelsRun run, string what, ScenarioFrame frame, Cam cam, LabelState state, World world)
    {
        const int Rows = 28, Wide = 520;
        var shot = world.ShotOf(cam);
        var direction = LabelsRun.Break == "mirror" ? cam.Direction with { X = -cam.Direction.X } : cam.Direction;
        var legend = Texels(run, state.Legend, "base_colour.png");
        var glow = Texels(run, state.Screen, "glow.png");
        var inks = new List<double>();
        var plastics = new List<double>();
        var glows = new List<double>();
        var glasses = new List<double>();
        int flipKey = 0, flipScreen = 0, mirrorScreen = 0;
        var (inkAt, plasticAt) = (Predicted("#202020", World.KeyNormal, direction), Predicted("#d8d4c8", World.KeyNormal, direction));
        var glassAt = Predicted("#0c1410", World.ScreenNormal, direction);
        var kinds = new Dictionary<string, (double Min, double Max)>();
        double over = 0;
        string? worstWhere = null;

        // A site's luma less the rule's: inside the window of its kind. The rule is for a matte surface; the key's ink (rough 0.3) and plastic (0.6) take a highlight
        // on top of it, which only adds, so the ink's window is wide above and the others are tight.
        void Deviation(string kind, double seen, double expected, Hit hit)
        {
            var (low, high) = kind switch { "ink" => (-InkBelow, InkAbove), "plastic" => (-PlasticWindow, PlasticWindow), _ => (-GlassWindow, GlassWindow) };
            var d = seen - expected;
            var outside = d < low ? low - d : d > high ? d - high : 0;
            if (outside > over) (over, worstWhere) = (outside, $"{kind} at ({hit.X},{hit.Y}) read {seen:F1}, expected {expected:F1} (window {low} to {high})");
            kinds[kind] = (Math.Min(kinds.GetValueOrDefault(kind).Min, d), Math.Max(kinds.GetValueOrDefault(kind).Max, d));
        }

        foreach (var hit in shot.Sites(Wide, Rows))
        {
            var (x, y) = shot.InFrame(hit.X, hit.Y);
            var seen = Luma(frame.Pixel(x, y));
            if (hit.Face.Face == world.KeyTop)
            {
                if (Class(legend, InTexels(hit, legend), HalfIn(hit, legend), InkOf) is not { } ink) continue;
                if (Class(legend, new Vector2(InTexels(hit, legend).X, legend.Size - InTexels(hit, legend).Y), HalfIn(hit, legend), InkOf) != ink) flipKey++;
                (ink == Ink.Ink ? inks : plastics).Add(seen);
                Deviation(ink.ToString().ToLowerInvariant(), seen, ink == Ink.Ink ? inkAt : plasticAt, hit);
            }
            else if (hit.Face.Face == world.ScreenFront)
            {
                var at = InTexels(hit, glow);
                if (Class(glow, at, HalfIn(hit, glow), GlowOf) is not { } g) continue;
                if (Class(glow, new Vector2(at.X, glow.Size - at.Y), HalfIn(hit, glow), GlowOf) != g) flipScreen++;
                if (Class(glow, new Vector2(glow.Size - at.X, at.Y), HalfIn(hit, glow), GlowOf) != g) mirrorScreen++;
                (g == Glow.Glowing ? glows : glasses).Add(seen);
                if (g == Glow.Glass || LabelsRun.Break == "glow-dark") Deviation("glass", seen, glassAt, hit);
            }
        }

        double Mean(List<double> l) => l.Count == 0 ? double.NaN : l.Average();
        run.Log.Add($"{what} [{state.Name}]: key ink {inks.Count} (mean {Mean(inks):F1}, rule {inkAt:F1}) plastic {plastics.Count} (mean {Mean(plastics):F1}, rule {plasticAt:F1}); screen glow {glows.Count} (mean {Mean(glows):F1}) glass {glasses.Count} (mean {Mean(glasses):F1}, rule {glassAt:F1}); deviation from the rule {string.Join(", ", kinds.Select(k => $"{k.Key} {k.Value.Min:F1} to {k.Value.Max:F1}"))}; flipped-v {flipKey}+{flipScreen}, mirrored-u {mirrorScreen}");
        if (cam.KeySites > 0 && (inks.Count < cam.KeySites || plastics.Count < cam.KeySites)) run.Note($"{what} [{state.Name}]: sees {inks.Count} ink and {plastics.Count} plastic sites on the key, at least {cam.KeySites} of each needed");
        if (cam.ScreenSites > 0 && (glows.Count < cam.ScreenSites || glasses.Count < cam.ScreenSites)) run.Note($"{what} [{state.Name}]: sees {glows.Count} glow and {glasses.Count} glass sites on the screen, at least {cam.ScreenSites} of each needed");
        if (over > 0) run.Note($"{what} [{state.Name}]: a site is {over:F1} luma outside the window of the colour rule's prediction: {worstWhere}");
        if (cam.KeySites > 0)
        {
            if (Mean(plastics) - Mean(inks) < InkMargin) run.Note($"{what} [{state.Name}]: the ink is {Mean(plastics) - Mean(inks):F1} luma darker than the plastic, at least {InkMargin} needed");
            if (flipKey < 3) run.Note($"{what} [{state.Name}]: only {flipKey} key sites change class under a v-flipped texture, at least 3 needed");
        }

        if (cam.ScreenSites > 0)
        {
            if (LabelsRun.Break != "glow-dark" && Mean(glows) - Mean(glasses) < GlowMargin) run.Note($"{what} [{state.Name}]: the glow is {Mean(glows) - Mean(glasses):F1} luma brighter than the glass, at least {GlowMargin} needed");
            if (LabelsRun.Break == "glow-dark" && Mean(glows) - Mean(glasses) > 10) run.Note($"{what} [{state.Name}]: expected the glow dark as the glass; it is {Mean(glows) - Mean(glasses):F1} brighter");
            if (flipScreen < 3 || mirrorScreen < 3) run.Note($"{what} [{state.Name}]: only {flipScreen} screen sites change class under a v-flip and {mirrorScreen} under a u-mirror, at least 3 of each needed");
        }

        // RV-194: the spread over the label faces' own sites (ink, plastic, glow and glass), not the whole frame, where the bezel against the sky would pass it.
        var faces = inks.Concat(plastics).Concat(glows).Concat(glasses).ToList();
        if (faces.Count == 0) run.Note($"{what}: no site on a label face to take a luma spread of");
        else if (faces.Max() - faces.Min() < 25) run.Note($"{what}: the luma spread over the label faces is {faces.Max() - faces.Min():F1}, under 25");
    }

    /// <summary>The windows, in luma, a site may lie from the colour rule's lit prediction (measured on this scenario's first run: plastic and glass within 3, the ink 0 to 37 above, its highlight).</summary>
    public const double InkBelow = 6, InkAbove = 45, PlasticWindow = 8, GlassWindow = 6;

    /// <summary>The least luma by which the plastic is brighter than the ink on the key (the texels' #d8d4c8 against #202020).</summary>
    public const double InkMargin = 60;

    /// <summary>The least luma by which the screen's glow is brighter than its glass.</summary>
    public const double GlowMargin = 60;
}
