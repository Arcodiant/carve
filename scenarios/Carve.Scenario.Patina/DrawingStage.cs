using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Carve.Debug;
using StbImageSharp;
using StbImageWriteSharp;

namespace Carve.Scenario.Patina;

/// <summary>
/// T-380's stage, M-48's drawn marks seen through patina's own tools (stage group <c>drawing</c>, suite
/// <c>scenario-patina-drawing</c>). Each drawing sample (phosphor-trace, orbits, ringed-planet, bezel) is opened, checked clean,
/// exported at 512 and compared byte for byte with <c>samples/graphs/&lt;name&gt;/</c>; its sheet at tiling 1 is worked cell by
/// cell from those texels (the tiled cell shows the clip: a mark crossing a tile's edge would show in it), its sphere at 0 and 90
/// is judged by <see cref="LibrarySphere"/>, its cube at tiling 1 face by face by <see cref="SwatchCubeCheck.Judge"/>, and its
/// clipped edge is read from an export at 2048. phosphor-trace's drawn masks (read through named outputs added by
/// <c>edit_graph</c>, the sample's file untouched) are held at 512 against 2048 box-filtered 4 x 4 (T-376's rule, RV-68), and its
/// glow beside the trace. The breaks are made here (<c>drawing-breaks.txt</c>). Writes <c>drawing-checks.tsv</c>, the crops and the
/// size pair for a person, and <c>drawing-times.txt</c> (orbits exported at 2048, for the record, not a check).
/// </summary>
internal sealed class DrawingStage : IPatinaStage
{
    private const int Size = 512;
    private const int Big = 2048;
    private const int SheetTop = 24;

    /// <summary>A texel at this luma or more is white for the cube, at <see cref="CubeBlackMax"/> or less black, between them not judged.</summary>
    /// <remarks>The person ruled 2026-12-23 (RV-212): keep 150 / 60 for the drawing cubes (the grid's cubes keep red 128).</remarks>
    internal const double CubeWhiteMin = 150;
    internal const double CubeBlackMax = 60;

    /// <summary>
    /// Where a sample's mark meets its <c>rect</c>, in texels at 2048: the edge is the first row or column wholly outside it
    /// (vertical: a column at x = Edge), the span runs along the edge, and every texel from the edge to Depth beyond must be the
    /// background texel at (Bx, By) of <see cref="Output"/>.
    /// </summary>
    private sealed record Clip(string Output, bool Vertical, int Edge, int From, int To, int Depth, int Bx, int By);

    private sealed record Sample(string Name, Clip? Clip);

    private static readonly Sample[] Samples =
    [
        // The trace runs to u 1 and its rect ends at 0.92 (1884.16 texels): its own mask, since the glow spills past rect.
        new("phosphor-trace", new Clip("trace", true, 1885, 0, Big, Big - 1885, 2047, 0)),
        // The transfer runs to u 0.99 and its rect ends at 0.94 (1925.12).
        new("orbits", new Clip("base_colour", true, 1926, 0, Big, Big - 1926, 0, 0)),
        // No rect: its close view is where the ring's back half passes behind the planet (RingBehind), at its 300 degree crossing, 512 texels (346, 177).
        new("ringed-planet", null),
        // key3, turned 8 degrees, is clipped at its rect's v 0.84 (1720.32); the span is its column, clear of keys 2 and 4.
        new("bezel", new Clip("base_colour", false, 1721, 1014, 1443, 160, 0, 0)),
    ];

    private sealed record Done(string Name, string[] Columns, Dictionary<string, byte[]> Files, ScenarioFrame Sheet, ScenarioFrame Sphere0, ScenarioFrame Sphere90, ScenarioFrame Cube);

    private readonly StringBuilder _measured = new("sample\twhat\tvalue\n");

    private void Measured(string sample, string what, FormattableString value) =>
        _measured.Append(CultureInfo.InvariantCulture, $"{sample}\t{what}\t{value.ToString(CultureInfo.InvariantCulture)}\n");

    public async Task RunAsync(ScenarioDriver driver, PatinaChecks checks)
    {
        var samples = Path.Combine(SwatchStage.RepoRoot(), "samples", "graphs");
        var breaks = new StringBuilder();
        var times = new StringBuilder();
        var done = new List<Done>();
        foreach (var sample in Samples)
        {
            var d = await SampleAsync(driver, checks, samples, sample);
            done.Add(d);
            if (sample.Clip is { } clip) await ClipAsync(driver, checks, sample.Name, clip, sample.Name == "orbits" ? times : null, breaks);
            if (sample.Name == "phosphor-trace") await TraceAsync(driver, checks, d, breaks);
            if (sample.Name == "ringed-planet") await RingAsync(driver, checks, d, breaks);
        }
        Breaks(driver, checks, done, breaks);
        File.WriteAllText(Path.Combine(driver.RunFolder, "drawing-checks.tsv"), _measured.ToString());
        File.WriteAllText(Path.Combine(driver.RunFolder, "drawing-breaks.txt"), breaks.ToString());
        File.WriteAllText(Path.Combine(driver.RunFolder, "drawing-times.txt"), times.ToString());
    }

