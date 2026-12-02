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

    /// <summary>
    /// Points on the step's four sides where the field crosses <see cref="Level"/> (the mesh is 4 m across, uv = (x, z) / 4),
    /// each with its side's direction: along x or along z.
    /// </summary>
    private static IEnumerable<(double X, double Z, bool AlongX)> StepContour()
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
            yield return (Bisect(x => At(x, z), 2.0, 2.4), z, false);
            yield return (Bisect(x => At(x, z), 3.0, 2.6), z, false);
        }
        foreach (var x in new[] { 2.4, 2.5, 2.6 })
        {
            yield return (x, Bisect(z => At(x, z), 0.0, 0.4), true);
            yield return (x, Bisect(z => At(x, z), 1.0, 0.6), true);
        }
    }

    /// <summary>
    /// How far point (x, z) is, seen from above, from the nearest edge of the top's triangles that runs along its side (within
    /// 0.98 of the side's direction): an edge that only crosses the side is no match (RV-126).
    /// </summary>
    private static double FromAlongEdge(PolygonMesh mesh, double x, double z, bool alongX) =>
        mesh.Style!.FacesOf(DetailGroup)!.SelectMany(f =>
        {
            var l = mesh.Faces[f].Loop;
            return Enumerable.Range(0, l.Count).Select(i => (A: mesh.Vertices[l[i]], B: mesh.Vertices[l[(i + 1) % l.Count]]));
        }).Select(e =>
        {
            double dx = e.B.X - e.A.X, dz = e.B.Z - e.A.Z, length = Math.Sqrt(dx * dx + dz * dz);
            if (length < 1e-9 || Math.Abs((alongX ? dx : dz) / length) < 0.98) return double.PositiveInfinity;
            var t = Math.Clamp(((x - e.A.X) * dx + (z - e.A.Z) * dz) / (length * length), 0, 1);
            return Math.Sqrt(Math.Pow(x - e.A.X - t * dx, 2) + Math.Pow(z - e.A.Z - t * dz, 2));
        }).Min();

    /// <summary>The farthest any contour point is from an edge along its side.</summary>
    private static double Farthest(PolygonMesh mesh) => StepContour().Max(p => FromAlongEdge(mesh, p.X, p.Z, p.AlongX));

    [Fact]
    public void The_steps_contour_lies_on_mesh_edges_with_feature_level_and_not_without()
    {
        var plain = Ok(Displaced(DetailSlab(), new Refinement(0.02, 0.4, 0.04)));
        var featured = Ok(Displaced(DetailSlab(), new Refinement(0.02, 0.4, 0.04, Level)));
        Assert.True(Farthest(featured) < 0.005, $"featured {Farthest(featured)}");
        Assert.True(Farthest(plain) > Farthest(featured) * 2, $"plain {Farthest(plain)}");
    }

    /// <summary>
    /// RV-126: a hard square step 110 texels of 256 across, its outline on texel borders x and z = 73/64 and 183/64: off every
    /// point the refine's lattice and halvings reach, so only the feature line puts edges along it, and the flip pass runs after.
    /// </summary>
    private const double Lo = 73 / 64.0, Hi = 183 / 64.0;

    private static HeightField OffLatticeStep()
    {
        var values = new float[256 * 256];
        for (var y = 73; y < 183; y++)
            for (var x = 73; x < 183; x++) values[y * 256 + x] = 1;
        return new HeightField(256, 256, values);
    }

    /// <summary>The outline's points, 100 a side, that are farther than <paramref name="within"/> from an edge along their side.</summary>
    private static List<(double X, double Z)> OffOutline(PolygonMesh mesh, double within) =>
        [.. Enumerable.Range(0, 100).Select(i => Lo + (Hi - Lo) * (i + 0.5) / 100)
            .SelectMany(t => new[] { (X: Lo, Z: t, AlongX: false), (X: Hi, Z: t, AlongX: false), (X: t, Z: Lo, AlongX: true), (X: t, Z: Hi, AlongX: true) })
            .Where(p => FromAlongEdge(mesh, p.X, p.Z, p.AlongX) > within).Select(p => (p.X, p.Z))];

    [Fact]
    public void An_off_lattice_steps_whole_outline_lies_along_edges_after_the_flips()
    {
        const double tolerance = 0.01;
        EditResult Step(double? level) => Displacement.Displace(DetailSlab(), null, new FieldSource(OffLatticeStep(), "step"), 0.2f, 0f, Up,
            out _, [0], pinBorder: true, refine: new Refinement(tolerance, 0.5, 0.04, level));
        var featured = OffOutline(Ok(Step(0.5)), tolerance);
        Assert.True(featured.Count == 0, $"off the edges: {string.Join(" ", featured.Take(20).Select(p => $"({p.X:F3},{p.Z:F3})"))}");
        Assert.True(OffOutline(Ok(Step(null)), tolerance).Count > 40, "without feature_level the refine only crosses the outline");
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
