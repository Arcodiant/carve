using System.Text.Json;
using System.Text.Json.Nodes;
using Carve.Debug;
using Patina.Graphs.Imaging;
using StbImageWriteSharp;

namespace Carve.Scenario.Patina;

/// <summary>
/// T-401's stage, the <c>atlas</c> node (T-400) on the real patina from a plain launch: samples/graphs/keycaps.texgraph (2048, 82
/// entries) opened from a copy beside its nested graph and font, checked (the three problems T-400's ruling expects), seen in every
/// swatch view (the flat view judged: four named cells hold ink, their padding rings none, outside the blocks 0), exported at 2048
/// byte for byte against samples/graphs/keycaps/ and at 512 (cell 32, padding 2). The cell rectangles come from T-399's
/// <see cref="AtlasLayout"/>, not retyped. Then the refusals, each leaving the graph as it was (a size of 1024, a name used twice,
/// an export at 64), and an entry FN added at the end: every old cell's texels unchanged, the new cell at the next slot.
/// Writes atlas-flat-top-left-4x2.png and atlas-512-a-cell-x8.png beside the frames.
/// </summary>
internal sealed class AtlasStage : IPatinaStage
{
    private const int Size = 2048, Cell = 128, Padding = 8;
    private static readonly string[] Named = ["ESC", "A", "0", ">"];
    private static readonly string[] Files = ["base_colour.png", "roughness.png"];

    /// <summary>Ink is a base-colour texel this far in luma from its cell's corner (the background, which the padding repeats).</summary>
    private const double InkLuma = 60;