    private static JsonElement Json(string text) => JsonDocument.Parse(text[text.IndexOf('{')..]).RootElement.Clone();

    private static (byte[] Pixels, int Side) Decode(string path)
    {
        var image = ImageResult.FromMemory(File.ReadAllBytes(path), StbImageSharp.ColorComponents.RedGreenBlueAlpha);
        if (image.Width != image.Height) throw new InvalidOperationException($"drawing: {path} is {image.Width} x {image.Height}");
        return (image.Data, image.Width);
    }

    private static byte[] DecodeAt(string path, int side) =>
        Decode(path) is var (pixels, s) && s == side ? pixels : throw new InvalidOperationException($"drawing: {path} is not {side} x {side}");

    private static async Task<string> ExportAsync(PatinaChecks checks, string folder, int size, params string[] outputs) =>
        await checks.CallAsync("export", outputs.Length == 0 ? JsonSerializer.Serialize(new { folder, size }) : JsonSerializer.Serialize(new { folder, size, outputs }));

    private async Task<Done> SampleAsync(ScenarioDriver driver, PatinaChecks checks, string samples, Sample s)
    {
        var opened = await checks.CallAsync("open", JsonSerializer.Serialize(new { path = Path.Combine(samples, s.Name + ".texgraph") }));
        checks.Check(opened.Contains("no faults: it evaluates", StringComparison.Ordinal), $"drawing: {s.Name} opened with faults: {opened}");
        var verdict = Json(await checks.CallAsync("check", "{}"));
        checks.Check(verdict.GetProperty("ok").GetBoolean() && verdict.GetProperty("problems").GetArrayLength() == 0, $"drawing: {s.Name} check is not clean: {verdict}");

        // export at 512: byte for byte with the committed PNGs, and no file more or fewer.
        var folder = Path.Combine(driver.RunFolder, $"drawing-{s.Name}-texels");
        await ExportAsync(checks, folder, Size);
        var committed = Path.Combine(samples, s.Name);
        var kept = Directory.GetFiles(committed, "*.png").Select(f => Path.GetFileName(f)).Where(f => f != "swatch.png").Order(StringComparer.Ordinal).ToArray();
        var made = Directory.Exists(folder) ? Directory.GetFiles(folder, "*.png").Select(f => Path.GetFileName(f)).Order(StringComparer.Ordinal).ToArray() : [];
        checks.Check(kept.SequenceEqual(made), $"drawing: {s.Name} exported [{string.Join(", ", made)}] but {committed} holds [{string.Join(", ", kept)}]");
        var files = new Dictionary<string, byte[]>();
        foreach (var file in kept)
        {
            var mine = Path.Combine(folder, file);
            checks.Check(File.Exists(mine) && File.ReadAllBytes(mine).AsSpan().SequenceEqual(File.ReadAllBytes(Path.Combine(committed, file))), $"drawing: {s.Name}'s exported {file} is not the committed file byte for byte");
            files[file] = DecodeAt(Path.Combine(committed, file), Size);
            Measured(s.Name, $"{file}: texels of the outer 2 not the corner's colour", $"{CheckBorder(checks, s.Name, file, files[file])}");
        }
        // The drawing samples have base colour and named outputs only: base_colour first, then the names a to z.
        string[] columns = [.. kept.Where(f => f == "base_colour.png"), .. kept.Where(f => f != "base_colour.png")];

        var sheet = await driver.CaptureToolAsync("swatch", $"drawing-{s.Name}-sheet", new { tiling = 1 });
        var sphere0 = await driver.CaptureToolAsync("swatch", $"drawing-{s.Name}-sphere-0", new { view = "sphere", angle = 0 });
        var sphere90 = await driver.CaptureToolAsync("swatch", $"drawing-{s.Name}-sphere-90", new { view = "sphere", angle = 90 });
        var cube = await driver.CaptureToolAsync("swatch", $"drawing-{s.Name}-cube", new { view = "cube", tiling = 1 });
        var d = new Done(s.Name, columns, files, sheet, sphere0, sphere90, cube);
        CheckSheet(checks, d, mirror: false, shift: 0);

        foreach (var (frame, angle) in new[] { (sphere0, 0f), (sphere90, 90f) })
        {
            if (frame.Width != SwatchSphere.Size || frame.Height != SwatchSphere.Size) { checks.Check(false, $"drawing: {s.Name} sphere {angle} is {frame.Width} x {frame.Height}"); continue; }
            var (outside, slateInside, inside) = CheckSilhouette(checks, s.Name, frame, angle);
            Measured(s.Name, $"sphere {angle} silhouette outside / slate inside / inside", $"{outside} / {slateInside} / {inside}");
        }
        var (r, n) = SphereCorrelation(d, mirror: false);
        Measured(s.Name, "sphere correlation (r over pixels)", $"{r:0.000} over {n}");
        Measured(s.Name, "sphere correlation u-mirrored", $"{SphereCorrelation(d, mirror: true).R:0.000}");
        checks.Check(n > 20000 && r >= LibrarySphere.CorrelationMin, $"drawing: {s.Name} sphere: tone difference correlates {r:0.000} with the frames' luma difference over {n} pixels, the rule at least {LibrarySphere.CorrelationMin}");

        CheckCube(checks, d, mirror: false, measure: true);
        return d;
    }

