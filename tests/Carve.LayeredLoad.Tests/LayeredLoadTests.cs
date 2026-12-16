using Carve.Core;
using Carve.Core.Baking;
using Carve.Graphs;
using Carve.LoadChecks;
using Empyrean;
using Xunit;
using Model = Carve.Core.Model;

namespace Carve.LayeredLoad.Tests;

/// <summary>
/// What a game sees of the exported layered crate, the saved file held to the sample, and the flattened texels: the last step of suite <c>scenario-layered</c>.
/// The run folder comes from <c>CARVE_LAYERED_RUN</c>, which <c>scripts/run-layered-scenario.ps1</c> sets; with it unset every test is skipped
/// (the script fails a run that skipped one).
/// </summary>
[Trait("Tier", "regression")]
public class LayeredLoadTests
{
    private const string Wood = "crate-wood";
    private static readonly string? Run = Environment.GetEnvironmentVariable("CARVE_LAYERED_RUN");

    private static string RunFolder => Run ?? throw new InvalidOperationException("CARVE_LAYERED_RUN is unset");

    private static Model Read(string path)
    {
        var read = CarveFile.Read(File.ReadAllText(path), Path.GetDirectoryName(path));
        return read.Model ?? throw new InvalidOperationException($"{path}: {string.Join("; ", read.Errors)}");
    }

    private static IReadOnlyDictionary<string, byte[]> Flatten(Model model) =>
        LayerFlatten.Rgba(model, "crate", model.FindMaterial(Wood)!, LayerFlatten.SizeOf(model.FindMaterial(Wood)!), cancel: TestContext.Current.CancellationToken);

    private static Model Without(Model model, string layer) => model.WithoutLayer(Wood, layer, out var problem) ?? throw new InvalidOperationException(problem);

    private static BakeImage Mask(Model model, string layer)
    {
        var material = model.FindMaterial(Wood)!;
        return LayerMaskBake.Image(model, "crate", Wood, material.Layers[material.Layers.IndexOf(layer)], LayerFlatten.SizeOf(material), cancel: TestContext.Current.CancellationToken);
    }

    private static double Luma(byte[] rgba, int i) => (0.2126 * rgba[i] + 0.7152 * rgba[i + 1] + 0.0722 * rgba[i + 2]) / 255.0;

    [SkippableOrRun]
    public void The_saved_file_is_the_sample_by_content()
    {
        var saved = Read(Path.Combine(RunFolder, "crate-layered.carve"));
        var sample = Read(RunContent.SamplePath("crate-layered.carve"));
        var folder = Path.GetDirectoryName(RunContent.SamplePath("crate-layered.carve"))!;
        Assert.Equal(CarveFile.Write(sample, folder), CarveFile.Write(saved, RunFolder));
        Assert.Equal(["paint", "dirt"], sample.FindMaterial(Wood)!.Layers.Select(l => l.Name));
    }

    [SkippableOrRun]
    public void The_glb_loads_with_no_warning_and_each_texture_is_the_flatten_byte_for_byte()
    {
        var loaded = RunContent.Loader(RunFolder).Load(new ContentPath("models/crate-layered.glb"));
        Assert.Empty(loaded.Warnings);
        var material = Assert.Single(loaded.SubmeshMaterials.Select(m => m!));
        var model = Read(Path.Combine(RunFolder, "crate-layered.carve"));
        var size = LayerFlatten.SizeOf(model.FindMaterial(Wood)!);
        var flat = Flatten(model).ToDictionary(p => p.Key, p => Patina.Graphs.Imaging.Png.Encode(p.Value, size, size));
        Assert.Equal(flat[GraphSlotBake.BaseColour], material.TextureBytes);
        Assert.Equal(flat[GraphSlotBake.MetallicRoughness], material.MetallicRoughnessTexture?.Bytes);
        Assert.Equal(flat[GraphSlotBake.Normal], material.NormalTexture?.Bytes);
        Assert.Equal(flat[GraphSlotBake.Occlusion], material.OcclusionTexture?.Bytes);
    }

