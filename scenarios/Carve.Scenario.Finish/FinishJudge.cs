using System.Collections.Concurrent;
using System.Numerics;
using Carve.Debug;
using Carve.Scenario.Crate;
using Carve.Scenario.Shed;
using static Carve.Scenario.Shed.Checks;

namespace Carve.Scenario.Finish;

/// <summary>Pixel checks worked from the placed triangles and their corner normals (M-4, M-9): a ray test through the shed's camera, <see cref="ColourRule"/> for the light.</summary>
internal static class FinishJudge
{
    /// <summary>A luma spread each shaded frame must hold (M-42), over the face pixels the ray test is sure of, the background left out (as CutsLook.Contrast).</summary>
    public const int LumaSpread = 25;

    private static bool InCaption(int x, int y) => x < 48 && y < 32;

    private static int Luma((int R, int G, int B) p) => (int)(0.2126 * p.R + 0.7152 * p.G + 0.0722 * p.B);

    private static (int R, int G, int B) Rgb3(ScenarioFrame f, int x, int y) { var p = f.Pixel(x, y); return (p.R, p.G, p.B); }

    /// <summary>Where the frame is read for expected pixel (x, y): the same, or left for right under the <c>mirror</c> break.</summary>
    private static int ReadX(int size, int x) => FinishBreak.Value == "mirror" ? size - 1 - x : x;

    /// <summary>The nearest triangle a ray meets whose front is toward it: its index, the barycentric weights of B and C and how far it is, or -1.</summary>
    public static (int Index, float U, float V, float Distance) Cast(FinishWorld w, Vector3 origin, Vector3 direction)
    {
        var (best, bu, bv, nearest) = (-1, 0f, 0f, float.MaxValue);
        for (var i = 0; i < w.Tris.Length; i++)
        {
            var t = w.Tris[i];
            if (Vector3.Dot(t.Face, direction) >= 0) continue;
            var (e1, e2) = (t.B - t.A, t.C - t.A);
            var p = Vector3.Cross(direction, e2);
            var det = Vector3.Dot(e1, p);
            if (Math.Abs(det) < 1e-12f) continue;
            var s = origin - t.A;
            var u = Vector3.Dot(s, p) / det;
            if (u < 0 || u > 1) continue;
            var q = Vector3.Cross(s, e1);
            var v = Vector3.Dot(direction, q) / det;
            if (v < 0 || u + v > 1) continue;
            var d = Vector3.Dot(e2, q) / det;
            if (d > 1e-5f && d < nearest) (best, bu, bv, nearest) = (i, u, v, d);
        }

        return (best, bu, bv, nearest);
    }

    private static (int Index, float U, float V, float Distance) CastPixel(FinishWorld w, Camera camera, int x, int y)
    {
        var (origin, ray) = camera.Ray(x, y);
        return Cast(w, origin, ray);
    }

    /// <summary>The face a pixel shows when it and its four neighbours show the same one (or all the background): -1 for background, -2 when not sure.</summary>
    private static (int Id, int Index, float U, float V) Sure(FinishWorld w, Camera camera, int x, int y)
    {
        var centre = CastPixel(w, camera, x, y);
        var id = centre.Index < 0 ? -1 : w.Tris[centre.Index].Id;
        foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
        {
            var n = CastPixel(w, camera, x + dx, y + dy);
            if ((n.Index < 0 ? -1 : w.Tris[n.Index].Id) != id) return (-2, -1, 0, 0);
        }

        return (id, centre.Index, centre.U, centre.V);
    }

    private static Vector3 Raw(Tri t, float u, float v) => ((1 - u - v) * t.NA) + (u * t.NB) + (v * t.NC);

    public static Vector3 NormalAt(Tri t, float u, float v) => Vector3.Normalize(Raw(t, u, v));

    public static (int R, int G, int B) Shade(Tri t, Vector3 normal, Vector3 direction)
    {
        var lit = t.Colour is { } hex
            ? ColourRule.Lit(hex, normal, direction)
            : ColourRule.Lit(ColourRule.Grey.X, ColourRule.Grey.Y, ColourRule.Grey.Z, normal, direction);
        return (ColourRule.Encode(lit[0]), ColourRule.Encode(lit[1]), ColourRule.Encode(lit[2]));
    }

    private static int Worst((int R, int G, int B) p, (int R, int G, int B) q) => Math.Max(Math.Abs(p.R - q.R), Math.Max(Math.Abs(p.G - q.G), Math.Abs(p.B - q.B)));

    private static string Evidence(string what, string line)
    {
        Console.Error.WriteLine($"finish: {what}: {line}");
        return line;
    }

