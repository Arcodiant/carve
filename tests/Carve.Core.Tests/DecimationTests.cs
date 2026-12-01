using System.Numerics;
using Xunit;
using static Carve.Core.Tests.TestMeshes;

namespace Carve.Core.Tests;

/// <summary>T-277's decimate: quadric collapses on a dense displaced copy of M-42's fixture, the border pinned.</summary>
[Trait("Tier", "unit")]
public class DecimationTests
{
    private const double Tolerance = 0.01;

    private static readonly Lazy<(PolygonMesh Dense, int[] Group)> DenseFixture = new(() =>
    {
        var slab = Ok(Tessellation.Tessellate(DetailSlab(), 0.1, [0]));
        var group = slab.Style!.FacesOf(DetailGroup)!.ToArray();
        var dense = Ok(Displacement.Displace(slab, null, new FieldSource(DetailField(), "detail"), 0.4f, 0.5f, null, out _, group, pinBorder: true));
        return (dense, group);
    });

    private static PolygonMesh Dense => DenseFixture.Value.Dense;
    private static int[] Group => DenseFixture.Value.Group;

    private static (PolygonMesh Mesh, DecimateReport Report) Run(double? tolerance, int? maxFaces = null)
    {
        var result = Decimation.Decimate(Dense, tolerance, maxFaces, Group, out var report);
        return (Ok(result), report!);
    }

    [Fact]
    public void At_a_tolerance_the_surface_stays_within_it_of_the_dense_one_and_most_triangles_go()
    {
        var (mesh, report) = Run(Tolerance);
        Assert.Equal(Group.Length, report.FacesBefore);
        Assert.True(report.FacesAfter < report.FacesBefore / 3, $"{report.FacesBefore} -> {report.FacesAfter}");
        Assert.True(report.LargestError <= Tolerance);

        var triangles = Group.Select(f => Dense.Faces[f].Corners.Select(v => Dense.Vertices[v]).ToArray()).ToArray();
        var worst = 0.0;
        foreach (var f in mesh.Style!.FacesOf(DetailGroup)!)
        {
            var c = mesh.Faces[f].Corners.Select(v => mesh.Vertices[v]).ToArray();
            Vector3[] samples = [(c[0] + c[1] + c[2]) / 3, (c[0] + c[1]) / 2, (c[1] + c[2]) / 2, (c[2] + c[0]) / 2];
            foreach (var p in samples)
                worst = Math.Max(worst, triangles.Min(t => Distance(p, t[0], t[1], t[2])));
        }
        Assert.True(worst <= Tolerance, $"worst sample {worst}");
    }

    [Fact]
    public void Border_vertices_and_every_face_outside_are_unmoved_the_mesh_is_closed_and_no_warning_is_new()
    {
        var (mesh, _) = Run(Tolerance);
        var inside = Group.ToHashSet();
        var border = Dense.LiveFaces.Where(f => !inside.Contains(f)).SelectMany(f => Dense.Faces[f].Corners).ToHashSet();
        foreach (var v in border)
        {
            Assert.False(mesh.IsVertexDeleted(v));
            Assert.Equal(Dense.Vertices[v], mesh.Vertices[v]);
        }
        foreach (var f in Dense.LiveFaces.Where(f => !inside.Contains(f))) Assert.Equal(Dense.Faces[f], mesh.Faces[f]);
        foreach (var v in mesh.LiveVertices) Assert.Equal(Dense.Vertices[v], mesh.Vertices[v]);

        var (a, b) = (MeshReport.Create(Dense), MeshReport.Create(mesh));
        Assert.True(a.Closed);
        Assert.True(b.Closed);
        Assert.Empty(b.Warnings.Select(w => w.ToString()).Except(a.Warnings.Select(w => w.ToString())));
    }

    [Fact]
    public void Removed_faces_and_vertices_are_tombstones_and_the_group_and_uvs_follow_the_surviving_faces()
    {
        var (mesh, report) = Run(Tolerance);
        Assert.Equal(Dense.Faces.Count, mesh.Faces.Count);
        Assert.Equal(Dense.LiveFaceCount - (report.FacesBefore - report.FacesAfter), mesh.LiveFaceCount);
        var kept = mesh.Style!.FacesOf(DetailGroup)!;
        Assert.Equal(report.FacesAfter, kept.Count);
        foreach (var f in kept)
        {
            var uv = mesh.Uvs!.Of(f)!;
            for (var i = 0; i < 3; i++)
            {
                var p = mesh.Vertices[mesh.Faces[f].Corners[i]];
                Assert.True(Vector2.Distance(uv[i], new Vector2(p.X / 4, p.Z / 4)) < 1e-5f, $"face {f} corner {i}");
            }
        }
    }

    [Fact]
    public void A_face_budget_stops_at_the_budget_and_the_same_arguments_give_the_same_mesh()
    {
        var (a, report) = Run(null, 2000);
        Assert.InRange(report.FacesAfter, 1999, 2000);
        var (b, _) = Run(null, 2000);
        Assert.Equal(a.Faces, b.Faces);
        Assert.Equal(a.Style!.FacesOf(DetailGroup), b.Style!.FacesOf(DetailGroup));
    }

    [Fact]
    public void A_tight_tolerance_removes_less_than_a_loose_one()
    {
        Assert.True(Run(0.002).Report.FacesAfter > Run(0.02).Report.FacesAfter);
    }

    [Fact]
    public void Quads_are_refused_by_name_and_so_is_a_call_with_nothing_to_stop_on()
    {
        var refused = Decimation.Decimate(Cube(), 0.1, null, [2], out _);
        Assert.False(refused.Succeeded);
        Assert.Contains(refused.Errors, e => e.Element == "faces[2]" && e.Message.Contains("triangles"));
        Assert.Contains(Decimation.Decimate(Dense, null, null, Group, out _).Errors, e => e.Element == "tolerance, max_faces");
        Assert.Contains(Decimation.Decimate(Dense, 0, null, Group, out _).Errors, e => e.Element == "tolerance");
        Assert.Contains(Decimation.Decimate(Dense, null, 0, Group, out _).Errors, e => e.Element == "max_faces");
    }

    /// <summary>The distance from <paramref name="p"/> to triangle abc (Ericson, Real-Time Collision Detection).</summary>
    private static double Distance(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
    {
        Vector3 ab = b - a, ac = c - a, ap = p - a;
        float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap);
        if (d1 <= 0 && d2 <= 0) return Vector3.Distance(p, a);
        var bp = p - b;
        float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp);
        if (d3 >= 0 && d4 <= d3) return Vector3.Distance(p, b);
        float vc = d1 * d4 - d3 * d2;
        if (vc <= 0 && d1 >= 0 && d3 <= 0) return Vector3.Distance(p, a + ab * (d1 / (d1 - d3)));
        var cp = p - c;
        float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp);
        if (d6 >= 0 && d5 <= d6) return Vector3.Distance(p, c);
        float vb = d5 * d2 - d1 * d6;
        if (vb <= 0 && d2 >= 0 && d6 <= 0) return Vector3.Distance(p, a + ac * (d2 / (d2 - d6)));
        float va = d3 * d6 - d5 * d4;
        if (va <= 0 && d4 - d3 >= 0 && d5 - d6 >= 0) return Vector3.Distance(p, b + (c - b) * ((d4 - d3) / (d4 - d3 + d5 - d6)));
        float denom = 1 / (va + vb + vc), s = vb * denom, t = vc * denom;
        return Vector3.Distance(p, a + ab * s + ac * t);
    }
}
