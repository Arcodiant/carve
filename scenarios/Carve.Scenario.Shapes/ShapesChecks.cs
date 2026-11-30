using System.Numerics;
using Carve.Debug;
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

    /// <summary>
    /// The wireframe line rule of every shape stage (the person's decision, 2026-11-29): a stretch of an edge is drawn when the brightest
    /// pixel touching it is nearer <paramref name="colour"/> than <see cref="Fill"/> is, so past the midpoint between the two; no tuned number.
    /// </summary>
    /// <summary>The weakest brightest pixel that passed, per frame and expected colour, for the run's log.</summary>
    public static readonly Dictionary<string, (byte R, byte G, byte B, byte A)> Weakest = [];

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


    /// <summary>The hue test's closest calls per frame and side ("lit" or "plain"): the window's pixel nearest Orange, its squared gap to Orange and to Edge.</summary>
    public static readonly Dictionary<string, ((byte R, byte G, byte B, byte A) P, double Orange, double Edge)> Hue = [];

    /// <summary>
    /// The hue rule of every wireframe stage (the person's decision, 2026-11-29): of the window Present reads, the pixel nearest Orange is
    /// nearer Orange than Edge on a highlighted stretch and nearer Edge on a plain one; no tuned number.
    /// </summary>
    public static void Hued(ScenarioFrame frame, Vector2 from, Vector2 to, bool lit, string what)
    {
        var best = (Gap: double.MaxValue, X: 0, Y: 0, P: default((byte R, byte G, byte B, byte A)));
        for (var step = 0; step <= 16; step++)
        {
            var at = Vector2.Lerp(from, to, step / 16f);
            var (x, y) = ((int)MathF.Floor(at.X), (int)MathF.Floor(at.Y));
            for (var dy = -1; dy <= 1; dy++)
            for (var dx = -1; dx <= 1; dx++)
            {
                var p = frame.Pixel(x + dx, y + dy);
                var gap = Math.Pow(Orange.R - p.R, 2) + Math.Pow(Orange.G - p.G, 2) + Math.Pow(Orange.B - p.B, 2);
                if (gap < best.Gap)
                {
                    best = (gap, x + dx, y + dy, p);
                }
            }
        }

        var toEdge = Math.Pow(Edge.R - best.P.R, 2) + Math.Pow(Edge.G - best.P.G, 2) + Math.Pow(Edge.B - best.P.B, 2);
        var key = $"{frame.Name} {(lit ? "lit" : "plain")}";
        // The closest call is the smallest margin on a lit side and the largest on a plain one.
        if (!Hue.TryGetValue(key, out var close) || (lit ? toEdge - best.Gap < close.Edge - close.Orange : toEdge - best.Gap > close.Edge - close.Orange))
        {
            Hue[key] = (best.P, best.Gap, toEdge);
        }

        if ((best.Gap < toEdge) != lit)
        {
            Note($"{frame.Name}: {what}, {from} to {to}: the pixel nearest Orange {Orange} is {best.P} at ({best.X}, {best.Y}), nearer {(best.Gap < toEdge ? "Orange" : "Edge")} {(best.Gap < toEdge ? Orange : Edge)}, on a {(lit ? "highlighted" : "plain")} stretch");
        }
    }

    /// <summary>Holds' closest calls per frame and side ("lit" or "plain"): the pixel of the stretch's own colour with the least margin, and its squared gaps to Orange and Edge.</summary>
    public static readonly Dictionary<string, ((byte R, byte G, byte B, byte A) P, double Orange, double Edge)> Own = [];

    /// <summary>
    /// The own-colour rule of every wireframe edge stretch (the filter's answer, for the person to confirm): the window Present reads holds a
    /// pixel nearer Edge than Orange on a plain stretch, and nearer Orange than Edge on a highlighted one; no tuned number.
    /// </summary>
    public static void Holds(ScenarioFrame frame, Vector2 from, Vector2 to, bool lit, string what)
    {
        var best = (Margin: double.MinValue, X: 0, Y: 0, P: default((byte R, byte G, byte B, byte A)), O: 0d, E: 0d);
        for (var step = 0; step <= 16; step++)
        {
            var at = Vector2.Lerp(from, to, step / 16f);
            var (x, y) = ((int)MathF.Floor(at.X), (int)MathF.Floor(at.Y));
            for (var dy = -1; dy <= 1; dy++)
            for (var dx = -1; dx <= 1; dx++)
            {
                var p = frame.Pixel(x + dx, y + dy);
                var o = Math.Pow(Orange.R - p.R, 2) + Math.Pow(Orange.G - p.G, 2) + Math.Pow(Orange.B - p.B, 2);
                var e = Math.Pow(Edge.R - p.R, 2) + Math.Pow(Edge.G - p.G, 2) + Math.Pow(Edge.B - p.B, 2);
                var margin = lit ? e - o : o - e;
                if (margin > best.Margin)
                {
                    best = (margin, x + dx, y + dy, p, o, e);
                }
            }
        }

        var key = $"{frame.Name} {(lit ? "lit" : "plain")}";
        if (!Own.TryGetValue(key, out var low) || best.Margin < (lit ? low.Edge - low.Orange : low.Orange - low.Edge))
        {
            Own[key] = (best.P, best.O, best.E);
        }

        if (best.Margin <= 0)
        {
            Note($"{frame.Name}: {what}, {from} to {to}: no pixel of its own colour; the nearest is {best.P} at ({best.X}, {best.Y}), on a {(lit ? "highlighted" : "plain")} stretch");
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
}