    private static byte[] Mirror(byte[] image, int side)
    {
        var mirrored = new byte[image.Length];
        for (var y = 0; y < side; y++)
            for (var x = 0; x < side; x++)
                Buffer.BlockCopy(image, (y * side + side - 1 - x) * 4, mirrored, (y * side + x) * 4, 4);
        return mirrored;
    }

    /// <summary>The image moved half its side in u and v, wrapping: the break that puts marks across the tile's edge.</summary>
    private static byte[] Rolled(byte[] image, int side)
    {
        var rolled = new byte[image.Length];
        for (var y = 0; y < side; y++)
            for (var x = 0; x < side; x++)
                Buffer.BlockCopy(image, (((y + side / 2) % side) * side + (x + side / 2) % side) * 4, rolled, (y * side + x) * 4, 4);
        return rolled;
    }

    /// <summary>
    /// No mark crosses a tile's edge: every texel of an export's outer 2 is its corner texel's colour. The tiled cell is the export
    /// tiled, so a mark wrapped across the image's edge by the core would be in the export, the prediction and the cell alike; here it
    /// shows.
    /// </summary>
    private static int CheckBorder(PatinaChecks checks, string name, string file, byte[] texels)
    {
        var off = 0;
        for (var y = 0; y < Size; y++)
            for (var x = 0; x < Size; x++)
                if ((x < 2 || y < 2 || x >= Size - 2 || y >= Size - 2) && !texels.AsSpan((y * Size + x) * 4, 3).SequenceEqual(texels.AsSpan(0, 3))) off++;
        checks.Check(off == 0, $"drawing: {name} {file}: {off} texel(s) of the outer 2 are not the corner's colour, so a mark reaches the tile's edge");
        return off;
    }

    private static (int Outside, int SlateInside, int Inside) CheckSilhouette(PatinaChecks checks, string name, ScenarioFrame frame, float angle)
    {
        var (outside, slateInside, inside) = LibrarySphere.Silhouette(frame, angle);
        checks.Check(outside == 0 && slateInside <= inside * SwatchStage.SlateInside,
            $"drawing: {name} sphere {angle}: {outside} pixel(s) outside the silhouette are not the slate, {slateInside} of {inside} inside are");
        return (outside, slateInside, inside);
    }

    private static (double R, int Pixels) SphereCorrelation(Done d, bool mirror)
    {
        var texels = mirror ? Mirror(d.Files["base_colour.png"], Size) : d.Files["base_colour.png"];
        return LibrarySphere.Correlation(LibrarySphere.Tones(texels, null, 0, 1, 0, Size), LibrarySphere.Tones(texels, null, 90, 1, 0, Size), d.Sphere0, d.Sphere90);
    }

    /// <summary>The cube at tiling 1, face by face: no face with more than 0.5 % of its judged pixels wrong, and the three visible faces judged.</summary>
    private void CheckCube(PatinaChecks checks, Done d, bool mirror, bool measure)
    {
        if (d.Cube.Width != SwatchSphere.Size || d.Cube.Height != SwatchSphere.Size) { checks.Check(false, $"drawing: {d.Name} cube is {d.Cube.Width} x {d.Cube.Height}"); return; }
        var wrongAt = new List<string>();
        var faces = SwatchCubeCheck.Judge(d.Cube, d.Files["base_colour.png"], Size, CubeWhiteMin, CubeBlackMax, mirror, wrongAt);
        var text = string.Join(", ", Enumerable.Range(0, 6).Select(f => $"{SwatchCubeRays.NameOf(f)} {faces.Wrong[f]}/{faces.Judged[f]}"));
        if (measure) Measured(d.Name, "cube wrong/judged by face; the first wrong pixels", $"{text}; {string.Join("; ", wrongAt.Take(48))}");
        checks.Check(!SwatchCubeCheck.FaceWrong(faces), $"drawing: {d.Name} cube: a face has more than 0.5 % of its judged pixels wrong ({text})");
        foreach (var face in new[] { 0, 3, 4 })
            checks.Check(faces.Judged[face] > 1500, $"drawing: {d.Name} cube: only {faces.Judged[face]} pixels of the {SwatchCubeRays.NameOf(face)} face were judged");
    }

