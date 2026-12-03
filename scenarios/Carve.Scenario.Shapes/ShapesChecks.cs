using System.Numerics;
using Carve.Debug;
using Carve.Scenario.Crate;
using Carve.Scenario.Cuts;
using Carve.Scenario.Shed;
using static Carve.Scenario.Cuts.CutsChecks;
using static Carve.Scenario.Shed.Checks;
using Rgb = (int R, int G, int B);

namespace Carve.Scenario.Shapes;

/// <summary>
/// The checks the shape stages share, over a <see cref="Solid"/> of every mesh: the ray test names the face each probe
/// shows, a face coloured with set_colour reads <see cref="ColourRule"/>'s pixel, a grey face reads one shade all over, and a
/// point where a ray meets nothing is the background. T-214 and T-215 use these and invent no rule of their own.
/// </summary>
internal static class ShapesChecks
{
    /// <summary>Each face's shade, read at the first probe that surely shows it.</summary>
    public static Func<int, Rgb?> Shades(ScenarioFrame frame, Camera camera, Solid solid, (string Name, Vector3 At)[] probes)
    {
        var shades = new Dictionary<int, Rgb>();
        foreach (var (_, at) in probes)
        {
            var (x, y) = camera.Pixel(at);
            var seen = solid.Seen(camera, frame.Width, x, y);
            if (seen >= 0 && !shades.ContainsKey(seen))
            {
                var p = frame.Pixel(x, y);
                shades[seen] = (p.R, p.G, p.B);
            }
        }

        return f => shades.TryGetValue(f, out var c) ? c : null;
    }

    /// <summary>A coloured face's pixel under the frame's light, else the grey face's own <paramref name="shades"/>.</summary>
    public static Func<int, Rgb?> ColourOf(Dictionary<int, string> coloured, Solid solid, Camera camera, Func<int, Rgb?> shades) =>
        f => coloured.TryGetValue(f, out var hex) ? Lit(hex, solid.Normal(f), camera.Direction) : shades(f);

    /// <summary>
    /// Each coloured face turned to the eye (cosine over 0.5) and not behind another face (the ray to its centre meets it first) must have a probe the ray test surely shows it at (the nine pixels
    /// round it agree), and that pixel is its colour from <see cref="ColourRule.Lit"/>.
    /// </summary>
    public static int Coloured(ScenarioFrame frame, Camera camera, int size, Solid solid, (string Name, Vector3 At)[] probes, Dictionary<int, string> coloured, int left = 0, int top = 0)
    {
        var checkedFaces = 0;
        foreach (var (face, hex) in coloured)
        {
            var loop = solid.Faces[face].Loop;
            var centre = ShapesPlan.Centre(solid, face);
            if (Vector3.Dot(solid.Normal(face), Vector3.Normalize(camera.Eye - centre)) <= 0.5f || solid.FirstHit(camera.Eye, centre - camera.Eye) != face)
            {
                continue;
            }

            checkedFaces++;
            var sure = 0;
            foreach (var (_, at) in probes.Where(p => p.Name == $"face {face}"))
            {
                var (x, y) = camera.Pixel(at);
                if (solid.SeenNarrow(camera, size, x, y) != face)
                {
                    continue;
                }

                sure++;
                Colour(frame, (x + left, y + top), Lit(hex, solid.Normal(face), camera.Direction), Exact, $"{frame.Name}: coloured face {face} {hex} at {at}");
            }

            if (sure == 0)
            {
                Note($"{frame.Name}: coloured face {face} faces the eye but no probe on it is surely seen");
            }
        }

        return checkedFaces;
    }

    /// <summary>One tile of a sheet, as <see cref="CutsChecks.Look"/> checks a whole frame, at <paramref name="left"/> and <paramref name="top"/> in the sheet; the tile's caption rows are left out.</summary>
    public static void Tile(ScenarioFrame frame, Camera camera, int size, Solid solid, (string Name, Vector3 At)[] probes, Dictionary<int, string> coloured, int left, int top, string what)
    {
        var shades = new Dictionary<int, Rgb>();
        var tested = 0;
        foreach (var (_, at) in probes)
        {
            var (x, y) = camera.Pixel(at);
            var seen = solid.Seen(camera, size, x, y);
            if (seen == -2 || y < 28)
            {
                continue;
            }

            tested++;
            var pixel = (X: x + left, Y: y + top);
            if (seen == -1)
            {
                Background(frame, pixel, $"{what}: {at}, which a ray meets nowhere");
                continue;
            }

            NotBackground(frame, pixel, $"{what}: {at}, face {seen}");
            var p = frame.Pixel(pixel.X, pixel.Y);
            if (coloured.TryGetValue(seen, out var hex))
            {
                Colour(frame, pixel, Lit(hex, solid.Normal(seen), camera.Direction), Exact, $"{what}: {at}, coloured face {seen}");
            }
            else if (shades.TryGetValue(seen, out var shade))
            {
                Colour(frame, pixel, shade, Exact, $"{what}: {at}, face {seen}");
            }
            else
            {
                shades[seen] = (p.R, p.G, p.B);
            }
        }

        if (tested < 40)
        {
            Note($"{frame.Name}: {what}: only {tested} probes were surely a face or the background");
        }
    }

    /// <summary>The weakest brightest pixel that passed <see cref="Present"/>, per frame and expected colour, for the run's log.</summary>
    public static readonly Dictionary<string, (byte R, byte G, byte B, byte A)> Weakest = [];

