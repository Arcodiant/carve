using System.Numerics;
using System.Text.RegularExpressions;
using Carve.Debug;
using Carve.Rover;
using Carve.Scenario.Parts;
using Carve.Scenario.Shed;
using static Carve.Rover.RoverLodsSpec;
using static Carve.Scenario.Shed.Checks;

namespace Carve.Scenario.Lods;

internal static partial class LodsStages
{
    /// <summary>The least sure inner-wheel pixels a top frame shows of each wheel (every second pixel each way).</summary>
    private const int WheelLeast = 400;

    // ---- 2. frames --------------------------------------------------------------------------------------------------

    /// <summary>
    /// Each LOD from the back left, from the front and from above (the top frame must show all four wheels: the rear right is hidden from
    /// the first two), then a close frame on the mast at LODs 1 and 2, where the lamp is there and then gone.
    /// </summary>
    public static async Task<Dictionary<string, ScenarioFrame>> FramesAsync(ScenarioDriver driver, LodsWorld world)
    {
        var frames = new Dictionary<string, ScenarioFrame>();
        foreach (var lod in LodList)
        {
            var drawn = world.Draw(null, lod.Lod);
            var terms = new[] { $"lod {lod.Lod}" };
            var back = frames[$"lod{lod.Lod}-back-left"] = await driver.CaptureAsync($"lod{lod.Lod}-back-left", new { lod = lod.Lod, direction = new[] { -1f, 0.6f, -1f } });
            CheckCaption(back, drawn, terms);
            CheckWhole(back, drawn, BackLeft, 4000);
            var front = frames[$"lod{lod.Lod}-front"] = await driver.CaptureAsync($"lod{lod.Lod}-front", new { lod = lod.Lod, direction = new[] { 1.6f, 1.2f, 2.2f }, projection = "orthographic" });
            CheckCaption(front, drawn, terms);
            CheckWhole(front, drawn, Front, 4000, orthographic: true);
            var top = frames[$"lod{lod.Lod}-top"] = await driver.CaptureAsync($"lod{lod.Lod}-top", new { lod = lod.Lod, view = "+y", projection = "orthographic" });
            CheckCaption(top, drawn, terms);
            CheckWhole(top, drawn, Vector3.UnitY, 4000, orthographic: true, up: -Vector3.UnitZ);
            var camera = PartsJudge.CameraFor(drawn, Vector3.UnitY, Size, orthographic: true, up: -Vector3.UnitZ);
            foreach (var wheel in new[] { "Wheel_FL", "Wheel_FR", "Wheel_RL", "Wheel_RR" })
            {
                var seen = SurePixels(drawn, camera, Size, wheel);
                Console.Error.WriteLine($"lods: {top.Name}: {wheel} is sure in {seen} pixels");
                if (seen < WheelLeast) Note($"{top.Name}: only {seen} pixels are sure to show {wheel}, fewer than {WheelLeast}: the frame cannot show it");
            }
        }

        // The mast close: the lamp is the mast's child, drawn at LOD 1 (level 1) and gone at LOD 2 (dropped).
        foreach (var n in new[] { 1, 2 })
        {
            var drawn = world.Draw("Mast", n);
            var frame = frames[$"mast-lod{n}"] = await driver.CaptureAsync($"mast-lod{n}", new { lod = n, part = "Mast", direction = new[] { 1f, 1.5f, 0.5f } });
            CheckCaption(frame, drawn, $"lod {n}", "part Mast");
            CheckWhole(frame, drawn, MastView, 1500, tells: n == 1);
            var camera = PartsJudge.CameraFor(drawn, MastView, Size);
            var lamp = SurePixels(drawn, camera, Size, "Lamp");
            Console.Error.WriteLine($"lods: {frame.Name}: the lamp is sure in {lamp} pixels");
            if (n == 1 && lamp < 300) Note($"{frame.Name}: only {lamp} pixels are sure to show the lamp at LOD 1");
            if (n == 2)
            {
                if (lamp != 0) Note($"{frame.Name}: the lamp is drawn at LOD 2 in {lamp} pixels");
                // Where LOD 1's lamp would be seen from this camera, LOD 2's frame shows the background.
                var lampAt = world.Draw("Mast", 1);
                var (gone, shown) = (0, 0);
                // Under the lods-swapped break the expected LOD 1 has no lamp: nothing was the lamp, and the count below says so.
                var lampFaces = lampAt.Occurrences.Any(o => o.Part == "Lamp") ? lampAt.FacesOf("Lamp") : 0..0;
                for (var y = 4; y < Size - 4; y += 2)
                for (var x = 4; x < Size - 4; x += 2)
                {
                    var before = lampAt.Solid.Seen(camera, Size, x, y);
                    if (before < lampFaces.Start.Value || before >= lampFaces.End.Value) continue;
                    if (drawn.Solid.Seen(camera, Size, x, y) != -1) continue;
                    gone++;
                    var (mx, _) = LodsBreak.Value == "mirror" ? (Size - 1 - x, y) : (x, y);
                    if (!IsBackground(frame.Pixel(mx, y))) shown++;
                }

                Console.Error.WriteLine($"lods: {frame.Name}: {gone} pixels were the lamp at LOD 1 and are the sky now");
                if (gone < 300) Note($"{frame.Name}: only {gone} pixels were the lamp at LOD 1 and are background at LOD 2, fewer than 300");
                if (shown > 0) Note($"{frame.Name}: {shown} of {gone} pixels where the lamp was are not the background");
            }
        }

        return frames;
    }

