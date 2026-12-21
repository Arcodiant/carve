using System.Numerics;
using System.Text.Json;
using Xunit;

namespace Carve.ModelViewer.Tests;

/// <summary>The fixture group (<c>Box</c>, two levels) and the runs at <c>--lod</c> 0, 1 and 5 and the cube with no group (T-332).</summary>
public sealed class LodRuns : IDisposable
{
    public const string Side = "side=0,0.5,3";

    private readonly string _temp = Directory.CreateTempSubdirectory("carve-viewer-lod-").FullName;

    public LodRuns()
    {
        var Content = Path.Combine(_temp, "Content");
        Directory.CreateDirectory(Path.Combine(Content, "models"));
        File.WriteAllBytes(Path.Combine(Content, "models/box.glb"), LodCubeFixture.Write());
        File.WriteAllBytes(Path.Combine(Content, "models/cube.glb"), CubeFixture.Write());
        Level0 = ViewerProcess.Run(Content, "models/box.glb", Path.Combine(_temp, "l0"), Side, "--lod", "0");
        Level1 = ViewerProcess.Run(Content, "models/box.glb", Path.Combine(_temp, "l1"), Side, "--lod", "1");
        Level5 = ViewerProcess.Run(Content, "models/box.glb", Path.Combine(_temp, "l5"), Side, "--lod", "5");
        Bad = ViewerProcess.Run(Content, "models/box.glb", Path.Combine(_temp, "bad"), Side, "--lod", "8");
        NoGroups = ViewerProcess.Run(Content, "models/cube.glb", Path.Combine(_temp, "none"), Side, "--lod", "0");
    }

    internal ViewerResult Level0 { get; }

    internal ViewerResult Level1 { get; }

    internal ViewerResult Level5 { get; }

    internal ViewerResult Bad { get; }

    internal ViewerResult NoGroups { get; }

    public void Dispose() => Directory.Delete(_temp, recursive: true);
}

[Trait("Tier", "regression")]
public class ViewerLodTests(LodRuns runs) : IClassFixture<LodRuns>
{
    private static readonly Vector3 Centre = new(0.5f, 0.5f, 0.5f);

    private static JsonElement View(ViewerResult run)
    {
        Assert.True(run.ExitCode == 0, run.Output);
        return JsonDocument.Parse(File.ReadAllText(Path.Combine(run.Out, "view.json"))).RootElement;
    }

    private static (int R, int G, int B) Middle(ViewerResult run)
    {
        var eye = View(run).GetProperty("views")[0].GetProperty("eye").EnumerateArray().Select(n => n.GetSingle()).ToArray();
        return new ViewerFrame(Path.Combine(run.Out, "side.png"), new Vector3(eye[0], eye[1], eye[2]), Centre).At(new Vector3(0.5f, 0.5f, 1f));
    }

    [Fact]
    public void Level_n_of_the_group_is_drawn_and_view_json_lists_the_group_and_its_triangles()
    {
        var (r0, g0, _) = Middle(runs.Level0);
        Assert.True(r0 > g0 + 40, $"level 0 should be red at the middle, got R{r0} G{g0}");
        var (r1, g1, _) = Middle(runs.Level1);
        Assert.True(g1 > r1 + 40, $"level 1 should be green at the middle, got R{r1} G{g1}");

        var zero = View(runs.Level0);
        Assert.Equal(0, zero.GetProperty("lod").GetInt32());
        Assert.Equal(12, zero.GetProperty("triangles").GetInt32());
        var group = Assert.Single(zero.GetProperty("groups").EnumerateArray());
        Assert.Equal("Box", group.GetProperty("name").GetString());
        Assert.Equal(12, group.GetProperty("triangles").GetInt32());
        Assert.Equal(2, View(runs.Level1).GetProperty("groups")[0].GetProperty("triangles").GetInt32());
    }

    [Fact]
    public void A_level_past_a_groups_last_draws_its_coarsest()
    {
        var group = View(runs.Level5).GetProperty("groups")[0];
        Assert.Equal(1, group.GetProperty("level").GetInt32());
        Assert.Equal(2, group.GetProperty("triangles").GetInt32());
    }

    [Fact]
    public void A_file_with_no_groups_and_a_level_outside_0_to_7_are_errors()
    {
        Assert.NotEqual(0, runs.NoGroups.ExitCode);
        Assert.Contains("has none", runs.NoGroups.Output);
        Assert.NotEqual(0, runs.Bad.ExitCode);
        Assert.Contains("not a level from 0 to 7", runs.Bad.Output);
    }
}
