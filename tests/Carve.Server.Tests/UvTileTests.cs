using System.Numerics;
using Empyrean;

namespace Carve.Server.Tests;

/// <summary>T-351: <c>render</c> <c>mode: "uvs"</c> with <c>meshes</c>, off the engine: each refusal that needs no model, the hatch's pixels, the window and the legend.</summary>
[Trait("Tier", "unit")]
public sealed class UvTileTests() : FileToolTests("carve-uv-tile")
{
    private static string Quad(string name) => $$"""{"name":"{{name}}","vertices":[[0,0,0],[1,0,0],[1,1,0],[0,1,0]],"faces":[[0,1,2,3]]}""";

    private static string Uvs(string mesh) => $$"""{"mesh":"{{mesh}}","faces":[{"face":0,"uv":[[0,1],[1,1],[1,0],[0,0]]}]}""";

    [Theory]
    [InlineData("""{"mode":"uvs","meshes":["a","b","a"]}""", "meshes: 'a' is listed 2 times; list each mesh once")]
    [InlineData("""{"mode":"uvs","meshes":["a",""]}""", "meshes[1]: a mesh name must not be empty")]
    [InlineData("""{"mode":"uvs","meshes":["a",3]}""", "meshes[1]: expected a string")]
    [InlineData("""{"mode":"uvs","meshes":[]}""", "meshes: 1 to 16 mesh names, got 0")]
    [InlineData("""{"mode":"uvs","meshes":["1","2","3","4","5","6","7","8","9","10","11","12","13","14","15","16","17"]}""", "meshes: 1 to 16 mesh names, got 17")]
    [InlineData("""{"mode":"uvs","meshes":"a"}""", "meshes: expected a list of mesh names")]
    [InlineData("""{"mode":"uvs","meshes":["a"],"mesh":"a"}""", "meshes: not with mesh")]
    [InlineData("""{"mode":"uvs","meshes":["a","b"],"highlight":{"faces":[0]}}""", "highlight: not with meshes")]
    [InlineData("""{"mode":"uvs","meshes":[],"mesh":"a","highlight":{"faces":[0]}}""", "meshes: 1 to 16 mesh names, got 0")]
    [InlineData("""{"mode":"uvs","meshes":[],"mesh":"a","highlight":{"faces":[0]}}""", "meshes: not with mesh")]
    [InlineData("""{"mode":"uvs","meshes":[],"mesh":"a","highlight":{"faces":[0]}}""", "highlight: not with meshes")]
    [InlineData("""{"meshes":["a"]}""", "meshes: not with mode 'shaded'")]
    [InlineData("""{"mode":"wireframe","meshes":["a"]}""", "meshes: not with mode 'wireframe'")]
    [InlineData("""{"mode":"normals","meshes":["a"]}""", "meshes: not with mode 'normals'")]
    [InlineData("""{"mode":"checker","meshes":["a"]}""", "meshes: not with mode 'checker'")]
    public async Task Each_wrong_use_of_meshes_is_refused_by_name(string arguments, string expected)
    {
        var (carve, _) = await StartAsync(mesh: null);
        using var _ = carve;
        foreach (var name in new[] { "a", "b" }) Ok(await carve.CallToolAsync("define_mesh", Quad(name)));
        foreach (var name in new[] { "a", "b" }) Ok(await carve.CallToolAsync("set_uvs", Uvs(name)));
        var result = await carve.CallToolAsync("render", arguments);
        Assert.True(IsError(result));
        Assert.Contains(expected, TextOf(result));
    }

    [Fact]
    public async Task An_instance_or_an_empty_part_in_meshes_is_refused_naming_what_to_list()
    {
        var (carve, _) = await StartProcessAsync(mesh: null);
        using var _ = carve;
        Ok(await carve.CallToolAsync("define_mesh", Quad("a")));
        Ok(await carve.CallToolAsync("set_uvs", Uvs("a")));
        Ok(await carve.CallToolAsync("define_part", """{"part":"door_b","instance_of":"a"}"""));
        Ok(await carve.CallToolAsync("define_part", """{"part":"hollow"}"""));
        var text = TextOf(await carve.CallToolAsync("render", """{"mode":"uvs","meshes":["door_b","hollow"]}"""));
        Assert.Contains("meshes['door_b']: 'door_b' is an instance of 'a'; list 'a', whose layout it draws", text);
        Assert.Contains("meshes['hollow']: 'hollow' is an empty part with no geometry", text);
        Assert.DoesNotContain("edit", text);
    }

    [Fact]
    public async Task Image_and_meshes_outside_uvs_are_both_listed()
    {
        var (carve, _) = await StartAsync(mesh: null);
        using var _ = carve;
        var text = TextOf(await carve.CallToolAsync("render", """{"mode":"checker","meshes":["a"],"image":"x.png"}"""));
        Assert.Contains("2 problem(s)", text);
        Assert.Contains("image: not with mode 'checker'", text);
        Assert.Contains("meshes: not with mode 'checker'", text);
    }

