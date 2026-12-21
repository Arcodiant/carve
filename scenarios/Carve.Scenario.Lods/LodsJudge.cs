using System.Numerics;
using Carve.Debug;
using Carve.Scenario.Crate;
using Carve.Scenario.Parts;
using Carve.Scenario.Shed;
using static Carve.Scenario.Shed.Checks;

namespace Carve.Scenario.Lods;

/// <summary>
/// <see cref="PartsJudge"/>'s grid judgement with one change for this scenario (T-331, Waystone's filter's answer of 2026-12-21, for the
/// person to confirm): the reflected terms (the light's specular and the sky's) are worked from each pixel's own direction to the camera,
/// the eye to the point the ray test hits, not from the frame's one direction; the renderer lights each pixel as seen from the camera's
/// position, also in an orthographic draw. The directional light's own direction stays fixed for the frame, as <see cref="ColourRule"/> has it.
/// Every sure pixel is checked at the face's tolerance, as in <see cref="PartsJudge.Judge"/>; no constant is fitted. <c>Report</c> is
/// written to the run folder by the scenario: the sure grid pixels per frame.
/// </summary>
internal static class LodsJudge
{
    public static readonly List<string> Report = [];

    private static bool Near((int R, int G, int B) p, (int R, int G, int B) q, int within) =>
        Math.Abs(p.R - q.R) <= within && Math.Abs(p.G - q.G) <= within && Math.Abs(p.B - q.B) <= within;

    /// <summary>The face's pixel as <see cref="Placed.Shade"/> works it, with the reflected terms seen along <paramref name="toEye"/> and the light from <paramref name="direction"/>.</summary>
    private static (int R, int G, int B) Shade(Placed placed, int face, Vector3 direction, Vector3 toEye)
    {
        var n = placed.Solid.Normal(face);
        var hex = placed.Colours[face];
        var albedo = hex is null ? [ColourRule.Grey.X, ColourRule.Grey.Y, ColourRule.Grey.Z]
            : new double[] { ColourRule.Linear(Convert.ToInt32(hex[1..3], 16)), ColourRule.Linear(Convert.ToInt32(hex[3..5], 16)), ColourRule.Linear(Convert.ToInt32(hex[5..7], 16)) };
        var l = ColourRule.ToLight(direction);
        var diffuse = 0.25 + (ColourRule.Light * Math.Max(0, Vector3.Dot(n, l)) / Math.PI);
        var sky = ColourRule.SkyLight(n);
        var skySpecular = ColourRule.SkySpecular(n, toEye);
        var specular = Specular(n, l, toEye);
        int Pixel(int c) => ColourRule.Encode((albedo[c] * (diffuse + sky[c])) + specular + skySpecular[c]);
        return (Pixel(0), Pixel(1), Pixel(2));
    }

    /// <summary><see cref="ColourRule.Specular"/> with the light's direction <paramref name="l"/> and the view <paramref name="v"/> given apart.</summary>
    private static double Specular(Vector3 n, Vector3 l, Vector3 v)
    {
        var (nl, nv) = (Vector3.Dot(n, l), Vector3.Dot(n, v));
        if (nl <= 0 || nv <= 0) return 0;
        var h = Vector3.Normalize(l + v);
        var nh = Vector3.Dot(n, h);
        var a2 = Math.Pow(ColourRule.Roughness, 4);
        var d = a2 / (Math.PI * Math.Pow((nh * nh * (a2 - 1)) + 1, 2));
        var k = Math.Pow(ColourRule.Roughness + 1, 2) / 8;
        var g = nl / ((nl * (1 - k)) + k) * (nv / ((nv * (1 - k)) + k));
        var f = ColourRule.F0 + ((1 - ColourRule.F0) * Math.Pow(1 - Vector3.Dot(v, h), 5));
        return ColourRule.Light * d * g * f / (4 * nv);
    }

