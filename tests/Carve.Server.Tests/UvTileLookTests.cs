using System.Text.Json;
using StbImageSharp;

namespace Carve.Server.Tests;

/// <summary>
/// T-351: a two-mesh tile through the real <c>carve</c>. Every pixel is worked here from the UVs, never read from the server: the
/// legend of one row is 26 px, the unit square with its margin fills the size - 26 px above it, centred across the frame, a mesh's
/// face is its tint, and a pixel two meshes cover is orange where (x + y) mod 8 is under 3.
/// </summary>
[Trait("Tier", "regression")]
public sealed class UvTileLookTests() : TempFolderTests("carve-uv-tile-look")
{
    private static readonly string Frames =
        Directory.CreateDirectory(Path.Combine(Paths.RepoRoot, "artifacts", "uv-tile-tests")).FullName;

    private static readonly (int R, int G, int B) Blue = (0x2E, 0x70, 0xE0), Red = (0xC2, 0x35, 0x2A), Orange = (255, 196, 89), White = (255, 255, 255);

    /// <summary>u0, v0, u1, v1 of each mesh's one quad: they overlap in 0.4..0.6 by 0.3..0.7.</summary>
    private static readonly double[] A = [0.1, 0.1, 0.6, 0.7], B = [0.4, 0.3, 0.9, 0.9];

    private static string Quad(string name) => $$"""{"name":"{{name}}","vertices":[[0,0,0],[1,0,0],[1,1,0],[0,1,0]],"faces":[[0,1,2,3]]}""";

    private static string Uvs(string mesh, double[] r) =>
        FormattableString.Invariant($$"""{"mesh":"{{mesh}}","faces":[{"face":0,"uv":[[{{r[0]}},{{r[3]}}],[{{r[2]}},{{r[3]}}],[{{r[2]}},{{r[1]}}],[{{r[0]}},{{r[1]}}]]}]}""");

    private static void Ok(JsonElement result) => Assert.False(IsError(result), IsError(result) ? TextOf(result) : "");

    private static (int R, int G, int B) Px(ImageResult image, int x, int y)
    {
        var at = (y * image.Width + x) * 4;
        return (image.Data[at], image.Data[at + 1], image.Data[at + 2]);
    }

    private static bool Near((int R, int G, int B) got, (int R, int G, int B) want, int by = 2) =>
        Math.Abs(got.R - want.R) <= by && Math.Abs(got.G - want.G) <= by && Math.Abs(got.B - want.B) <= by;

    private static ImageResult Image(JsonElement result, string keepAs)
    {
        Ok(result);
        var png = Convert.FromBase64String(result.GetProperty("content")[0].GetProperty("data").GetString()!);
        File.WriteAllBytes(Path.Combine(Frames, keepAs + ".png"), png);
        return ImageResult.FromMemory(png, ColorComponents.RedGreenBlueAlpha);
    }

    private async Task<CarveProcess> StartAsync()
    {
        var carve = new CarveProcess([], workingDirectory: Root);
        await carve.InitializeAsync();
        foreach (var (name, uvs) in new[] { ("housing", A), ("deck", B) })
        {
            Ok(await carve.CallToolAsync("define_mesh", Quad(name)));
            Ok(await carve.CallToolAsync("set_uvs", Uvs(name, uvs)));
        }

        return carve;
    }

    /// <summary>Whether a pixel centre lies in a rectangle, <paramref name="inset"/> pixels inside it (negative: outside it).</summary>
    private static bool In(double[] r, double u, double v, double inset) => u > r[0] + inset && u < r[2] - inset && v > r[1] + inset && v < r[3] - inset;