    /// <summary>
    /// The sheet's cells against the exported texels at 512: each flat cell and each tiled cell (3 x 3 into 256, moved
    /// <paramref name="shift"/> texels on for the shift break) worked by the sheet's own nearest scaling, the labels, the gutters, and the
    /// sphere cell against the sphere view at angle 0.
    /// </summary>
    private static void CheckSheet(PatinaChecks checks, Done d, bool mirror, int shift)
    {
        var sheet = d.Sheet;
        var width = d.Columns.Length * 258 + 512;
        if (sheet.Width != width || sheet.Height != 538) { checks.Check(false, $"drawing: the {d.Name} sheet is {sheet.Width} x {sheet.Height}, not {width} x 538"); return; }
        for (var column = 0; column < d.Columns.Length; column++)
        {
            var label = Path.GetFileNameWithoutExtension(d.Columns[column]);
            var texels = mirror ? Mirror(d.Files[d.Columns[column]], Size) : d.Files[d.Columns[column]];
            var left = column * 258;
            SwatchStage.CheckRegion(checks, $"{d.Name} sheet {label} flat", sheet, left, SheetTop, 256, 256, SwatchStage.LabelBand,
                (x, y) => texels.AsSpan((SwatchStage.Under(y, 256, Size) * Size + SwatchStage.Under(x, 256, Size)) * 4, 4));
            SwatchStage.CheckRegion(checks, $"{d.Name} sheet {label} tiled", sheet, left, 282, 256, 256, SwatchStage.LabelBand,
                (x, y) => texels.AsSpan((((SwatchStage.Under(y, 256, 3 * Size) + shift) % Size) * Size + (SwatchStage.Under(x, 256, 3 * Size) + shift) % Size) * 4, 4));
            checks.Check(SwatchStage.Bright(sheet, left, SheetTop, 256, SwatchStage.LabelBand) && SwatchStage.Bright(sheet, left, 282, 256, SwatchStage.LabelBand), $"drawing: {d.Name} sheet column {label} has no label text");
        }
        checks.Check(SwatchStage.Bright(sheet, 0, 0, 512, SheetTop), $"drawing: the {d.Name} sheet has no title text");
        var slate = 0;
        for (var column = 0; column < d.Columns.Length; column++)
            for (var y = SheetTop; y < 538; y++)
                for (var x = column * 258 + 256; x < column * 258 + 258; x++) slate += SwatchStage.IsSlate(sheet, x, y) ? 0 : 1;
        checks.Check(slate == 0, $"drawing: the {d.Name} sheet has {slate} gutter pixel(s) that are not the slate");
        SwatchStage.CheckRegion(checks, $"{d.Name} sheet sphere cell against the sphere view", sheet, d.Columns.Length * 258, 25, 512, 512, SwatchStage.LabelBand,
            (x, y) => d.Sphere0.Pixels.AsSpan((y * 512 + x) * 4, 4));
    }

    /// <summary>
    /// The clipped edge at 2048: every texel from the edge to its depth is the background, the band just inside holds the mark (so
    /// the clip is not met by nothing drawn there), and a crop where the mark meets the edge, 4 x, is kept for a person.
    /// </summary>
    private async Task ClipAsync(ScenarioDriver driver, PatinaChecks checks, string name, Clip c, StringBuilder? times, StringBuilder breaks)
    {
        if (c.Output != "base_colour") await AddMasksAsync(checks);
        var folder = Path.Combine(driver.RunFolder, $"drawing-{name}-2048");
        var watch = Stopwatch.StartNew();
        await ExportAsync(checks, folder, Big, c.Output);
        times?.AppendLine(CultureInfo.InvariantCulture, $"{name} {c.Output} at {Big}: {watch.Elapsed.TotalSeconds:0.0} s");
        var texels = DecodeAt(Path.Combine(folder, c.Output + ".png"), Big);
        var (wrong, peak, floor, peakAt) = CheckClip(checks, name, c, texels);
        Measured(name, "texels past the clip that are not the background", $"{wrong}");
        Measured(name, "mark's peak luma just inside the clip, background", $"{peak:0.0}, {floor:0.0}");
        var (cx, cy) = c.Vertical ? (c.Edge, peakAt) : (peakAt, c.Edge);
        WriteCrop(Path.Combine(driver.RunFolder, $"drawing-{name}-clip-crop.png"), texels, Big, cx - 48, cy - 48, 96, 4, (c.Vertical, c.Edge));

        // The breaks, made on the decoded 2048 texels: one texel past the rect changed, and the band just inside held to the background.
        var n = Regex.Escape(name);
        var background = texels.AsSpan((c.By * Big + c.Bx) * 4, 4).ToArray();
        var past = texels.ToArray();
        var one = Index(c, (c.From + c.To) / 2, c.Edge + c.Depth / 2);
        for (var i = 0; i < 3; i++) past[one + i] = (byte)(255 - past[one + i]);
        Caught(driver, checks, breaks, $"one texel past {name}'s rect changed", p => CheckClip(p, name, c, past), $"{n}: 1 texel\\(s\\) of .* past its rect's edge");
        var bare = texels.ToArray();
        for (var along = c.From; along < c.To; along++)
            for (var across = c.Edge - 9; across < c.Edge - 1; across++) background.CopyTo(bare, Index(c, along, across));
        Caught(driver, checks, breaks, $"{name}'s mark cleared from the band inside its rect", p => CheckClip(p, name, c, bare), $"{n}: the mark does not reach its rect's edge");
    }

