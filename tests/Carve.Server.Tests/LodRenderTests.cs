using System.Text.Json;
using Carve.Core;
using Carve.Rover;
using StbImageSharp;

namespace Carve.Server.Tests;

/// <summary>
/// T-329 on the real <c>carve</c>: an LOD drawn, and the comparison's three panels and counts, on the two boxes of
/// <see cref="LodRenderArgumentTests.TwoBoxes"/>, whose pixels are worked by hand, and on the rover.
/// </summary>
[Trait("Tier", "regression")]
public sealed class LodRenderTests() : FileToolTests("carve-lod-render")
{
    private static readonly string Frames = Directory.CreateDirectory(Path.Combine(Paths.RepoRoot, "artifacts", "lod-render-tests")).FullName;

    private static readonly (int, int, int) Black = (0, 0, 0), Both = (128, 128, 128), Lost = (230, 40, 40), Gained = (40, 200, 230);

    private sealed record Frame(ImageResult Image, string Caption)
    {
        public (int, int, int) At(int x, int y)
        {
            var i = (y * Image.Width + x) * 4;
            return (Image.Data[i], Image.Data[i + 1], Image.Data[i + 2]);
        }

        /// <summary>One panel's pixels of a triptych, or the whole of a single frame.</summary>
        public List<(int, int, int)> Panel(int n)
        {
            var side = Image.Height;
            return [.. Enumerable.Range(0, side * side).Select(i => At(n * side + i % side, i / side))];
        }
    }

    private async Task<CarveProcess> OpenAsync(Model model)
    {
        File.WriteAllText(Path.Combine(Root, "lods.carve"), CarveFile.Write(model));
        var (carve, _) = await StartProcessAsync(mesh: null);
        Ok(await carve.CallToolAsync("open", """{"path":"lods.carve"}"""));
        return carve;
    }

    private static async Task<Frame> RenderAsync(CarveProcess carve, string arguments, string keepAs)
    {
        var result = await carve.CallToolAsync("render", arguments);
        if (IsError(result)) Assert.Fail(TextOf(result));
        var png = Convert.FromBase64String(result.GetProperty("content")[0].GetProperty("data").GetString()!);
        File.WriteAllBytes(Path.Combine(Frames, keepAs + ".png"), png);
        return new Frame(ImageResult.FromMemory(png, ColorComponents.RedGreenBlueAlpha), TextOf(result, 1));
    }

    /// <summary>The difference panel by hand, in pixels of 512 from its centre: Main x -215..-15, y ±80 (±120 at level 0), Side x 100..215, y ±50.</summary>
    private static (int, int, int) ByHand(int x, int y, bool wide)
    {
        bool In(int x0, int x1, int half) => x - 256 >= x0 && x - 256 < x1 && y - 256 >= -half && y - 256 < half;
        var (main, side) = (In(-215, -15, 80), In(100, 215, 50));
        return main ? Both : side ? Lost : wide && In(-215, -15, 120) ? Gained : Black;
    }

    [Fact]
    public async Task The_comparison_counts_a_dropped_box_as_lost_and_a_wider_level_as_gained_to_the_pixel()
    {
        using var carve = await OpenAsync(LodRenderArgumentTests.TwoBoxes());
        const string View = "\"view\":\"+z\",\"projection\":\"orthographic\"";
        var plain = await RenderAsync(carve, $"{{{View}}}", "boxes-live");
        var one = await RenderAsync(carve, $"{{{View},\"lod\":1,\"compare\":true}}", "boxes-lod1");
        var two = await RenderAsync(carve, $"{{{View},\"lod\":2,\"compare\":true}}", "boxes-lod2");

        // 200 x 160 + 115 x 100 = 43,500 px; Side's 11,500 lost; Main's 200 x 80 gained at level 0.
        Assert.Equal("1536x512, view +z, orthographic, lod 1 against lod 0, silhouette 11,500 of 43,500 px differ (26.44%): 11,500 lost, 0 gained; 12 triangles (budget 700)", one.Caption);
        Assert.Equal("1536x512, view +z, orthographic, lod 2 against lod 0, silhouette 27,500 of 43,500 px differ (63.22%): 11,500 lost, 16,000 gained; 12 triangles", two.Caption);
        foreach (var (frame, wide) in new[] { (one, false), (two, true) })
        {
            Assert.Equal((1536, 512), (frame.Image.Width, frame.Image.Height));
            // LOD 0 is the plain render to the pixel, on the left; the difference is on the right.
            Assert.Equal(plain.Panel(0), frame.Panel(0));
            Assert.Equal(Enumerable.Range(0, 512 * 512).Select(i => ByHand(i % 512, i / 512, wide)), frame.Panel(2));
            // The LOD, in the middle: Side is background, and Main has not moved, since LOD 0 frames both.
            var background = plain.At(2, 2);
            Assert.NotEqual(background, plain.At(256 + 150, 256));
            Assert.Equal(background, frame.At(512 + 256 + 150, 256));
            Assert.NotEqual(background, frame.At(512 + 256 - 210, 256));
            Assert.Equal(wide, frame.At(512 + 256 - 100, 256 - 100) != background);
        }
    }

