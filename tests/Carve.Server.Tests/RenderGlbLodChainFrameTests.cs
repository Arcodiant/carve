using System.Text.Json;
using Carve.Core;
using StbImageSharp;
using static Carve.Server.Tests.CarveProcess;

namespace Carve.Server.Tests;

/// <summary>
/// T-392 through the real server: the rover (a chain, moving parts, four wheels sharing a mesh) exported and drawn by
/// render_glb matches render of the live model at rest, from two directions, by the comparison RenderGlbTests uses; the same
/// file with its level nodes renamed, so the engine finds no group and draws every level overlapped, does not.
/// </summary>
[Trait("Tier", "regression")]
public sealed class RenderGlbLodChainFrameTests() : FileToolTests("carve-render-glb-lod")
{
    private const int Size = 512;

    private static readonly string Frames = Directory.CreateDirectory(Path.Combine(Paths.RepoRoot, "artifacts", "render-glb-lod-tests")).FullName;

    private static ImageResult Image(JsonElement result, string keepAs)
    {
        Assert.False(IsError(result), result.ToString());
        var png = Convert.FromBase64String(result.GetProperty("content")[0].GetProperty("data").GetString()!);
        File.WriteAllBytes(Path.Combine(Frames, keepAs + ".png"), png);
        return ImageResult.FromMemory(png, ColorComponents.RedGreenBlueAlpha);
    }

    private static double Share(ImageResult glb, ImageResult render)
    {
        var differing = 0;
        for (var i = 0; i < Size * Size * 4; i += 4)
            if (Enumerable.Range(0, 3).Any(c => Math.Abs(glb.Data[i + c] - render.Data[i + c]) > 8)) differing++;
        return 100.0 * differing / (Size * Size);
    }

    /// <summary>Two boxes whose LOD2 Main is wider than live (the coarse level sticks out, so every level drawn shows), Main and Side moving and Side instanced above.</summary>
    private static Model Boxes()
    {
        var boxes = LodRenderArgumentTests.TwoBoxes();
        return boxes.WithPart(boxes.FindPart("Main")! with { Moves = true }).WithPart(boxes.FindPart("Side")! with { Moves = true })
            .WithPart(new Part("Side2") { InstanceOf = "Side", Translation = new System.Numerics.Vector3(0, 1.5f, 0) });
    }

    [Fact]
    public async Task The_chain_draws_as_render_draws_the_live_model_and_every_level_drawn_does_not()
    {
        File.WriteAllText(Path.Combine(Root, "rover.carve"), CarveFile.Write(Boxes()));
        var (carve, _) = await StartProcessAsync(mesh: null);
        using var _ = carve;
        Ok(await carve.CallToolAsync("open", """{"path":"rover.carve"}"""));
        Ok(await carve.CallToolAsync("export", """{"path":"rover.glb"}"""));

        // The old behaviour, as a file: a level's name no longer ends in _LOD<n>, so no group is found and the merged load overlaps them.
        var gltf = SharpGLTF.Schema2.ModelRoot.Load(Path.Combine(Root, "rover.glb"));
        foreach (var node in gltf.LogicalNodes.Where(n => n.Name.Contains("_LOD", StringComparison.Ordinal))) node.Name = node.Name.Replace("_LOD", "_Lv", StringComparison.Ordinal);
        gltf.SaveGLB(Path.Combine(Root, "rover-all.glb"));

        foreach (var view in new[] { "+z", "front" })
        {
            var preview = Image(await carve.CallToolAsync("render", $$"""{"view":"{{view}}"}"""), $"rover-render{view}");
            var drawn = await carve.CallToolAsync("render_glb", $$"""{"path":"rover.glb","view":"{{view}}"}""");
            var share = Share(Image(drawn, $"rover-glb{view}"), preview);
            Assert.True(share <= 0.5, $"{view}: {share:0.00} % of pixels differ past 8/255");
            Assert.Contains("LOD chain", TextOf(drawn, 1));
            Assert.Contains(" 36 triangles", TextOf(drawn, 1));
            var all = Share(Image(await carve.CallToolAsync("render_glb", $$"""{"path":"rover-all.glb","view":"{{view}}"}"""), $"rover-glb-all{view}"), preview);
            Assert.True(all > 0.5, $"{view}: every level drawn differs by only {all:0.00} %, so the comparison cannot tell it");
        }
    }
}