    [SkippableOrRun]
    public void The_repaint_changes_no_texel_outside_paints_mask_in_any_slot_and_changes_some_inside()
    {
        var before = Read(Path.Combine(RunFolder, "crate-layered.carve"));
        var after = Read(Path.Combine(RunFolder, "crate-repainted.carve"));
        Assert.NotEqual(CarveFile.Write(before, RunFolder), CarveFile.Write(after, RunFolder));
        var (a, b) = (Flatten(before), Flatten(after));
        var mask = Mask(after, "paint");
        var size = LayerFlatten.SizeOf(after.FindMaterial(Wood)!);
        int outside = 0, inside = 0, changedInside = 0;
        foreach (var slot in a.Keys)
        {
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var i = (y * size + x) * 4;
                var same = a[slot].AsSpan(i, 4).SequenceEqual(b[slot].AsSpan(i, 4));
                if (mask[x, y] == 0f) { outside++; Assert.True(same, $"{slot} texel {x},{y} changed outside paint's mask"); }
                else { inside++; if (!same) changedInside++; }
            }
        }

        Assert.True(outside > inside && changedInside > 0, $"{outside} texels outside, {inside} inside, {changedInside} changed inside");
    }

    [SkippableOrRun]
    public void Dirt_moved_under_the_paint_is_covered_where_the_paint_is_full_and_the_lid_has_none_and_the_bands_have_it()
    {
        var model = Read(Path.Combine(RunFolder, "crate-layered.carve"));
        var size = LayerFlatten.SizeOf(model.FindMaterial(Wood)!);
        var (over, under) = (Flatten(model)[GraphSlotBake.BaseColour], Flatten(model.WithLayerMoved(Wood, "dirt", 0, out var problem) ?? throw new InvalidOperationException(problem))[GraphSlotBake.BaseColour]);
        var (paint, dirt) = (Mask(model, "paint"), Mask(model, "dirt"));
        var covered = new HashSet<(byte, byte, byte)>();
        int dirtyUnder = 0, dirtyOver = 0;
        for (var y = 0; y < size; y++)
        for (var x = 0; x < size; x++)
        {
            if (paint[x, y] < 1f) continue;
            var i = (y * size + x) * 4;
            covered.Add((under[i], under[i + 1], under[i + 2]));
            if (dirt[x, y] > 0.5f) { dirtyUnder++; if (!over.AsSpan(i, 3).SequenceEqual(under.AsSpan(i, 3))) dirtyOver++; }
        }

        Assert.True(dirtyUnder > 20, $"{dirtyUnder} texels hold both the paint and dirt");
        Assert.Single(covered); // the paint, full, over the dirt is one flat colour
        Assert.True(dirtyOver > 0.9 * dirtyUnder, $"dirt over the paint shows on {dirtyOver} of {dirtyUnder} texels");

        // The lid takes no dirt, and a plank within 2 cm of a band is darker with it, by the texels of the flatten.
        var clean = Flatten(Without(model, "dirt"))[GraphSlotBake.BaseColour];
        var layout = BakeLayout.Create(model.Meshes[0].Mesh, size).Layout!;
        double darker = 0; int near = 0, lid = 0, midChanged = 0;
        var mesh = model.Meshes[0].Mesh;
        foreach (var t in layout.Texels())
        {
            var i = (t.Y * size + t.X) * 4;
            var changed = !over.AsSpan(i, 4).SequenceEqual(clean.AsSpan(i, 4));
            if (t.FaceNormal.Y > 0.9f && t.Position.Y > 0.59f) { lid++; Assert.False(changed, $"lid texel {t.X},{t.Y} has dirt"); }
            var along = MathF.Abs(mesh.FaceNormal(t.Face).Z) > 0.5f ? MathF.Abs(t.Position.X) : MathF.Abs(t.Position.Z);
            if (MathF.Abs(mesh.FaceNormal(t.Face).Y) > 0.5f || along > 0.25f || mesh.FaceCentre(t.Face).Y is <= 0.1f or >= 0.5f) continue;
            if (t.Position.Y is > 0.25f and < 0.35f && along < 0.15f && changed) midChanged++;
            if (t.Position.Y is < 0.1f or > 0.5f) { near++; darker += Luma(clean, i) - Luma(over, i); }
        }

        Assert.True(lid > 1000 && near > 500);
        Assert.Equal(0, midChanged);
        Assert.True(darker / near > 0.02, $"dirt darkens the texels by a band by {darker / near:F3} in mean");
    }
}

/// <summary>A fact that is skipped when the run folder is not given.</summary>
public sealed class SkippableOrRunAttribute : FactAttribute
{
    public SkippableOrRunAttribute()
    {
        if (Environment.GetEnvironmentVariable("CARVE_LAYERED_RUN") is null)
        {
            Skip = "CARVE_LAYERED_RUN is unset";
        }
    }
}
