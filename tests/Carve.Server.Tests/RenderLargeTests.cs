extern alias carve;
using System.Text.Json;
using StbImageSharp;
using RenderOutput = carve::Carve.Server.RenderOutput;
using static Carve.Server.Tests.CarveProcess;

namespace Carve.Server.Tests;

/// <summary>
/// T-398 through the real server: frames of 2048 and 4096 drawn by the engine and written to PNG, the inline copy the file
/// scaled down, a frame at 1024 or less written as the very PNG the answer shows, and the standing sizes drawn as before
/// once a large size's targets are let go. The frames are kept in <c>artifacts/render-large-tests</c> for a person.
/// </summary>
[Trait("Tier", "regression")]
public sealed class RenderLargeTests() : TempFolderTests("carve-render-large")
{
    private const string Cube =
        """{"vertices":[[0,0,0],[1,0,0],[1,1,0],[0,1,0],[0,0,1],[1,0,1],[1,1,1],[0,1,1]],"faces":[[0,3,2,1],[4,5,6,7],[0,1,5,4],[3,7,6,2],[0,4,7,3],[1,2,6,5]]}""";

    private static readonly string Frames =
        Directory.CreateDirectory(Path.Combine(Paths.RepoRoot, "artifacts", "render-large-tests")).FullName;

    private async Task<CarveProcess> StartAsync()
    {
        var carve = new CarveProcess([], workingDirectory: Root);
        try
        {
            await carve.InitializeAsync();
            Assert.False(IsError(await carve.CallToolAsync("define_mesh", Cube)));
            return carve;
        }
        catch
        {
            carve.Dispose();
            throw;
        }
    }

    private static byte[] Png(JsonElement result)
    {
        Assert.False(IsError(result), result.ToString());
        return Convert.FromBase64String(result.GetProperty("content")[0].GetProperty("data").GetString()!);
    }

    private static ImageResult Decode(byte[] png) => ImageResult.FromMemory(png, ColorComponents.RedGreenBlueAlpha);

    /// <summary>The share of pixels whose green differs by more than 24 levels: the same scene, drawn at two sizes, differs only along edges.</summary>
    private static double Differing(ImageResult a, ImageResult b)
    {
        Assert.Equal((a.Width, a.Height), (b.Width, b.Height));
        var differing = 0;
        for (var i = 0; i < a.Data.Length; i += 4) if (Math.Abs(a.Data[i + 1] - b.Data[i + 1]) > 24) differing++;
        return differing / (double)(a.Width * a.Height);
    }

    [Theory]
    [InlineData(2048)]
    [InlineData(4096)]
    public async Task A_large_frame_is_written_at_full_size_and_shown_scaled_down_to_1024(int size)
    {
        using var carve = await StartAsync();
        var native = Decode(Png(await carve.CallToolAsync("render", """{"size":1024}""")));
        var output = Path.Combine(Root, "shots", $"front-{size}.png");

        var result = await carve.CallToolAsync("render", $$"""{"size":{{size}},"output":{{JsonSerializer.Serialize(output)}}}""");

        var shown = Png(result);
        Assert.Equal($"{size}x{size}, view front, 8 vertices, 6 faces\nwritten {size}x{size}: front-{size}.png to {output}; shown here scaled down to 1024x1024", TextOf(result, 1));
        var file = Decode(File.ReadAllBytes(output));
        File.Copy(output, Path.Combine(Frames, $"front-{size}.png"), overwrite: true);
        File.WriteAllBytes(Path.Combine(Frames, $"front-{size}-shown.png"), shown);
        Assert.Equal((size, size), (file.Width, file.Height));
        var inline = Decode(shown);
        Assert.Equal((1024, 1024), (inline.Width, inline.Height));
        Assert.Equal(RenderOutput.Shrink(file.Data, size, size, size / 1024).Pixels, inline.Data);

        // The same camera at both sizes: the scaled-down frame is the native 1024 frame but along the cube's edges.
        var differing = Differing(inline, native);
        Assert.True(differing < 0.01, $"{differing:P2} of the pixels differ from the native 1024 frame");
    }

