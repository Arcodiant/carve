using System.Globalization;
using Patina.Graphs.Evaluation;
using Patina.Graphs.Imaging;
using Patina.Graphs.Nodes.Drawing;
using StbImageSharp;
using Xunit;

namespace Patina.Graphs.Tests;

/// <summary>
/// T-376's <c>path</c> node: its SVG path data read by hand, <c>rotation</c> against points turned by hand, the same bytes
/// at every tile size and cap, every fault, and the phosphor-trace sample: its PNGs equal to the graph, and the sample at
/// 2048 box-filtered 4 x 4 within 4 levels of the sample at 512.
/// </summary>
[Trait("Tier", "unit")]
public class PathNodeTests(ITestOutputHelper output)
{
    private static string Graph(string pathParams, int size) =>
        $$"""{ "version": 1, "size": {{size}}, "seed": 0, "nodes": { "trace": { "type": "path", "params": { {{pathParams}} } }, "o": { "type": "output", "inputs": { "in": "trace" }, "params": { "role": "occlusion" } } } }""";

    private static TextureGraph Read(string pathParams, int size)
    {
        var read = TexGraphFile.Read(Graph(pathParams, size));
        Assert.True(read.Loaded, read.Error?.ToString());
        Assert.Empty(read.Faults);
        return read.Graph!;
    }

    private static byte[] Grey(string pathParams, int size, int? tileSize = null, long? cap = null)
    {
        var rgba = OutputImage.Rgba8(new GraphEvaluator(Read(pathParams, size)), OutputRole.Occlusion, size, tileSize, cap);
        return [.. rgba.Where((_, i) => i % 4 == 0)];
    }

    private static List<string> Faults(string pathParams)
    {
        var read = TexGraphFile.Read(Graph(pathParams, 64));
        Assert.True(read.Loaded, read.Error?.ToString());
        return [.. read.Faults.Select(f => f.Message)];
    }

    private static string F(double v) => v.ToString("R", CultureInfo.InvariantCulture);

    [Theory]
    [InlineData("M 0.25 0.5 L 0.75 0.5 L 0.75 0.25")]
    [InlineData("m0.25,0.5 l0.5,0 0-0.25")]                 // relative, the first m absolute, an implicit l
    [InlineData("M0.25 0.5H0.75V0.25")]
    [InlineData("M 0.25 0.5 h 0.5 v -0.25")]
    [InlineData("M 0.25 0.5 0.75 0.5 0.75 0.25")]           // implicit L after M
    [InlineData("M.25.5L.75.5.75.25")]                      // numbers parted by their points
    public void EveryWayOfWritingTheSameLinesReadsTheSame(string d)
    {
        var mark = PathData.Parse(d, 64, out var fault);
        Assert.Null(fault);
        var line = Assert.Single(mark!);
        Assert.False(line.Closed);
        Assert.Equal([(0.25, 0.5), (0.75, 0.5), (0.75, 0.25)], line.Points);
    }

    [Fact]
    public void ZClosesTheRunAndThePenGoesBackToItsStart()
    {
        var mark = PathData.Parse("M 0.1 0.1 L 0.2 0.1 L 0.2 0.2 Z l 0.5 0 M 0.9 0.9 L 0.8 0.8", 64, out _)!;
        Assert.Equal(3, mark.Count);
        Assert.True(mark[0].Closed);
        Assert.Equal([(0.1, 0.1), (0.6, 0.1)], mark[1].Points);   // after Z the pen is at (0.1, 0.1)
        Assert.Equal([(0.9, 0.9), (0.8, 0.8)], mark[2].Points);
    }

    [Fact]
    public void Rotation90IsThePathWithItsPointsTurnedByHand()
    {
        // Clockwise as seen about the centre of rect (0.5, 0.5): (u, v) -> (0.5 - (v - 0.5), 0.5 + (u - 0.5)).
        (double U, double V)[] points = [(0.25, 0.375), (0.75, 0.375), (0.625, 0.75)];
        string D(IEnumerable<(double U, double V)> p) => "M " + string.Join(" L ", p.Select(q => $"{F(q.U)} {F(q.V)}"));
        var turned = Grey($"\"d\": \"{D(points)}\", \"width\": 0.02, \"rotation\": 90", 64);
        var byHand = Grey($"\"d\": \"{D(points.Select(p => (1 - p.V, p.U)))}\", \"width\": 0.02", 64);
        Assert.Contains(byHand, b => b > 0);
        for (var i = 0; i < byHand.Length; i++) Assert.InRange(turned[i] - byHand[i], -1, 1);
        Assert.True(byHand.Zip(turned).Count(p => p.First != p.Second) < 8, "the turn differs from the hand-turned points in more than a few texels");
    }

