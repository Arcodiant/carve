using System.Globalization;
using System.Numerics;
using Empyrean;
using Carve.LoadChecks;
using Xunit;

namespace Carve.PackLoad.Tests;

/// <summary>
/// What a game sees of the exported terminal: the last step of suite <c>scenario-pack</c>. The run folder comes from <c>CARVE_PACK_RUN</c>, which
/// <c>scripts/run-pack-scenario.ps1</c> sets; with it unset every test is skipped (the script fails a run that skipped one). The file is read as the game
/// would read it: a content folder mounted on the engine's registry and <c>IModelGeometryLoader.Load</c>, no sidecar.
/// </summary>
[Trait("Tier", "regression")]
public class PackLoadTests
{
    private static readonly string? Run = Environment.GetEnvironmentVariable("CARVE_PACK_RUN");

    private static string RunFolder => Run ?? throw new InvalidOperationException("CARVE_PACK_RUN is unset");

    private static readonly ContentPath Glb = new("models/terminal.glb");

    private static string Key(float x, float y, float z, float u, float v) => string.Create(CultureInfo.InvariantCulture, $"{x:0.0000},{y:0.0000},{z:0.0000},{u:0.0000},{v:0.0000}");

    [SkippableOrRun]
    public void The_exports_texcoords_are_the_packed_uvs_at_every_corner()
    {
        // The scenario wrote each live face corner of the three meshes and the second door as world position and UV, from get_mesh, after the pack.
        var expected = File.ReadAllLines(Path.Combine(RunFolder, "packed-corners.tsv")).Select(l => l.Split('\t').Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray()).Select(n => Key(n[0], n[1], n[2], n[3], n[4])).ToHashSet();
        var model = RunContent.Loader(RunFolder).Load(Glb);
        Assert.Empty(model.Warnings ?? []);
        var got = model.MeshData.Vertices.Select(v => Key(v.Position.X, v.Position.Y, v.Position.Z, v.TexCoord.X, v.TexCoord.Y)).ToHashSet();
        Assert.Equal(expected.Count, got.Count);
        Assert.Empty(expected.Except(got));
    }

    [SkippableOrRun]
    public void The_two_doors_share_one_mesh_in_the_split_load()
    {
        var parsed = RunContent.Loader(RunFolder).Load(Glb, new ModelParseOptions(SplitParts: true));
        Assert.Empty(parsed.Warnings ?? []);
        var parts = parsed.Parts!.Parts.ToDictionary(p => p.Name);
        Assert.Equal(parts["door_a"].MeshIndex, parts["door_b"].MeshIndex);
        Assert.NotEqual(parts["door_a"].Translation, parts["door_b"].Translation);
        Assert.Equal(0.06f, parts["door_b"].Translation.Y - parts["door_a"].Translation.Y, 1e-5f);
    }

    [SkippableOrRun]
    public void The_export_is_clean()
    {
        Assert.DoesNotContain("warning(s)", File.ReadAllText(Path.Combine(RunFolder, "export-result.txt")));
    }
}

/// <summary>A fact that is skipped when the run folder is not given.</summary>
public sealed class SkippableOrRunAttribute : FactAttribute
{
    public SkippableOrRunAttribute()
    {
        if (Environment.GetEnvironmentVariable("CARVE_PACK_RUN") is null)
        {
            Skip = "CARVE_PACK_RUN is unset";
        }
    }
}
