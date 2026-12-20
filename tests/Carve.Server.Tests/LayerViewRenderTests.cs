using System.Text.Json;

namespace Carve.Server.Tests;

/// <summary>
/// T-269 through the real process: render's <c>layer</c> and <c>show</c> on the layered crate, and the <c>uvs</c> look's layer image.
/// The refusals come before any bake; the three draws share the crate's one flatten (the stack is cached by the layer's own key).
/// </summary>
[Trait("Tier", "regression")]
public sealed class LayerViewRenderTests() : FileToolTests("carve-layer-view-render")
{
    private static string Caption(JsonElement result) => IsError(result) ? throw new Xunit.Sdk.XunitException(TextOf(result)) : result.GetProperty("content")[1].GetProperty("text").GetString()!;

    [Fact]
    public async Task A_layer_alone_its_mask_and_the_uvs_mask_draw_and_each_wrong_call_is_refused_in_words()
    {
        File.Copy(Path.Combine(Paths.RepoRoot, "samples", "crate-layered.carve"), Path.Combine(Root, "crate.carve"));
        var graphs = Directory.CreateDirectory(Path.Combine(Root, "graphs")).FullName;
        foreach (var file in Directory.EnumerateFiles(Path.Combine(Paths.RepoRoot, "samples", "graphs")))
            File.Copy(file, Path.Combine(graphs, Path.GetFileName(file)));
        var (process, _) = await StartProcessAsync(mesh: null);
        using var carve = process;
        Ok(await carve.CallToolAsync("open", """{"path":"crate.carve"}"""));

        async Task<string> Refused(string args)
        {
            var result = await carve.CallToolAsync("render", args);
            Assert.True(IsError(result), args);
            return TextOf(result);
        }

        Assert.Contains("show: needs layer", await Refused("""{"show":"mask"}"""));
        Assert.Contains("show: 'dim' is not a way", await Refused("""{"layer":{"material":"crate-wood","name":"paint"},"show":"dim"}"""));
        Assert.Contains("layer: not with mode 'wireframe'", await Refused("""{"layer":{"material":"crate-wood","name":"paint"},"mode":"wireframe"}"""));
        Assert.Contains("layer: no material named 'oak'; the layered materials are 'crate-wood'", await Refused("""{"layer":{"material":"oak","name":"paint"}}"""));
        Assert.Contains("layer: material 'crate-wood' has no layer named 'gloss'; its layers are", await Refused("""{"layer":{"material":"crate-wood","name":"gloss"}}"""));
        Assert.Contains("layer: not with mode 'uvs'; the layout takes image", await Refused("""{"mode":"uvs","layer":{"material":"crate-wood","name":"paint"}}"""));

        Assert.Contains("layer: not with weights", await Refused("""{"layer":{"material":"crate-wood","name":"paint"},"weights":"bone"}"""));
        const string Uvs = """{"mode":"uvs","mesh":"crate","image":IMAGE}""";
        Assert.Contains("image.layer: a layer's name", await Refused(Uvs.Replace("IMAGE", """{"material":"crate-wood"}""")));
        Assert.Contains("image.mask: true or false", await Refused(Uvs.Replace("IMAGE", """{"material":"crate-wood","layer":"paint","mask":"yes"}""")));
        Assert.Contains("image.size: a whole number of pixels, 1 to 4096", await Refused(Uvs.Replace("IMAGE", """{"material":"crate-wood","layer":"paint","size":5000}""")));
        Assert.Contains("image.size: a whole number of pixels, 1 to 4096", await Refused(Uvs.Replace("IMAGE", """{"material":"crate-wood","layer":"paint","size":0}""")));
        Assert.Contains("image.gloss: not a field of a layer image", await Refused(Uvs.Replace("IMAGE", """{"material":"crate-wood","layer":"paint","gloss":1}""")));
        Assert.Contains("image: material 'crate-wood' has no layer named 'gloss'", await Refused(Uvs.Replace("IMAGE", """{"material":"crate-wood","layer":"gloss"}""")));

        var alone = Caption(await carve.CallToolAsync("render", """{"layer":{"material":"crate-wood","name":"paint"},"size":256}""", CarveProcess.BakeAnswer));
        TestContext.Current.TestOutputHelper?.WriteLine(alone);
        Assert.Contains("crate-wood/paint (layer 1 of 2) alone over grey; mask: ", alone);
        var mask = Caption(await carve.CallToolAsync("render", """{"layer":{"material":"crate-wood","name":"dirt"},"show":"mask","size":256}""", CarveProcess.BakeAnswer));
        Assert.Contains("mask of crate-wood/dirt: occlusion", mask);
        var layout = Caption(await carve.CallToolAsync("render", """{"mode":"uvs","mesh":"crate","image":{"material":"crate-wood","layer":"dirt","mask":true,"size":256},"size":256}""", CarveProcess.BakeAnswer));
        Assert.Contains("mask of crate-wood/dirt: occlusion", layout);
    }
}
