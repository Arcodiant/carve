extern alias carve;
using System.Text.Json;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using StbImageSharp;
using RenderOutput = carve::Carve.Server.RenderOutput;
using RenderTool = carve::Carve.Server.RenderTool;
using static Carve.Server.Tests.CarveProcess;

namespace Carve.Server.Tests;

/// <summary>
/// T-398's sizes and <c>output</c> with no device: what render and render_glb refuse, by argument, before any engine; the
/// scale-down of a large frame worked by hand; and the answer's file, inline image and caption line. The frames themselves,
/// at 2048 and 4096, are drawn by <see cref="RenderLargeTests"/> and scenario-cube.
/// </summary>
[Trait("Tier", "unit")]
public sealed class RenderOutputTests() : TempFolderTests("carve-render-output")
{
    private const string Cube = """{"vertices":[[0,0,0],[1,0,0],[1,1,0],[0,1,0],[0,0,1],[1,0,1],[1,1,1],[0,1,1]],"faces":[[0,3,2,1],[4,5,6,7],[0,1,5,4],[3,7,6,2],[0,4,7,3],[1,2,6,5]]}""";

    private async Task<ToolHarness> StartAsync()
    {
        var carve = new ToolHarness(workingDirectory: Root);
        try
        {
            await carve.InitializeAsync();
            Assert.False(IsError(await carve.CallToolAsync("define_mesh", Cube)), "define_mesh");
            return carve;
        }
        catch
        {
            await carve.DisposeAsync();
            throw;
        }
    }

    [Theory]
    [InlineData("""{"size":300}""", "size: 300 is not a size; use 256, 512, 1024, 2048 or 4096")]
    [InlineData("""{"size":8192,"output":"big.png"}""", "size: 8192 is not a size; use 256, 512, 1024, 2048 or 4096")]
    [InlineData("""{"size":2048}""", "size: 2048 is above 1024, the largest render answers inline; give output, a .png path, to write it to a file (the answer shows each frame or tile scaled down to 1024)")]
    [InlineData("""{"size":4096,"mode":"uvs"}""", "size: 4096 is above 1024, the largest render answers inline")]
    [InlineData("""{"size":3000,"views":["front","back"],"output":"s.png"}""", "size: 3000 is not a size; use 256, 512, 1024, 2048 or 4096")]
    [InlineData("""{"size":8192,"compare":true,"lod":1,"output":"c.png"}""", "size: 8192 is not a size")]
    [InlineData("""{"size":4096,"views":["front","back"]}""", "views: size 4096 is above 2048, the largest tile of a sheet or a comparison")]
    [InlineData("""{"size":4096,"compare":true,"lod":1}""", "compare: size 4096 is above 2048")]
    [InlineData("""{"size":4096,"output":"sheet.png","views":["front","back"]}""", "views: size 4096 is above 2048, the largest tile of a sheet or a comparison; use a size of 2048 or less")]
    [InlineData("""{"size":4096,"output":"lod.png","compare":true,"lod":1}""", "compare: size 4096 is above 2048, the largest tile of a sheet or a comparison")]
    [InlineData("""{"output":"shot.jpg"}""", "output: \"shot.jpg\" ends in \".jpg\"; render writes .png files, so the path must end in .png")]
    [InlineData("""{"output":"shot"}""", "output: \"shot\" has no extension; render writes .png files")]
    [InlineData("""{"output":""}""", "output: the path is empty; give a file path ending in .png, or leave output out")]
    [InlineData("""{"output":"frames/"}""", "output: \"frames/\" names a folder; give a file path ending in .png")]
    [InlineData("""{"mode":"uvs","output":"layout.tga"}""", "output: \"layout.tga\" ends in \".tga\"")]
    public async Task Render_refuses_a_size_or_an_output_it_cannot_take_before_the_engine(string arguments, string expected)
    {
        await using var carve = await StartAsync();
        var result = await carve.CallToolAsync("render", arguments);
        Assert.True(IsError(result), TextOf(result));
        Assert.Contains(expected, TextOf(result));
        Assert.Empty(Directory.GetFiles(Root, "*", SearchOption.AllDirectories));
    }