    private static int Index(Clip c, int along, int across) => (c.Vertical ? along * Big + across : across * Big + along) * 4;

    /// <summary>The clip at 2048: every texel past the edge is the background, and the mark reaches the edge (its brightest texel in the band just inside, leaving out the texel the edge cuts).</summary>
    private static (int Wrong, double Peak, double Floor, int PeakAt) CheckClip(PatinaChecks checks, string name, Clip c, byte[] texels)
    {
        ReadOnlySpan<byte> At(int along, int across) => texels.AsSpan(Index(c, along, across), 4);
        var background = texels.AsSpan((c.By * Big + c.Bx) * 4, 4).ToArray();
        var wrong = 0;
        for (var along = c.From; along < c.To; along++)
            for (var across = c.Edge; across < c.Edge + c.Depth; across++)
                if (!At(along, across)[..3].SequenceEqual(background.AsSpan(0, 3))) wrong++;
        checks.Check(wrong == 0, $"drawing: {name}: {wrong} texel(s) of {c.Output} at {Big} past its rect's edge ({(c.Vertical ? "x" : "y")} {c.Edge} on) are not the background");

        var (peak, peakAt) = (0.0, c.From);
        for (var along = c.From; along < c.To; along++)
            for (var across = c.Edge - 9; across < c.Edge - 1; across++)
            {
                var luma = SwatchStage.Luma(At(along, across));
                if (luma > peak) (peak, peakAt) = (luma, along);
            }
        var floor = SwatchStage.Luma(background);
        checks.Check(peak >= floor + 64, $"drawing: {name}: the mark does not reach its rect's edge at {Big} (peak luma {peak:0.0} just inside, the background {floor:0.0})");
        return (wrong, peak, floor, peakAt);
    }

    /// <summary>phosphor-trace's drawn masks as named outputs, added through edit_graph (the sample's file is not changed).</summary>
    private static async Task AddMasksAsync(PatinaChecks checks) =>
        await checks.CallAsync("edit_graph", """{"operations":[{"op":"set_node","node":"trace_out","type":"output","inputs":{"in":"trace"},"params":{"name":"trace"}},{"op":"set_node","node":"graticule_out","type":"output","inputs":{"in":"graticule"},"params":{"name":"graticule"}}]}""");

    /// <summary>
    /// A square of texels, scaled up by whole pixels, as a PNG (clamped to the image). With an edge, the first pixel row or column of
    /// the edge's texel (the first past the rect, held to the background) is drawn red, so a person sees where the rect ends.
    /// </summary>
    private static void WriteCrop(string path, byte[] texels, int side, int left, int top, int width, int scale, (bool Vertical, int At)? edge = null)
    {
        left = Math.Clamp(left, 0, side - width);
        top = Math.Clamp(top, 0, side - width);
        var to = width * scale;
        var pixels = new byte[to * to * 4];
        for (var y = 0; y < to; y++)
            for (var x = 0; x < to; x++)
                Buffer.BlockCopy(texels, ((top + y / scale) * side + left + x / scale) * 4, pixels, (y * to + x) * 4, 4);
        if (edge is var (vertical, at))
            for (var i = 0; i < to; i++)
            {
                var (x, y) = vertical ? ((at - left) * scale, i) : (i, (at - top) * scale);
                if (x >= 0 && x < to && y >= 0 && y < to) new byte[] { 255, 0, 0, 255 }.CopyTo(pixels, (y * to + x) * 4);
            }
        WritePng(path, pixels, to, to);
    }

    private static void WritePng(string path, byte[] rgba, int width, int height)
    {
        using var stream = File.Create(path);
        new ImageWriter().WritePng(rgba, width, height, StbImageWriteSharp.ColorComponents.RedGreenBlueAlpha, stream);
    }