    /// <summary>
    /// The levels a face may be off its prediction: T-94's ruling, 4 for <c>#3C3C3C</c> and 2 for the rest, and on smooth frames 4
    /// for <c>#4B5320</c>, ruled by the person on 2026-12-21 (measured worst 4, on faces seen at a slant).
    /// <c>#5E8A3A</c> is scenario-cuts' <c>solidify-smooth</c> alone: 3, ruled by the person on 2026-12-21 from "4 of 15594 pixels", the wrong
    /// denominator: the figure is 4 of the 1096 pixels of that colour (worst 3), and the person was told the first (B-46). Asked
    /// again on 2026-12-21 with the true figure, 4 of 1096, the person ruled that the 3 stands (B-48).
    /// </summary>
    private static int Allowed(string? colour, bool smooth) => (colour, smooth) switch
    {
        ("#3C3C3C", _) => 4,
        ("#4B5320", true) => 4,
        ("#5E8A3A", true) => 3,
        _ => Exact,
    };

    /// <summary>
    /// The pixels within 4 of a drawn line in sight (CutsLook's exclusion), worked from the geometry: each segment walked a pixel at a
    /// time, a point in sight when no face lies more than a hundredth of the box's half-diagonal before it (a line is lifted 0.004 of it).
    /// </summary>
    private static bool[] NearLines(FinishWorld w, Camera camera, int size, IEnumerable<(Vector3 From, Vector3 To)> lines)
    {
        var near = new bool[size * size];
        Parallel.ForEach(lines, line =>
        {
            var steps = Math.Clamp((int)Vector2.Distance(camera.Project(line.From), camera.Project(line.To)) + 1, 1, 2 * size);
            for (var i = 0; i <= steps; i++)
            {
                var at = Vector3.Lerp(line.From, line.To, i / (float)steps);
                var (px, py) = camera.Pixel(at);
                if (px < -4 || py < -4 || px > size + 4 || py > size + 4 || !InSight(w, camera, at)) continue;
                for (var dy = -4; dy <= 4; dy++)
                    for (var dx = -4; dx <= 4; dx++)
                        if ((dx * dx) + (dy * dy) <= 16 && px + dx >= 0 && py + dy >= 0 && px + dx < size && py + dy < size) near[((py + dy) * size) + px + dx] = true;
            }
        });
        return near;
    }

    private static bool InSight(FinishWorld w, Camera camera, Vector3 at, float slack = 0.01f)
    {
        var distance = Vector3.Distance(at, camera.Eye);
        return Cast(w, camera.Eye, (at - camera.Eye) / distance).Distance >= distance - (slack * w.Radius);
    }

    /// <summary>A pixel to probe on <paramref name="face"/>: inside the frame, off the caption, clear of every drawn line, and surely that face's.</summary>
    private static (int X, int Y, int Index, float U, float V)? Probe(FinishWorld w, Camera camera, int size, bool[] near, Vector3 at, int face)
    {
        var (x, y) = camera.Pixel(at);
        if (x < 6 || y < 6 || x > size - 6 || y > size - 6 || InCaption(x, y) || near[(y * size) + x]) return null;
        var (id, index, u, v) = Sure(w, camera, x, y);
        return id == face ? (x, y, index, u, v) : null;
    }

