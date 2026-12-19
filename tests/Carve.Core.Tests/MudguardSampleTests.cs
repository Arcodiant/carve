using System.Numerics;
using Carve.Core;
using Xunit;

namespace Carve.Core.Tests;

/// <summary>
/// T-314: <c>samples/mudguard.carve</c> is the strip (radius 0.46 about z, 15 to 165 degrees in 8 quads, z -0.11 to 0.18, faces outward)
/// solidified at 0.03 and offset 1 and coloured dark olive on every face, built here on the Core alone; the solidify tool's test makes it
/// through the tools. Set <c>CARVE_WRITE_MUDGUARD=1</c> to write it again.
/// </summary>
[Trait("Tier", "unit")]
public class MudguardSampleTests
{
    public static string Path() => System.IO.Path.Combine(Root(), "samples", "mudguard.carve");

    private static string Root()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(System.IO.Path.Combine(dir.FullName, "samples", "gatehouse.carve"))) dir = dir.Parent!;
        return dir.FullName;
    }

    /// <summary>The strip's vertices as the tool's worked example gives them: the arc's 9 columns to 4 places, low z then high z in each.</summary>
    public static Vector3[] StripPoints() => Enumerable.Range(0, 9).SelectMany(k =>
    {
        var a = (15 + 18.75 * k) * Math.PI / 180;
        var x = (float)Math.Round(0.46 * Math.Cos(a), 4) + 0f;
        var y = (float)Math.Round(0.46 * Math.Sin(a), 4);
        return new[] { new Vector3(x, y, -0.11f), new Vector3(x, y, 0.18f) };
    }).ToArray();

    [Fact]
    public void The_sample_is_the_strip_solidified_outward_at_0_03_and_coloured_olive()
    {
        var faces = Enumerable.Range(0, 8).Select(k => new Face([2 * k, 2 * k + 2, 2 * k + 3, 2 * k + 1])).ToArray();
        var strip = PolygonMesh.Create(StripPoints(), faces).Mesh!;
        var result = MeshSolidify.Solidify(strip, 0.03f, 1f);
        Assert.True(result.Succeeded, string.Join("; ", result.Errors));
        var style = (result.Mesh!.Style ?? FaceStyle.None).WithColour(Enumerable.Range(0, 34).ToArray(), "#4B5320");
        var made = CarveFile.Write(Model.Empty.With("Mudguard", result.Mesh!.WithStyle(style))).ReplaceLineEndings("\n");
        if (Environment.GetEnvironmentVariable("CARVE_WRITE_MUDGUARD") == "1") File.WriteAllText(Path(), made);
        Assert.Equal(File.ReadAllText(Path()).ReplaceLineEndings("\n"), made);
    }
}