    /// <summary>The worst level difference between a 512 mask and its 2048 export, box-filtered 4 x 4 or (the break) read at one texel.</summary>
    private static (int Worst, int Over) SizeDifference(byte[] small, byte[] big, bool filtered)
    {
        var (worst, over) = (0, 0);
        for (var y = 0; y < Size; y++)
            for (var x = 0; x < Size; x++)
            {
                double want;
                if (filtered)
                {
                    var sum = 0;
                    for (var dy = 0; dy < 4; dy++)
                        for (var dx = 0; dx < 4; dx++) sum += big[((4 * y + dy) * Big + 4 * x + dx) * 4];
                    want = sum / 16.0;
                }
                else want = big[((4 * y + 1) * Big + 4 * x + 1) * 4];
                var diff = (int)Math.Ceiling(Math.Abs(small[(y * Size + x) * 4] - want));
                worst = Math.Max(worst, diff);
                if (diff > 4) over++;
            }
        return (worst, over);
    }

    /// <summary>
    /// The size check on phosphor-trace's drawn masks (T-376's rule as the person ruled it: the trace and graticule, 2048 box-filtered
    /// 4 x 4 within 4 levels of 512; base colour and glow are held only to their PNGs), the pair of frames for a person, and the halo.
    /// </summary>
    private async Task TraceAsync(ScenarioDriver driver, PatinaChecks checks, Done d, StringBuilder breaks)
    {
        var small = Path.Combine(driver.RunFolder, "drawing-phosphor-trace-masks-512");
        var big = Path.Combine(driver.RunFolder, "drawing-phosphor-trace-masks-2048");
        await ExportAsync(checks, small, Size, "trace", "graticule");
        await ExportAsync(checks, big, Big, "trace", "graticule", "base_colour");
        var masks = new Dictionary<string, (byte[] Small, byte[] Big)>();
        foreach (var mask in new[] { "trace", "graticule" })
        {
            var m = masks[mask] = (DecodeAt(Path.Combine(small, mask + ".png"), Size), DecodeAt(Path.Combine(big, mask + ".png"), Big));
            var (worst, over) = SizeDifference(m.Small, m.Big, filtered: true);
            Measured(d.Name, $"size check {mask}: worst levels, texels over 4", $"{worst}, {over}");
            checks.Check(over == 0, $"drawing: phosphor-trace {mask}: {over} texel(s) at 512 differ from 2048 box-filtered 4 x 4 by more than 4 levels (worst {worst})");
        }
        // The break: 2048 read unfiltered, one texel of each 4 x 4.
        var probe = new PatinaChecks(driver);
        foreach (var (mask, m) in masks)
        {
            var (worst, over) = SizeDifference(m.Small, m.Big, filtered: false);
            probe.Check(over == 0, $"drawing: phosphor-trace {mask} unfiltered: {over} texel(s) differ by more than 4 levels (worst {worst})");
        }
        Logged(breaks, "2048 export compared unfiltered", probe);
        checks.Check(probe.Failures.Count == masks.Count, "drawing: the break 2048 compared unfiltered was not caught on both masks");

        // Side by side for a person: a 128-texel square of the 512 base colour at 4 x beside the same square of the 2048.
        var big2048 = DecodeAt(Path.Combine(big, "base_colour.png"), Big);
        var pair = new byte[1024 * 512 * 4];
        const int x0 = 100, y0 = 150;
        for (var y = 0; y < 512; y++)
            for (var x = 0; x < 512; x++)
            {
                Buffer.BlockCopy(d.Files["base_colour.png"], ((y0 + y / 4) * Size + x0 + x / 4) * 4, pair, (y * 1024 + x) * 4, 4);
                Buffer.BlockCopy(big2048, ((4 * y0 + y) * Big + 4 * x0 + x) * 4, pair, (y * 1024 + 512 + x) * 4, 4);
            }
        WritePng(Path.Combine(driver.RunFolder, "drawing-phosphor-trace-512-beside-2048.png"), pair, 1024, 512);

        var (beside, dim, edge) = CheckHalo(checks, masks["trace"].Small, d.Files["glow.png"]);
        Measured(d.Name, "halo: texels beside the trace, of them not above the bare screen, glow within 16 of the edge", $"{beside}, {dim}, {edge}");

        // The breaks: the glow left out (all 0), and the trace's rect opened to the whole image through edit_graph, so the trace runs
        // to u 1 and its glow (blur wraps, so that it tiles) reaches past the image's edge.
        Caught(driver, checks, breaks, "the glow left out", p => CheckHalo(p, masks["trace"].Small, new byte[Size * Size * 4]), "glow: [1-9]\\d* of \\d+ texels beside the trace are no brighter");
        await checks.CallAsync("edit_graph", """{"operations":[{"op":"set_params","node":"trace","params":{"rect":[0,0,1,1]}}]}""");
        var open = Path.Combine(driver.RunFolder, "drawing-phosphor-trace-rect-open");
        await ExportAsync(checks, open, Size, "trace", "glow");
        var (openTrace, openGlow) = (DecodeAt(Path.Combine(open, "trace.png"), Size), DecodeAt(Path.Combine(open, "glow.png"), Size));
        Caught(driver, checks, breaks, "the trace's rect opened to the whole image", p => CheckHalo(p, openTrace, openGlow), "glow: [1-9]\\d* texel\\(s\\) within 16 of the image's edge have glow");
    }

