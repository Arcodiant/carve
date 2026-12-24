using System.Security.Cryptography;
using Patina.Graphs.Evaluation;
using Patina.Graphs.Imaging;
using Patina.Graphs.Nodes;
using Xunit;

namespace Patina.Graphs.Tests;

/// <summary>
/// The <c>atlas</c> node (T-400): cells and dilated padding worked by hand, the mip bleed claim (and a padding of 0 failing
/// it), tiling, sizes, the file round trip, every fault and note, <see cref="GraphValidator.AtlasFeeding"/>, and the keycap
/// samples: the legend's measured text size and the canary.
/// </summary>
[Trait("Tier", "unit")]
public sealed class AtlasNodeTests : IDisposable
{
    /// <summary>
    /// SHA-256 of <c>keycaps</c>' base_colour at 2048 as RGBA8, row-major. Pinned at T-400 (2026-12-23, StbTrueTypeSharp 1.26.12, .NET 10).
    /// </summary>
    public const string CanaryHash = "fea2797bc4b9f7f31ec1fac4bde5c1bbfcba6f2bd44472d98e1817ac742c66cd";

    private static readonly string Samples = Path.Combine(PlexFont.RepoRoot, "samples", "graphs");

    private readonly string _dir = Directory.CreateTempSubdirectory("patina-atlas-").FullName;

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch (IOException) { }
    }

    /// <summary>A flat colour, <c>tint</c>, as base_colour, and a flat grey, <c>grey</c>'s level, as roughness.</summary>
    private const string Flat = """
        {
          "version": 2,
          "size": 64,
          "seed": 0,
          "parameters": {
            "tint": { "value": "#808080", "drives": ["c.colour"] },
            "grey": { "value": 0.5, "drives": ["g.out_low"] }
          },
          "nodes": {
            "c": { "type": "colour", "params": { "colour": "#808080" } },
            "base": { "type": "output", "inputs": { "in": "c" }, "params": { "role": "base_colour" } },
            "r": { "type": "gradient", "params": { "axis": "u" } },
            "g": { "type": "levels", "inputs": { "in": "r" }, "params": { "out_low": 0.5, "out_high": 1 } },
            "rough": { "type": "output", "inputs": { "in": "g" }, "params": { "role": "roughness" } }
          }
        }
        """;

    private static readonly string[] Tints = ["#ff0000", "#00ff00", "#0000ff", "#ffff00", "#00ffff", "#ff00ff", "#ffffff"];

    private static string Entries(int count) => "[" + string.Join(", ", Enumerable.Range(0, count).Select(i =>
        $$"""{ "name": "e{{i}}", "parameters": { "tint": "{{Tints[i % Tints.Length]}}" } }""")) + "]";

    private TexGraphReadResult Read(string atlasParams, string wiring = """ "out": { "type": "output", "inputs": { "in": "keys.base_colour" } }, "rough": { "type": "output", "inputs": { "in": "keys.roughness" }, "params": { "role": "roughness" } } """, int size = 256)
    {
        File.WriteAllText(Path.Combine(_dir, "flat.texgraph"), Flat);
        var text = $$"""
            { "version": 2, "size": {{size}}, "seed": 0, "nodes": {
              "keys": { "type": "atlas", "params": { "graph": "flat.texgraph", {{atlasParams}} } },
              {{wiring}}
            } }
            """;
        return TexGraphFile.Read(text, folder: _dir);
    }

    private TextureGraph Graph(string atlasParams, int size = 256)
    {
        var read = Read(atlasParams, size: size);
        Assert.True(read.Loaded, read.Error?.ToString());
        Assert.Empty(read.Faults);
        return read.Graph!;
    }

    private static byte[] Rgba(TextureGraph graph, int size, string output = "base_colour", int? tileSize = null) =>
        OutputImage.Rgba8(new GraphEvaluator(graph), output, size, tileSize);

    private static (byte, byte, byte) Tint(int i)
    {
        ParamSpec.TryParseColour(Tints[i % Tints.Length], out var c);
        return c;
    }

    [Fact]
    public void Each_cell_holds_its_entry_its_padding_is_dilated_and_the_rest_is_0()
    {
        // size 256, cell 32, padding 8: stride 48, 5 across; 7 entries, so row 1 holds two.
        var rgba = Rgba(Graph(""" "entries": %E, "cell": 32, "padding": 8 """.Replace("%E", Entries(7))), 256);
        for (var y = 0; y < 256; y++)
            for (var x = 0; x < 256; x++)
            {
                int bx = x / 48, by = y / 48, k = by * 5 + bx;
                var inBlock = bx < 5 && by < 5 && k < 7;
                var want = inBlock ? Tint(k) : ((byte)0, (byte)0, (byte)0);
                var i = (y * 256 + x) * 4;
                Assert.True((rgba[i], rgba[i + 1], rgba[i + 2]) == want, $"texel ({x}, {y})");
            }
    }

    [Fact]
    public void Padding_copies_the_nearest_edge_texel_of_its_own_cell()
    {
        // The nested gradient runs left to right, so a cell's columns differ: the left padding repeats column 0, the
        // right padding the last column, and the corners the corner texels; rows are all alike.
        var graph = Graph(""" "entries": %E, "cell": 32, "padding": 8 """.Replace("%E", Entries(2)));
        var grey = Rgba(graph, 256, "roughness");
        byte At(int x, int y) => grey[(y * 256 + x) * 4 + 1]; // roughness is G
        for (var y = 0; y < 48; y++)
        {
            for (var x = 0; x < 8; x++) Assert.Equal(At(8, Math.Clamp(y, 8, 39)), At(x, y));
            for (var x = 40; x < 48; x++) Assert.Equal(At(39, Math.Clamp(y, 8, 39)), At(x, y));
            for (var x = 8; x < 40; x++) Assert.Equal(At(x, 20), At(x, y));
        }
        Assert.NotEqual(At(8, 20), At(39, 20));
    }

    /// <summary>
    /// The mip claim's check at one level: every texel a bilinear lookup inside a cell's rectangle reads at level
    /// <paramref name="level"/> (its footprint meets the cell grown by half a texel of that level) holds exactly the
    /// cell's colour. The image is box-filtered 2 x 2 a level, as the engine's linear blit makes mips.
    /// </summary>
    private static bool Clean(byte[] rgba, int size, AtlasLayout layout, int level)
    {
        var image = new double[size * size * 3];
        for (var i = 0; i < size * size; i++)
            for (var c = 0; c < 3; c++) image[i * 3 + c] = rgba[i * 4 + c];
        var side = size;
        for (var l = 0; l < level; l++)
        {
            var half = side / 2;
            var next = new double[half * half * 3];
            for (var y = 0; y < half; y++)
                for (var x = 0; x < half; x++)
                    for (var c = 0; c < 3; c++)
                        next[(y * half + x) * 3 + c] = (image[((2 * y) * side + 2 * x) * 3 + c] + image[((2 * y) * side + 2 * x + 1) * 3 + c]
                            + image[((2 * y + 1) * side + 2 * x) * 3 + c] + image[((2 * y + 1) * side + 2 * x + 1) * 3 + c]) / 4;
            image = next;
            side = half;
        }
        var f = 1 << level;
        for (var k = 0; k < layout.Entries.Count; k++)
        {
            var cell = layout.Entries[k].Cell;
            var want = Tint(k);
            // Level texels whose footprint [x f, (x + 1) f) meets the cell grown by f / 2 on each side.
            int x0 = Math.Max(0, (cell.X - f / 2) / f), x1 = Math.Min(side - 1, (cell.X + cell.Width + f / 2 - 1) / f);
            int y0 = Math.Max(0, (cell.Y - f / 2) / f), y1 = Math.Min(side - 1, (cell.Y + cell.Height + f / 2 - 1) / f);
            for (var y = y0; y <= y1; y++)
                for (var x = x0; x <= x1; x++)
                {
                    var i = (y * side + x) * 3;
                    if (image[i] != want.Item1 || image[i + 1] != want.Item2 || image[i + 2] != want.Item3) return false;
                }
        }
        return true;
    }

    [Fact]
    public void Mips_1_to_3_are_clean_with_padding_8_and_padding_0_fails_at_level_1()
    {
        // The keycaps' own layout: 2048, cells of 128 with padding 8, a stride of 144.
        const int size = 2048;
        var graph = Graph(""" "entries": %E, "cell": 128, "padding": 8, "size": 2048 """.Replace("%E", Entries(20)), size);
        var layout = AtlasLayout.Create(size, 128, 8, [.. Enumerable.Range(0, 20).Select(i => $"e{i}")]).Layout!;
        var rgba = Rgba(graph, size);
        for (var level = 1; level <= 3; level++) Assert.True(Clean(rgba, size, layout, level), $"level {level}");
        // Level 4 is not claimed: a 16-texel footprint reaches 8 past the cell, past the padding, so neighbours may meet
        // (on this layout they happen not to, as 144 is a multiple of 16, but a layout of another stride bleeds).

        var bare = Graph(""" "entries": %E, "cell": 128, "padding": 0, "size": 2048 """.Replace("%E", Entries(20)), size);
        var bareLayout = AtlasLayout.Create(size, 128, 0, [.. Enumerable.Range(0, 20).Select(i => $"e{i}")]).Layout!;
        Assert.False(Clean(Rgba(bare, size), size, bareLayout, 1));
    }

    [Fact]
    public void The_bytes_do_not_depend_on_the_tile_size()
    {
        var graph = Graph(""" "entries": %E, "cell": 32, "padding": 4 """.Replace("%E", Entries(9)));
        Assert.Equal(Rgba(graph, 256), Rgba(graph, 256, tileSize: 32));
        Assert.Equal(Rgba(graph, 256, "roughness"), Rgba(graph, 256, "roughness", tileSize: 64));
    }

    [Fact]
    public void Sizes_scale_the_layout_and_a_fractional_padding_is_a_fault()
    {
        var graph = Graph(""" "entries": %E, "cell": 32, "padding": 8 """.Replace("%E", Entries(3)));
        // At 128 a cell is 16, evaluated at 32 and box-filtered down; flat, so still exact.
        var small = Rgba(graph, 128);
        Assert.Equal(Tint(1), (small[(12 * 128 + 24 + 12) * 4], small[(12 * 128 + 24 + 12) * 4 + 1], small[(12 * 128 + 24 + 12) * 4 + 2]));
        var wide = Graph(""" "entries": %E, "cell": 128, "padding": 8, "size": 2048 """.Replace("%E", Entries(3)));
        var e = Assert.Throws<GraphFaultException>(() => Rgba(wide, 128)); // padding 8 of 2048 is half a texel at 128
        Assert.Contains("is not a whole number of texels", e.Faults.Single().Message);
    }

    [Fact]
    public void Entries_round_trip_through_the_file()
    {
        var graph = Graph(""" "entries": [{ "name": "A", "parameters": { "tint": "#102030" } }, { "name": "B" }], "cell": 32 """);
        var again = TexGraphFile.Read(TexGraphFile.Write(graph), folder: _dir);
        Assert.Empty(again.Faults);
        Assert.Equal(TexGraphFile.Write(graph), TexGraphFile.Write(again.Graph!));
        Assert.Equal(graph.Nodes["keys"].Params["entries"], again.Graph!.Nodes["keys"].Params["entries"]);
        Assert.Equal(2, TexGraphFormat.Current.VersionOf(graph));
    }

    [Theory]
    [InlineData(""" "entries": [{ "name": "A", "parameters": { "hue": 1 } }] """, "node 'keys' parameter 'entries': entries['A']: parameters['hue']: the graph has no such parameter; its parameters are grey, tint (flat.texgraph)")]
    [InlineData(""" "entries": [{ "name": "A", "parameters": { "grey": "#102030" } }] """, "node 'keys' parameter 'entries': entries['A']: parameters['grey']: is \"#102030\", but must be a number from 0 to 2 (flat.texgraph)")]
    [InlineData(""" "entries": [{ "name": "A" }, { "name": "A" }] """, "node 'keys': entry 'A' is named 2 times; names must be unique")]
    [InlineData(""" "entries": [{ "name": "A" }], "cell": 100 """, "node 'keys': parameter 'cell' is 100; it must be a power of two from 8 to 2048")]
    [InlineData(""" "entries": [{ "name": "A" }], "cell": 4096 """, "node 'keys' parameter 'cell' is 4096, but must be a whole number from 8 to 2048")]
    [InlineData(""" "entries": [{ "name": "A" }], "cells": 4 """, "node 'keys' parameter 'cells': atlas has no such parameter; its parameters are graph, entries, size, cell, padding")]
    [InlineData(""" "entries": 3 """, "node 'keys' parameter 'entries' is 3, but must be a list of entries [{\"name\": \"A\", \"parameters\": {...}}, ...]")]
    [InlineData(""" "cell": 8 """, "node 'keys' parameter 'entries': an atlas needs entries, [{\"name\": \"A\", \"parameters\": {...}}, ...], one cell each")]
    public void A_fault_is_named_on_the_atlas(string atlasParams, string message)
    {
        var read = Read(atlasParams);
        Assert.True(read.Loaded, read.Error?.ToString());
        Assert.True(read.Faults.Any(f => f.Message == message), string.Join("\n", read.Faults.Select(f => f.Message)));
        Assert.All(read.Faults, f => Assert.Equal("keys", f.Node));
    }

    [Fact]
    public void An_entry_that_does_not_fit_is_a_fault_naming_every_one()
    {
        var read = Read(""" "entries": %E, "cell": 32, "padding": 8 """.Replace("%E", Entries(27)));
        Assert.Contains(read.Faults, f => f.Message.StartsWith("node 'keys': entries 'e25', 'e26' do not fit", StringComparison.Ordinal));
    }

    [Fact]
    public void A_nested_graph_with_inputs_or_faults_or_a_foreign_type_is_refused()
    {
        File.WriteAllText(Path.Combine(_dir, "takes.texgraph"), """
            { "version": 2, "size": 64, "seed": 0, "nodes": {
              "in": { "type": "input", "params": { "kind": "colour", "name": "in", "default": "#000000" } },
              "out": { "type": "output", "inputs": { "in": "in" } } } }
            """);
        File.WriteAllText(Path.Combine(_dir, "broken.texgraph"), """
            { "version": 2, "size": 64, "seed": 0, "nodes": { "out": { "type": "output", "inputs": { "in": "nothing" } } } }
            """);
        string Faults(string file, NodeRegistry? registry = null) => string.Join("\n", TexGraphFile.Read($$"""
            { "version": 2, "size": 256, "seed": 0, "nodes": {
              "keys": { "type": "atlas", "params": { "graph": "{{file}}", "entries": [{ "name": "A" }], "cell": 32 } },
              "out": { "type": "output", "inputs": { "in": "keys" } } } }
            """, registry, folder: _dir).Faults.Select(f => f.Message));
        Assert.Contains("node 'keys' parameter 'graph': takes.texgraph has input nodes (in); an atlas's graph takes no inputs", Faults("takes.texgraph"));
        Assert.Contains("node 'keys' parameter 'entries': entries['A']: node 'out' input 'in': names 'nothing', which is not a node", Faults("broken.texgraph"));

        File.WriteAllText(Path.Combine(_dir, "mesh.texgraph"), """
            { "version": 2, "size": 64, "seed": 0, "nodes": { "m": { "type": "hash" }, "out": { "type": "output", "inputs": { "in": "m" } } } }
            """);
        Assert.Contains("node 'keys' parameter 'graph': mesh.texgraph has node 'm' of type hash, which is not one of patina's own types",
            Faults("mesh.texgraph", NodeRegistry.BuiltIn.With(new HashNode())));
        Assert.Contains("node 'keys' parameter 'graph': no file at", Faults("missing.texgraph"));
    }

    [Fact]
    public void A_graph_with_an_atlas_is_not_a_graph_node_and_feeds_one_atlas()
    {
        var graph = Graph(""" "entries": %E, "cell": 32 """.Replace("%E", Entries(2)));
        File.WriteAllText(Path.Combine(_dir, "keys.texgraph"), TexGraphFile.Write(graph));
        var outer = TexGraphFile.Read("""
            { "version": 2, "size": 256, "seed": 0, "nodes": {
              "k": { "type": "graph", "params": { "path": "keys.texgraph" } }, "out": { "type": "output", "inputs": { "in": "k" } } } }
            """, folder: _dir);
        Assert.Contains(outer.Faults, f => f.Message.StartsWith("node 'k' parameter 'path': keys.texgraph has an atlas node ('keys')", StringComparison.Ordinal));

        var feed = GraphValidator.AtlasFeeding(graph, "base_colour");
        Assert.Null(feed.Fault);
        Assert.Equal("keys", feed.Node);
        Assert.Equal([0.03125, 0.03125, 0.15625, 0.15625], feed.Layout!.Entries[0].Uv); // the cell exactly, inside its padding
        Assert.Equal("the graph has no normal output; it has base_colour, roughness", GraphValidator.AtlasFeeding(graph, "normal").Fault);

        var two = TexGraphFile.Read($$"""
            { "version": 2, "size": 256, "seed": 0, "nodes": {
              "a": { "type": "atlas", "params": { "graph": "flat.texgraph", "entries": {{Entries(2)}}, "cell": 32 } },
              "b": { "type": "atlas", "params": { "graph": "flat.texgraph", "entries": {{Entries(3)}}, "cell": 32 } },
              "m": { "type": "blend", "inputs": { "a": "a.base_colour", "b": "b.base_colour" } },
              "out": { "type": "output", "inputs": { "in": "m" } },
              "rough": { "type": "output", "inputs": { "in": "a.roughness" }, "params": { "role": "roughness" } },
              "plain": { "type": "colour" }, "named": { "type": "output", "inputs": { "in": "plain" }, "params": { "name": "plain" } } } }
            """, folder: _dir);
        Assert.Empty(two.Faults);
        Assert.Equal("output base_colour reads 2 atlas nodes (a, b); an output an entry points into reads one", GraphValidator.AtlasFeeding(two.Graph!, "base_colour").Fault);
        Assert.Equal("a", GraphValidator.AtlasFeeding(two.Graph!, "roughness").Node);
        Assert.Equal("output plain reads no atlas node", GraphValidator.AtlasFeeding(two.Graph!, "plain").Fault);
    }

    // ---- The keycap samples.

    private static readonly string[] Labels = File.ReadAllText(Path.Combine(Samples, "keycaps.texgraph")) is var text
        ? [.. TexGraphFile.Read(text, folder: Samples).Graph!.Nodes["keys"].Params["entries"].Entries.Select(e => e.Name)] : [];

    private static readonly Patina.Graphs.Fonts.FontFace Plex = Patina.Graphs.Fonts.FontFace.Load(PlexFont.Bytes);

    /// <summary>Whether every label sets in the legend's box at text size <paramref name="size"/> on one line, with no fault and no note.</summary>
    private static bool AllFit(TextureGraph legend, double size)
    {
        var sized = legend.WithNode("label", legend.Nodes["label"].WithParam("size", ParamValue.Of(size)));
        var box = legend.Nodes["label"].Params["box"].Numbers.ToArray();
        return Labels.All(label =>
        {
            var set = GraphParameters.WithOverrides(sized, new Dictionary<string, ParamValue> { ["label"] = ParamValue.Of(label) }).Graph!;
            // the text node breaks a line too wide for its box rather than faulting, so one line is checked on its own
            return GraphValidator.Validate(set).Count == 0 && GraphValidator.Notes(set).Count == 0
                && Patina.Graphs.Fonts.TextLayout.Lay(Plex, label, box, size).Lines.Count == 1;
        });
    }

    [Fact]
    public void The_legend_size_is_the_largest_to_0_01_that_sets_every_label()
    {
        Assert.Equal(82, Labels.Length);
        var legend = TexGraphFile.ReadFile(Path.Combine(Samples, "keycap-legend.texgraph")).Graph!;
        var size = legend.Nodes["label"].Params["size"].Number;
        var largest = Enumerable.Range(1, 100).Select(i => i / 100.0).Last(s => AllFit(legend, s));
        Assert.Equal(largest, size);
        Assert.Equal("HOM", Labels.MaxBy(l => Patina.Graphs.Fonts.TextLayout.Lay(Plex, l, [0, 0, 10, 10], 1).Lines[0].Width));
    }

    [Fact]
    public void The_keycaps_canary_holds()
    {
        var graph = TexGraphFile.ReadFile(Path.Combine(Samples, "keycaps.texgraph")).Graph!;
        var hash = Convert.ToHexStringLower(SHA256.HashData(Rgba(graph, 2048)));
        Assert.True(CanaryHash == hash, $"the canary moved: {hash}");
    }
}