    [Fact]
    public async Task After_a_large_frame_the_standing_sizes_draw_as_before_with_their_labels()
    {
        using var carve = await StartAsync();
        var plain = Png(await carve.CallToolAsync("render", "{}"));
        var labelled = Png(await carve.CallToolAsync("render", """{"labels":"both","size":256}"""));

        var large = await carve.CallToolAsync("render", """{"size":2048,"labels":"faces","output":"labels-2048.png"}""");
        Assert.False(IsError(large), large.ToString());
        Assert.False(IsError(await carve.CallToolAsync("render", """{"size":2048,"output":"plain-2048.png"}""")));
        File.Copy(Path.Combine(Root, "labels-2048.png"), Path.Combine(Frames, "labels-2048.png"), overwrite: true);
        // The labels are drawn on the large frame too.
        Assert.NotEqual(Decode(File.ReadAllBytes(Path.Combine(Root, "plain-2048.png"))).Data, Decode(File.ReadAllBytes(Path.Combine(Root, "labels-2048.png"))).Data);

        Assert.Equal(plain, Png(await carve.CallToolAsync("render", "{}")));
        Assert.Equal(labelled, Png(await carve.CallToolAsync("render", """{"labels":"both","size":256}""")));
    }

    [Fact]
    public async Task At_512_the_written_file_is_the_inline_png_and_the_plain_render()
    {
        using var carve = await StartAsync();
        var plain = Png(await carve.CallToolAsync("render", """{"view":"back"}"""));

        var result = await carve.CallToolAsync("render", """{"view":"back","output":"back.png"}""");

        Assert.Equal(plain, Png(result));
        Assert.Equal(plain, File.ReadAllBytes(Path.Combine(Root, "back.png")));
        Assert.EndsWith($"\nwritten 512x512: back.png to {Path.Combine(Root, "back.png")}", TextOf(result, 1));
    }

    [Fact]
    public async Task A_sheet_of_2048_tiles_and_a_uvs_layout_at_4096_are_written_at_full_size()
    {
        using var carve = await StartAsync();
        var sheet = await carve.CallToolAsync("render", """{"views":["front","back"],"size":2048,"output":"sheet.png"}""");
        var file = Decode(File.ReadAllBytes(Path.Combine(Root, "sheet.png")));
        Assert.Equal((4098, 2048), (file.Width, file.Height));
        var shown = Decode(Png(sheet));
        Assert.Equal((2049, 1024), (shown.Width, shown.Height));

        Assert.False(IsError(await carve.CallToolAsync("project_uvs", """{"method":"box"}""")));
        var layout = await carve.CallToolAsync("render", """{"mode":"uvs","size":4096,"output":"layout.png"}""");
        Assert.Equal((1024, 1024), (Decode(Png(layout)).Width, Decode(Png(layout)).Height));
        var big = Decode(File.ReadAllBytes(Path.Combine(Root, "layout.png")));
        Assert.Equal((4096, 4096), (big.Width, big.Height));
        File.Copy(Path.Combine(Root, "layout.png"), Path.Combine(Frames, "uvs-4096.png"), overwrite: true);
    }

    [Fact]
    public async Task Render_glb_writes_a_large_frame_that_agrees_with_render_s()
    {
        using var carve = await StartAsync();
        Assert.False(IsError(await carve.CallToolAsync("export", """{"path":"cube.glb"}""")));
        var standing = Png(await carve.CallToolAsync("render_glb", """{"path":"cube.glb"}"""));

        var glb = await carve.CallToolAsync("render_glb", """{"path":"cube.glb","size":2048,"output":"glb-2048.png"}""");
        Assert.Contains("\nwritten 2048x2048: glb-2048.png to ", TextOf(glb, 1));
        var file = Decode(File.ReadAllBytes(Path.Combine(Root, "glb-2048.png")));
        Assert.Equal((2048, 2048), (file.Width, file.Height));
        Assert.Equal(RenderOutput.Shrink(file.Data, 2048, 2048, 2).Pixels, Decode(Png(glb)).Data);

        Assert.False(IsError(await carve.CallToolAsync("render", """{"size":2048,"output":"render-2048.png"}""")));
        var drawn = Decode(File.ReadAllBytes(Path.Combine(Root, "render-2048.png")));
        var differing = Differing(file, drawn);
        Assert.True(differing < 0.01, $"{differing:P2} of the pixels differ between render_glb and render at 2048");

        // Once the large size is let go, render_glb at the standing size draws as before.
        Assert.Equal(standing, Png(await carve.CallToolAsync("render_glb", """{"path":"cube.glb"}""")));
    }
}
