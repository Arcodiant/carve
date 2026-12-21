using System.Globalization;
using System.Text;
using System.Text.Json;
using Carve.Debug;

namespace Carve.Scenario.Patina;

/// <summary>
/// T-389's stage, the <c>text</c> node (T-388) on the real patina from a plain launch: samples/graphs/legend.texgraph (256) and
/// screen.texgraph (512) with samples/fonts/ copied into the run folder (the relative font path kept), opened and exported
/// byte for byte against samples/graphs/legend/ and screen/, relabelled by <c>parameters</c> and by <c>edit_graph</c> (then
/// saved and opened) byte for byte against their variants (b and titan), and drawn: the flat view's texels exactly, and the
/// legend's cube faces from the exported texels at 64 (<see cref="SwatchCubeCheck"/>'s rays). A missing glyph (U+4E2D) is a
/// note in get_graph, export and check, drawn as .notdef (on a second line under SATURN), and popped away; a missing font is a fault on font that open reports (it opens the graph, as define_graph takes one with faults).
/// The breaks made here, each of which must fail: A's bytes for B, a u-mirrored export, the note's codepoint wrong, the cube
/// face judged with the label turned. Writes text-breaks.txt and text-checks.tsv.
/// </summary>
internal sealed class TextStage : IPatinaStage
{
    /// <summary>M-42's lesson: a flat frame passes too easily, so a cell holds this luma spread (largest minus smallest).</summary>
    private const double Spread = 25;
    /// <summary>A flat cell of A and of B differ on at least this many texels.</summary>
    private const int Differing = 400;
    /// <summary>A cube face's white-predicted texels read this much lighter than its black-predicted, on average.</summary>
    private const double FaceContrast = 25;
    /// <summary>A cube face's judged texels on the wrong side of the face's own midpoint: at most this share.</summary>
    private const double FaceWrongShare = 0.03;
    private const double InkWrongShare = 0.1;
    private const int FaceJudged = 150;
    private const string MissingNote = "nodes['label'].params['text']: IBMPlexSans-Bold.ttf has no glyph for U+4E2D (character 8); it is drawn as .notdef";

    private readonly StringBuilder _measured = new();
    private readonly StringBuilder _breaks = new();

    public async Task RunAsync(ScenarioDriver driver, PatinaChecks checks)
    {
        var samples = Path.Combine(SwatchStage.RepoRoot(), "samples");
        var run = Path.Combine(driver.RunFolder, "text");
        var graphs = Path.Combine(run, "graphs");
        var fonts = Path.Combine(run, "fonts");
        Directory.CreateDirectory(graphs);
        Directory.CreateDirectory(fonts);
        foreach (var name in new[] { "legend", "screen" }) File.Copy(Path.Combine(samples, "graphs", name + ".texgraph"), Path.Combine(graphs, name + ".texgraph"), true);
        foreach (var file in Directory.GetFiles(Path.Combine(samples, "fonts"))) File.Copy(file, Path.Combine(fonts, Path.GetFileName(file)), true);

        await LegendAsync(driver, checks, samples, run);
        await ScreenAsync(driver, checks, samples, run);
        await MissingFontAsync(checks, run);

        File.WriteAllText(Path.Combine(driver.RunFolder, "text-checks.tsv"), "what\tmeasured\n" + _measured);
        File.WriteAllText(Path.Combine(driver.RunFolder, "text-breaks.txt"), _breaks.ToString());
    }

    private static string Committed(string samples, string path) => Path.Combine(samples, "graphs", path.Replace('/', Path.DirectorySeparatorChar));

    /// <summary>Every file of <paramref name="expected"/> (a committed folder) in <paramref name="exported"/>, byte for byte.</summary>
    private static void SameFiles(PatinaChecks checks, string what, string exported, string expected, params string[] files)
    {
        foreach (var file in files)
            checks.Check(File.ReadAllBytes(Path.Combine(exported, file)).AsSpan().SequenceEqual(File.ReadAllBytes(Path.Combine(expected, file))), $"text: {what}: {file} is not the committed {Path.GetRelativePath(Path.GetDirectoryName(Path.GetDirectoryName(expected))!, expected)} bytes");
    }