    /// <summary>An axis-aligned rectangle in pixels, as two triangles.</summary>
    private static List<(Vector2, Vector2, Vector2)> Rect(float x0, float y0, float x1, float y1) =>
        [(new(x0, y0), new(x1, y0), new(x1, y1)), (new(x0, y0), new(x1, y1), new(x0, y1))];

    private static HashSet<(int X, int Y)> Hatched(params List<(Vector2, Vector2, Vector2)>[] meshes) =>
        UvTile.Hatched(meshes, 64).SelectMany(r => Enumerable.Range(r.From, r.To - r.From).Select(x => (x, r.Y))).ToHashSet();

    [Fact]
    public void The_hatch_is_the_diagonal_lines_of_the_pixels_two_meshes_cover()
    {
        // The overlap is 16..40 by 8..32: 24 x 24 pixels, three full periods, so exactly 3 in 8 of them.
        var got = Hatched(Rect(0, 0, 40, 32), Rect(16, 8, 64, 64));
        var want = from x in Enumerable.Range(16, 24) from y in Enumerable.Range(8, 24) where (x + y) % 8 < 3 select (x, y);
        Assert.Equal(24 * 24 * 3 / 8, got.Count);
        Assert.True(got.SetEquals(want));
    }

    [Fact]
    public void Meshes_that_meet_along_an_edge_and_overlap_within_one_mesh_are_not_hatched()
    {
        // The shared edge runs through pixel centres, so a pixel counted for both sides would show here.
        Assert.Empty(Hatched(Rect(0, 0, 20.5f, 64), Rect(20.5f, 0, 64, 64)));
        Assert.Empty(Hatched([(new(0, 0), new(64, 0), new(64, 64))], [(new(0, 0), new(64, 64), new(0, 64))]));
        Assert.Empty(Hatched([.. Rect(0, 0, 40, 40), .. Rect(10, 10, 50, 50)]));
    }

    private static UvTile Tile(int size, params string[] names) => new(names.Select((n, i) => (n, new ElementWindow(4 * i, i, 1))).ToList(), size);

    [Fact]
    public void A_tile_is_compared_by_value()
    {
        Assert.Equal(Tile(512, "a", "b"), Tile(512, "a", "b"));
        Assert.NotEqual(Tile(512, "a", "b"), Tile(256, "a", "b"));
        Assert.NotEqual(Tile(512, "a", "b"), Tile(512, "b", "a"));
    }

    [Fact]
    public void The_legend_wraps_and_cuts_long_names_and_the_window_stays_above_it()
    {
        var one = Tile(256, "housing", "deck", "door");
        Assert.Equal([("housing", 4, 0), ("deck", 88, 0), ("door", 148, 0)], UvLegend.Entries(one));
        Assert.Equal(26, UvLegend.Height(one));
        // 256: at most 12 characters, two to a row.
        Assert.Equal([("a_ver.._name", 4, 0), ("twelve_chars", 128, 0), ("c", 4, 1)], UvLegend.Entries(Tile(256, "a_very_long_name", "twelve_chars", "c")));

        // The most there can be: 16 long names at the smallest size, 8 rows, and the tile still there above them.
        var most = Tile(256, [.. Enumerable.Range(0, 16).Select(i => new string('w', 30) + i)]);
        Assert.Equal(8 * 18 + 8, UvLegend.Height(most));
        Assert.All(UvLegend.Entries(most), e => Assert.True(e.X + 16 + 8 * e.Text.Length <= 256));
        foreach (var tile in new[] { one, most })
        {
            var h = 256 - UvLegend.Height(tile);
            var window = UvWindow.Unit.Above(256 - h, 256);
            Assert.Equal(h / 16f, window.Pixel(Vector2.Zero, 256).Y, 1e-3f);
            Assert.Equal(h * 15 / 16f, window.Pixel(Vector2.One, 256).Y, 1e-3f);
            Assert.Equal(256, window.Pixel(Vector2.Zero, 256).X + window.Pixel(Vector2.One, 256).X, 1e-3f);
        }
    }

    [Fact]
    public void The_corner_labels_stay_above_the_legend()
    {
        var tile = Tile(256, "a", "b");
        var strip = UvLegend.Height(tile);
        var labels = LabelLayout.UvLabels(UvWindow.Unit.Above(strip, 256), 256, [], t => new Vector2(8 * t.Length, 16), strip);
        Assert.Equal(4, labels.Count);
        Assert.All(labels, l => Assert.True(l.Backing.Y + l.Backing.Height <= 256 - strip));
    }

    [Fact]
    public void The_ninth_mesh_takes_the_first_tint_again()
    {
        Assert.Equal(8, UvTile.Tints.Distinct().Count());
        Assert.Equal(UvTile.Tint(0), UvTile.Tint(8));
    }
}