    [Theory]
    [InlineData(256)]
    [InlineData(512)]
    [InlineData(1024)]
    public async Task Each_mesh_shows_in_its_tint_and_the_overlap_hatched_at_every_size(int size)
    {
        using var carve = await StartAsync();
        var result = await carve.CallToolAsync("render", $$"""{"mode":"uvs","meshes":["housing","deck"],"size":{{size}}}""");
        var image = Image(result, $"two-{size}");
        Assert.Equal((size, size), (image.Width, image.Height));
        Assert.Equal($"{size}x{size}, uvs housing + deck, 8 vertices, 2 faces", TextOf(result, 1));

        var tile = size - 26;
        var side = 8.0 / 7 / tile;
        var (hatched, wrong) = (0, new List<string>());
        for (var y = 0; y < tile; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var (u, v) = (0.5 + (x + 0.5 - size / 2.0) * side, 0.5 + (y + 0.5 - tile / 2.0) * side);
                var line = 2 * side; // clear of the white edges
                (int, int, int)? want = null;
                if (In(A, u, v, line) && In(B, u, v, line)) want = (x + y) % 8 < 3 ? Orange : Red;
                else if (In(A, u, v, line) && !In(B, u, v, -line)) want = Blue;
                else if (In(B, u, v, line) && !In(A, u, v, -line)) want = Red;
                if (want is not { } c) continue;
                if (c == Orange) hatched++;
                if (!Near(Px(image, x, y), c)) wrong.Add($"({x}, {y}) is {Px(image, x, y)}, want {c}");
            }
        }

        Assert.True(wrong.Count == 0, $"{wrong.Count} wrong, first {string.Join("; ", wrong.Take(6))}");
        // The overlap is 0.2 x 0.4 of UV, three pixels in eight of it hatched, less the rows by its edges.
        Assert.InRange(hatched, 0.6 * 0.08 * 3 / 8 / (side * side), 0.08 * 3 / 8 / (side * side));