    /// <summary>
    /// The halo: beside the trace (no trace there, the trace within 2 texels) the glow is above the bare screen's (the glow at a
    /// corner far from every mark); and within 16 texels of the image's edge there is no glow, so none wraps across it.
    /// </summary>
    private static (int Beside, int Dim, int Edge) CheckHalo(PatinaChecks checks, byte[] trace, byte[] glow)
    {
        var bare = glow[0];
        int beside = 0, dim = 0, edge = 0;
        for (var y = 0; y < Size; y++)
            for (var x = 0; x < Size; x++)
            {
                var at = (y * Size + x) * 4;
                if (x < 16 || y < 16 || x >= Size - 16 || y >= Size - 16) { if (glow[at] != 0) edge++; continue; }
                if (trace[at] != 0) continue;
                var near = false;
                for (var dy = -2; dy <= 2 && !near; dy++)
                    for (var dx = -2; dx <= 2 && !near; dx++) near = trace[((y + dy) * Size + x + dx) * 4] >= 128;
                if (!near) continue;
                beside++;
                if (glow[at] <= bare) dim++;
            }
        checks.Check(beside > 1000 && dim == 0 && bare == 0, $"drawing: phosphor-trace glow: {dim} of {beside} texels beside the trace are no brighter than the bare screen ({bare})");
        checks.Check(edge == 0, $"drawing: phosphor-trace glow: {edge} texel(s) within 16 of the image's edge have glow");
        return (beside, dim, edge);
    }

    /// <summary>
    /// ringed-planet: on the ring's back half, where it passes over the planet's disc, every texel is the planet's colour (the
    /// planet hides it), and where it passes outside the disc the ring is drawn. The break is the graph edited through edit_graph
    /// to blend the back half over the planet, exported and judged by the same check.
    /// </summary>
    private async Task RingAsync(ScenarioDriver driver, PatinaChecks checks, Done d, StringBuilder breaks)
    {
        var (hidden, shown) = RingBehind(d.Files["base_colour.png"]);
        Measured(d.Name, "back half over the disc not the planet's colour, outside the disc the planet's colour", $"{hidden}, {shown}");
        checks.Check(hidden == 0 && shown == 0, $"drawing: ringed-planet: {hidden} texel(s) of the ring's back half over the planet are not the planet's colour, {shown} outside the disc are");
        WriteCrop(Path.Combine(driver.RunFolder, "drawing-ringed-planet-behind-crop.png"), d.Files["base_colour.png"], Size, 346 - 64, 177 - 64, 128, 4);

        await checks.CallAsync("edit_graph", """{"operations":[{"op":"set_node","node":"under","type":"blend","inputs":{"a":"planet_tone","b":"back_tone","mask":"back"},"params":{"mode":"mix"}}]}""");
        var folder = Path.Combine(driver.RunFolder, "drawing-ringed-planet-back-over");
        await ExportAsync(checks, folder, Size, "base_colour");
        var over = RingBehind(DecodeAt(Path.Combine(folder, "base_colour.png"), Size));
        var probe = new PatinaChecks(driver);
        probe.Check(over.Hidden == 0, $"drawing: ringed-planet back half over the planet: {over.Hidden} texel(s) over the disc are not the planet's colour");
        Logged(breaks, "the ring's back half drawn over the planet", probe);
        checks.Check(probe.Failures.Count == 1, "drawing: the break the ring's back half over the planet was not caught");

        // The break for "outside the disc": every texel past the planet's radius painted the planet's colour, so the ring is not drawn there.
        var hiddenRing = d.Files["base_colour.png"].ToArray();
        for (var y = 0; y < Size; y++)
            for (var x = 0; x < Size; x++)
                if (Math.Sqrt((x + 0.5 - 256) * (x + 0.5 - 256) + (y + 0.5 - 256) * (y + 0.5 - 256)) > 0.22 * Size)
                    Buffer.BlockCopy(hiddenRing, (256 * Size + 256) * 4, hiddenRing, (y * Size + x) * 4, 3);
        Caught(driver, checks, breaks, "the ring not drawn outside the planet's disc", p =>
        {
            var (h, s) = RingBehind(hiddenRing);
            p.Check(h == 0 && s == 0, $"drawing: ringed-planet: {h} texel(s) of the ring's back half over the planet are not the planet's colour, {s} outside the disc are");
        }, "ringed-planet: 0 texel\\(s\\) of the ring's back half over the planet are not the planet's colour, [1-9]\\d* outside the disc are");
    }