    // ---- 3. compare -------------------------------------------------------------------------------------------------

    private static readonly Regex CompareCaptionPattern =
        new(@"silhouette ([\d,]+) of ([\d,]+) px differ \(([\d.]+)%\): ([\d,]+) lost, ([\d,]+) gained", RegexOptions.Compiled);

    private static int Count(Group g) => int.Parse(g.Value.Replace(",", ""));

    /// <summary>
    /// <c>compare</c> for LODs 1 and 2, each at 512 and at 256 (the far size: the smallest render takes): the first two panels are LOD 0 and the LOD from LOD 0's
    /// camera, and the third is predicted pixel by pixel from the two ray tests, a pixel counted only where both are sure.
    /// </summary>
    public static async Task CompareAsync(ScenarioDriver driver, LodsWorld world, Dictionary<string, ScenarioFrame> frames)
    {
        foreach (var n in new[] { 1, 2 })
        foreach (var size in new[] { Size, Far })
        {
            var name = $"compare-lod{n}-{size}";
            var frame = frames[name] = await driver.CaptureAsync(name, new { lod = n, compare = true, size });
            Equal($"{name}: size", (3 * size, size), (frame.Width, frame.Height));
            var (live, lod) = (world.Draw(null, 0), world.Draw(null, n));
            var camera = PartsJudge.CameraFor(live, Front, size);
            var least = size == Size ? 4000 : 1000;
            LodsJudge.AllRight(frame, live, camera, $"{name} panel 0", least, size);
            LodsJudge.AllRight(frame, lod, camera, $"{name} panel 1", least, size, left: size);
            if (size == Size) LodsJudge.TellsMirrorAndUp(frame, live, camera, $"{name} panel 0", 500, size);
            Contrast(frame, live, camera, size, 0);
            Contrast(frame, lod, camera, size, size);
            CheckDifference(frame, live, lod, camera, size, n);
        }
    }

