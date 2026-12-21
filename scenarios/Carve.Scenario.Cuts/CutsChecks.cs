using System.Numerics;
using System.Text.Json;
using Carve.Debug;
using Carve.Scenario.Crate;
using Carve.Scenario.Shed;
using static Carve.Scenario.Shed.Checks;
using Rgb = (int R, int G, int B);

namespace Carve.Scenario.Cuts;

/// <summary>
/// The helpers the cut stages share, and the gatehouse with them (it links this file): reading a tool's result, laying
/// out probes, and the probe checks a stage runs against its own <see cref="Solid"/>. Each was written once per stage
/// first; the checks are unchanged.
/// </summary>
internal static class CutsChecks
{
    /// <summary><c>CARVE_CUTS_BREAK</c>: a stage's scenario-side break, making what it predicts wrong on purpose (<c>bevel-mirror</c>, <c>bevel-soft</c>); its checks must then fail.</summary>
    public static string? Break { get; } = Environment.GetEnvironmentVariable("CARVE_CUTS_BREAK");

    public static Vector3 ToVector(double[] d) => new((float)d[0], (float)d[1], (float)d[2]);

    public static IEnumerable<string> Ids(IEnumerable<JsonElement> ids) => ids.Select(i => $"{i.GetInt32()}");

    /// <summary>An edit's summary: its vertex and face counts and whether the mesh is closed.</summary>
    public static void Summary(string what, JsonElement result, int vertices, int faces, bool closed)
    {
        Equal($"{what}: vertices", vertices, result.GetProperty("vertices").GetInt32());
        Equal($"{what}: faces", faces, result.GetProperty("faces").GetInt32());
        Equal($"{what}: closed", closed, result.GetProperty("closed").GetBoolean());
    }

    /// <summary>One probe named <paramref name="name"/> at each pair of <paramref name="steps"/>, placed by <paramref name="at"/>.</summary>
    public static IEnumerable<(string, Vector3)> Grid(string name, float[] steps, Func<float, float, Vector3> at) =>
        steps.SelectMany(u => steps.Select(v => (name, at(u, v))));

    /// <summary>The signs of a square's four corners, counter-clockwise from (-, -).</summary>
    public static (float X, float Y)[] Signs() => [(-1, -1), (1, -1), (1, 1), (-1, 1)];

    /// <summary>The directions of a square's four sides, in the order of <see cref="Signs"/>.</summary>
    public static (float X, float Y)[] Sides() => [(0, -1), (1, 0), (0, 1), (-1, 0)];

    /// <summary>
    /// The pixel of a face coloured <paramref name="hex"/> from the grey pixel of a face of the same <paramref name="normal"/>
    /// in the same frame along <paramref name="direction"/>: T-82's diffuse plus the PBR specular (<see cref="ColourRule"/>).
    /// </summary>
    public static Rgb Predict(Rgb grey, string hex, Vector3 normal, Vector3 direction)
    {
        var lit = ColourRule.Predict([ColourRule.Linear(grey.R), ColourRule.Linear(grey.G), ColourRule.Linear(grey.B)], hex, normal, direction);
        return Srgb(lit[0], lit[1], lit[2]);
    }

    /// <summary>The pixel of a face coloured <paramref name="hex"/> straight from T-82's light model (<see cref="ColourRule.Lit"/>).</summary>
    public static Rgb Lit(string hex, Vector3 normal, Vector3 direction)
    {
        var lit = ColourRule.Lit(hex, normal, direction);
        return Srgb(lit[0], lit[1], lit[2]);
    }