    [Theory]
    [InlineData("""{"path":"a.glb","size":300}""", "size: 300 is not a size; use 256, 512, 1024, 2048 or 4096")]
    [InlineData("""{"path":"a.glb","size":4096}""", "size: 4096 is above 1024, the largest render answers inline; give output")]
    [InlineData("""{"path":"a.glb","output":"a.jpeg"}""", "output: \"a.jpeg\" ends in \".jpeg\"; render_glb writes .png files, so the path must end in .png")]
    public async Task Render_glb_refuses_a_size_or_an_output_it_cannot_take_before_reading_the_file(string arguments, string expected)
    {
        await using var carve = await StartAsync();
        var result = await carve.CallToolAsync("render_glb", arguments);
        Assert.True(IsError(result), TextOf(result));
        Assert.Contains(expected, TextOf(result));
        Assert.DoesNotContain("no file at", TextOf(result));
        Assert.Empty(Directory.GetFiles(Root, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task Both_tools_offer_the_five_sizes_and_output_in_their_schemas()
    {
        await using var carve = await StartAsync();
        var tools = (await carve.ListToolsAsync()).EnumerateArray().ToList();
        foreach (var name in new[] { "render", "render_glb" })
        {
            var properties = tools.Single(t => t.GetProperty("name").GetString() == name).GetProperty("inputSchema").GetProperty("properties");
            Assert.Equal([256, 512, 1024, 2048, 4096], properties.GetProperty("size").GetProperty("enum").EnumerateArray().Select(e => e.GetInt32()));
            Assert.Contains("string", properties.GetProperty("output").GetProperty("type").ToString());
        }
    }

    [Fact]
    public void A_frame_scaled_down_takes_the_rounded_mean_of_each_block()
    {
        // 4 x 2, factor 2: two blocks. Left block R 10, 20, 30, 41 (mean 25.25 -> 25); right block R 0, 1, 0, 0 (0.25 -> 0), G 255 x 3 and 0 (191.25 -> 191).
        byte[] rgba =
        [
            10, 0, 0, 255, 20, 0, 0, 255, 0, 255, 0, 255, 1, 255, 0, 255,
            30, 0, 0, 255, 41, 0, 0, 255, 0, 255, 0, 255, 0, 0, 0, 255,
        ];
        var (pixels, width, height) = RenderOutput.Shrink(rgba, 4, 2, 2);
        Assert.Equal((2, 1), (width, height));
        Assert.Equal([25, 0, 0, 255, 0, 191, 0, 255], pixels);
    }

    [Fact]
    public void A_sheet_whose_width_is_not_a_multiple_of_the_factor_takes_the_part_of_its_last_block_inside_it()
    {
        // 3 x 1, factor 2: the second block holds one pixel only, so it is that pixel.
        byte[] rgba = [100, 100, 100, 255, 200, 200, 200, 255, 7, 8, 9, 255];
        var (pixels, width, height) = RenderOutput.Shrink(rgba, 3, 1, 2);
        Assert.Equal((2, 1), (width, height));
        Assert.Equal([150, 150, 150, 255, 7, 8, 9, 255], pixels);
    }

    [Fact]
    public void At_four_times_each_pixel_is_the_mean_of_sixteen()
    {
        var rgba = new byte[8 * 8 * 4];
        for (var i = 0; i < 64; i++) rgba[i * 4] = (byte)i;
        var (pixels, width, height) = RenderOutput.Shrink(rgba, 8, 8, 4);
        Assert.Equal((2, 2), (width, height));
        // The top-left block holds x 0..3 of rows 0..3: values y * 8 + x, mean 13.5, rounded half up to 14.
        Assert.Equal([14, 18, 46, 50], new[] { pixels[0], pixels[4], pixels[8], pixels[12] });
    }

    /// <summary>A frame of a size: a gradient, so a wrong scale-down or a mirror shows.</summary>
    private static byte[] Gradient(int width, int height)
    {
        var rgba = new byte[width * height * 4];
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            var at = (y * width + x) * 4;
            (rgba[at], rgba[at + 1], rgba[at + 2], rgba[at + 3]) = ((byte)(x * 255 / (width - 1)), (byte)(y * 255 / (height - 1)), 40, 255);
        }

        return rgba;
    }

    /// <summary>The answer as a client reads it: the image's PNG bytes and the caption.</summary>
    private static (byte[] Inline, string Caption) Parts(CallToolResult result)
    {
        Assert.NotEqual(true, result.IsError);
        var json = JsonSerializer.SerializeToElement(result, McpJsonUtilities.DefaultOptions);
        var content = json.GetProperty("content");
        Assert.Equal("image/png", content[0].GetProperty("mimeType").GetString());
        return (Convert.FromBase64String(content[0].GetProperty("data").GetString()!), content[1].GetProperty("text").GetString()!);
    }

    [Fact]
    public void At_1024_or_less_the_file_holds_the_very_png_the_answer_shows()
    {
        var rgba = Gradient(512, 512);
        var target = carve::Carve.Server.ToolPaths.Resolve("render", "shots/front.png", ".png", out _, Root)!;
        var (shown, caption) = Parts(RenderOutput.Answer("render", rgba, 512, 512, 512, target, "512x512, view front, 8 vertices, 6 faces"));

        Assert.Equal(File.ReadAllBytes(target.FullPath), shown);
        Assert.Equal(RenderTool.EncodePng(rgba, 512, 512), shown);
        Assert.Equal($"512x512, view front, 8 vertices, 6 faces\nwritten 512x512: front.png to {target.FullPath}", caption);

        var (_, again) = Parts(RenderOutput.Answer("render", rgba, 512, 512, 512, target, "c"));
        Assert.Equal($"c\nwritten 512x512: front.png to {target.FullPath} (replaced)", again);
    }

    [Fact]
    public void Above_1024_the_file_is_full_size_and_the_answer_shows_it_scaled_down_to_1024()
    {
        var rgba = Gradient(2048, 2048);
        var target = carve::Carve.Server.ToolPaths.Resolve("render", "big.png", ".png", out _, Root)!;
        var (shown, caption) = Parts(RenderOutput.Answer("render", rgba, 2048, 2048, 2048, target, "2048x2048, view front, 8 vertices, 6 faces"));

        var file = ImageResult.FromMemory(File.ReadAllBytes(target.FullPath), ColorComponents.RedGreenBlueAlpha);
        Assert.Equal((2048, 2048), (file.Width, file.Height));
        Assert.Equal(rgba, file.Data);
        var inline = ImageResult.FromMemory(shown, ColorComponents.RedGreenBlueAlpha);
        Assert.Equal((1024, 1024), (inline.Width, inline.Height));
        Assert.Equal(RenderOutput.Shrink(file.Data, 2048, 2048, 2).Pixels, inline.Data);
        Assert.Equal($"2048x2048, view front, 8 vertices, 6 faces\nwritten 2048x2048: big.png to {target.FullPath}; shown here scaled down to 1024x1024", caption);
    }

    [Fact]
    public void A_sheet_of_2048_tiles_is_shown_halved()
    {
        // Two tiles at 2048 side by side with the 2-pixel gutter: 4098 x 2048, shown 2049 x 1024.
        var rgba = Gradient(4098, 2048);
        var target = carve::Carve.Server.ToolPaths.Resolve("render", "sheet.png", ".png", out _, Root)!;
        var (shown, caption) = Parts(RenderOutput.Answer("render", rgba, 4098, 2048, 2048, target, "2x1 tiles"));
        var inline = ImageResult.FromMemory(shown, ColorComponents.RedGreenBlueAlpha);
        Assert.Equal((2049, 1024), (inline.Width, inline.Height));
        Assert.EndsWith("; shown here scaled down to 2049x1024", caption);
    }

    [Fact]
    public void A_write_that_fails_is_a_tool_error_naming_the_path()
    {
        var folder = Directory.CreateDirectory(Path.Combine(Root, "taken.png")).FullName;
        var target = carve::Carve.Server.ToolPaths.Resolve("render", "taken.png", ".png", out _, Root)!;
        var result = RenderOutput.Answer("render", Gradient(256, 256), 256, 256, 256, target, "c");
        Assert.True(result.IsError);
        Assert.Equal($"render: could not write {folder}: it is a folder", Assert.IsType<TextContentBlock>(result.Content[0]).Text);
    }
}