    private static void CheckDifference(ScenarioFrame frame, Placed live, Placed lod, Camera camera, int size, int n)
    {
        var rows = new (int Lost, int Gained, int Covered, int Unsure, int Wrong, int LampLost, int LampRed, string? First)[size];
        var lamp = live.Occurrences.Any(o => o.Part == "Lamp") ? live.FacesOf("Lamp") : default;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        // Outside the screen box of both draws (and a margin) no ray meets anything: background in both, not worth a ray test.
        var (lo, hi) = (Vector3.Min(live.Min, lod.Min), Vector3.Max(live.Max, lod.Max));
        var corners = Enumerable.Range(0, 8).Select(i => camera.Project(new Vector3((i & 1) == 0 ? lo.X : hi.X, (i & 2) == 0 ? lo.Y : hi.Y, (i & 4) == 0 ? lo.Z : hi.Z))).ToArray();
        var (x0, x1, y0, y1) = ((int)corners.Min(c => c.X) - 6, (int)corners.Max(c => c.X) + 6, (int)corners.Min(c => c.Y) - 6, (int)corners.Max(c => c.Y) + 6);
        Parallel.For(0, size, y =>
        {
            var row = (Lost: 0, Gained: 0, Covered: 0, Unsure: 0, Wrong: 0, LampLost: 0, LampRed: 0, First: (string?)null);
            for (var x = 0; x < size; x++)
            {
                var inside = x >= x0 && x <= x1 && y >= y0 && y <= y1;
                var (a, b) = inside ? (live.Solid.Seen(camera, size, x, y), lod.Solid.Seen(camera, size, x, y)) : (-1, -1);
                if (a == -2 || b == -2)
                {
                    row.Unsure++;
                    continue;
                }

                var (before, after) = (a != -1, b != -1);
                var expected = (before, after) switch { (true, true) => (128, 128, 128), (true, false) => (230, 40, 40), (false, true) => (40, 200, 230), _ => (0, 0, 0) };
                if (before) row.Covered++;
                if (before && !after) row.Lost++;
                if (after && !before) row.Gained++;
                var read = LodsBreak.Value == "mirror" ? size - 1 - x : x;
                var p = frame.Pixel(2 * size + read, y);
                var bad = Math.Abs(p.R - expected.Item1) > 2 || Math.Abs(p.G - expected.Item2) > 2 || Math.Abs(p.B - expected.Item3) > 2;
                if (bad)
                {
                    row.Wrong++;
                    row.First ??= $"({x}, {y}) is {(p.R, p.G, p.B)}, expected {expected}";
                }

                if (lamp.End.Value > 0 && a >= lamp.Start.Value && a < lamp.End.Value && !after)
                {
                    row.LampLost++;
                    if (p.R > 200 && p.G < 80 && p.B < 80) row.LampRed++;
                }
            }

            rows[y] = row;
        });

        Console.Error.WriteLine($"lods: {frame.Name}: the difference panel took {clock.ElapsedMilliseconds} ms");
        var (lost, gained, covered, unsure) = (rows.Sum(r => r.Lost), rows.Sum(r => r.Gained), rows.Sum(r => r.Covered), rows.Sum(r => r.Unsure));
        var wrong = rows.Sum(r => r.Wrong);
        Console.Error.WriteLine($"lods: {frame.Name}: sure lost {lost}, gained {gained}, LOD 0 covers {covered}, unsure {unsure}, lamp lost {rows.Sum(r => r.LampLost)}");
        if (wrong > 0) Note($"{frame.Name}: {wrong} of {size * size - unsure} sure pixels of the difference panel are not as the two ray tests say, e.g. {rows.First(r => r.First is not null).First}");
        if (n == 2 && size == Size && lost + gained < size / 4) Note($"{frame.Name}: the ray tests are sure of only {lost + gained} differing pixels, fewer than {size / 4}: the panel proves nothing");

        // The caption's counts agree with the prediction within the boundary pixels the rule leaves out.
        var m = frame.Caption is null ? null : CompareCaptionPattern.Match(frame.Caption);
        if (m is not { Success: true })
        {
            Note($"{frame.Name}: the caption '{frame.Caption}' has no silhouette counts");
            return;
        }

        var (captionLost, captionGained, captionReference) = (Count(m.Groups[4]), Count(m.Groups[5]), Count(m.Groups[2]));
        void Within(string what, int caption, int sure)
        {
            if (caption < sure || caption > sure + unsure) Note($"{frame.Name}: the caption's {what} is {caption}, outside the ray tests' {sure} to {sure + unsure}");
        }

        Within("lost", captionLost, lost);
        Within("gained", captionGained, gained);
        Within("pixels of LOD 0", captionReference, covered);
        Equal($"{frame.Name}: the caption's total", Count(m.Groups[1]), captionLost + captionGained);

        // The lamp's loss at LOD 2 shows as red; at LOD 1 the lamp is still there.
        var (lampLost, lampRed) = (rows.Sum(r => r.LampLost), rows.Sum(r => r.LampRed));
        var floor = size == Size ? 200 : 1;
        if (n == 2 && lampLost < floor) Note($"{frame.Name}: only {lampLost} pixels were surely the lamp at LOD 0 and are gone at LOD 2, fewer than {floor}");
        if (n == 2 && lampRed != lampLost) Note($"{frame.Name}: only {lampRed} of the {lampLost} pixels the lamp lost at LOD 2 are red");
        if (n == 1 && lampLost != 0) Note($"{frame.Name}: {lampLost} pixels of the lamp are lost at LOD 1, which keeps it");
    }

    // ---- 4. saved ---------------------------------------------------------------------------------------------------

    /// <summary>
    /// <c>save</c> as <c>rover-lods.carve</c> and compare it byte for byte with the committed sample (<c>CARVE_WRITE_LODS_SAMPLE</c>, a path,
    /// writes it there instead); <c>open</c> it again, and draw frames byte-identical to the first ones.
    /// </summary>
    public static async Task SavedAsync(ScenarioDriver driver, Dictionary<string, ScenarioFrame> frames)
    {
        var path = Path.Combine(driver.RunFolder, "lods", "rover-lods.carve");
        var partsBefore = await CallTextAsync(driver, "get_parts", new { });
        await CallTextAsync(driver, "save", new { path });
        var saved = await File.ReadAllBytesAsync(path);
        if (Environment.GetEnvironmentVariable("CARVE_WRITE_LODS_SAMPLE") is { Length: > 0 } write) File.Copy(path, write, true);
        var committed = Path.Combine(Here, "rover-lods.carve");
        if (!File.Exists(committed)) Note("samples/rover-lods.carve is not there beside the scenario: run once with CARVE_WRITE_LODS_SAMPLE set to its path");
        else if (!Enumerable.SequenceEqual(saved, await File.ReadAllBytesAsync(committed))) Note($"the saved model ({saved.Length} bytes) is not samples/rover-lods.carve ({new FileInfo(committed).Length} bytes), byte for byte");

        await CallTextAsync(driver, "open", new { path });
        Equal("get_parts after save and open", partsBefore, await CallTextAsync(driver, "get_parts", new { }));
        foreach (var lod in LodList)
        {
            var again = await driver.CaptureAsync($"reopened-lod{lod.Lod}-back-left", new { lod = lod.Lod, direction = new[] { -1f, 0.6f, -1f } });
            driver.AssertBytesEqual($"reopened-lod{lod.Lod}-back-left against lod{lod.Lod}-back-left", frames[$"lod{lod.Lod}-back-left"].Png, again.Png);
        }

        var compare = await driver.CaptureAsync("reopened-compare-lod2-512", new { lod = 2, compare = true, size = Size });
        driver.AssertBytesEqual("reopened compare against compare-lod2-512", frames["compare-lod2-512"].Png, compare.Png);
    }
}
