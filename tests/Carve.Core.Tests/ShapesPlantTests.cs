using System.Numerics;
using Xunit;
using static Carve.Core.Tests.TestMeshes;

namespace Carve.Core.Tests;

/// <summary>
/// T-216 (Opus): the shape tools acceptance round's plant, Fixtures/barrel-start.carve. It is T-215's barrel blank (a
/// cylinder of radius 0.36, height 1, 16 sides, 4 bands, mesh Barrel) with ring-3 vertex 53 put 0.004 m above its mirror
/// place, so the first symmetric scale over rings 1 and 3 is refused naming it. CARVE_WRITE_SHAPES_PLANT=1 rewrites the file.
/// </summary>
[Trait("Tier", "unit")]
public class ShapesPlantTests
{
    public const int Planted = 53;

    private static PolygonMesh Plant()
    {
        var (mesh, errors) = Primitives.Build(Primitives.Cylinder(0.36f, 1, 16, 4, Vector3.Zero));
        Assert.True(mesh is not null, string.Join("; ", errors));
        return Ok(MeshEdits.Move(mesh, [Planted], null, null, new Vector3(0, 0.004f, 0)));
    }

    private static string FixturePath()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (!Directory.Exists(Path.Combine(dir.FullName, "samples"))) dir = dir.Parent!;
        return Path.Combine(dir.FullName, "tests", "Carve.Core.Tests", "Fixtures", "barrel-start.carve");
    }

    [Fact]
    public void The_plant_file_equals_what_is_built()
    {
        var text = CarveFile.Write(Model.Of("Barrel", Plant()));
        if (Environment.GetEnvironmentVariable("CARVE_WRITE_SHAPES_PLANT") == "1") File.WriteAllText(FixturePath(), text);
        var read = CarveFile.Read(File.ReadAllText(FixturePath()));
        Assert.True(read.Succeeded, string.Join("; ", read.Errors));
        Assert.Equal(text, CarveFile.Write(read.Model!));
    }

    [Fact]
    public void A_symmetric_scale_of_rings_1_and_3_is_refused_naming_the_planted_vertex_and_its_partner_only()
    {
        var m = Plant();
        Assert.Equal((80, 66), (m.LiveVertexCount, m.LiveFaceCount));
        var result = MeshEdits.Scale(m, Enumerable.Range(16, 16).Concat(Enumerable.Range(48, 16)), null, null,
            new Vector3(1.06f, 1, 1.06f), null, false, new MirrorPlane(1, 0));
        Assert.Equal(new[] { "vertices[21]", $"vertices[{Planted}]" }, result.Errors.Select(e => e.Element).Order());

        // Recovery as the checks define it: put the vertex back, and the same scale succeeds.
        var back = Ok(MeshEdits.Move(m, [Planted], null, null, new Vector3(0, -0.004f, 0)));
        Ok(MeshEdits.Scale(back, Enumerable.Range(16, 16), null, null, new Vector3(1.06f, 1, 1.06f), null, false, new MirrorPlane(1, 0)));
    }
}