        // The legend, clear of the tile: its two swatches, and white ink in each name.
        foreach (var (at, chars, tint) in new[] { (4, 7, Blue), (4 + 16 + 56 + 12, 4, Red) })
        {
            for (var dy = 0; dy < 12; dy++)
            for (var dx = 0; dx < 12; dx++)
                Assert.True(Near(Px(image, at + dx, tile + 7 + dy), tint), $"swatch ({at + dx}, {tile + 7 + dy}) is {Px(image, at + dx, tile + 7 + dy)}");
            var ink = 0;
            for (var y = tile + 5; y < tile + 21; y++)
            for (var x = at + 16; x < at + 16 + 8 * chars; x++)
                if (Px(image, x, y) == White) ink++;
            Assert.True(ink > 10 * chars, $"{ink} white pixels in a name");
        }
    }

    [Fact]
    public async Task Labels_name_mesh_and_face_an_image_replaces_the_tints_and_one_mesh_is_untouched_by_a_tile()
    {
        using var carve = await StartAsync();
        var before = Image(await carve.CallToolAsync("render", """{"mode":"uvs","mesh":"deck"}"""), "one-before");
        var plain = Image(await carve.CallToolAsync("render", """{"mode":"uvs","meshes":["housing","deck"]}"""), "plain");
        var labelled = await carve.CallToolAsync("render", """{"mode":"uvs","meshes":["housing","deck"],"labels":"faces"}""");
        Assert.Equal("512x512, uvs housing + deck, labels faces, 8 vertices, 2 faces", TextOf(labelled, 1));
        var shown = Image(labelled, "labels");

        // Each label is centred on its quad and 8 px a character: "housing:0" at (0.35, 0.4), "deck:0" at (0.65, 0.6).
        foreach (var (u, v, chars) in new[] { (0.35, 0.4, 9), (0.65, 0.6, 6) })
        {
            var (cx, cy) = ((int)(256 + (u - 0.5) * 486 * 7 / 8), (int)(243 + (v - 0.5) * 486 * 7 / 8));
            int Changed(int x0) => Enumerable.Range(cy - 8, 16).Sum(y => Enumerable.Range(x0, 8).Count(x => Px(shown, x, y) != Px(plain, x, y)));
            Assert.True(Changed(cx - 4 * chars) > 60, "the label's first character");
            Assert.True(Changed(cx + 4 * chars - 8) > 60, "the label's last character");
            Assert.Equal(0, Changed(cx - 4 * chars - 12));
            Assert.Equal(0, Changed(cx + 4 * chars + 4));
        }

        File.WriteAllBytes(Path.Combine(Root, "marker.png"), TestPng.Marker);
        var result = await carve.CallToolAsync("render", """{"mode":"uvs","meshes":["housing","deck"],"image":"marker.png"}""");
        var imaged = Image(result, "image");
        Assert.Equal("512x512, uvs housing + deck, image marker.png 64 x 64, 8 vertices, 2 faces", TextOf(result, 1));
        (int X, int Y) At(double u, double v) => ((int)(256 + (u - 0.5) * 486 * 7 / 8), (int)(243 + (v - 0.5) * 486 * 7 / 8));
        var (rx, ry) = At(0.2, 0.2);
        Assert.True(Near(Px(imaged, rx, ry), (255, 0, 0)), $"the marker's red in housing is {Px(imaged, rx, ry)}");
        var (px, py) = At(0.05, 0.05);
        Assert.True(Near(Px(imaged, px, py), (128, 0, 0)), $"the marker's red outside is {Px(imaged, px, py)}");

        // A seam shows yellow, and the one-mesh frame after all of it is the one before.
        Ok(await carve.CallToolAsync("mark_edges", """{"mesh":"housing","edges":[[0,3]],"seam":true}"""));
        var seamed = Image(await carve.CallToolAsync("render", """{"mode":"uvs","meshes":["housing","deck"]}"""), "seam");
        var (sx, sy) = At(0.1, 0.5);
        Assert.Contains(Enumerable.Range(sx - 2, 5), x => Px(seamed, x, sy) is var p && p.R > 170 && p.G > 140 && p.B < 150 && p.R - p.B > 60);
        var after = Image(await carve.CallToolAsync("render", """{"mode":"uvs","mesh":"deck"}"""), "one-after");
        Assert.True(before.Data.AsSpan().SequenceEqual(after.Data), "the one-mesh frame changed");
    }

    [Fact]
    public async Task An_instance_or_an_empty_part_in_meshes_is_refused_naming_what_to_list()
    {
        using var carve = await StartAsync();
        Ok(await carve.CallToolAsync("define_mesh", Quad("a")));
        Ok(await carve.CallToolAsync("set_uvs", Uvs("a", A)));
        Ok(await carve.CallToolAsync("define_part", """{"part":"door_b","instance_of":"a"}"""));
        Ok(await carve.CallToolAsync("define_part", """{"part":"hollow"}"""));
        var text = TextOf(await carve.CallToolAsync("render", """{"mode":"uvs","meshes":["door_b","hollow"]}"""));
        Assert.Contains("meshes['door_b']: 'door_b' is an instance of 'a'; list 'a', whose layout it draws", text);
        Assert.Contains("meshes['hollow']: 'hollow' is an empty part with no geometry", text);
        Assert.DoesNotContain("edit", text);
    }

    private const string MeshGraph = """{ "version": 2, "size": 64, "seed": 1, "nodes": { "m": { "type": "mesh_curvature" }, "o": { "type": "output", "inputs": { "in": "m" }, "params": { "name": "wear" } } } }""";

    /// <summary>The refusals that need the model, which <c>render</c> reads once the engine has settled.</summary>
    [Fact]
    public async Task A_mesh_the_tile_cannot_draw_is_refused_by_name_and_so_is_an_image_that_reads_the_mesh()
    {
        using var carve = await StartAsync();
        Ok(await carve.CallToolAsync("define_mesh", Quad("bare")));
        async Task<string> Refused(string arguments)
        {
            var result = await carve.CallToolAsync("render", arguments);
            Assert.True(IsError(result));
            return TextOf(result);
        }

        var both = await Refused("""{"mode":"uvs","meshes":["housing","nope","bare"]}""");
        Assert.Contains("meshes: no mesh named 'nope'; the model's meshes are", both);
        Assert.Contains("meshes: mesh 'bare' has no UVs; give it some with set_uvs, project_uvs or unwrap", both);

        File.WriteAllText(Path.Combine(Root, "wear.texgraph"), MeshGraph);
        const string image = "\"image\":{\"graph\":\"wear.texgraph\",\"output\":\"wear\"}";
        Assert.Contains("image: with several meshes, a PNG or a graph that reads no mesh", await Refused($$"""{"mode":"uvs","meshes":["housing","deck"],{{image}}}"""));
        Ok(await carve.CallToolAsync("render", $$"""{"mode":"uvs","meshes":["housing"],{{image}}}"""));
    }

    /// <summary>M-44's three parts as <c>project_uvs</c> lays them, all over one another, and the most a legend holds: 16 long names at 256.</summary>
    [Fact]
    public async Task Three_boxes_over_one_another_and_sixteen_meshes_keep_the_legend_off_the_tile()
    {
        using var carve = new CarveProcess([], workingDirectory: Root);
        await carve.InitializeAsync();
        foreach (var (name, x, y, z) in new[] { ("housing", 0.4, 0.35, 0.35), ("deck", 0.5, 0.05, 0.3), ("door", 0.16, 0.04, 0.02) })
        {
            Ok(await carve.CallToolAsync("primitive", FormattableString.Invariant($$"""{"kind":"box","name":"{{name}}","size":[{{x}},{{y}},{{z}}]}""")));
            Ok(await carve.CallToolAsync("project_uvs", $$"""{"mesh":"{{name}}","method":"box"}"""));
        }

        foreach (var size in new[] { 256, 512 })
        {
            var image = Image(await carve.CallToolAsync("render", $$"""{"mode":"uvs","meshes":["housing","deck","door"],"size":{{size}},"labels":"{{(size == 512 ? "faces" : "none")}}"}"""), $"terminal-{size}");
            Assert.Contains(Enumerable.Range(0, size * size), i => Near(Px(image, i % size, i / size), Orange));
        }

        File.WriteAllBytes(Path.Combine(Root, "marker.png"), TestPng.Marker);
        Image(await carve.CallToolAsync("render", """{"mode":"uvs","meshes":["housing","deck","door"],"image":"marker.png"}"""), "terminal-image");

        var names = Enumerable.Range(0, 16).Select(i => $"a_long_mesh_name_{i}").ToList();
        for (var i = 0; i < 16; i++)
        {
            Ok(await carve.CallToolAsync("define_mesh", Quad(names[i])));
            Ok(await carve.CallToolAsync("set_uvs", Uvs(names[i], [i % 4 / 4.0, i / 4 / 4.0, i % 4 / 4.0 + 0.2, i / 4 / 4.0 + 0.2])));
        }

        // Two to a row, the second at 4 + (16 + 12 characters + 12) px; 8 rows of 18 and 4 px above and below.
        var most = Image(await carve.CallToolAsync("render", $$"""{"mode":"uvs","size":256,"meshes":{{JsonSerializer.Serialize(names)}}}"""), "sixteen-256");
        for (var i = 0; i < 16; i++)
        {
            var (x, y) = (4 + i % 2 * 124 + 6, 256 - 152 + 4 + i / 2 * 18 + 9);
            var first = i % 8;
            Assert.True(Near(Px(most, x, y), Px(most, 4 + first % 2 * 124 + 6, 256 - 152 + 4 + first / 2 * 18 + 9)), $"swatch {i} is {Px(most, x, y)}");
        }

        Assert.True(Near(Px(most, 10, 256 - 152 + 13), Blue));
        Assert.True(Near(Px(most, 134, 256 - 152 + 13), Red));
    }
}
