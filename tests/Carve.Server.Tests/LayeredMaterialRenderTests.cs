using System.Text.Json;
using StbImageSharp;

namespace Carve.Server.Tests;

/// <summary>
/// T-268 on the real process: the layered crate (samples/crate-layered.carve: planks under green paint and dirt) is drawn by
/// render from its flatten, answering with <c>baked</c> once per slot and not again; exported, render_glb draws it as render does
/// under D-6's frame rule, front and three-quarter; and the same crate exported without its paint layer must fail that rule.
/// </summary>
[Trait("Tier", "regression")]
public sealed class LayeredMaterialRenderTests() : FileToolTests("carve-layered-material-render")
{
    private static readonly string Frames =
        Directory.CreateDirectory(Path.Combine(Paths.RepoRoot, "artifacts", "layered-material-render-tests")).FullName;

    private static ImageResult Frame(JsonElement result, string keepAs)
    {
        Assert.False(IsError(result), IsError(result) ? TextOf(result) : "");
        var png = Convert.FromBase64String(result.GetProperty("content")[0].GetProperty("data").GetString()!);
        File.WriteAllBytes(Path.Combine(Frames, keepAs + ".png"), png);
        return ImageResult.FromMemory(png, ColorComponents.RedGreenBlueAlpha);
    }

    /// <summary>D-6's frame rule: fails past 0.5 % of the pixels differing or an 8-connected patch past 50.</summary>
    private static bool Passes(ImageResult a, ImageResult b, out string measured)
    {
        var (differing, patch) = RenderGlbTargetsTests.Measure(a, b);
        measured = $"{differing} px differ (limit {a.Width * a.Height * 0.005}), largest patch {patch} (limit 50)";
        return differing <= a.Width * a.Height * 0.005 && patch <= 50;
    }

    [Fact]
    public async Task The_layered_crate_renders_and_exports_from_its_flatten_and_render_glb_draws_it_as_render_does()
    {
        File.Copy(Path.Combine(Paths.RepoRoot, "samples", "crate-layered.carve"), Path.Combine(Root, "crate.carve"));
        var graphs = Directory.CreateDirectory(Path.Combine(Root, "graphs")).FullName;
        foreach (var file in Directory.EnumerateFiles(Path.Combine(Paths.RepoRoot, "samples", "graphs")))
            File.Copy(file, Path.Combine(graphs, Path.GetFileName(file)));
        var (process, _) = await StartProcessAsync(mesh: null);
        using var carve = process;
        Ok(await carve.CallToolAsync("open", """{"path":"crate.carve"}"""));

        string[] views = ["""{"view":"front","size":512}""", """{"direction":[1,0.8,1],"size":512}"""];
        var first = await carve.CallToolAsync("render", views[0], CarveProcess.BakeAnswer);
        var caption = first.GetProperty("content")[1].GetProperty("text").GetString()!;
        File.WriteAllText(Path.Combine(Frames, "crate-render-caption.txt"), caption);
        TestContext.Current.TestOutputHelper?.WriteLine(caption); // the flatten's time, in the log a runner returns
        foreach (var slot in new[] { "base_colour_texture", "metallic_roughness_texture", "normal_texture", "occlusion_texture" })
            Assert.Contains($$"""{"material":"crate-wood","mesh":"crate","slot":"{{slot}}","size":1024,"ms":""", caption);
        var drawn = new[] { Frame(first, "crate-render-0"), Frame(await carve.CallToolAsync("render", views[1]), "crate-render-1") };
        Assert.DoesNotContain("baked:", Caption(await carve.CallToolAsync("render", views[0])));

        var exported = TextOf(await carve.CallToolAsync("export", """{"path":"crate.glb"}"""));
        TestContext.Current.TestOutputHelper?.WriteLine(exported);
        Assert.DoesNotContain("baked:", exported); // render flattened it already
        for (var i = 0; i < views.Length; i++)
        {
            var glb = Frame(await carve.CallToolAsync("render_glb", views[i].Replace("{", "{\"path\":\"crate.glb\",")), $"crate-glb-{i}");
            Assert.True(Passes(drawn[i], glb, out var measured), $"render_glb against render, view {i}: {measured}");
            File.AppendAllText(Path.Combine(Frames, "crate-render-caption.txt"), $"\nview {i} render_glb against render: {measured}");
        }

        // The control: the crate without its paint, exported and drawn by render_glb, must fail against the painted render.
        Ok(await carve.CallToolAsync("delete_layer", """{"material":"crate-wood","name":"paint"}"""));
        var line = TextOf(await carve.CallToolAsync("export", """{"path":"control.glb"}""", CarveProcess.BakeAnswer));
        Assert.Contains("\"slot\":\"base_colour_texture\"", line); // the stack changed, so export flattened it again
        var control = Frame(await carve.CallToolAsync("render_glb", """{"path":"control.glb","view":"front","size":512}"""), "crate-glb-control");
        Assert.False(Passes(drawn[0], control, out var controlled), $"the control (no paint) must fail: {controlled}");
        File.AppendAllText(Path.Combine(Frames, "crate-render-caption.txt"), $"\ncontrol: {controlled}\n");
    }

    private static string Caption(JsonElement result) => result.GetProperty("content")[1].GetProperty("text").GetString()!;
}