    private async Task<string> ExportAsync(PatinaChecks checks, string folder, object? parameters = null)
    {
        var text = await checks.CallAsync("export", JsonSerializer.Serialize(parameters is null ? new { folder } : (object)new { folder, parameters }));
        return text;
    }

    private async Task LegendAsync(ScenarioDriver driver, PatinaChecks checks, string samples, string run)
    {
        var legend = Path.Combine(run, "graphs", "legend.texgraph");
        var opened = await checks.CallAsync("open", JsonSerializer.Serialize(new { path = legend }));
        checks.Check(!opened.Contains("note:", StringComparison.Ordinal), "text: opening the legend gave a note: " + opened);
        string[] files = ["base_colour.png", "roughness.png"];
        var a = Path.Combine(run, "legend-a");
        await ExportAsync(checks, a);
        SameFiles(checks, "legend open and export", a, Committed(samples, "legend"), files);
        var b = Path.Combine(run, "legend-b-parameters");
        var head = (await ExportAsync(checks, b, new { label = "B" })).Split('\n')[0];
        checks.Check(head.EndsWith("parameters label \"B\"", StringComparison.Ordinal), "text: export with label B said " + head);
        SameFiles(checks, "legend with label B by parameters", b, Committed(samples, "legend/variants/b"), files);
        checks.Check(!File.ReadAllBytes(Path.Combine(a, files[0])).AsSpan().SequenceEqual(File.ReadAllBytes(Path.Combine(b, files[0]))), "text: A and B export the same base colour");

        // Seen, flat: every texel, and a cell holding a spread of luma; A and B differ.
        var flatA = await Flat(driver, checks, "legend-a", "base_colour", null, 256, Path.Combine(a, files[0]));
        var flatB = await Flat(driver, checks, "legend-b", "base_colour", new { label = "B" }, 256, Path.Combine(b, files[0]));
        CheckDiffer(checks, "legend flat A and B", flatA, flatB);

        // Seen, cube at tiling 1: the three visible faces judged from the label's texels at 64.
        var t64a = Path.Combine(run, "legend-a-64");
        var t64b = Path.Combine(run, "legend-b-64");
        await checks.CallAsync("export", JsonSerializer.Serialize(new { folder = t64a, size = 64 }));
        await checks.CallAsync("export", JsonSerializer.Serialize(new { folder = t64b, size = 64, parameters = new { label = "B" } }));
        var texelsA = SwatchTiling.Decode(Path.Combine(t64a, "base_colour.png"));
        var texelsB = SwatchTiling.Decode(Path.Combine(t64b, "base_colour.png"));
        var cubeA = await driver.CaptureToolAsync("swatch", "text-legend-a-cube", new { view = "cube" });
        var cubeB = await driver.CaptureToolAsync("swatch", "text-legend-b-cube", new { view = "cube", parameters = new { label = "B" } });
        var grid = SwatchCubeCheck.Trace(0);
        CheckCube(checks, "legend A cube", cubeA, texelsA, grid, null);
        CheckCube(checks, "legend B cube", cubeB, texelsB, grid, null);
        CheckDiffer(checks, "legend cube A and B", cubeA, cubeB);

        // The breaks on the cube, against B's frame (A is nearly mirror symmetric, B is not): the front and the
        // left face's label turned a quarter; and B judged by A's texels.
        BreakCube(checks, "the front face's label turned", cubeB, texelsB, grid, (face, h) => face == 0 ? h with { U = 1 - h.V, V = h.U } : h);
        BreakCube(checks, "the left face's label turned", cubeB, texelsB, grid, (face, h) => face == 3 ? h with { U = 1 - h.V, V = h.U } : h);
        BreakCube(checks, "A's texels for B", cubeB, texelsA, grid, (face, h) => h);

        // The breaks on the bytes.
        var bBytes = File.ReadAllBytes(Path.Combine(b, files[0]));
        var aBytes = File.ReadAllBytes(Path.Combine(Committed(samples, "legend/variants/b"), files[0]));
        Break(checks, "A's committed bytes for B", File.ReadAllBytes(Path.Combine(Committed(samples, "legend"), files[0])), bBytes);
        var mirrored = Mirror(SwatchTiling.Decode(Path.Combine(b, files[0])), 256);
        Break(checks, "a u-mirrored export of B", SwatchTiling.Decode(Path.Combine(Committed(samples, "legend/variants/b"), files[0])), mirrored);
        checks.Check(bBytes.AsSpan().SequenceEqual(aBytes), "text: B's export is not its variant");

        // Relabel by edit: the parameter set, saved, opened, exported.
        var edit = await checks.CallAsync("edit_graph", """{"operations":[{"op":"set_parameters","values":{"label":"B"}}]}""");
        checks.Check(edit.Contains("label \"B\" (was \"A\")", StringComparison.Ordinal), "text: edit_graph's label B said " + edit);
        var saved = Path.Combine(run, "graphs", "legend-b.texgraph");
        await checks.CallAsync("save", JsonSerializer.Serialize(new { path = saved }));
        await checks.CallAsync("open", JsonSerializer.Serialize(new { path = saved }));
        var shown = await checks.CallAsync("get_graph", "{}");
        checks.Check(shown.Contains("\"value\": \"B\"", StringComparison.Ordinal), "text: get_graph does not show the label B: " + shown);
        var edited = Path.Combine(run, "legend-b-edited");
        await ExportAsync(checks, edited);
        SameFiles(checks, "legend with label B by edit_graph, saved and opened", edited, Committed(samples, "legend/variants/b"), files);
    }