    public async Task RunAsync(ScenarioDriver driver, PatinaChecks checks)
    {
        var samples = Path.Combine(SwatchStage.RepoRoot(), "samples");
        var run = Path.Combine(driver.RunFolder, "atlas");
        Directory.CreateDirectory(Path.Combine(run, "graphs"));
        Directory.CreateDirectory(Path.Combine(run, "fonts"));
        foreach (var name in new[] { "keycaps", "keycap-legend" }) File.Copy(Path.Combine(samples, "graphs", name + ".texgraph"), Path.Combine(run, "graphs", name + ".texgraph"), true);
        foreach (var file in Directory.GetFiles(Path.Combine(samples, "fonts"))) File.Copy(file, Path.Combine(run, "fonts", Path.GetFileName(file)), true);
        var committed = Path.Combine(samples, "graphs", "keycaps");
        var path = Path.Combine(run, "graphs", "keycaps.texgraph");

        var entries = JsonNode.Parse(File.ReadAllText(path))!["nodes"]!["keys"]!["params"]!["entries"]!.AsArray();
        var names = entries.Select(e => e!["name"]!.GetValue<string>()).ToList();
        var layout = AtlasLayout.Create(Size, Cell, Padding, names).Layout!;
        checks.Check(names.Count == 82 && layout.Across == 14 && layout.Entries[1].Block.X == 144, $"atlas: the layout of the sample is {names.Count} entries, {layout.Across} across, not 82 and 14 with a stride of 144");

        // 1. Open and check.
        var opened = await checks.CallAsync("open", JsonSerializer.Serialize(new { path }));
        checks.Check(opened.Contains("no faults", StringComparison.Ordinal) && !opened.Contains("note:", StringComparison.Ordinal), "atlas: opening keycaps said " + opened);
        var check = await checks.CallAsync("check", "{}");
        checks.Check(Count(check, "base-colour-range") == 1 && Count(check, "does-not-tile") == 2, "atlas: check did not report exactly base-colour-range once and does-not-tile twice (T-400): " + check);

        // 2. Every swatch view; the flat one judged.
        foreach (var view in new[] { "sheet", "tiled", "sphere", "cube" })
        {
            var frame = await driver.CaptureToolAsync("swatch", "atlas-" + view, new { view });
            checks.Check(frame.Width > 0, $"atlas: the {view} view is empty");
        }
        var flat = await driver.CaptureToolAsync("swatch", "atlas-flat", new { view = "flat" });
        var exported = Path.Combine(run, "export-2048");
        var result = await checks.CallAsync("export", JsonSerializer.Serialize(new { folder = exported }));
        checks.Check(result.StartsWith($"export: wrote 2 files to {exported} at size {Size}\n", StringComparison.Ordinal), "atlas: export said " + result);
        var texels = SwatchTiling.Decode(Path.Combine(exported, Files[0]));
        checks.Check(flat.Width == Size && flat.Height == Size, $"atlas: the flat view is {flat.Width} x {flat.Height}, not {Size} square");
        if (flat.Width == Size)
        {
            SwatchStage.CheckRegion(checks, "atlas flat", flat, 0, 0, Size, Size, 0, (x, y) => texels.AsSpan((y * Size + x) * 4, 4));
            Judge(checks, "flat", flat.Pixels, Size, layout.ScaledTo(flat.Width).Layout!);
        }

        // 3. The export is the committed one, byte for byte.
        foreach (var file in Files)
            checks.Check(File.ReadAllBytes(Path.Combine(exported, file)).AsSpan().SequenceEqual(File.ReadAllBytes(Path.Combine(committed, file))), $"atlas: {file} at 2048 is not the committed keycaps bytes");
        WriteCrop(Path.Combine(driver.RunFolder, "atlas-flat-top-left-4x2.png"), texels, Size, 0, 0, 4 * 144, 2 * 144, 1);

        // 4. At 512 the layout scales.
        var at512 = layout.ScaledTo(512).Layout!;
        checks.Check(at512.Cell == 32 && at512.Padding == 2, $"atlas: the layout at 512 is cell {at512.Cell}, padding {at512.Padding}, not 32 and 2");
        var small = Path.Combine(run, "export-512");
        await checks.CallAsync("export", JsonSerializer.Serialize(new { folder = small, size = 512 }));
        var small512 = SwatchTiling.Decode(Path.Combine(small, Files[0]));
        Judge(checks, "512", small512, 512, at512);
        var a = at512.Find("A")!.Block;
        WriteCrop(Path.Combine(driver.RunFolder, "atlas-512-a-cell-x8.png"), small512, 512, a.X, a.Y, a.Width, a.Height, 8);

        // 5. Refused, nothing changed.
        var before = await checks.CallAsync("get_graph", "{}");
        await checks.CallAsync("push_snapshot", """{"label":"keycaps"}""");
        var tooSmall = await checks.CallAsync("edit_graph", """{"operations":[{"op":"set_params","node":"keys","params":{"size":1024}}]}""", refused: true);
        var fit = AtlasLayout.Create(1024, Cell, Padding, names).Faults.Select(f => f.Message).FirstOrDefault(m => m.Contains("do not fit", StringComparison.Ordinal)) ?? "";
        checks.Check(fit.Contains("2048 holds all", StringComparison.Ordinal) && fit.Contains("1024 holds 49", StringComparison.Ordinal), "atlas: T-399's fit fault changed: " + fit);
        var missing = names.Skip(49).Where(n => !tooSmall.Contains($"'{n}'", StringComparison.Ordinal)).ToList();
        checks.Check(missing.Count == 0 && tooSmall.Contains("2048 holds all", StringComparison.Ordinal), $"atlas: size 1024 was refused without naming {string.Join(", ", missing)} or saying 2048 holds them all: {tooSmall}");
        checks.Check(await checks.CallAsync("get_graph", "{}") == before, "atlas: get_graph changed after the refused size");

        var twice = JsonSerializer.Serialize(new { operations = new[] { new { op = "set_params", node = "keys", @params = new { entries = WithEntry(entries, "A") } } } });
        var duplicate = await checks.CallAsync("edit_graph", twice, refused: true);
        checks.Check(duplicate.Contains("'A' is named 2 times", StringComparison.Ordinal), "atlas: a second A was refused without the duplicate-name fault: " + duplicate);
        checks.Check(await checks.CallAsync("get_graph", "{}") == before, "atlas: get_graph changed after the refused duplicate");

        var sixtyFour = await checks.CallAsync("export", JsonSerializer.Serialize(new { folder = Path.Combine(run, "export-64"), size = 64 }), refused: true);
        var smallest = layout.ScaledTo(64).Faults.Select(f => f.Message).FirstOrDefault() ?? "";
        var phrase = smallest[smallest.IndexOf("the smallest output size allowed", StringComparison.Ordinal)..];
        checks.Check(smallest.Contains("allowed is ", StringComparison.Ordinal) && sixtyFour.Contains(phrase, StringComparison.Ordinal), $"atlas: export at 64 did not say '{phrase}': {sixtyFour}");

        // 6. An entry at the end: the old cells do not move, the new one takes the next slot.
        var withFn = JsonSerializer.Serialize(new { operations = new[] { new { op = "set_params", node = "keys", @params = new { entries = WithEntry(entries, "FN") } } } });
        var edit = await checks.CallAsync("edit_graph", withFn);
        checks.Check(edit.Contains("1 operation applied", StringComparison.Ordinal), "atlas: adding FN said " + edit);
        var more = AtlasLayout.Create(Size, Cell, Padding, [.. names, "FN"]).Layout!;
        var fnCell = more.Find("FN")!.Cell;
        checks.Check(fnCell.X == 82 % 14 * 144 + Padding && fnCell.Y == 82 / 14 * 144 + Padding, $"atlas: FN's cell is at {fnCell.X}, {fnCell.Y}, not slot 82 (column 12, row 5)");
        var grown = Path.Combine(run, "export-fn");
        await checks.CallAsync("export", JsonSerializer.Serialize(new { folder = grown }));
        var now = SwatchTiling.Decode(Path.Combine(grown, Files[0]));
        var moved = layout.Entries.Count(e => !SameBlock(texels, now, Size, e.Block));
        checks.Check(moved == 0, $"atlas: {moved} of the 82 old cells changed when FN was added");
        checks.Check(Ink(now, Size, fnCell).Count > 0, "atlas: the FN cell holds no ink");
        await checks.CallAsync("pop_snapshot", "{}");
        checks.Check(await checks.CallAsync("get_graph", "{}") == before, "atlas: pop_snapshot did not put the graph back");
    }

