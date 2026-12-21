using System.Numerics;
using Xunit;
using static Carve.Core.Tests.TestMeshes;

namespace Carve.Core.Tests;

/// <summary>
/// T-357 (Sonnet 5.5): the CRT face and the key top of M-45's sketch, built through the Core edits step for step as the scenario
/// will through the tools, and kept equal by content to samples/crt-face.carve and samples/key-top.carve.
/// Set CARVE_WRITE_BULGE_SAMPLES=1 to rewrite the two samples from what this builds.
/// </summary>
[Trait("Tier", "unit")]
public class BulgeSamplesTests
{
    private const string Slab = "#2e3033", Orange = "#ff8c1a", Key = "#b3b3b8", Blue = "#2a5fd6";

    /// <summary>A built sample: the mesh as it was before the bulge (cut and coloured), the mesh after it, and the bulge's axis and depth.</summary>
    private sealed record Built(PolygonMesh Before, PolygonMesh After, string Group, Vector3 Axis, double Depth);

    private static PolygonMesh Box(Vector3 size, Vector3 centre)
    {
        var (mesh, errors) = Primitives.Build(Primitives.Box(size, centre));
        Assert.True(mesh is not null, string.Join("; ", errors));
        return mesh;
    }

    /// <summary>The box coloured, its one face in <paramref name="group"/>, and UVs: that face planar along <paramref name="along"/> into the left half of the unit square, the other five by box projection into the right half, so no two overlap.</summary>
    private static PolygonMesh Dressed(PolygonMesh m, string hex, string side, int sideFace, string group, int groupFace, Vector3 along)
    {
        var all = Enumerable.Range(0, m.Faces.Count).ToList();
        var style = FaceStyle.None.WithColour(all, hex).WithColour([sideFace], side).WithGroup(group, [groupFace]);
        m = m.WithStyle(style);
        var planar = UvProjection.Planar(m, [groupFace], along, new UvProjection.Rect(0, 0, 0.5, 1));
        var rest = UvProjection.Box(m, [.. all.Where(f => f != groupFace)], new UvProjection.Rect(0.5, 0, 1, 1)).Uvs;
        return m.WithUvs(MeshUvs.None.WithFaces(planar.Concat(rest).Select(p => KeyValuePair.Create(p.Key, (IReadOnlyList<Vector2>?)p.Value))));
    }

    private static Built Cut(PolygonMesh m, string group, double maxEdge, double depth, Vector3 axis, out PolygonMesh cut)
    {
        // The tool reads max_edge as a float, so the scenario's tessellate gets (double)(float)maxEdge: build with that value.
        m = Ok(Tessellation.Tessellate(m, (double)(float)maxEdge, [.. m.Style!.FacesOf(group)!]));
        cut = m;
        var result = Bulge.Apply(m, [.. m.Style!.FacesOf(group)!], new BulgeShape(BulgeProfile.Dome, depth), null, out var report);
        Assert.True(result.Succeeded, string.Join("; ", result.Errors));
        Assert.Empty(report!.Warnings);
        return new Built(m, result.Mesh!, group, axis, depth);
    }

    /// <summary>The CRT face: a 0.30 x 0.225 x 0.02 box, its +z face (1) the glass, its +x side (5) orange; tessellate 0.01, bulge 0.004, smooth with the box's own edges hard.</summary>
    private static PolygonMesh CrtFace(out Built built)
    {
        var m = Dressed(Box(new Vector3(0.30f, 0.225f, 0.02f), Vector3.Zero), Slab, Orange, 5, "glass", 1, Vector3.UnitZ);
        built = Cut(m, "glass", 0.01, 0.004, Vector3.UnitZ, out _);
        var smooth = built.After.WithShade((built.After.Shade ?? MeshShade.Flat).WithMode(ShadingMode.Smooth));
        var hard = OriginalSideEdges(smooth, 1);
        var shade = Shading.MarkEdges(smooth, hard, true, out var notEdges);
        Assert.Empty(notEdges);
        return smooth.WithShade(shade);
    }

    /// <summary>The key top: a 0.018 x 0.008 x 0.018 box from y = 0 to 0.008, its +y face (3) the top, its -z side (0) blue; tessellate 0.001, bulge -0.0007.</summary>
    private static PolygonMesh KeyTop(out Built built)
    {
        var m = Dressed(Box(new Vector3(0.018f, 0.008f, 0.018f), new Vector3(0, 0.004f, 0)), Key, Blue, 0, "top", 3, Vector3.UnitY);
        built = Cut(m, "top", 0.001, -0.0007, Vector3.UnitY, out _);
        return built.After;
    }