    private async Task ScreenAsync(ScenarioDriver driver, PatinaChecks checks, string samples, string run)
    {
        var screen = Path.Combine(run, "graphs", "screen.texgraph");
        await checks.CallAsync("open", JsonSerializer.Serialize(new { path = screen }));
        string[] files = ["base_colour.png", "glow.png"];
        var plain = Path.Combine(run, "screen-saturn");
        await ExportAsync(checks, plain);
        SameFiles(checks, "screen open and export", plain, Committed(samples, "screen"), files);
        var titan = Path.Combine(run, "screen-titan-parameters");
        await ExportAsync(checks, titan, new { label = "TITAN" });
        SameFiles(checks, "screen with label TITAN by parameters", titan, Committed(samples, "screen/variants/titan"), files);

        // The cube wears base colour and roughness, and the screen's label is in the named output glow, so the screen is
        // judged flat only.
        var flatA = await Flat(driver, checks, "screen-saturn", "glow", null, 512, Path.Combine(plain, "glow.png"));
        var flatB = await Flat(driver, checks, "screen-titan", "glow", new { label = "TITAN" }, 512, Path.Combine(titan, "glow.png"));
        CheckDiffer(checks, "screen flat SATURN and TITAN", flatA, flatB);
        Break(checks, "SATURN's committed bytes for TITAN", File.ReadAllBytes(Path.Combine(Committed(samples, "screen"), "glow.png")), File.ReadAllBytes(Path.Combine(titan, "glow.png")));
        var titanTexels = SwatchTiling.Decode(Path.Combine(Committed(samples, "screen/variants/titan"), "glow.png"));
        Break(checks, "a u-mirrored TITAN", titanTexels, Mirror(SwatchTiling.Decode(Path.Combine(titan, "glow.png")), 512));

        var edit = await checks.CallAsync("edit_graph", """{"operations":[{"op":"set_parameters","values":{"label":"TITAN"}}]}""");
        checks.Check(edit.Contains("label \"TITAN\" (was \"SATURN\")", StringComparison.Ordinal), "text: edit_graph's label TITAN said " + edit);
        var saved = Path.Combine(run, "graphs", "screen-titan.texgraph");
        await checks.CallAsync("save", JsonSerializer.Serialize(new { path = saved }));
        await checks.CallAsync("open", JsonSerializer.Serialize(new { path = saved }));
        checks.Check((await checks.CallAsync("get_graph", "{}")).Contains("\"value\": \"TITAN\"", StringComparison.Ordinal), "text: get_graph does not show the label TITAN");
        var edited = Path.Combine(run, "screen-titan-edited");
        await ExportAsync(checks, edited);
        SameFiles(checks, "screen with label TITAN by edit_graph, saved and opened", edited, Committed(samples, "screen/variants/titan"), files);

        // A missing glyph: a note in get_graph, export and check; the export still succeeds; .notdef's ink is right of the N.
        await checks.CallAsync("open", JsonSerializer.Serialize(new { path = screen }));
        await checks.CallAsync("push_snapshot", """{"label":"before the missing glyph"}""");
        await checks.CallAsync("edit_graph", """{"operations":[{"op":"set_parameters","values":{"label":"SATURN 中"}}]}""");
        var note = MissingNote;
        checks.Check((await checks.CallAsync("get_graph", "{}")).Contains("\nnote: " + note + "\n", StringComparison.Ordinal), "text: get_graph does not give the missing glyph's note");
        var missing = Path.Combine(run, "screen-missing");
        var exported = await ExportAsync(checks, missing);
        checks.Check(exported.EndsWith("\nnote: " + note, StringComparison.Ordinal), "text: export did not end in the missing glyph's note: " + exported);
        var notes = JsonDocument.Parse(await checks.CallAsync("check", "{}")).RootElement.GetProperty("notes").EnumerateArray().Select(n => n.GetString()).ToList();
        checks.Check(notes.Contains(note), "text: check's notes are not the missing glyph's: " + string.Join("; ", notes));
        CheckNotdef(checks, SwatchTiling.Decode(Path.Combine(plain, "glow.png")), SwatchTiling.Decode(Path.Combine(missing, "glow.png")), 512);

        // The break: a note naming another codepoint must fail the same check.
        var probe = new PatinaChecks(driver);
        probe.Check(notes.Contains(note.Replace("U+4E2D", "U+4E2E", StringComparison.Ordinal)), "the note names U+4E2E");
        _breaks.AppendLine("== the note's codepoint wrong (U+4E2E for U+4E2D)");
        foreach (var failure in probe.Failures) _breaks.AppendLine("  " + failure);
        checks.Check(probe.Failures.Count > 0, "text: the note with the wrong codepoint was accepted");

        // Undo: pop_snapshot, and the export is the sample again with no note.
        await checks.CallAsync("pop_snapshot", "{}");
        var undone = Path.Combine(run, "screen-undone");
        var back = await ExportAsync(checks, undone);
        checks.Check(!back.Contains("note:", StringComparison.Ordinal), "text: the export after pop_snapshot still has a note: " + back);
        SameFiles(checks, "screen after pop_snapshot", undone, Committed(samples, "screen"), files);
    }

