using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Patina.Graphs.Checks;
using Patina.Graphs.Evaluation;
using Patina.Graphs.Fonts;
using Patina.Graphs.Nodes;
using Xunit;

namespace Patina.Graphs.Tests;

/// <summary>
/// The <c>text</c> node (T-388): the canary, texels worked by hand, tiling, clipping, the notes, the faults, a string
/// parameter driving it, and a table of broken copies each caught.
/// </summary>
[Trait("Tier", "unit")]
public sealed class TextNodeTests : IDisposable
{
    private static readonly string FontFolder = Path.GetDirectoryName(PlexFont.Path_)!;
    private const string Font = "IBMPlexSans-Bold.ttf";

    /// <summary>The screen sample's text parameters, with SATURN.</summary>
    private const string Saturn = """ "text": "SATURN", "size": 0.22, "box": [0.05, 0.25, 0.9, 0.5] """;

    /// <summary>
    /// SHA-256 of SATURN's mask at 256 with the screen sample's parameters, each texel's coverage x 255 rounded, row-major.
    /// Pinned at T-388 (2026-12-20, StbTrueTypeSharp 1.26.12, .NET 10).
    /// </summary>
    public const string CanaryHash = "35ac644bf812f3c5a573f9613d7419783b89f497997010abcebfb27de3269978";