    /// <summary>
    /// The presence rule of every wireframe stage (the person's decision, 2026-11-29): a stretch of an edge is drawn when the brightest
    /// pixel touching it is nearer <paramref name="colour"/> than <see cref="Fill"/> is, so past the midpoint between the two; no tuned number.
    /// <see cref="Holds"/> is the colour rule beside it.</summary>
    public static void Present(ScenarioFrame frame, Vector2 from, Vector2 to, Rgb colour, string what)
    {
        var best = (Sum: -1, X: 0, Y: 0, P: default((byte R, byte G, byte B, byte A)));
        for (var step = 0; step <= 16; step++)
        {
            var at = Vector2.Lerp(from, to, step / 16f);
            var (x, y) = ((int)MathF.Floor(at.X), (int)MathF.Floor(at.Y));
            for (var dy = -1; dy <= 1; dy++)
            for (var dx = -1; dx <= 1; dx++)
            {
                var p = frame.Pixel(x + dx, y + dy);
                if (p.R + p.G + p.B > best.Sum)
                {
                    best = (p.R + p.G + p.B, x + dx, y + dy, p);
                }
            }
        }

        static double Gap(Rgb a, (byte R, byte G, byte B, byte A) b) => Math.Pow(a.R - b.R, 2) + Math.Pow(a.G - b.G, 2) + Math.Pow(a.B - b.B, 2);
        var key = $"{frame.Name} {(colour == Orange ? "orange" : "edge")}";
        if (!Weakest.TryGetValue(key, out var low) || best.Sum < low.R + low.G + low.B)
        {
            Weakest[key] = best.P;
        }

        if (Gap(colour, best.P) >= Gap(Fill, best.P))
        {
            Note($"{frame.Name}: {what}, {from} to {to}: the brightest pixel {best.P} at ({best.X}, {best.Y}) is nearer Fill {Fill} than {colour}");
        }
    }


    /// <summary>Holds' closest calls per frame and side ("lit" or "plain"): the own-colour pixel with the least margin, and its squared gaps to Orange, Edge and Fill.</summary>
    public static readonly Dictionary<string, ((byte R, byte G, byte B, byte A) P, double Orange, double Edge, double Fill, double Margin)> Own = [];

    /// <summary>
    /// The own-colour rule of every wireframe edge stretch (the filter's answer, for the person to confirm): the window Present reads holds a
    /// pixel nearest its own colour among Fill, Edge and Orange (Orange on a highlighted stretch, Edge on a plain one); no tuned number.
    /// </summary>
    public static void Holds(ScenarioFrame frame, Vector2 from, Vector2 to, bool lit, string what)
    {
        var best = (Margin: double.MinValue, X: 0, Y: 0, P: default((byte R, byte G, byte B, byte A)), O: 0d, E: 0d, F: 0d);
        for (var step = 0; step <= 16; step++)
        {
            var at = Vector2.Lerp(from, to, step / 16f);
            var (x, y) = ((int)MathF.Floor(at.X), (int)MathF.Floor(at.Y));
            for (var dy = -1; dy <= 1; dy++)
            for (var dx = -1; dx <= 1; dx++)
            {
                var p = frame.Pixel(x + dx, y + dy);
                double Gap(Rgb c) => Math.Pow(c.R - p.R, 2) + Math.Pow(c.G - p.G, 2) + Math.Pow(c.B - p.B, 2);
                var (o, e, f) = (Gap(Orange), Gap(Edge), Gap(Fill));
                // shortcut: an Edge/Fill 50/50 blend (161, 162, 163) is nearest Orange (15,468 against 16,877 to Edge and Fill), so this guard holds only
                // because the renderer's anti-aliased values skip grey about 158 to 166; upgrade (e.g. a margin, or ruling out blends) if that band is ever populated.
                var margin = lit ? Math.Min(e, f) - o : Math.Min(o, f) - e;
                if (margin > best.Margin)
                {
                    best = (margin, x + dx, y + dy, p, o, e, f);
                }
            }
        }

        var key = $"{frame.Name} {(lit ? "lit" : "plain")}";
        if (!Own.TryGetValue(key, out var low) || best.Margin < low.Margin)
        {
            Own[key] = (best.P, best.O, best.E, best.F, best.Margin);
        }

        if (best.Margin <= 0)
        {
            Note($"{frame.Name}: {what}, {from} to {to}: no pixel nearest its own colour; the closest is {best.P} at ({best.X}, {best.Y}), on a {(lit ? "highlighted" : "plain")} stretch");
        }
    }

    public static void CaptionHas(ScenarioFrame frame, string part)
    {
        if (frame.Caption?.Contains(part) != true)
        {
            Note($"{frame.Name}: the caption is '{frame.Caption}', expected it to contain '{part}'");
        }
    }

    public static double[] Arr(Vector3 v) => [v.X, v.Y, v.Z];

    /// <summary>
    /// One sample of a checker face: at <paramref name="p"/> on <paramref name="face"/>, where the ray test surely shows it, the pixel is the hue of the
    /// cell (an eighth of a metre in these UVs) <paramref name="uvOf"/> names there. False when the point is off screen or shows another face; a wrong hue is noted.
    /// </summary>
    public static bool CheckerSample(ScenarioFrame frame, Camera camera, Solid solid, int face, Vector3 p, Func<Vector3, Vector2> uvOf)
    {
        var (x, y) = camera.Pixel(p);
        if (y < 32 || solid.Seen(camera, frame.Width, x, y) != face)
        {
            return false;
        }

        var uv = uvOf(p);
        var (column, row) = ((int)MathF.Floor(uv.X * 8) & 7, (int)MathF.Floor(uv.Y * 8) & 7);
        var px = frame.Pixel(x, y);
        var (ok, expected, nearest) = CheckerColours.Judge(px.R, px.G, px.B, true, column, row);
        if (!ok)
        {
            Note($"{frame.Name}: face {face} at {p} (pixel {x}, {y}) should show {expected}, shows column {nearest}");
        }

        return true;
    }
}