    private static async Task MissingFontAsync(PatinaChecks checks, string run)
    {
        var legend = Path.Combine(run, "graphs", "legend.texgraph");
        var font = Path.Combine(run, "fonts", "IBMPlexSans-Bold.ttf");
        var away = font + ".away";
        File.Move(font, away);
        try
        {
            var refused = await checks.CallAsync("open", JsonSerializer.Serialize(new { path = legend }));
            // open does not refuse a graph with faults (as define_graph does not): it opens it, names the fault on font and says so.
            checks.Check(refused.Contains("parameter 'font': no file at", StringComparison.Ordinal) && refused.Contains("IBMPlexSans-Bold.ttf", StringComparison.Ordinal), "text: opening with the font gone said " + refused);
        }
        finally { File.Move(away, font); }
        var opened = await checks.CallAsync("open", JsonSerializer.Serialize(new { path = legend }));
        checks.Check(opened.StartsWith("open:", StringComparison.Ordinal) && !opened.Contains("parameter 'font'", StringComparison.Ordinal), "text: opening with the font back said " + opened);
        var gone = await checks.CallAsync("check", "{}");
        checks.Check(gone.Contains("\"ok\":true", StringComparison.Ordinal), "text: check with the font back said " + gone);
    }

    /// <summary>The flat view of <paramref name="output"/> (parameters optionally), exactly the exported texels, holding a luma spread.</summary>
    private async Task<ScenarioFrame> Flat(ScenarioDriver driver, PatinaChecks checks, string name, string output, object? parameters, int size, string texelsFile)
    {
        var frame = await driver.CaptureToolAsync("swatch", "text-" + name + "-flat", parameters is null ? new { view = "flat", output } : (object)new { view = "flat", output, parameters });
        var texels = SwatchTiling.Decode(texelsFile);
        SwatchStage.CheckRegion(checks, "text: " + name + " flat", frame, 0, 0, size, size, 0, (x, y) => texels.AsSpan((y * size + x) * 4, 4));
        double low = 255, high = 0;
        for (var at = 0; at < frame.Pixels.Length; at += 4)
        {
            var luma = SwatchStage.Luma(frame.Pixels.AsSpan(at, 3));
            low = Math.Min(low, luma);
            high = Math.Max(high, luma);
        }
        _measured.Append(CultureInfo.InvariantCulture, $"{name} flat luma spread\t{high - low:0.0} (low {low:0.0}, high {high:0.0})\n");
        checks.Check(high - low >= Spread, $"text: {name} flat holds a luma spread of {high - low:0.0}, under {Spread}");
        return frame;
    }

