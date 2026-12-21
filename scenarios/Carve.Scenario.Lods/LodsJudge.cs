using System.Numerics;
using Carve.Debug;
using Carve.Scenario.Parts;
using Carve.Scenario.Shed;
using static Carve.Scenario.Shed.Checks;

namespace Carve.Scenario.Lods;

/// <summary>
/// <see cref="PartsJudge"/>'s grid judgement with the person's rule for this scenario (T-331, 2026-12-21): a pixel is checked only if
/// all eight pixels around it show the same face (the background counts as a face), so a pixel on an outline, where the draw's edge filter
/// blends two faces, is not asked its colour. The tolerance is the same. <c>Report</c> is written to the run folder by the scenario:
/// per frame, the grid pixels the plain rule was sure of and the pixels this rule still checks, and each pixel the plain rule would fail
/// with its neighbours' faces.
/// </summary>
internal static class LodsJudge
{
    public static readonly List<string> Report = [];

    private static bool Near((int R, int G, int B) p, (int R, int G, int B) q, int within) =>
        Math.Abs(p.R - q.R) <= within && Math.Abs(p.G - q.G) <= within && Math.Abs(p.B - q.B) <= within;

    public static void AllRight(ScenarioFrame frame, Placed placed, Camera camera, string what, int least, int size, int left = 0)
    {
        // Each grid row is judged on its own thread (the ray test is read-only): nine rays a pixel is slow in a row.
        var rows = Enumerable.Range(0, (size - 8 + 3) / 4).Select(i => 4 + 4 * i).ToArray();
        var done = new (int Before, int After, List<string> Wrong, List<string> Lines)[rows.Length];
        Parallel.For(0, rows.Length, r =>
        {
            var (before, after, wrong, lines) = (0, 0, new List<string>(), new List<string>());
            var y = rows[r];
            for (var x = 4; x < size - 4; x += 4)
            {
                if (x < 48 && y < 32) continue;
                var seen = placed.Solid.Seen(camera, size, x, y);
                if (seen == -2) continue;
                before++;
                var around = new List<int>();
                for (var dy = -1; dy <= 1; dy++)
                for (var dx = -1; dx <= 1; dx++)
                    if (dx != 0 || dy != 0) around.Add(placed.Solid.Seen(camera, size, x + dx, y + dy));
                var inside = around.All(a => a == seen);
                var (px, _) = LodsBreak.Value == "mirror" ? (size - 1 - x, y) : (x, y);
                var q = frame.Pixel(left + px, y);
                var p = ((int)q.R, (int)q.G, (int)q.B);
                var bad = seen == -1 ? !IsBackground(q) : !Near(p, placed.Shade(seen, camera.Direction), placed.Tolerance(seen));
                if (bad) lines.Add($"{what}: ({x}, {y}) is {p}, face {seen}, its eight neighbours' faces {string.Join(" ", around)}: {(inside ? "NOT on an outline" : "on an outline")}");
                if (!inside) continue;
                after++;
                if (bad) wrong.Add($"({x}, {y}) is {p}, expected {(seen == -1 ? "the background" : $"face {seen} colour {placed.Colours[seen]} {placed.Shade(seen, camera.Direction)}")}");
            }

            done[r] = (before, after, wrong, lines);
        });
        var (before, after) = (done.Sum(d => d.Before), done.Sum(d => d.After));
        var wrong = done.SelectMany(d => d.Wrong).ToList();
        lock (Report) Report.AddRange(done.SelectMany(d => d.Lines));

        lock (Report) Report.Add($"{what}: grid pixels sure {before}, checked by the outline rule {after}");
        if (after < least) Note($"{what}: the ray test is sure of {after} grid pixels away from an outline, fewer than {least}");
        if (wrong.Count > 0) Note($"{what}: {wrong.Count} of {after} grid pixels wrong: {string.Join("; ", wrong.Take(6))}");
    }
}
