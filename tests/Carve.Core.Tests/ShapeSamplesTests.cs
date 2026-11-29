using System.Numerics;
using Xunit;
using static Carve.Core.Tests.TestMeshes;

namespace Carve.Core.Tests;

/// <summary>
/// T-215 (Sonnet): the wheel and the barrel of M-10's sketch, built from a cylinder through the Core edits alone, with the
/// counts the person agreed, and kept equal by content to samples/wheel.carve and samples/barrel-turned.carve.
/// Set CARVE_WRITE_SHAPE_SAMPLES=1 to rewrite the two samples from what this builds.
/// </summary>
[Trait("Tier", "unit")]
public class ShapeSamplesTests
{
    private static PolygonMesh Primitive(PrimitiveShape shape)
    {
        var (mesh, errors) = Primitives.Build(shape);
        Assert.True(mesh is not null, string.Join("; ", errors));
        return mesh;
    }

    private static (PolygonMesh Mesh, int Faces) Wheel(out PolygonMesh welded)
    {
        var m = Primitive(Primitives.Cylinder(0.35f, 0.06f, 16, 1, Vector3.Zero));
        Assert.Equal((32, 18), (m.LiveVertexCount, m.LiveFaceCount));
        m = Ok(MeshEdits.Rotate(m, null, null, [.. m.LiveFaces], Vector3.UnitZ, 90, Vector3.Zero));
        m = Ok(MeshEdits.Move(m, [.. m.LiveVertices], null, null, new Vector3(0.03f, 0, 0)));
        Assert.All(m.LiveVertices, v => Assert.InRange(m.Vertices[v].X, -1e-6f, 0.06f + 1e-6f));
        m = Ok(MeshDelete.Delete(m, null, [17]));
        Assert.Equal((32, 17), (m.LiveVertexCount, m.LiveFaceCount));
        m = Ok(MeshEdits.Extrude(m, [16], 0.04f, 0.22f));
        Assert.Equal((48, 33), (m.LiveVertexCount, m.LiveFaceCount));
        welded = m;
        m = Ok(MeshMirror.Mirror(m, null, new MirrorPlane(0, 0)));
        Assert.Equal((80, 66), (m.LiveVertexCount, m.LiveFaceCount));
        var (unwrapped, errors) = Unwrap.Run(m);
        Assert.True(unwrapped is not null, string.Join("; ", errors));
        return (unwrapped.Mesh, 66);
    }

    private static PolygonMesh Barrel()
    {
        var m = Primitive(Primitives.Cylinder(0.36f, 1, 16, 4, Vector3.Zero));
        Assert.Equal((80, 66), (m.LiveVertexCount, m.LiveFaceCount));
        m = Ok(MeshEdits.Scale(m, Enumerable.Range(32, 16), null, null, new Vector3(1.17f, 1, 1.17f), null));
        m = Ok(MeshEdits.Scale(m, Enumerable.Range(16, 16), null, null, new Vector3(1.06f, 1, 1.06f), null, false, new MirrorPlane(1, 0)));
        var (unwrapped, errors) = Unwrap.Run(m);
        Assert.True(unwrapped is not null, string.Join("; ", errors));
        return unwrapped.Mesh;
    }

    private static string Path(string file)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (!Directory.Exists(System.IO.Path.Combine(dir.FullName, "samples"))) dir = dir.Parent!;
        return System.IO.Path.Combine(dir.FullName, "samples", file);
    }

    [Fact]
    public void The_wheel_comes_out_with_the_counts_and_is_closed_and_silent()
    {
        var (wheel, _) = Wheel(out _);
        Assert.Equal((80, 66), (wheel.LiveVertexCount, wheel.LiveFaceCount));
        var health = MeshHealth.Create(wheel);
        Assert.True(health.Ok, string.Join("; ", health.Problems.Select(p => p.ToString()).Concat(health.Warnings.Select(w => w.ToString()))));
    }

    [Fact]
    public void The_barrel_comes_out_with_ring_3_following_ring_1_and_is_closed_and_silent()
    {
        var barrel = Barrel();
        Assert.Equal((80, 66), (barrel.LiveVertexCount, barrel.LiveFaceCount));
        float R(int v) => MathF.Sqrt(barrel.Vertices[v].X * barrel.Vertices[v].X + barrel.Vertices[v].Z * barrel.Vertices[v].Z);
        Assert.Equal(0.36f * 1.06f, R(16), 1e-5f);
        Assert.Equal(R(16), R(48), 1e-5f);
        Assert.Equal(0.36f * 1.17f, R(32), 1e-5f);
        Assert.Equal(0.36f, R(0), 1e-5f);
        var health = MeshHealth.Create(barrel);
        Assert.True(health.Ok, string.Join("; ", health.Problems.Select(p => p.ToString()).Concat(health.Warnings.Select(w => w.ToString()))));
    }

    [Theory]
    [InlineData("wheel.carve", true)]
    [InlineData("barrel-turned.carve", false)]
    public void The_sample_equals_what_is_built(string file, bool wheel)
    {
        var built = wheel ? Wheel(out _).Mesh : Barrel();
        var text = CarveFile.Write(Model.Of(wheel ? "Wheel" : "Barrel", built));
        if (Environment.GetEnvironmentVariable("CARVE_WRITE_SHAPE_SAMPLES") == "1") File.WriteAllText(Path(file), text);
        var read = CarveFile.Read(File.ReadAllText(Path(file)));
        Assert.True(read.Succeeded, string.Join("; ", read.Errors));
        Assert.Equal(text, CarveFile.Write(read.Model!));
    }
}