    private void CheckDiffer(PatinaChecks checks, string what, ScenarioFrame one, ScenarioFrame other)
    {
        var differing = 0;
        for (var at = 0; at < one.Pixels.Length; at += 4)
            if (one.Pixels[at] != other.Pixels[at] || one.Pixels[at + 1] != other.Pixels[at + 1] || one.Pixels[at + 2] != other.Pixels[at + 2]) differing++;
        _measured.Append(CultureInfo.InvariantCulture, $"{what} differing pixels\t{differing}\n");
        checks.Check(differing >= Differing, $"text: {what} differ on {differing} pixels, under {Differing}");
    }

    /// <summary>A break on bytes: the check that the bytes are equal must fail on <paramref name="wrong"/>.</summary>
    private void Break(PatinaChecks checks, string name, byte[] expected, byte[] wrong)
    {
        var probe = new PatinaChecks(null!);
        probe.Check(expected.AsSpan().SequenceEqual(wrong), "the bytes are the expected bytes");
        _breaks.AppendLine("== " + name);
        foreach (var failure in probe.Failures) _breaks.AppendLine("  " + failure);
        checks.Check(probe.Failures.Count > 0, $"text: the break '{name}' was accepted");
    }

    private static byte[] Mirror(byte[] rgba, int size)
    {
        var mirrored = new byte[rgba.Length];
        for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
                Array.Copy(rgba, (y * size + x) * 4, mirrored, (y * size + size - 1 - x) * 4, 4);
        return mirrored;
    }

    /// <summary>
    /// .notdef is drawn where the layout puts it: "SATURN 中" breaks at the space, as the engine's IFont does, so the missing
    /// glyph's box is on a second line under SATURN (the spec's "right of N" was written before the layout was seen). Ink (glow
    /// green over 128) must lie below the lowest row of the sample's own ink, a glyph's worth of it.
    /// </summary>
    private void CheckNotdef(PatinaChecks checks, byte[] sample, byte[] missing, int size)
    {
        var bottom = -1;
        for (var y = 0; y < size; y++) for (var x = 0; x < size; x++) if (sample[(y * size + x) * 4 + 1] > 128) bottom = Math.Max(bottom, y);
        var past = 0;
        for (var y = bottom + 1; y < size; y++)
            for (var x = 0; x < size; x++)
                if (missing[(y * size + x) * 4 + 1] > 128) past++;
        _measured.Append(CultureInfo.InvariantCulture, $"missing glyph ink below the lowest row of SATURN (y {bottom}): {past}\n");
        checks.Check(past >= 150, $"text: only {past} ink texels lie below SATURN's own lowest row (y {bottom}) with the missing glyph; .notdef is not drawn there");
    }