    [Fact]
    public async Task An_lod_is_drawn_framed_and_captioned_as_what_it_draws()
    {
        using var carve = await OpenAsync(LodRenderArgumentTests.TwoBoxes());
        var one = await RenderAsync(carve, """{"lod":1}""", "boxes-lod1-alone");
        Assert.Equal("512x512, view front, lod 1, 8 vertices, 6 faces, 12 triangles (budget 700)", one.Caption);
        // LOD 1 is Main alone, live: the very frame a render of the part gives.
        Assert.Equal((await RenderAsync(carve, """{"part":"Main"}""", "boxes-main")).Panel(0), one.Panel(0));
        var zero = await RenderAsync(carve, """{"lod":0}""", "boxes-lod0");
        Assert.Equal("512x512, view front, lod 0, 16 vertices, 12 faces, 24 triangles", zero.Caption);
        Assert.Equal((await RenderAsync(carve, "{}", "boxes-plain")).Panel(0), zero.Panel(0));
        Assert.Equal("512x512, view front, part Main, lod 1, 8 vertices, 6 faces, 12 of 12 triangles (budget 700)", (await RenderAsync(carve, """{"lod":1,"part":"Main"}""", "boxes-main-lod1")).Caption);
        Assert.EndsWith("2x1 tiles of 256x256, wireframe, views +x, +z, lod 2, 8 vertices, 6 faces, 12 triangles", (await RenderAsync(carve, """{"lod":2,"views":["+x","+z"],"mode":"wireframe","size":256}""", "boxes-sheet")).Caption);

        Assert.Contains("lod: nothing is drawn at lod 1 under 'Side'", TextOf(await carve.CallToolAsync("render", """{"lod":1,"part":"Side","compare":true}""")));
        Assert.Contains("mesh: 'Side' is not drawn at lod 1", TextOf(await carve.CallToolAsync("render", """{"lod":1,"mesh":"Side","labels":"faces"}""")));
        // Side's own x range is inside LOD 0's bounds, which a comparison is framed on, and outside LOD 1's.
        var outside = await carve.CallToolAsync("render", """{"lod":1,"target":[2,0,0]}""");
        Assert.True(CarveProcess.IsError(outside), TextOf(outside));
        Assert.Contains("is outside the mesh's bounds", TextOf(outside));
        Assert.Contains(", target (2, 0, 0), lod 1 against lod 0,", (await RenderAsync(carve, """{"lod":1,"compare":true,"target":[2,0,0],"zoom":2,"size":256}""", "boxes-target")).Caption);
    }

    [Fact]
    public async Task Labels_and_highlight_take_the_ids_of_the_mesh_the_lod_draws()
    {
        // LOD 1 drops Main, so Side is alone; LOD 2 keeps both, and Side's ids follow Main's.
        var model = LodRenderArgumentTests.TwoBoxes().WithLods([
            new Lod(1) { Cuts = [new LodCut { Part = "Main", Drop = true }] },
            new Lod(2) { Cuts = [new LodCut { Part = "Main", Level = 0 }] }]);
        using var carve = await OpenAsync(model);
        foreach (var lod in new[] { 1, 2 })
        {
            var arguments = $"\"lod\":{lod},\"mesh\":\"Side\",\"view\":\"+z\",\"projection\":\"orthographic\"";
            var plain = await RenderAsync(carve, $"{{{arguments}}}", $"side-lod{lod}");
            var picked = await RenderAsync(carve, $"{{{arguments},\"labels\":\"faces\",\"highlight\":{{\"faces\":[0,1,2,3,4,5]}}}}", $"side-lod{lod}-picked");
            var changed = Enumerable.Range(0, 512 * 512).Where(i => plain.At(i % 512, i / 512) != picked.At(i % 512, i / 512)).ToArray();
            // Side's face seen from +z turns orange: all of the frame's right of centre, none of Main's box.
            Assert.True(changed.Length > 11_000, $"lod {lod}: {changed.Length} pixels changed");
            if (lod == 2) Assert.All(changed, i => Assert.True(i % 512 >= 256 + 99, $"({i % 512}, {i / 512}) is outside Side"));
        }
    }

    [Fact]
    public async Task The_rover_with_its_lamp_dropped_loses_the_lamps_pixels_and_no_other()
    {
        var rover = RoverSpec.Build().WithLod(new Lod(1) { Budget = 700, Cuts = [new LodCut { Part = "Lamp", Drop = true }] });
        using var carve = await OpenAsync(rover);
        var frame = await RenderAsync(carve, """{"lod":1,"compare":true}""", "rover-no-lamp");
        TestContext.Current.TestOutputHelper?.WriteLine(frame.Caption);
        Assert.StartsWith("1536x512, view front, lod 1 against lod 0, silhouette ", frame.Caption);
        Assert.Contains(" lost, 0 gained; ", frame.Caption);
        var lost = frame.Panel(2).Count(p => p == Lost);
        Assert.True(lost > 50, $"{lost} px lost");
        Assert.Contains($": {lost:N0} lost", frame.Caption);
        // Whatever changed between the two shaded panels is where the lamp was drawn: every lost pixel is among them.
        var (before, after, map) = (frame.Panel(0), frame.Panel(1), frame.Panel(2));
        Assert.All(Enumerable.Range(0, map.Count).Where(i => map[i] == Lost), i => Assert.NotEqual(before[i], after[i]));
    }
}
