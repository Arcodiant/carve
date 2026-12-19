using System.Numerics;
using Carve.Core;
using Xunit;

namespace Carve.Core.Tests;

/// <summary>
/// T-256: <c>samples/bevelled-block.carve</c> is the agreed block (six faces in six colours, the top-front edge hard)
/// bevelled at 0.1 on four edges, built here on the Core alone; the bevel tool's test makes it through the tools.
/// Set <c>CARVE_WRITE_BEVEL=1</c> to write it again.
/// </summary>
[Trait("Tier", "unit")]
public class BevelSampleTests
{
    public static readonly string[] Colours = ["#D94C3D", "#3D7FD9", "#4CC94C", "#E0C03C", "#A04CD9", "#3CC9C9"];

    public static string Path() => System.IO.Path.Combine(Root(), "samples", "bevelled-block.carve");

    private static string Root()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(System.IO.Path.Combine(dir.FullName, "samples", "gatehouse.carve"))) dir = dir.Parent!;
        return dir.FullName;
    }

    [Fact]
    public void The_sample_is_the_agreed_block_coloured_with_its_top_front_edge_hard_and_four_edges_bevelled()
    {
        Vector3[] corners =
        [
            new(-0.5f, 0, 0.3f), new(0.5f, 0, 0.3f), new(0.5f, 0.6f, 0.3f), new(-0.5f, 0.6f, 0.3f),
            new(-0.5f, 0, -0.3f), new(0.5f, 0, -0.3f), new(0.5f, 0.6f, -0.3f), new(-0.5f, 0.6f, -0.3f),
        ];
        Face[] faces = [new([0, 1, 2, 3]), new([5, 4, 7, 6]), new([1, 5, 6, 2]), new([4, 0, 3, 7]), new([3, 2, 6, 7]), new([4, 5, 1, 0])];
        var style = FaceStyle.None;
        for (var f = 0; f < 6; f++) style = style.WithColour([f], Colours[f]);
        var box = PolygonMesh.Create(corners, faces).Mesh!.WithStyle(style).WithShade(MeshShade.Of(ShadingMode.Smooth, [(2, 3)]));

        var result = MeshBevel.Bevel(box, [(3, 2), (2, 6), (6, 7), (1, 2)], 0.1f);
        Assert.True(result.Succeeded, string.Join("; ", result.Errors));
        var made = CarveFile.Write(Model.Empty.With("mesh", result.Mesh!)).ReplaceLineEndings("\n");
        if (Environment.GetEnvironmentVariable("CARVE_WRITE_BEVEL") == "1") File.WriteAllText(Path(), made);
        Assert.Equal(File.ReadAllText(Path()).ReplaceLineEndings("\n"), made);
    }
}
