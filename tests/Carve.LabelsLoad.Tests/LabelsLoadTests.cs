using Carve.Core;
using Carve.LoadChecks;
using Empyrean;
using StbImageSharp;
using Xunit;
using Model = Carve.Core.Model;

namespace Carve.LabelsLoad.Tests;

/// <summary>
/// What a game sees of the exported labelled key and screen, and the saved file held to the sample: the last step of suite <c>scenario-labels</c>.
/// The run folder comes from <c>CARVE_LABELS_RUN</c>, which <c>scripts/run-labels-scenario.ps1</c> sets; with it unset every test is skipped
/// (the script fails a run that skipped one).
/// </summary>
[Trait("Tier", "regression")]
public class LabelsLoadTests
{
    private static readonly string? Run = Environment.GetEnvironmentVariable("CARVE_LABELS_RUN");

    private static string RunFolder => Run ?? throw new InvalidOperationException("CARVE_LABELS_RUN is unset");

    private static Model Read(string path)
    {
        var read = CarveFile.Read(File.ReadAllText(path), Path.GetDirectoryName(path));
        return read.Model ?? throw new InvalidOperationException($"{path}: {string.Join("; ", read.Errors)}");
    }

    private static (int W, int H, byte[] Rgba) Decode(byte[] png)
    {
        var image = ImageResult.FromMemory(png, ColorComponents.RedGreenBlueAlpha);
        return (image.Width, image.Height, image.Data);
    }

    private static (int W, int H, byte[] Rgba) Committed(string relative) => Decode(File.ReadAllBytes(Path.Combine(Path.GetDirectoryName(RunContent.SamplePath("labels.carve"))!, "graphs", relative)));

    private static void SameTexels(string what, string relative, byte[]? loaded)
    {
        Assert.True(loaded is not null, $"{what}: the glb has no such texture");
        var (want, got) = (Committed(relative), Decode(loaded!));
        Assert.Equal((want.W, want.H), (got.W, got.H));
        Assert.True(want.Rgba.AsSpan().SequenceEqual(got.Rgba), $"{what}: the glb's texels are not {relative}'s");
    }

    [SkippableOrRun]
    public void The_glb_loads_with_no_warning_and_the_textures_are_the_b_and_titan_variants_decoded_texel_for_texel()
    {
        var loaded = RunContent.Loader(RunFolder).Load(new ContentPath("models/labels.glb"));
        Assert.Empty(loaded.Warnings);
        var materials = loaded.SubmeshMaterials.Select(m => m!).ToArray();
        Assert.Equal(4, materials.Length);
        var textured = materials.Where(m => m.TextureBytes is { Length: > 0 }).ToArray();
        Assert.Equal(2, textured.Length);
        var key = Assert.Single(textured, m => m.MetallicRoughnessTexture is not null);
        var screen = Assert.Single(textured, m => m.EmissiveTexture is not null);
        SameTexels("key base_colour", "legend/variants/b/base_colour.png", key.TextureBytes);
        SameTexels("key roughness (packed as the export packs it)", "legend/variants/b/roughness.png", key.MetallicRoughnessTexture?.Bytes);
        SameTexels("screen base_colour", "screen/variants/titan/base_colour.png", screen.TextureBytes);
        SameTexels("screen glow", "screen/variants/titan/glow.png", screen.EmissiveTexture?.Bytes);
    }

    [SkippableOrRun]
    public void The_content_folder_holds_the_glb_and_no_other_file()
    {
        var content = Path.Combine(RunFolder, "game", "Content");
        var files = Directory.GetFiles(content, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(content, f).Replace("\\", "/")).ToArray();
        Assert.Equal(["models/labels.glb"], files);
    }

    [SkippableOrRun]
    public void The_triangle_count_is_that_of_the_same_two_boxes_with_plain_colours()
    {
        var loaded = RunContent.Loader(RunFolder).Load(new ContentPath("models/labels.glb"));
        // Worked from the boxes: two meshes of six live quads, two triangles each.
        var saved = Read(Path.Combine(RunFolder, "labels.carve"));
        Assert.Equal(["key", "screen"], saved.Meshes.Select(m => m.Name));
        var triangles = saved.Meshes.Sum(m => m.Mesh.LiveFaces.Sum(f => m.Mesh.Faces[f].Loop.Count - 2));
        Assert.Equal(24, triangles);
        Assert.Equal(triangles * 3, loaded.MeshData.Indices!.Length);
    }

    [SkippableOrRun]
    public void The_saved_file_is_the_sample_by_content_in_version_16()
    {
        var saved = Read(Path.Combine(RunFolder, "labels.carve"));
        var path = RunContent.SamplePath("labels.carve");
        var sample = Read(path);
        Assert.Equal(CarveFile.Write(sample, Path.GetDirectoryName(path)!), CarveFile.Write(saved, RunFolder));
        Assert.StartsWith("{", File.ReadAllText(path).TrimStart());
        Assert.Contains("\"carve\": 17", File.ReadAllText(path));
        Assert.Contains("\"label\": \"TITAN\"", File.ReadAllText(path));
    }
}

/// <summary>A fact that is skipped when the run folder is not given.</summary>
public sealed class SkippableOrRunAttribute : FactAttribute
{
    public SkippableOrRunAttribute()
    {
        if (Environment.GetEnvironmentVariable("CARVE_LABELS_RUN") is null)
        {
            Skip = "CARVE_LABELS_RUN is unset";
        }
    }
}