    private readonly string _dir = Directory.CreateTempSubdirectory("patina-text-").FullName;

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch (IOException) { }
    }

    private static TextureGraph Graph(string parameters, int size, string? folder = null, bool font = true)
    {
        var read = TexGraphFile.Read(Json(parameters, size, font), folder: folder ?? FontFolder);
        Assert.True(read.Loaded, read.Error?.ToString());
        Assert.Empty(read.Faults);
        return read.Graph!;
    }

    private static string Json(string parameters, int size, bool font = true) =>
        $$"""{ "version": 2, "size": {{size}}, "seed": 0, "nodes": { "t": { "type": "text", "params": { {{(font ? $"\"font\": \"{Font}\", " : "")}}{{parameters}} } }, "o": { "type": "output", "inputs": { "in": "t" }, "params": { "role": "roughness" } } } }""";

    /// <summary>The text node's texels at <paramref name="size"/>, row-major.</summary>
    private static float[] Mask(TextureGraph graph, int size, NodeRegistry? registry = null, int? tileSize = null, long? cacheBytes = null)
    {
        var result = new float[size * size];
        new GraphEvaluator(graph, registry).Evaluate("roughness", size, tile =>
        {
            for (var y = tile.Rect.Y; y < tile.Rect.Bottom; y++)
                for (var x = tile.Rect.X; x < tile.Rect.Right; x++)
                    result[y * size + x] = tile.Grey(x, y);
        }, tileSize, cacheBytes);
        return result;
    }

    private static float[] Mask(string parameters, int size, NodeRegistry? registry = null) => Mask(Graph(parameters, size), size, registry);

    private static string Hash(float[] mask) =>
        Convert.ToHexStringLower(SHA256.HashData(mask.Select(v => (byte)Math.Round(v * 255)).ToArray()));

    /// <summary>The plan validation made for node t.</summary>
    private static TextPlan Plan(TextureGraph graph) => GraphValidator.Analyse(graph, NodeRegistry.BuiltIn).Nodes["t"].Parameters.TextPlan!;

    /// <summary>The ink's bounding box in texels, [x0, y0, x1, y1) .</summary>
    private static (int X0, int Y0, int X1, int Y1) Ink(float[] mask, int size)
    {
        int x0 = size, y0 = size, x1 = -1, y1 = -1;
        for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
                if (mask[y * size + x] > 0) (x0, y0, x1, y1) = (Math.Min(x0, x), Math.Min(y0, y), Math.Max(x1, x + 1), Math.Max(y1, y + 1));
        return (x0, y0, x1, y1);
    }

    /// <summary>Each drawn glyph's pixel box at <paramref name="size"/>, placed as the node places it.</summary>
    private static IEnumerable<(int X0, int Y0, int X1, int Y1)> GlyphBoxes(TextPlan plan, int size)
    {
        var scale = plan.Face.ScaleForEm((float)(plan.EmSize * size));
        foreach (var g in plan.Layout.Glyphs.Where(g => plan.LineDrawn[g.Line]))
        {
            double px = g.X * size, py = g.Y * size;
            int ix = (int)Math.Floor(px), iy = (int)Math.Floor(py);
            var (x0, y0, x1, y1) = plan.Face.GlyphBox(g.Glyph, scale, (float)(px - ix), (float)(py - iy));
            if (x1 > x0) yield return (ix + x0, iy + y0, ix + x1, iy + y1);
        }
    }

    private static NodeRegistry Broken(TextBreak brk) =>
        new(NodeRegistry.BuiltIn.Names.Where(n => n != TextNode.TypeName).Select(n => NodeRegistry.BuiltIn.Find(n)!).Append(new TextNode { Break = brk }));

    // ---- The checks the breaks run, each a test of its own below too.

    private static string CanaryOf(NodeRegistry? registry) => Hash(Mask(Saturn, 256, registry));

    /// <summary>A W wider than its box at the right of the image: true when column 0 is empty and the last column has ink.</summary>
    private static bool ClippedAtTheImageEdge(NodeRegistry? registry)
    {
        const int size = 128;
        var mask = Mask(""" "text": "W", "size": 1, "box": [0.7, 0, 0.3, 1], "align": "left" """, size, registry);
        var column0 = Enumerable.Range(0, size).All(y => mask[y * size] == 0);
        var last = Enumerable.Range(0, size).Any(y => mask[y * size + size - 1] > 0);
        return column0 && last;
    }

    /// <summary>A W in a narrower box: true when every texel whose centre is outside the box is 0, and ink reaches the box's left and right columns.</summary>
    private static bool ClippedAtTheBox(NodeRegistry? registry)
    {
        const int size = 128;
        var mask = Mask(""" "text": "W", "size": 0.5, "box": [0.4, 0.2, 0.2, 0.6] """, size, registry);
        bool Inside(int x, int y) => (x + 0.5) / size is >= 0.4 and < 0.6 && (y + 0.5) / size is >= 0.2 and < 0.8;
        var outside = Enumerable.Range(0, size * size).All(i => Inside(i % size, i / size) || mask[i] == 0);
        int left = (int)Math.Ceiling(0.4 * size - 0.5), right = (int)Math.Ceiling(0.6 * size - 0.5) - 1;
        return outside && Enumerable.Range(0, size).Any(y => mask[y * size + left] > 0) && Enumerable.Range(0, size).Any(y => mask[y * size + right] > 0);
    }

    /// <summary>Two Os overlapping by negative spacing: true when no texel passes 1.</summary>
    private static bool OverlapIsMaxed(NodeRegistry? registry) =>
        Mask(""" "text": "OO", "size": 0.5, "spacing": -0.5 """, 128, registry).All(v => v <= 1);

    [Fact]
    public void The_canary_holds_saturns_bytes()
    {
        var hash = CanaryOf(null);
        Assert.True(hash == CanaryHash,
            $"SATURN's mask hash is {hash}, pinned {CanaryHash}. A change means the rasteriser's bytes moved (an engine bump raising "
            + "StbTrueTypeSharp, or a .NET change): it goes back to the person (D-7's text canary, M-47), never re-taken silently.");
    }

    [Fact]
    public void The_middle_of_Ts_stem_is_one()
    {
        const int size = 256;
        var mask = Mask(""" "text": "T", "size": 0.6 """, size);
        var (x0, y0, x1, y1) = Ink(mask, size);
        Assert.Equal(1f, mask[(y0 + (y1 - y0) * 3 / 4) * size + (x0 + x1) / 2]);
    }

    [Fact]
    public void Between_letters_is_zero()
    {
        const int size = 256;
        var graph = Graph(""" "text": "II", "size": 0.4 """, size);
        var mask = Mask(graph, size);
        var boxes = GlyphBoxes(Plan(graph), size).ToList();
        Assert.Equal(2, boxes.Count);
        Assert.True(boxes[1].X0 - boxes[0].X1 >= 3, "the Is' boxes are apart");
        var x = (boxes[0].X1 + boxes[1].X0) / 2;
        var y = (boxes[0].Y0 + boxes[0].Y1) / 2;
        Assert.Equal(0f, mask[y * size + x]);
        Assert.Equal(1f, mask[y * size + (boxes[0].X0 + boxes[0].X1) / 2]);
    }

    [Fact]
    public void The_inks_box_is_the_layouts_glyph_boxes_within_a_texel()
    {
        const int size = 256;
        var graph = Graph(Saturn, size);
        var ink = Ink(Mask(graph, size), size);
        var boxes = GlyphBoxes(Plan(graph), size).ToList();
        var union = (boxes.Min(b => b.X0), boxes.Min(b => b.Y0), boxes.Max(b => b.X1), boxes.Max(b => b.Y1));
        Assert.InRange(Math.Abs(ink.X0 - union.Item1), 0, 1);
        Assert.InRange(Math.Abs(ink.Y0 - union.Item2), 0, 1);
        Assert.InRange(Math.Abs(ink.X1 - union.Item3), 0, 1);
        Assert.InRange(Math.Abs(ink.Y1 - union.Item4), 0, 1);
    }

    [Fact]
    public void Mean_coverage_agrees_within_two_percent_at_256_512_and_1024()
    {
        var means = new[] { 256, 512, 1024 }.Select(s => Mask(Graph(Saturn, s), s).Average(v => (double)v)).ToArray();
        foreach (var m in means) Assert.InRange(m / means[0], 0.98, 1.02);
        Assert.True(means[0] > 0.01, "SATURN has ink");
    }

    [Theory]
    [InlineData(16, null)]
    [InlineData(32, 0L)]
    [InlineData(64, null)]
    [InlineData(128, 0L)]
    public void A_texel_is_the_same_in_every_tile(int tileSize, long? cacheBytes)
    {
        const int size = 256;
        var graph = Graph(Saturn, size);
        Assert.Equal(Mask(graph, size, tileSize: size), Mask(graph, size, tileSize: tileSize, cacheBytes: cacheBytes));
    }

    [Fact]
    public void A_box_narrower_than_the_text_clips_at_its_edge() => Assert.True(ClippedAtTheBox(null));

    [Fact]
    public void Text_across_the_right_edge_leaves_column_0_empty() => Assert.True(ClippedAtTheImageEdge(null));

    [Fact]
    public void Overlapping_glyphs_take_the_larger_coverage() => Assert.True(OverlapIsMaxed(null));

    [Fact]
    public void A_missing_glyph_is_drawn_as_notdef_and_noted()
    {
        var graph = Graph(""" "text": "A中B" """, 128);
        Assert.Equal(["nodes['t'].params['text']: IBMPlexSans-Bold.ttf has no glyph for U+4E2D (at codepoint 2 of the text); it is drawn as .notdef"],
            GraphValidator.Notes(graph).Select(n => n.Message));
        Assert.Equal(("t", "text"), (GraphValidator.Notes(graph)[0].Node, GraphValidator.Notes(graph)[0].Parameter));
        Assert.True(Mask(""" "text": "中" """, 128).Sum() > 10, ".notdef has ink");
    }

    [Fact]
    public void A_nested_text_nodes_notes_come_up_all_levels_down()
    {
        // RV-194: a graph node wrapping a graph node wrapping a text node with a missing glyph.
        File.Copy(PlexFont.Path_, Path.Combine(_dir, Font));
        File.WriteAllText(Path.Combine(_dir, "inner.texgraph"), Json(""" "text": "A中" """, 64));
        static string Wrapping(string id, string path) =>
            $$"""{ "version": 2, "size": 64, "seed": 0, "nodes": { "{{id}}": { "type": "graph", "params": { "path": "{{path}}" } }, "o": { "type": "output", "inputs": { "in": "{{id}}" }, "params": { "role": "roughness" } } } }""";
        File.WriteAllText(Path.Combine(_dir, "middle.texgraph"), Wrapping("m", "inner.texgraph"));
        var outer = TexGraphFile.Read(Wrapping("g", "middle.texgraph"), folder: _dir);
        Assert.Empty(outer.Faults);

        var note = Assert.Single(GraphValidator.Notes(outer.Graph!));
        Assert.Equal(("g/m/t", "text"), (note.Node, note.Parameter));
        Assert.Equal("nodes['g/m/t'].params['text']: IBMPlexSans-Bold.ttf has no glyph for U+4E2D (at codepoint 2 of the text); it is drawn as .notdef", note.Message);
    }

    [Fact]
    public void A_glyph_wider_than_the_box_is_noted()
    {
        var graph = Graph(""" "text": "W", "size": 0.5, "box": [0.4, 0.2, 0.2, 0.6] """, 128);
        Assert.Equal(["nodes['t'].params['text']: the glyph for U+0057 'W' (at codepoint 1 of the text) is wider than the box; it is clipped"],
            GraphValidator.Notes(graph).Select(n => n.Message));
    }

    [Fact]
    public void A_graph_with_notes_evaluates_and_checks()
    {
        var graph = Graph(""" "text": "A中" """, 128);
        Assert.Empty(GraphValidator.Validate(graph));
        Assert.NotEmpty(GraphValidator.Notes(graph));
        CheckRules.Run(CheckSet.OfGraph(new GraphEvaluator(graph), 128));
    }

    [Fact]
    public void A_graph_without_text_nodes_has_no_notes() =>
        Assert.Empty(GraphValidator.Notes(TexGraphFile.ReadFile(Path.Combine(PlexFont.RepoRoot, "samples", "graphs", "bricks.texgraph")).Graph!));

    [Fact]
    public void The_font_is_among_the_files_validation_reads()
    {
        var graph = Graph(Saturn, 64);
        Assert.Equal([Path.GetFullPath(PlexFont.Path_)], GraphValidator.Files(graph));
    }

    [Fact]
    public void A_text_node_needs_version_2()
    {
        var v1 = TexGraphFile.Read(Json(Saturn, 64).Replace("\"version\": 2", "\"version\": 1"), folder: FontFolder);
        Assert.False(v1.Loaded && v1.Faults.Count == 0);
    }

    /// <summary>The byte at which the table record of <paramref name="tag"/> starts.</summary>
    private static int RecordAt(byte[] b, string tag)
    {
        for (var i = 0; ; i++)
            if (System.Text.Encoding.ASCII.GetString(b, 12 + (16 * i), 4) == tag) return 12 + (16 * i);
    }

    private IReadOnlyList<GraphFault> Faults(string parameters, bool font = true)
    {
        var read = TexGraphFile.Read(Json(parameters, 64, font), folder: _dir);
        Assert.True(read.Loaded, read.Error?.ToString());
        return read.Faults;
    }

    [Theory]
    [InlineData("none", "font", "a text node needs font")]
    [InlineData("missing", "font", "nothere.ttf")]
    [InlineData("ttc", "font", "is not a font patina reads")]
    [InlineData("png", "font", "is not a font patina reads")]
    [InlineData("symbol", "font", "no Unicode subtable")]
    [InlineData("empty", "text", "must be a text of 1 to 512 UTF-16 code units")]
    [InlineData("w0", "box", "its w is 0")]
    [InlineData("h0", "box", "its h is 0")]
    [InlineData("right", "box", "its x + w is 1.2, past the image's right edge")]
    [InlineData("bottom", "box", "its y + h is 1.1, past the image's bottom edge")]
    // The person's ruling of 2026-12-21: a line the box cannot hold refuses the graph, rather than being dropped.
    [InlineData("below", "text", "node 't' parameter 'text': 2 of 3 lines fall below the box, which cannot hold them; make the box taller, the size smaller or the text shorter, or set valign")]
    [InlineData("above", "text", "node 't' parameter 'text': 1 of 2 lines falls above the box, which cannot hold it; make the box taller, the size smaller or the text shorter, or set valign")]
    public void Each_fault_names_its_parameter(string what, string parameter, string says)
    {
        File.Copy(PlexFont.Path_, Path.Combine(_dir, Font));
        File.WriteAllBytes(Path.Combine(_dir, "coll.ttc"), [.. "ttcf"u8, 0, 1, 0, 0, 0, 0, 0, 1, 0, 0, 0, 16, 0, 0, 0, 0]);
        File.Copy(Path.Combine(PlexFont.RepoRoot, "samples", "graphs", "bricks", "normal.png"), Path.Combine(_dir, "png.ttf"));
        var symbol = PlexFont.Bytes; // RV-198: every cmap record rewritten to platform 3, encoding 0
        var cmap = (symbol[RecordAt(symbol, "cmap") + 8] << 24) | (symbol[RecordAt(symbol, "cmap") + 9] << 16) | (symbol[RecordAt(symbol, "cmap") + 10] << 8) | symbol[RecordAt(symbol, "cmap") + 11];
        for (var i = 0; i < ((symbol[cmap + 2] << 8) | symbol[cmap + 3]); i++)
            (symbol[cmap + 4 + (8 * i)], symbol[cmap + 5 + (8 * i)], symbol[cmap + 6 + (8 * i)], symbol[cmap + 7 + (8 * i)]) = (0, 3, 0, 0);
        File.WriteAllBytes(Path.Combine(_dir, "symbol.ttf"), symbol);
        var faults = what switch
        {
            "none" => Faults(""" "text": "A" """, font: false),
            "missing" => Faults(""" "text": "A", "font": "nothere.ttf" """, font: false),
            "ttc" => Faults(""" "text": "A", "font": "coll.ttc" """, font: false),
            "png" => Faults(""" "text": "A", "font": "png.ttf" """, font: false),
            "symbol" => Faults(""" "text": "A", "font": "symbol.ttf" """, font: false),
            "empty" => Faults(""" "text": "" """),
            "w0" => Faults(""" "box": [0, 0, 0, 1] """),
            "h0" => Faults(""" "box": [0, 0, 1, 0] """),
            "right" => Faults(""" "box": [0.5, 0, 0.7, 1] """),
            "below" => Faults(""" "text": "A\nB\nC", "size": 0.3, "box": [0, 0, 1, 0.4], "valign": "top" """),
            "above" => Faults(""" "text": "A\nB", "size": 0.3, "box": [0, 0.3, 1, 0.3], "valign": "bottom" """),
            _ => Faults(""" "box": [0, 0.5, 1, 0.6] """),
        };
        var fault = Assert.Single(faults);
        Assert.Equal(("t", parameter), (fault.Node, fault.Parameter));
        Assert.Contains(says, fault.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Label_B_through_WithOverrides_equals_B_written_in()
    {
        var folder = Path.Combine(PlexFont.RepoRoot, "samples", "graphs");
        var file = Path.Combine(folder, "legend.texgraph");
        var legend = TexGraphFile.ReadFile(file).Graph!;
        var overridden = GraphParameters.WithOverrides(legend, new Dictionary<string, ParamValue> { ["label"] = ParamValue.Of("B") });
        Assert.Null(overridden.Error);

        var json = JsonNode.Parse(File.ReadAllText(file))!.AsObject();
        json.Remove("parameters");
        json["nodes"]!["label"]!["params"]!["text"] = "B";
        var written = TexGraphFile.Read(json.ToJsonString(), folder: folder);
        Assert.Empty(written.Faults);

        foreach (var output in new[] { "base_colour", "roughness" })
            Assert.Equal(OutputImage.Rgba8(new GraphEvaluator(written.Graph!), output, 256), OutputImage.Rgba8(new GraphEvaluator(overridden.Graph!), output, 256));
        Assert.NotEqual(OutputImage.Rgba8(new GraphEvaluator(legend), "roughness", 256), OutputImage.Rgba8(new GraphEvaluator(written.Graph!), "roughness", 256));
    }

    [Theory]
    [InlineData("Wrap", "edge")]
    [InlineData("Add", "overlap")]
    [InlineData("NoBox", "box")]
    [InlineData("PixelLayout", "canary")]
    [InlineData("NoShift", "canary")]
    [InlineData("NoKerning", "canary")]
    public void Each_broken_copy_is_caught(string name, string check)
    {
        var brk = Enum.Parse<TextBreak>(name);
        var registry = Broken(brk);
        var holds = check switch
        {
            "edge" => ClippedAtTheImageEdge(registry),
            "overlap" => OverlapIsMaxed(registry),
            "box" => ClippedAtTheBox(registry),
            _ => CanaryOf(registry) == CanaryOf(null),
        };
        Assert.False(holds, $"{brk} passed the {check} check");
        Assert.True(check switch { "edge" => ClippedAtTheImageEdge(null), "overlap" => OverlapIsMaxed(null), "box" => ClippedAtTheBox(null), _ => true });
    }

    [Fact]
    public void The_registry_has_text_with_its_parameters()
    {
        var type = NodeRegistry.BuiltIn.Find("text")!;
        Assert.Equal(["text", "font", "size", "box", "align", "valign", "spacing"], type.Parameters.Select(p => p.Name));
        Assert.Empty(type.Inputs);
        Assert.Equal(["out"], type.Outputs);
    }
}