    /// <summary>
    /// Points of the back half (start 180, sweep 180: angles from +u toward +v, tilt -15 turning the same way) every degree; those
    /// 3 texels or more inside the planet's radius 0.22 must read the planet's colour (the texel at the centre), those 3 or more
    /// outside it must not.
    /// </summary>
    private static (int Hidden, int Shown) RingBehind(byte[] texels)
    {
        var planet = texels.AsSpan((256 * Size + 256) * 4, 3).ToArray();
        var (tc, ts) = (Math.Cos(-15 * Math.PI / 180), Math.Sin(-15 * Math.PI / 180));
        int hidden = 0, shown = 0;
        for (var degree = 181; degree < 360; degree++)
        {
            var (c, s) = (Math.Cos(degree * Math.PI / 180), Math.Sin(degree * Math.PI / 180));
            var (ex, ey) = (0.42 * c, 0.12 * s);
            var (u, v) = (0.5 + ex * tc - ey * ts, 0.5 + ex * ts + ey * tc);
            var r = Math.Sqrt((u - 0.5) * (u - 0.5) + (v - 0.5) * (v - 0.5)) * Size;
            var same = texels.AsSpan(((int)(v * Size) * Size + (int)(u * Size)) * 4, 3).SequenceEqual(planet);
            if (r <= 0.22 * Size - 3 && !same) hidden++;
            if (r >= 0.22 * Size + 3 && same) shown++;
        }
        return (hidden, shown);
    }

    /// <summary>A break: <paramref name="run"/> against a probe, logged; each pattern in <paramref name="by"/> must be among its failures (none: recorded only).</summary>
    private static void Caught(ScenarioDriver driver, PatinaChecks checks, StringBuilder log, string name, Action<PatinaChecks> run, params string[] by)
    {
        var probe = new PatinaChecks(driver);
        run(probe);
        Logged(log, name, probe);
        foreach (var pattern in by)
            checks.Check(probe.Failures.Any(f => Regex.IsMatch(f, pattern)), $"drawing: the break {name} was not caught by /{pattern}/");
    }

    private static void Logged(StringBuilder log, string name, PatinaChecks probe)
    {
        log.AppendLine("== " + name);
        foreach (var failure in probe.Failures.Take(12)) log.AppendLine("  " + failure);
    }

    /// <summary>
    /// Per sample: marks moved across the image's edge (the border check), a pixel painted outside the sphere (the silhouette), and the
    /// u-mirror and half-image shift against the sheets the product drew. Each must fail the check named for it.
    /// </summary>
    private void Breaks(ScenarioDriver driver, PatinaChecks checks, List<Done> done, StringBuilder log)
    {
        void Caught(string name, Action<PatinaChecks> run, params string[] by) => DrawingStage.Caught(driver, checks, log, name, run, by);
        foreach (var d in done)
        {
            var n = Regex.Escape(d.Name);
            Caught($"marks moved across the image's edge, {d.Name}", p => CheckBorder(p, d.Name, "base_colour.png", Rolled(d.Files["base_colour.png"], Size)),
                $"{n} base_colour.png: [1-9]\\d* texel\\(s\\) of the outer 2");
            var marked = d.Sphere0.Pixels.ToArray();
            marked[0] = marked[1] = marked[2] = 255;
            var frame = new ScenarioFrame(d.Sphere0.Name, d.Sphere0.Path, d.Sphere0.Png, d.Sphere0.Width, d.Sphere0.Height, marked, null);
            Caught($"a pixel painted outside the sphere, {d.Name}", p => CheckSilhouette(p, d.Name, frame, 0), $"{n} sphere 0: 1 pixel\\(s\\) outside the silhouette");
            Caught($"u-mirror, {d.Name} sheet", p => CheckSheet(p, d, mirror: true, shift: 0), $"{n} sheet base_colour flat", $"{n} sheet base_colour tiled");
            Caught($"half-image shift, {d.Name} sheet", p => CheckSheet(p, d, mirror: false, shift: Size / 2), $"{n} sheet base_colour tiled");
            // Recorded, not required: a sample near mirror symmetry cannot fail these.
            Caught($"u-mirror, {d.Name} cube (recorded)", p => CheckCube(p, d, mirror: true, measure: false));
        }
    }
}
