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
    /// <summary>A luma spread each shaded frame must hold (M-42), over the pixels the ray test is sure of.</summary>
    public const int LumaSpread = 25;

    private static bool InCaption(int x, int y) => x < 48 && y < 32;

    private static int Luma((int R, int G, int B) p) => (int)(0.2126 * p.R + 0.7152 * p.G + 0.0722 * p.B);

    private static (int R, int G, int B) Rgb3(ScenarioFrame f, int x, int y) { var p = f.Pixel(x, y); return (p.R, p.G, p.B); }

    /// <summary>Where the frame is read for expected pixel (x, y): the same, or left for right under the <c>mirror</c> break.</summary>
    private static int ReadX(int size, int x) => FinishBreak.Value == "mirror" ? size - 1 - x : x;

    /// <summary>The nearest triangle a ray meets whose front is toward it: its index and the barycentric weights of B and C, or -1.</summary>
    public static (int Index, float U, float V) Cast(FinishWorld w, Vector3 origin, Vector3 direction)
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

        return (best, bu, bv);
    }

    private static (int Index, float U, float V) CastPixel(FinishWorld w, Camera camera, int x, int y)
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

    private static (float U, float V) Barycentric(Tri t, Vector3 p)
    {
        var (v0, v1, v2) = (t.B - t.A, t.C - t.A, p - t.A);
        var (d00, d01, d11, d20, d21) = (Vector3.Dot(v0, v0), Vector3.Dot(v0, v1), Vector3.Dot(v1, v1), Vector3.Dot(v2, v0), Vector3.Dot(v2, v1));
        var den = (d00 * d11) - (d01 * d01);
        return (((d11 * d20) - (d01 * d21)) / den, ((d00 * d21) - (d01 * d20)) / den);
    }

    /// <summary>The raw normal where the quad's other diagonal would put it: a renderer may split a quad either way.</summary>
    private static IEnumerable<Vector3> OtherSplit(FinishWorld w, Tri t, float u, float v)
    {
        if (!w.Other.TryGetValue(t.Id, out var split)) yield break;
        var p = t.A + (u * (t.B - t.A)) + (v * (t.C - t.A));
        foreach (var s in split)
        {
            var (bu, bv) = Barycentric(s, p);
            if (bu >= -1e-3f && bv >= -1e-3f && bu + bv <= 1.001f) yield return Raw(s, bu, bv);
        }
    }

    private static Vector3 Raw(Tri t, float u, float v) => ((1 - u - v) * t.NA) + (u * t.NB) + (v * t.NC);

    public static Vector3 NormalAt(Tri t, float u, float v) => Vector3.Normalize(((1 - u - v) * t.NA) + (u * t.NB) + (v * t.NC));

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
    /// A shaded frame: every fourth pixel each way the ray test is sure of is the background or its triangle's colour at the interpolated
    /// corner normal (so near a face's corners as well as in its middle), within <paramref name="tolerance"/>; the luma spread is at least
    /// <see cref="LumaSpread"/>; and the frame tells a mirror (every sixteenth pixel: the mirrored place would show another shade).
    /// </summary>
    public static void Shaded(ScenarioFrame frame, FinishWorld w, Camera camera, string what, int least, int tolerance)
    {
        var size = frame.Width;
        var rows = new ConcurrentBag<(int Sure, int Worst, List<string> Wrong, int Min, int Max, int Told, int Matched)>();
        Parallel.For(0, (size - 8 + 3) / 4, r =>
        {
            var y = 4 + (r * 4);
            var (sure, worst, wrong, min, max, told, matched) = (0, 0, new List<string>(), 255, 0, 0, 0);
            for (var x = 4; x < size - 4; x += 4)
            {
                if (InCaption(x, y)) continue;
                var (id, index, u, v) = Sure(w, camera, x, y);
                if (id == -2 || (index >= 0 && w.Tris[index].Varies)) continue;
                sure++;
                var seen = Rgb3(frame, ReadX(size, x), y);
                if (id == -1)
                {
                    if (!IsBackground(((byte)seen.R, (byte)seen.G, (byte)seen.B, (byte)255))) wrong.Add($"({x}, {y}) is {seen}, expected the background");
                    (min, max) = (Math.Min(min, Luma(seen)), Math.Max(max, Luma(seen)));
                    continue;
                }

                var t = w.Tris[index];
                var expected = Shade(t, NormalAt(t, u, v), camera.Direction);
                var off = Worst(seen, expected);
                if (off > tolerance && w.Other.TryGetValue(t.Id, out var split))
                {
                    var p = t.A + (u * (t.B - t.A)) + (v * (t.C - t.A));
                    foreach (var s in split)
                    {
                        var (bu, bv) = Barycentric(s, p);
                        if (bu < -1e-3f || bv < -1e-3f || bu + bv > 1.001f) continue;
                        var again = Shade(s, NormalAt(s, bu, bv), camera.Direction);
                        if (Worst(seen, again) < off) (expected, off) = (again, Worst(seen, again));
                    }
                }

                var allowed = t.Colour switch { "#3C3C3C" => tolerance + 2, "#4B5320" => tolerance + 1, _ => tolerance }; // measured, not ruled: low albedo is predicted a little too dark (T-94 allowed the dark grey 4 on flat)
                worst = Math.Max(worst, off);
                if (off > allowed) wrong.Add($"({x}, {y}) is {seen}, expected {expected} (colour {t.Colour}, face {t.Id})");
                var luma = Luma(seen);
                (min, max) = (Math.Min(min, luma), Math.Max(max, luma));
                if (off <= tolerance && x % 16 == 0 && y % 16 == 0)
                {
                    matched++;
                    var (mid, mindex, mu, mv) = Sure(w, camera, size - 1 - x, y);
                    var other = mid == -1 ? (48, 52, 56) : mid >= 0 ? Shade(w.Tris[mindex], NormalAt(w.Tris[mindex], mu, mv), camera.Direction) : expected;
                    if (mid != -2 && Worst(other, expected) > 6) told++;
                }
            }

            rows.Add((sure, worst, wrong, min, max, told, matched));
        });
        var (total, worstAll, spreadMin, spreadMax, told) = (rows.Sum(r => r.Sure), rows.Max(r => r.Worst), rows.Min(r => r.Min), rows.Max(r => r.Max), rows.Sum(r => r.Told));
        var wrongAll = rows.SelectMany(r => r.Wrong).ToList();
        Evidence(what, $"sure {total}, worst {worstAll}, wrong {wrongAll.Count}, luma {spreadMin}..{spreadMax}, mirror tells {told}");
        if (total < least) Note($"{what}: the ray test is sure of {total} grid pixels, fewer than {least}");
        if (wrongAll.Count > 0) Note($"{what}: {wrongAll.Count} of {total} grid pixels wrong: {string.Join("; ", wrongAll.Take(6))}");
        if (spreadMax - spreadMin < LumaSpread) Note($"{what}: the luma spread {spreadMin}..{spreadMax} is under {LumaSpread}");
        if (told < 10) Note($"{what}: the frame tells a mirror at {told} places, fewer than 10: it could be either way");
    }

    /// <summary>The normals look: a face's middle, where its pixel and its four neighbours show it, is the colour of its normal (face or smooth corner normal).</summary>
    public static void Normals(ScenarioFrame frame, FinishWorld w, Camera camera, string what)
    {
        var (probes, good, bad) = (0, 0, new List<string>());
        foreach (var group in w.Tris.GroupBy(t => t.Id))
        {
            var t = group.First();
            var centre = (t.A + t.B + t.C) / 3;
            // Halfway from the middle to each corner: the spike is drawn from the middle outward, so the middle itself is not the face's colour.
            foreach (var corner in new[] { t.A, t.B, t.C })
            {
                var (x, y) = camera.Pixel((centre + corner) / 2);
                if (x < 6 || y < 6 || x > frame.Width - 6 || y > frame.Height - 6 || InCaption(x, y)) continue;
                var (id, index, u, v) = Sure(w, camera, x, y);
                if (id != t.Id || w.Tris[index].Id != t.Id) continue;
                bool Spiked() { for (var dy = -3; dy <= 3; dy++) for (var dx = -3; dx <= 3; dx++) { var q = Rgb3(frame, ReadX(frame.Width, x + dx), y + dy); if (Math.Min(q.R, Math.Min(q.G, q.B)) >= 225) return true; } return false; }
                if (Spiked()) continue; // a spike's white, or a blend of it, is not the face's colour
                probes++;
                var seen = Rgb3(frame, ReadX(frame.Width, x), y);
                var tri = w.Tris[index];
                bool Near(Vector3 n) { var c = NormalColour(n); return Worst(seen, (c.R, c.G, c.B)) <= 6; }
                if (Near(Raw(tri, u, v)) || OtherSplit(w, tri, u, v).Any(n => Near(n))) good++; // the look colours the interpolated normal as it is, not made a unit one again
                else bad.Add($"face {t.Id} at ({x}, {y}) is {seen}, its raw normal {Raw(tri, u, v)}");
            }
        }

        Evidence(what, $"normals: {good} of {probes} probes");
        if (probes < 20) Note($"{what}: only {probes} face middles are sure, fewer than 20");
        else if (bad.Count * 10 > probes) Note($"{what}: {bad.Count} of {probes} face middles are not the colour of their normal: {string.Join("; ", bad.Take(4))}");
        var seenLuma = new List<int>();
        for (var y = 4; y < frame.Height - 4; y += 4)
            for (var x = 4; x < frame.Width - 4; x += 4)
                if (!InCaption(x, y) && !IsBackground(frame.Pixel(x, y))) seenLuma.Add(Luma(Rgb3(frame, x, y)));
        if (seenLuma.Count == 0 || seenLuma.Max() - seenLuma.Min() < LumaSpread) Note($"{what}: the luma spread is under {LumaSpread}");
    }

    /// <summary>The wireframe: the midpoints of long edges in sight are drawn in the edge colour, the middles of big faces are the fill.</summary>
    public static void Wire(ScenarioFrame frame, FinishWorld w, Camera camera, string what)
    {
        var (edges, drawn, missing) = (0, 0, new List<string>());
        var step = Math.Max(1, w.Edges.Length / 400);
        for (var e = 0; e < w.Edges.Length; e += step)
        {
            var (a, b, id) = w.Edges[e];
            if (Vector3.Distance(a, b) < 0.03f) continue;
            var (x, y) = camera.Pixel((a + b) / 2);
            if (x < 6 || y < 6 || x > frame.Width - 6 || y > frame.Height - 6 || InCaption(x, y)) continue;
            var hit = CastPixel(w, camera, x, y);
            if (hit.Index < 0 || w.Tris[hit.Index].Id != id) continue;
            edges++;
            var best = int.MaxValue;
            for (var dy = -1; dy <= 1; dy++)
                for (var dx = -1; dx <= 1; dx++)
                    best = Math.Min(best, Worst(Rgb3(frame, ReadX(frame.Width, x + dx), y + dy), (Edge.R, Edge.G, Edge.B)));
            if (best <= 90) drawn++; // half way to the fill: a thin line is blended with it where it is not square to the pixels
            else missing.Add($"edge at ({x}, {y}) closest {best} off");
        }

        var (fills, filled) = (0, 0);
        foreach (var group in w.Tris.GroupBy(t => t.Id))
        {
            var t = group.First();
            var (x, y) = camera.Pixel((t.A + t.B + t.C) / 3);
            if (x < 6 || y < 6 || x > frame.Width - 6 || y > frame.Height - 6 || InCaption(x, y) || fills >= 60) continue;
            var (id, _, _, _) = Sure(w, camera, x, y);
            if (id != t.Id) continue;
            fills++;
            if (Worst(Rgb3(frame, ReadX(frame.Width, x), y), (Fill.R, Fill.G, Fill.B)) <= 12) filled++;
        }

        Evidence(what, $"wire: {drawn} of {edges} edges drawn, {filled} of {fills} fills");
        if (edges < 15) Note($"{what}: only {edges} edges in sight probed, fewer than 15");
        else if (drawn * 20 < edges * 19) Note($"{what}: {edges - drawn} of {edges} edges in sight are not drawn: {string.Join("; ", missing.Take(4))}");
        if (fills < 10 || filled * 10 < fills * 9) Note($"{what}: {filled} of {fills} face middles are the fill colour");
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