    [Fact]
    public void TheSameBytesAtEveryTileSizeAndCap()
    {
        const string p = "\"d\": \"M 0.1 0.2 L 0.9 0.3 L 0.5 0.9 Z M 0.3 0.4 h 0.2 v 0.2 h -0.2 z\", \"fill\": \"both\", \"width\": 0.01, \"rotation\": 17, \"rect\": [0.05, 0.1, 0.95, 0.8]";
        var whole = Grey(p, 256, tileSize: 256);
        Assert.Contains(whole, b => b > 0 && b < 255);
        foreach (var side in new[] { 16, 64, 128 })
            foreach (var cap in new[] { 0L, GraphEvaluator.DefaultCacheBytes })
                Assert.Equal(whole, Grey(p, 256, side, cap));
    }

    [Theory]
    [InlineData("\"d\": \"M 0 0 L 1 1 X 0 0\"", "command 3 'X' is not a path command here (M L H V Z C S Q T A, either case)")]
    [InlineData("\"d\": \"M 0 0 L 1 1 x\"", "command 3 'x' is not a path command here")]
    [InlineData("\"d\": \"M 0 0 L 1\"", "command 2 'L' has 1 number, but takes one or more pairs of numbers")]
    [InlineData("\"d\": \"M 0 0 H\"", "command 2 'H' has 0 numbers, but takes one or more numbers")]
    [InlineData("\"d\": \"M 0 0 L 1 1 Z 0.5\"", "command 3 'Z' has 1 number, but takes no numbers")]
    [InlineData("\"d\": \"L 0 0 L 1 1\"", "command 1 'L' must be M or m")]
    [InlineData("\"d\": \"0 0 L 1 1\"", "must start with a command (M), not '0'")]
    [InlineData("\"d\": \"M 0 0 L 1 # 1\"", "'#' at character 11 is not a number or a command")]
    [InlineData("\"d\": \"M 0 0 L 1e999 1\"", "command 2 'L' has a number that is not finite")]
    [InlineData("\"d\": \"\"", "parameter 'd' is \"\", but must be text, not empty")]
    [InlineData("\"width\": 0.01", "parameter 'd': is missing")]
    [InlineData("\"d\": \"M 0 0 L 1 1\", \"rect\": [0.5, 0, 0.5, 1]", "parameter 'rect': is [0.5, 0, 0.5, 1], but must be [u0, v0, u1, v1] with u0 < u1 and v0 < v1")]
    [InlineData("\"d\": \"M 0 0 L 1 1\", \"rect\": [0, 0.6, 1, 0.2]", "with u0 < u1 and v0 < v1")]
    [InlineData("\"d\": \"M 0 0 L 1 1\", \"rect\": [0, 0, 1]", "parameter 'rect' is [0, 0, 1], but must be a list of 4 numbers")]
    [InlineData("\"d\": \"M 0 0 L 1 1\", \"rect\": [0, 0, 1, 1.5]", "each from 0 to 1")]
    [InlineData("\"d\": \"M 0 0 L 1 1\", \"width\": 0.3", "parameter 'width' is 0.3, but must be a number from 0 to 0.25")]
    [InlineData("\"d\": \"M 0 0 L 1 1\", \"fill\": \"solid\"", "one of stroke, fill, both")]
    [InlineData("\"d\": \"M 0 0 L 1 1\", \"rotation\": 400", "a number from -360 to 360")]
    public void EveryFaultNamesTheNodeAndWhatIsWrong(string pathParams, string expected)
    {
        var fault = Assert.Single(Faults(pathParams));
        Assert.Contains("node 'trace'", fault);
        Assert.Contains(expected, fault);
    }

    [Fact]
    public void ADPastTheCapIsAFault()
    {
        var d = "M 0 0" + string.Concat(Enumerable.Repeat(" L 0.5 0.5", PathData.MostCharacters / 10));
        Assert.True(d.Length > PathData.MostCharacters);
        Assert.Contains($"is {d.Length} characters long; the most is {PathData.MostCharacters}", Assert.Single(Faults($"\"d\": \"{d}\"")));
        var longest = "M 0 0" + string.Concat(Enumerable.Repeat(" L 0.5 0.5", (PathData.MostCharacters - 5) / 10));
        Assert.Empty(Faults($"\"d\": \"{longest}\""));
    }

    private static string SampleFile { get; } = Path.Combine(Samples.Folder, "phosphor-trace.texgraph");

    private static TextureGraph Sample()
    {
        var read = TexGraphFile.ReadFile(SampleFile);
        Assert.True(read.Loaded, read.Error?.ToString());
        Assert.Empty(read.Faults);
        return read.Graph!;
    }

    /// <summary>The sample with its two path nodes also given as named outputs, so the size check can read the masks.</summary>
    private static TextureGraph SampleWithMaskOutputs()
    {
        var text = File.ReadAllText(SampleFile).Replace("\"nodes\": {",
            "\"nodes\": { \"trace_out\": { \"type\": \"output\", \"inputs\": { \"in\": \"trace\" }, \"params\": { \"name\": \"trace\" } }, " +
            "\"graticule_out\": { \"type\": \"output\", \"inputs\": { \"in\": \"graticule\" }, \"params\": { \"name\": \"graticule\" } },");
        var read = TexGraphFile.Read(text);
        Assert.True(read.Loaded, read.Error?.ToString());
        Assert.Empty(read.Faults);
        return read.Graph!;
    }

