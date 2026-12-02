using System.Numerics;
using Xunit;
using static Carve.Core.Tests.TestMeshes;

namespace Carve.Core.Tests;

/// <summary>T-276: refine's feature_level, the field's contour at a height inserted as edges before refinement, on M-42's square step.</summary>
[Trait("Tier", "unit")]
public class FeatureLineTests
{
    private const float Level = 0.625f;
    private static readonly Vector3 Up = Vector3.UnitY;

    private static EditResult Displaced(PolygonMesh mesh, Refinement refine, DisplaceSource? source = null) =>
        Displacement.Displace(mesh, null, source ?? new FieldSource(DetailField(), "detail"), 0.2f, 0.5f, Up, out _, [0], pinBorder: true, refine: refine);

    /// <summary>Points on the step's four sides where the field crosses <see cref="Level"/> (the mesh is 4 m across, uv = (x, z) / 4).</summary>
    private static IEnumerable<(double X, double Z)> StepContour()
    {
        var field = DetailField();
        double Bisect(Func<double, double> value, double lo, double hi)
        {
            for (var i = 0; i < 50; i++)
            {
                var mid = (lo + hi) / 2;
                if ((value(mid) - Level > 0) == (value(lo) - Level > 0)) lo = mid; else hi = mid;
            }
            return lo;
        }
        double At(double x, double z) => field.Sample(new Vector2((float)(x / 4), (float)(z / 4)));
        foreach (var z in new[] { 0.4, 0.5, 0.6 })
        {
            yield return (Bisect(x => At(x, z), 2.0, 2.4), z);
            yield return (Bisect(x => At(x, z), 3.0, 2.6), z);
        }
        foreach (var x in new[] { 2.4, 2.5, 2.6 })
        {
            yield return (x, Bisect(z => At(x, z), 0.0, 0.4));
            yield return (x, Bisect(z => At(x, z), 1.0, 0.6));
        }
    }

    /// <summary>The farthest any contour point is from every edge of the top's triangles.</summary>
    private static double Farthest(PolygonMesh mesh)
    {
        var edges = mesh.Style!.FacesOf(DetailGroup)!.SelectMany(f =>
        {
            var l = mesh.Faces[f].Loop;
            return Enumerable.Range(0, l.Count).Select(i => (A: mesh.Vertices[l[i]], B: mesh.Vertices[l[(i + 1) % l.Count]]));
        }).ToList();
        double Distance((double X, double Z) p, (Vector3 A, Vector3 B) e)
        {
            double dx = e.B.X - e.A.X, dz = e.B.Z - e.A.Z;
            var t = Math.Clamp(((p.X - e.A.X) * dx + (p.Z - e.A.Z) * dz) / (dx * dx + dz * dz), 0, 1);
            return Math.Sqrt(Math.Pow(p.X - e.A.X - t * dx, 2) + Math.Pow(p.Z - e.A.Z - t * dz, 2));
        }
        return StepContour().Max(p => edges.Min(e => Distance(p, e)));
    }

    [Fact]
    public void The_steps_contour_lies_on_mesh_edges_with_feature_level_and_not_without()
    {
        var plain = Ok(Displaced(DetailSlab(), new Refinement(0.02, 0.4, 0.04)));
        var featured = Ok(Displaced(DetailSlab(), new Refinement(0.02, 0.4, 0.04, Level)));
        Assert.True(Farthest(featured) < 0.005, $"featured {Farthest(featured)}");
        Assert.True(Farthest(plain) > Farthest(featured) * 2, $"plain {Farthest(plain)}");
    }

    [Fact]
    public void Feature_level_is_refused_for_noise_and_outside_0_to_1()
    {
        var noise = Displaced(DetailSlab(), new Refinement(0.02, 0.4, 0.04, 0.5), new NoiseSource(1, 1, 3));
        Assert.False(noise.Succeeded);
        Assert.Contains("noise", noise.Errors[0].ToString());
        Assert.False(Displaced(DetailSlab(), new Refinement(0.02, 0.4, 0.04, 1.5)).Succeeded);
    }

    [Fact]
    public void Neighbours_are_unmoved_and_the_mesh_stays_closed()
    {
        var before = DetailSlab();
        var result = Displaced(before, new Refinement(0.02, 0.4, 0.04, Level));
        var after = Ok(result);
        Assert.Equal([0], result.Split.Select(s => s.Face)); // only the top is split
        for (var v = 0; v < before.Vertices.Count; v++) Assert.Equal(before.Vertices[v], after.Vertices[v]);
        for (var f = 1; f < before.Faces.Count; f++)
        {
            // A side keeps its corners in order and gains only points on its rim, which stay on its plane.
            var loop = after.Faces[f].Loop;
            Assert.Equal(before.Faces[f].Loop, loop.Where(v => v < before.Vertices.Count));
            Assert.All(loop, v => Assert.Equal(0, Vector3.Dot(after.Vertices[v] - before.Vertices[before.Faces[f].Loop[0]], before.FaceNormal(f)), 5));
        }
        Assert.True(MeshReport.Create(after).Closed, string.Join("; ", MeshReport.Create(after).Warnings));
        Assert.Equal(MeshReport.Create(before).Warnings, MeshReport.Create(after).Warnings);
    }
}