    /// <summary>Every edge between two of the box's original sides: the piece of the cut face (an id of 6 or over) counts as that face.</summary>
    private static List<(int A, int B)> OriginalSideEdges(PolygonMesh m, int cutFace) =>
    [
        .. m.Topology.Edges
            .Where(e => e.Faces.Count == 2 && (e.Faces[0].Face < 6 ? e.Faces[0].Face : cutFace) != (e.Faces[1].Face < 6 ? e.Faces[1].Face : cutFace))
            .Select(e => (e.Lo, e.Hi)),
    ];

    private static string Path(string file)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (!Directory.Exists(System.IO.Path.Combine(dir.FullName, "samples"))) dir = dir.Parent!;
        return System.IO.Path.Combine(dir.FullName, "samples", file);
    }

    /// <summary>The held properties of a built sample, on <paramref name="after"/> (as built, or read back from the file).</summary>
    private static void Holds(Built b, PolygonMesh after)
    {
        var group = b.Before.Style!.FacesOf(b.Group)!.ToHashSet();
        var inside = group.SelectMany(f => b.Before.Faces[f].Corners).ToHashSet();
        var rim = inside.Where(v => b.Before.Topology.VertexFaces(v).Any(f => !group.Contains(f))).ToHashSet();
        Assert.Equal(b.Before.Vertices.Count, after.Vertices.Count);

        var deepest = 0.0;
        for (var v = 0; v < after.Vertices.Count; v++)
        {
            var (was, now) = (b.Before.Vertices[v], after.Vertices[v]);
            if (inside.Contains(v) && !rim.Contains(v))
            {
                var offset = Vector3.Dot(now - was, b.Axis);
                if (Math.Abs(offset) > Math.Abs(deepest)) deepest = offset;
                continue;
            }
            Assert.Equal(BitConverter.SingleToInt32Bits(was.X), BitConverter.SingleToInt32Bits(now.X));
            Assert.Equal(BitConverter.SingleToInt32Bits(was.Y), BitConverter.SingleToInt32Bits(now.Y));
            Assert.Equal(BitConverter.SingleToInt32Bits(was.Z), BitConverter.SingleToInt32Bits(now.Z));
        }
        Assert.Equal(b.Depth, deepest, 1e-6);

        for (var f = 0; f < b.Before.Faces.Count; f++)
        {
            Assert.Equal(b.Before.Style!.ColourOf(f), after.Style!.ColourOf(f));
            Assert.Equal(b.Before.Uvs?.Of(f), after.Uvs?.Of(f));
        }
        var health = MeshHealth.Create(after);
        Assert.True(health.Ok && health.Warnings.Count == 0, string.Join("; ", health.Problems.Select(p => p.ToString()).Concat(health.Warnings.Select(w => w.ToString()))));
    }

    [Fact]
    public void The_crt_face_holds_its_depth_its_rim_its_uvs_and_colours_and_is_silent()
    {
        var mesh = CrtFace(out var built);
        Assert.Equal(ShadingMode.Smooth, mesh.ShadingMode);
        Assert.Equal(116, mesh.HardEdges.Count);
        Holds(built, mesh);
    }

    [Fact]
    public void The_key_top_holds_its_depth_its_rim_its_uvs_and_colours_and_is_silent()
    {
        var mesh = KeyTop(out var built);
        Holds(built, mesh);
        Assert.True(mesh.Vertices.Select(v => v.Y).Min() >= 0);
    }

    [Theory]
    [InlineData("crt-face.carve", "CRT face", true)]
    [InlineData("key-top.carve", "Key top", false)]
    public void The_sample_equals_what_is_built_and_holds_after_it_is_read_back(string file, string name, bool crt)
    {
        var mesh = crt ? CrtFace(out var built) : KeyTop(out built);
        var text = CarveFile.Write(Model.Of(name, mesh));
        if (Environment.GetEnvironmentVariable("CARVE_WRITE_BULGE_SAMPLES") == "1") File.WriteAllText(Path(file), text);
        Assert.Equal(text, File.ReadAllText(Path(file)));
        var read = CarveFile.Read(File.ReadAllText(Path(file)));
        Assert.True(read.Succeeded, string.Join("; ", read.Errors));
        Assert.Equal(text, CarveFile.Write(read.Model!));
        Holds(built, read.Model!.Meshes[0].Mesh);
        if (crt) Assert.Equal(mesh.HardEdges, read.Model.Meshes[0].Mesh.HardEdges);
    }
}