    [Theory]
    [InlineData("base_colour")]
    [InlineData("glow")]
    public void ThePhosphorTracePngsEqualTheGraph(string name)
    {
        var g = Sample();
        Assert.Equal(512, g.Size);
        var png = ImageResult.FromMemory(File.ReadAllBytes(Path.Combine(Samples.Folder, "phosphor-trace", name + ".png")), ColorComponents.RedGreenBlueAlpha);
        Assert.Equal((512, 512), (png.Width, png.Height));
        Assert.True(OutputImage.Rgba8(new GraphEvaluator(g), name, 512).AsSpan().SequenceEqual(png.Data),
            $"phosphor-trace/{name}.png differs from the graph; run tools/Patina.SampleGraphs");
    }

    [Fact]
    public void TheTraceIsClippedAtTheScreensRightEdgeAndNothingWraps()
    {
        var rgba = OutputImage.Rgba8(new GraphEvaluator(Sample()), "glow", 512);
        // The waveform runs past u = 0.92 and is clipped there; the halo blurs it 0.01 further at most, so the image's
        // left and right edge columns are dark, and the halo's last lit column lies within the blur of the clip.
        for (var y = 0; y < 512; y++)
        {
            Assert.Equal(0, rgba[(y * 512) * 4]);
            Assert.Equal(0, rgba[(y * 512 + 511) * 4]);
        }
        var lastLit = Enumerable.Range(0, 512).Last(x => Enumerable.Range(0, 512).Any(y => rgba[(y * 512 + x) * 4] > 0));
        Assert.InRange(lastLit, (int)(0.92 * 512), (int)(0.92 * 512) + 16);
    }

    /// <summary>
    /// The export rule's figure (RV-68): the sample at 2048, box-filtered 4 x 4, lies within 4 levels of the sample at
    /// 512 in every texel. Held, by the person's rulings (2026-12-22), on the drawn masks themselves (the trace and
    /// graticule paths): base_colour and glow are held only to their PNGs, base_colour because its trace is added to its
    /// halo then clamped, glow because blur at a 5-texel radius is up to 4.75 levels off across sizes (blur's own, left
    /// as it is here).
    /// </summary>
    [Theory]
    [InlineData("trace")]
    [InlineData("graticule")]
    public void At2048BoxFilteredItAgreesWith512WithinFourLevels(string name)
    {
        var evaluator = new GraphEvaluator(SampleWithMaskOutputs());
        var small = OutputImage.Rgba8(evaluator, name, 512);
        var large = OutputImage.Rgba8(evaluator, name, 2048);
        var worst = new List<(int Diff, int X, int Y, int C)>();
        for (var y = 0; y < 512; y++)
            for (var x = 0; x < 512; x++)
                for (var c = 0; c < 3; c++)
                {
                    var sum = 0;
                    for (var dy = 0; dy < 4; dy++)
                        for (var dx = 0; dx < 4; dx++) sum += large[((y * 4 + dy) * 2048 + x * 4 + dx) * 4 + c];
                    var diff = Math.Abs(sum / 16.0 - small[(y * 512 + x) * 4 + c]);
                    worst.Add(((int)Math.Ceiling(diff - 1e-9), x, y, c));
                }
        var top = worst.OrderByDescending(w => w.Diff).Take(12).ToList();
        // A texel whose 4 x 4 block straddles an edge of the screen rect, where the clip is a hard step at each size.
        bool AtClip((int Diff, int X, int Y, int C) w) =>
            Straddles(w.X, 0.08) || Straddles(w.X, 0.92) || Straddles(w.Y, 0.12) || Straddles(w.Y, 0.88);
        static bool Straddles(int t, double edge) => Math.Abs(t + 0.5 - edge * 512) < 1;
        var over = worst.Where(w => w.Diff > 4).ToList();
        output.WriteLine($"over 4 levels: {over.Count(AtClip)} at the clip's edges, {over.Count(w => !AtClip(w))} elsewhere");
        output.WriteLine(string.Join("\n", over.Where(w => !AtClip(w)).OrderByDescending(w => w.Diff).Take(12)
            .Select(w => $"  elsewhere {w.Diff} levels at ({w.X}, {w.Y}) channel {w.C}: 512 gives {small[(w.Y * 512 + w.X) * 4 + w.C]}")));
        output.WriteLine(string.Join("\n", top.Select(w => $"{w.Diff} levels at ({w.X}, {w.Y}) channel {w.C}")));
        output.WriteLine($"over 4 levels: {worst.Count(w => w.Diff > 4)} of {worst.Count}");
        Assert.True(top[0].Diff <= 4, $"{name}: {worst.Count(w => w.Diff > 4)} channels over 4 levels, the worst {top[0].Diff} at ({top[0].X}, {top[0].Y})");
    }
}