    /// <summary>
    /// A shaded frame: every fourth pixel each way the ray test is sure of is the background or its triangle's colour at the interpolated
    /// corner normal (so near a face's corners as well as in its middle), within <see cref="Allowed"/>; the faces' luma spread is at least
    /// <see cref="LumaSpread"/>; and the frame tells a mirror (every sixteenth pixel: the mirrored place would show another shade).
    /// </summary>
    public static void Shaded(ScenarioFrame frame, FinishWorld w, Camera camera, string what, int least, bool smooth)
    {
        var size = frame.Width;
        var rows = new ConcurrentBag<(int Sure, Dictionary<string, int> Worst, List<string> Wrong, int Min, int Max, int Told, int Matched)>();
        Parallel.For(0, (size - 8 + 3) / 4, r =>
        {
            var y = 4 + (r * 4);
            var (sure, worst, wrong, min, max, told, matched) = (0, new Dictionary<string, int>(), new List<string>(), 255, 0, 0, 0);
            for (var x = 4; x < size - 4; x += 4)
            {
                if (InCaption(x, y)) continue;
                var (id, index, u, v) = Sure(w, camera, x, y);
                if (id == -2) continue;
                sure++;
                var seen = Rgb3(frame, ReadX(size, x), y);
                if (id == -1)
                {
                    if (!IsBackground(((byte)seen.R, (byte)seen.G, (byte)seen.B, (byte)255))) wrong.Add($"({x}, {y}) is {seen}, expected the background");
                    continue;
                }

                var t = w.Tris[index];
                var expected = Shade(t, NormalAt(t, u, v), camera.Direction);
                if (FinishBreak.Value == "levels") expected = (expected.R + 3, expected.G + 3, expected.B + 3);
                var off = Worst(seen, expected);

                var allowed = Allowed(t.Colour, smooth);
                var name = t.Colour ?? "uncoloured";
                worst[name] = Math.Max(worst.GetValueOrDefault(name), off);
                if (off > allowed) wrong.Add($"({x}, {y}) is {seen}, expected {expected} (colour {t.Colour}, face {t.Id})");
                var luma = Luma(seen);
                (min, max) = (Math.Min(min, luma), Math.Max(max, luma));
                if (off <= Math.Min(allowed, 3) && x % 16 == 0 && y % 16 == 0)
                {
                    matched++;
                    var (mid, mindex, mu, mv) = Sure(w, camera, size - 1 - x, y);
                    var other = mid == -1 ? (48, 52, 56) : mid >= 0 ? Shade(w.Tris[mindex], NormalAt(w.Tris[mindex], mu, mv), camera.Direction) : expected;
                    if (mid != -2 && Worst(other, expected) > 6) told++;
                }
            }

            rows.Add((sure, worst, wrong, min, max, told, matched));
        });
        var worstAll = string.Join(", ", rows.SelectMany(r => r.Worst).GroupBy(c => c.Key).OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Max(c => c.Value)} of {Allowed(g.Key, smooth)}"));
        var (total, spreadMin, spreadMax, told) = (rows.Sum(r => r.Sure), rows.Min(r => r.Min), rows.Max(r => r.Max), rows.Sum(r => r.Told));
        var wrongAll = rows.SelectMany(r => r.Wrong).ToList();
        Evidence(what, $"sure {total}, worst by colour: {worstAll}; wrong {wrongAll.Count}, face luma {spreadMin}..{spreadMax}, mirror tells {told}");
        if (total < least) Note($"{what}: the ray test is sure of {total} grid pixels, fewer than {least}");
        if (wrongAll.Count > 0) Note($"{what}: {wrongAll.Count} of {total} grid pixels wrong: {string.Join("; ", wrongAll.Take(6))}");
        if (spreadMax - spreadMin < LumaSpread) Note($"{what}: the luma spread {spreadMin}..{spreadMax} is under {LumaSpread}");
        if (told < 10) Note($"{what}: the frame tells a mirror at {told} places, fewer than 10: it could be either way");
    }

    /// <summary>
    /// The normals look: on each face, halfway from its triangle's middle to each corner, clear of every spike in sight, the pixel is the
    /// colour of its normal: the corners' colours, 8 bits a channel as the vertices hold them, interpolated. Any miss fails.
    /// </summary>
    public static void Normals(ScenarioFrame frame, FinishWorld w, Camera camera, string what)
    {
        static Vector3 Stored(Vector3 n) { var c = (n + Vector3.One) / 2 * 255; return new Vector3(MathF.Round(c.X), MathF.Round(c.Y), MathF.Round(c.Z)) / 255; }
        var (probes, good, bad) = (0, 0, new List<string>());
        var near = NearLines(w, camera, frame.Width, w.Spikes);
        foreach (var group in w.Tris.GroupBy(t => t.Id))
        {
            var t = group.First();
            var centre = (t.A + t.B + t.C) / 3;
            foreach (var corner in new[] { t.A, t.B, t.C })
            {
                if (Probe(w, camera, frame.Width, near, (centre + corner) / 2, t.Id) is not var (x, y, index, u, v)) continue;
                var tri = w.Tris[index];
                var c = ((1 - u - v) * Stored(tri.NA)) + (u * Stored(tri.NB)) + (v * Stored(tri.NC)); // the interpolated normal as it is, not made a unit one again
                var expected = Srgb(c.X, c.Y, c.Z);
                if (FinishBreak.Value == "one-miss" && probes == 0) expected.G -= 5;
                probes++;
                var seen = Rgb3(frame, ReadX(frame.Width, x), y);
                if (Worst(seen, expected) <= Exact) good++;
                else bad.Add($"face {t.Id} at ({x}, {y}) is {seen}, expected {expected}");
            }
        }

        Evidence(what, $"normals: {good} of {probes} probes");
        if (probes < 20) Note($"{what}: only {probes} probes are sure, fewer than 20");
        if (bad.Count > 0) Note($"{what}: {bad.Count} of {probes} probes are not the colour of their normal: {string.Join("; ", bad)}");
        var seenLuma = new List<int>();
        for (var y = 4; y < frame.Height - 4; y += 4)
            for (var x = 4; x < frame.Width - 4; x += 4)
                if (!InCaption(x, y) && !IsBackground(frame.Pixel(x, y))) seenLuma.Add(Luma(Rgb3(frame, x, y)));
        if (seenLuma.Count == 0 || seenLuma.Max() - seenLuma.Min() < LumaSpread) Note($"{what}: the luma spread is under {LumaSpread}");
    }