    /// <summary>
    /// The pixel of a flat face coloured <paramref name="hex"/> at <paramref name="point"/>: <see cref="Lit(string, Vector3, Vector3)"/>
    /// with the light along the camera's axis (it turns with the camera) but the specular worked from the eye to the point,
    /// as the renderer does under a perspective camera. On a face seen at a grazing angle the eye vector turns enough across the
    /// face to move a dark face's pixel by 3 levels (the +y slab face in the CRT frames), which one view vector cannot predict.
    /// </summary>
    public static Rgb Lit(string hex, Vector3 normal, Camera camera, Vector3 point)
    {
        var n = Vector3.Normalize(normal);
        var v = Vector3.Normalize(camera.Eye - point);
        var l = ColourRule.ToLight(camera.Direction);
        var nl = Math.Max(0, Vector3.Dot(n, l));
        var diffuse = 0.25 + (ColourRule.Light * nl / Math.PI);
        var sky = ColourRule.SkyLight(n);
        var nv = Vector3.Dot(n, v);
        double spec = 0;
        if (nl > 0 && nv > 0)
        {
            var h = Vector3.Normalize(l + v);
            var nh = Vector3.Dot(n, h);
            var a2 = Math.Pow(ColourRule.Roughness, 4);
            var d = a2 / (Math.PI * Math.Pow((nh * nh * (a2 - 1)) + 1, 2));
            var k = Math.Pow(ColourRule.Roughness + 1, 2) / 8;
            var g = nl / ((nl * (1 - k)) + k) * (nv / ((nv * (1 - k)) + k));
            var f = ColourRule.F0 + ((1 - ColourRule.F0) * Math.Pow(1 - Vector3.Dot(v, h), 5));
            spec = ColourRule.Light * d * g * f / (4 * nv);
        }

        var sky2 = ColourRule.SkySpecular(n, v);
        double Channel(int c, double light, double reflected) => ColourRule.Linear(c) * (diffuse + light) + spec + reflected;
        var (r, g2, b) = (Convert.ToInt32(hex[1..3], 16), Convert.ToInt32(hex[3..5], 16), Convert.ToInt32(hex[5..7], 16));
        return (ColourRule.Encode(Channel(r, sky[0], sky2[0])), ColourRule.Encode(Channel(g2, sky[1], sky2[1])), ColourRule.Encode(Channel(b, sky[2], sky2[2])));
    }

    /// <summary>
    /// The ray test must give <paramref name="face"/> at every probe named <paramref name="name"/> it is sure of, and be
    /// sure of at least <paramref name="least"/> of them.
    /// </summary>
    public static void Expect(ScenarioFrame frame, Camera camera, Solid solid, (string Name, Vector3 At)[] probes, string name, int face, int least)
    {
        var sure = 0;
        foreach (var (_, at) in probes.Where(p => p.Name == name))
        {
            var (x, y) = camera.Pixel(at);
            var seen = solid.Seen(camera, frame.Width, x, y);
            if (seen == -2)
            {
                continue;
            }

            sure++;
            Equal($"{frame.Name}: what the geometry shows at {name} {at} (pixel ({x}, {y}))", face, seen);
        }

        if (sure < least)
        {
            Note($"{frame.Name}: only {sure} probes on {name} were sure, fewer than {least}");
        }
    }

    /// <summary>
    /// Every probe the ray test is sure of, and that is more than 4 pixels from every one of <paramref name="lines"/>, must
    /// be the background where a ray meets nothing, and otherwise not the background and in the face's colour from
    /// <paramref name="colourOf"/>, when it gives one.
    /// </summary>
    public static void Look(ScenarioFrame frame, Camera camera, Solid solid, (string Name, Vector3 At)[] probes, Func<int, Rgb?> colourOf, (Vector2 From, Vector2 To)[] lines, string what, bool corners = true) =>
        Look(frame, camera, solid, probes, (face, _) => colourOf(face), lines, what, corners);