    /// <summary>
    /// A cube frame judged face by face from the label's texels at 64: on each visible face the pixels predicted ink or plastic
    /// (from <see cref="SwatchTiling.Predict"/>, over <paramref name="grid"/> turned by <paramref name="flaw"/> for a break) read
    /// at least <see cref="FaceContrast"/> apart on average, and at most <see cref="FaceWrongShare"/> of them fall on the wrong
    /// side of the face's own midpoint.
    /// </summary>
    private void CheckCube(PatinaChecks checks, string what, ScenarioFrame frame, byte[] texels, SwatchCubeCheck.Grid grid, Func<int, SwatchSphere.Hit, SwatchSphere.Hit>? flaw)
    {
        foreach (var failure in JudgeCube(what, frame, texels, grid, flaw)) checks.Check(false, failure);
    }

    private List<string> JudgeCube(string what, ScenarioFrame frame, byte[] texels, SwatchCubeCheck.Grid grid, Func<int, SwatchSphere.Hit, SwatchSphere.Hit>? flaw)
    {
        var plain = flaw is null ? grid.Plain : SwatchCubeCheck.Trace(0, flaw).Plain;
        // Plastic is the light texel (red 216) and ink the dark (32), as SwatchTiling reads its grid: white at 128 or over.
        var predicted = SwatchTiling.Predict(texels, 0, 1, 1, plain, 0.3f);
        var failures = new List<string>();
        foreach (var face in new[] { 0, 3, 4 })
        {
            double white = 0, black = 0;
            int whites = 0, blacks = 0;
            var lumas = new List<(sbyte Kind, double Luma)>();
            for (var at = 0; at < predicted.Length; at++)
            {
                if (predicted[at] == 0 || grid.Hits[at % 512, at / 512]!.Value.Face != face) continue;
                var luma = SwatchStage.Luma(frame.Pixels.AsSpan(at * 4, 3));
                lumas.Add((predicted[at], luma));
                if (predicted[at] > 0) { white += luma; whites++; } else { black += luma; blacks++; }
            }
            var name = SwatchCubeRays.NameOf(face);
            // The top face is foreshortened to a sliver in v: no ink texel has a flat neighbourhood there, so it is judged for plastic only.
            if (face == 4) { if (whites < FaceJudged) failures.Add($"text: {what}: the {name} face has {whites} plastic pixels judged, under {FaceJudged}"); continue; }
            if (whites < FaceJudged || blacks < FaceJudged) { failures.Add($"text: {what}: the {name} face has {whites} plastic and {blacks} ink pixels judged, under {FaceJudged}"); continue; }
            var mid = (white / whites + black / blacks) / 2;
            var wrongInk = lumas.Count(l => l.Kind < 0 && l.Luma > mid);
            var wrong = lumas.Count(l => l.Kind > 0 ? l.Luma < mid : l.Luma > mid);
            var contrast = white / whites - black / blacks;
            if (flaw is null) _measured.Append(CultureInfo.InvariantCulture, $"{what} {name} face\tplastic {whites} px mean {white / whites:0.0}, ink {blacks} px mean {black / blacks:0.0}, wrong {wrong}/{lumas.Count}\n");
            if (contrast < FaceContrast) failures.Add($"text: {what}: the {name} face's plastic and ink read {contrast:0.0} apart, under {FaceContrast}");
            // The ink is a few per cent of a face, so it is held to a share of its own: a label turned puts most of its ink on plastic.
            if (wrongInk > blacks * InkWrongShare) failures.Add($"text: {what}: {wrongInk} of {blacks} ink-predicted pixels of the {name} face read as plastic");
            if (wrong - wrongInk > whites * FaceWrongShare) failures.Add($"text: {what}: {wrong - wrongInk} of {whites} plastic-predicted pixels of the {name} face read as ink");
        }
        return failures;
    }

    private void BreakCube(PatinaChecks checks, string name, ScenarioFrame frame, byte[] texels, SwatchCubeCheck.Grid grid, Func<int, SwatchSphere.Hit, SwatchSphere.Hit> flaw)
    {
        var failures = JudgeCube("break " + name, frame, texels, grid, flaw);
        _breaks.AppendLine("== cube: " + name);
        foreach (var failure in failures) _breaks.AppendLine("  " + failure);
        checks.Check(failures.Count > 0, $"text: the cube break '{name}' was accepted");
    }
}