    /// <summary>The wireframe: the midpoints of long edges in sight are drawn in the edge colour, and the middles of faces and halfway to their corners, clear of every line in sight, are the fill. Any miss fails.</summary>
    public static void Wire(ScenarioFrame frame, FinishWorld w, Camera camera, string what)
    {
        var (edges, drawn, sunk, missing) = (0, 0, 0, new List<string>());
        var step = Math.Max(1, w.Edges.Length / 400);
        var lines = w.Edges.Where((_, e) => e % step == 0);
        if (FinishBreak.Value == "one-miss")
        {
            // A line across the widest triangle in sight, which is no edge of the mesh.
            var t = w.Tris.Where(t => Vector3.Dot(t.Face, camera.Direction) > 0.2f && InSight(w, camera, (t.A + ((t.B + t.C) / 2)) / 2)).MaxBy(t => Vector3.Cross(t.B - t.A, t.C - t.A).LengthSquared())!;
            var lift = FinishWorld.LineLift * w.Radius * t.Face;
            lines = lines.Append((((t.A + t.B) / 2) + lift, ((t.A + t.C) / 2) + lift, t.Id));
        }

        foreach (var (a, b, id) in lines)
        {
            if (Vector3.Distance(a, b) < 0.03f) continue;
            var (x, y) = camera.Pixel((a + b) / 2);
            if (x < 6 || y < 6 || x > frame.Width - 6 || y > frame.Height - 6 || InCaption(x, y)) continue;
            if (!InSight(w, camera, (a + b) / 2)) continue;
            if (!InSight(w, camera, (a + b) / 2, 1e-4f)) { sunk++; continue; } // the lift put the line just inside another face: where two parts touch
            edges++;
            var best = int.MaxValue;
            for (var dy = -1; dy <= 1; dy++)
                for (var dx = -1; dx <= 1; dx++)
                    best = Math.Min(best, Worst(Rgb3(frame, ReadX(frame.Width, x + dx), y + dy), (Edge.R, Edge.G, Edge.B)));
            if (best <= 90) drawn++; // half way to the fill: a thin line is blended with it where it is not square to the pixels
            else missing.Add($"the edge of face {id} at ({x}, {y}), closest {best} off");
        }

        var (fills, filled, unfilled) = (0, 0, new List<string>());
        var near = NearLines(w, camera, frame.Width, w.Edges.Select(e => (e.A, e.B)));
        foreach (var group in w.Tris.GroupBy(t => t.Id))
        {
            var t = group.First();
            var centre = (t.A + t.B + t.C) / 3;
            foreach (var at in new[] { centre, (centre + t.A) / 2, (centre + t.B) / 2, (centre + t.C) / 2 })
            {
                if (Probe(w, camera, frame.Width, near, at, t.Id) is not var (x, y, _, _, _)) continue;
                var expected = FinishBreak.Value == "one-miss" && fills == 0 ? Orange : Fill;
                fills++;
                var seen = Rgb3(frame, ReadX(frame.Width, x), y);
                if (Worst(seen, expected) <= Exact) filled++;
                else unfilled.Add($"face {t.Id} at ({x}, {y}) is {seen}");
            }
        }

        Evidence(what, $"wire: {drawn} of {edges} edges drawn, {sunk} just under another face, {filled} of {fills} fills");
        if (edges < 15) Note($"{what}: only {edges} edges in sight probed, fewer than 15");
        if (missing.Count > 0) Note($"{what}: {missing.Count} of {edges} edges in sight are not drawn: {string.Join("; ", missing)}");
        if (fills < 10) Note($"{what}: only {fills} fill probes are sure, fewer than 10");
        if (unfilled.Count > 0) Note($"{what}: {unfilled.Count} of {fills} probes are not the fill colour: {string.Join("; ", unfilled)}");
    }

    /// <summary>The pixels whose luma differs by more than 8, from one frame to another.</summary>
    public static int Changed(ScenarioFrame a, ScenarioFrame b)
    {
        var n = 0;
        for (var i = 0; i < a.Pixels.Length; i += 4)
            if (Math.Abs((0.2126 * (a.Pixels[i] - b.Pixels[i])) + (0.7152 * (a.Pixels[i + 1] - b.Pixels[i + 1])) + (0.0722 * (a.Pixels[i + 2] - b.Pixels[i + 2]))) > 8) n++;
        return n;
    }
}