    /// <summary>As above (<paramref name="corners"/> false for a zoomed frame whose corners are the model, not the background), the colour asked from the face and the point the ray meets on it (a specular highlight follows the eye's direction there, not the camera's axis).</summary>
    public static void Look(ScenarioFrame frame, Camera camera, Solid solid, (string Name, Vector3 At)[] probes, Func<int, Vector3, Rgb?> colourOf, (Vector2 From, Vector2 To)[] lines, string what, bool corners = true)
    {
        Size(frame, 512, 512);
        if (corners) Corners(frame);
        var tested = 0;
        foreach (var (name, at) in probes)
        {
            var (x, y) = camera.Pixel(at);
            var seen = solid.Seen(camera, frame.Width, x, y);
            if (seen == -2 || lines.Any(l => DistanceToSegment(new Vector2(x + 0.5f, y + 0.5f), l.From, l.To) < 4))
            {
                continue;
            }

            tested++;
            if (seen == -1)
            {
                Background(frame, (x, y), $"{what}: {name} {at}, which a ray meets nowhere");
                continue;
            }

            NotBackground(frame, (x, y), $"{what}: {name} {at}, face {seen}");
            var (o, d) = camera.Ray(x, y);
            var n = solid.Normal(seen);
            var hit = o + d * (Vector3.Dot(solid.Vertices[solid.Faces[seen].Loop[0]] - o, n) / Vector3.Dot(n, d));
            if (colourOf(seen, hit) is { } colour)
            {
                Colour(frame, (x, y), colour, Exact, $"{what}: {name} {at}, face {seen}");
            }
        }

        if (tested < 40)
        {
            Note($"{frame.Name}: only {tested} probes were surely a face or the background");
        }
    }

    /// <summary>
    /// The edge colour over the fill at 3 of 4 samples, in linear: at some slopes (upright, 45 degrees, 2:1, flat) 4x MSAA
    /// never gives a 1-pixel line all four, so its brightest pixel is this blend; the person chose to accept it for
    /// <see cref="TessellateStage"/>'s edges (T-237) and, in M-45, for the lattice edges of the bulge stages
    /// (<see cref="BulgeStage"/>, T-359's key top). Every other edge keeps the plain <see cref="Checks.Line"/>.
    /// </summary>
    public static readonly Rgb ThreeQuarters = Srgb(0.75 * 0.85 + 0.25 * 0.09, 0.75 * 0.85 + 0.25 * 0.095, 0.75 * 0.85 + 0.25 * 0.10);

    /// <summary>The luma spread a shaded frame must show over its sure face pixels (the Room scenario's <c>RoomLook.ContrastFloor</c>, restated: the Room project is not linked).</summary>
    public const int ContrastFloor = 25;

    /// <summary>
    /// The luma of the lightest sure face pixel less the darkest is at least <see cref="ContrastFloor"/>: a frame too flat
    /// to show its point fails. Every eighth pixel, a face counted where its eight neighbours agree. Returns the spread.
    /// </summary>
    public static double Contrast(ScenarioFrame frame, Camera camera, Solid solid)
    {
        var luma = new List<double>();
        for (var x = 4; x < frame.Width - 4; x += 8)
        {
            for (var y = 4; y < frame.Height - 4; y += 8)
            {
                if (solid.SeenNarrow(camera, frame.Width, x, y) >= 0)
                {
                    var p = frame.Pixel(x, y);
                    luma.Add(0.2126 * p.R + 0.7152 * p.G + 0.0722 * p.B);
                }
            }
        }

        var spread = luma.Count == 0 ? 0 : luma.Max() - luma.Min();
        Console.Error.WriteLine($"CONTRAST {frame.Name}: {spread:F0} of {ContrastFloor} over {luma.Count} pixels");
        if (spread < ContrastFloor)
        {
            Note($"{frame.Name}: contrast {spread:F0} on the luma, under {ContrastFloor}: the frame is too flat to show its point");
        }

        return spread;
    }

    /// <summary>
    /// Runs <paramref name="check"/> and takes back the failures it noted: a control. Returns how many it noted; the caller
    /// says what a control that noted none means (a check that cannot fail).
    /// </summary>
    public static int Noted(Action check)
    {
        var from = Failures.Count;
        check();
        var made = Failures.Count - from;
        Failures.RemoveRange(from, made);
        return made;
    }
}