    public static void AllRight(ScenarioFrame frame, Placed placed, Camera camera, string what, int least, int size, int left = 0)
    {
        // Each grid row is judged on its own thread (the ray test is read-only).
        var rows = Enumerable.Range(0, (size - 8 + 3) / 4).Select(i => 4 + 4 * i).ToArray();
        var done = new (int Sure, List<string> Wrong)[rows.Length];
        Parallel.For(0, rows.Length, r =>
        {
            var (sure, wrong, y) = (0, new List<string>(), rows[r]);
            for (var x = 4; x < size - 4; x += 4)
            {
                if (x < 48 && y < 32) continue;
                var seen = placed.Solid.Seen(camera, size, x, y);
                if (seen == -2) continue;
                sure++;
                var (px, _) = LodsBreak.Value == "mirror" ? (size - 1 - x, y) : (x, y);
                var q = frame.Pixel(left + px, y);
                var p = ((int)q.R, (int)q.G, (int)q.B);
                if (seen == -1) { if (!IsBackground(q)) wrong.Add($"({x}, {y}) is {p}, expected the background"); continue; }
                var (o, d) = camera.Ray(x, y);
                var n = placed.Solid.Normal(seen);
                var hit = o + d * (Vector3.Dot(placed.Solid.Vertices[placed.Solid.Faces[seen].Loop[0]] - o, n) / Vector3.Dot(d, n));
                var want = Shade(placed, seen, camera.Direction, Vector3.Normalize(camera.Eye - hit));
                if (!Near(p, want, placed.Tolerance(seen))) wrong.Add($"({x}, {y}) is {p}, expected face {seen} colour {placed.Colours[seen]} {want}");
            }

            done[r] = (sure, wrong);
        });
        var (total, bad) = (done.Sum(d => d.Sure), done.SelectMany(d => d.Wrong).ToList());
        lock (Report) Report.Add($"{what}: sure grid pixels {total}, wrong {bad.Count}");
        if (total < least) Note($"{what}: the ray test is sure of {total} grid pixels, fewer than {least}");
        if (bad.Count > 0) Note($"{what}: {bad.Count} of {total} grid pixels wrong: {string.Join("; ", bad.Take(6))}");
    }

    /// <summary><see cref="PartsJudge.TellsMirrorAndUp"/> with the same rule, rows on their own threads (the ray test is read-only): it was most of the run's time.</summary>
    public static void TellsMirrorAndUp(ScenarioFrame frame, Placed placed, Camera camera, string what, int least, int size, int left = 0)
    {
        var told = new[] { true, false }.Select(turned => Told(frame, placed, camera, size, left, turned)).ToArray();
        var note = $"{what}: mirrored {told[0]}, upside down {told[1]} grid pixels would change";
        if (told.Max() < least) Note($"{note}, fewer than {least} either way: the frame could be either way");
        else if (told.Any(t => t >= PartsJudge.Symmetric && t < least)) Note($"{note}: one turn tells fewer than {least} yet more than the {PartsJudge.Symmetric} of a symmetry");
        Console.Error.WriteLine($"lods: {note}");
    }

    private static int Told(ScenarioFrame frame, Placed placed, Camera camera, int size, int left, bool turned)
    {
        var told = 0;
        Parallel.For(0, (size - 8 + 3) / 4, i =>
        {
            var (y, row) = (4 + 4 * i, 0);
            for (var x = 4; x < size - 4; x += 4)
            {
                if (x < 48 && y < 32) continue;
                var seen = placed.Solid.Seen(camera, size, x, y);
                if (seen < 0) continue;
                var q = frame.Pixel(left + x, y);
                var shade = placed.Shade(seen, camera.Direction);
                if (!Near(((int)q.R, (int)q.G, (int)q.B), shade, placed.Tolerance(seen))) continue;
                var (mx, my) = turned ? (size - 1 - x, y) : (x, size - 1 - y);
                if (mx < 48 && my < 32) continue;
                var there = placed.Solid.Seen(camera, size, mx, my);
                if (there == -2) continue;
                var other = there == -1 ? (48, 52, 56) : placed.Shade(there, camera.Direction);
                if (!Near(other, shade, 6)) row++;
            }

            Interlocked.Add(ref told, row);
        });
        return told;
    }
}