    private static int Count(string text, string word) => text.Split(word).Length - 1;

    /// <summary>The sample's entries and one more named <paramref name="name"/> (labelled the same), as the argument edit_graph takes.</summary>
    private static JsonArray WithEntry(JsonArray entries, string name)
    {
        var all = JsonNode.Parse(entries.ToJsonString())!.AsArray();
        all.Add(new JsonObject { ["name"] = name, ["parameters"] = new JsonObject { ["label"] = name } });
        return all;
    }

    private static bool SameBlock(byte[] one, byte[] other, int size, TexelRect block)
    {
        for (var y = block.Y; y < block.Bottom; y++)
            for (var x = block.X; x < block.Right; x++)
                if (!one.AsSpan((y * size + x) * 4, 4).SequenceEqual(other.AsSpan((y * size + x) * 4, 4))) return false;
        return true;
    }

    /// <summary>The texels of <paramref name="cell"/> that are ink: far in luma from the cell's corner texel.</summary>
    private static List<(int X, int Y)> Ink(byte[] rgba, int size, TexelRect cell)
    {
        var ink = new List<(int, int)>();
        var corner = SwatchStage.Luma(rgba.AsSpan((cell.Y * size + cell.X) * 4, 4));
        for (var y = cell.Y; y < cell.Bottom; y++)
            for (var x = cell.X; x < cell.Right; x++)
                if (Math.Abs(SwatchStage.Luma(rgba.AsSpan((y * size + x) * 4, 4)) - corner) >= InkLuma) ink.Add((x, y));
        return ink;
    }

    /// <summary>The four named cells hold ink, their padding rings none, and outside every padded block the texels are 0 (T-400's gutter).</summary>
    private static void Judge(PatinaChecks checks, string what, byte[] rgba, int size, AtlasLayout layout)
    {
        foreach (var name in Named)
        {
            var entry = layout.Find(name)!;
            checks.Check(Ink(rgba, size, entry.Cell).Count > 0, $"atlas {what}: cell {name} holds no ink inside {entry.Cell}");
            var corner = SwatchStage.Luma(rgba.AsSpan((entry.Cell.Y * size + entry.Cell.X) * 4, 4));
            var ring = 0;
            for (var y = entry.Block.Y; y < entry.Block.Bottom; y++)
                for (var x = entry.Block.X; x < entry.Block.Right; x++)
                    if ((x < entry.Cell.X || x >= entry.Cell.Right || y < entry.Cell.Y || y >= entry.Cell.Bottom)
                        && Math.Abs(SwatchStage.Luma(rgba.AsSpan((y * size + x) * 4, 4)) - corner) >= InkLuma) ring++;
            checks.Check(ring == 0, $"atlas {what}: the padding ring of {name} holds {ring} ink texel(s)");
        }
        var covered = new bool[size * size];
        foreach (var e in layout.Entries)
            for (var y = e.Block.Y; y < e.Block.Bottom; y++)
                for (var x = e.Block.X; x < e.Block.Right; x++) covered[y * size + x] = true;
        var lit = 0;
        for (var i = 0; i < covered.Length; i++)
            if (!covered[i] && (rgba[i * 4] != 0 || rgba[i * 4 + 1] != 0 || rgba[i * 4 + 2] != 0)) lit++;
        checks.Check(lit == 0, $"atlas {what}: {lit} texel(s) outside the padded blocks are not 0");
    }

    /// <summary>A crop of <paramref name="rgba"/> (a square of <paramref name="size"/>) for a person to look at, each texel <paramref name="scale"/> pixels.</summary>
    private static void WriteCrop(string path, byte[] rgba, int size, int left, int top, int width, int height, int scale)
    {
        var pixels = new byte[width * scale * height * scale * 4];
        for (var y = 0; y < height * scale; y++)
            for (var x = 0; x < width * scale; x++)
                Buffer.BlockCopy(rgba, ((top + y / scale) * size + left + x / scale) * 4, pixels, (y * width * scale + x) * 4, 4);
        using var stream = File.Create(path);
        new ImageWriter().WritePng(pixels, width * scale, height * scale, StbImageWriteSharp.ColorComponents.RedGreenBlueAlpha, stream);
    }
}
