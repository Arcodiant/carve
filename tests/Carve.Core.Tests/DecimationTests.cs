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

    [Fact]
    public void Decimating_to_the_floor_leaves_no_collapse_a_second_call_could_make()
    {
        // Legality does not depend on cost, so once the heap is truly empty nothing legal is left; a re-pricing that drops
        // still-valid candidates stops early and the second call finds more.
        var (once, report) = Run(null, 1);
        Assert.Contains("max_faces 1 not reached", report.Warning);
        Ok(Decimation.Decimate(once, null, 1, once.Style!.FacesOf(DetailGroup), out var again));
        Assert.Equal(report.FacesAfter, again!.FacesAfter);
    }

    [Fact]
    public void A_closed_selection_with_nothing_pinned_decimated_to_its_floor_stays_manifold_with_no_coincident_faces()
    {
        var mesh = Ok(Decimation.Decimate(Ok(Tessellation.Tessellate(Cube(), 0.5)), null, 1, null, out var report));
        Assert.True(report!.FacesAfter >= 4);
        Assert.NotNull(report.Warning);
        var health = MeshReport.Create(mesh);
        Assert.True(health.Closed);
        Assert.Empty(health.Warnings);
        var sets = mesh.LiveFaces.Select(f => string.Join(",", mesh.Faces[f].Corners.Order())).ToList();
        Assert.Equal(sets.Count, sets.Distinct().Count());
    }

    [Fact]
    public void A_vertex_where_two_closed_fans_meet_is_kept()
    {
        // Two octahedra touching at vertex 0: every edge is shared by two selected triangles, but 0's faces are two fans.
        var vertices = new List<Vector3> { Vector3.Zero };
        var faces = new List<int[]>();
        Vector3[] axes = [Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitZ];
        foreach (var dy in new[] { 1f, -1f })
        {
            var centre = new Vector3(0, dy, 0);
            var id = new int[6];
            for (var i = 0; i < 6; i++)
                if (centre + axes[i] == Vector3.Zero) id[i] = 0;
                else { id[i] = vertices.Count; vertices.Add(centre + axes[i]); }
            foreach (var sx in new[] { 0, 1 })
                foreach (var sy in new[] { 2, 3 })
                    foreach (var sz in new[] { 4, 5 })
                        faces.Add((sx + sy + sz) % 2 == 0 ? [id[sx], id[sy], id[sz]] : [id[sx], id[sz], id[sy]]);
        }
        var mesh = Ok(Decimation.Decimate(Make(vertices, faces), null, 1, null, out var report));
        Assert.True(report!.FacesAfter < 16, "something collapses");
        Assert.False(mesh.IsVertexDeleted(0));
    }

    public static TheoryData<string, int> Refusals => new()
    {
        { "plain", 6 }, { "mapped", 6 }, { "colour", 8 }, { "material", 8 }, { "group", 8 },
        { "uv split at u", 8 }, { "uv split at v", 8 }, { "hard edge", 8 }, { "seam", 8 }, { "flip", 10 },
    };

    /// <summary>
    /// Each refusal the description promises, on a flat fan whose one free vertex is its centre (4 on a 3 x 3 grid of
    /// triangles; 0 on a five-pointed star, where every collapse of the centre turns a triangle over): without its rule the
    /// centre goes, as it does on the plain and the mapped grid.
    /// </summary>
    [Theory, MemberData(nameof(Refusals))]
    public void Each_promised_refusal_keeps_the_centre_of_a_small_fan(string rule, int facesAfter)
    {
        var fan = Fan();
        Vector2 Plain(int c) => new(fan.Vertices[c].X / 4, fan.Vertices[c].Z / 4);
        PolygonMesh Mapped(Func<int, int, Vector2> uv) => fan.WithUvs(MeshUvs.None.WithFaces(fan.LiveFaces.Select(f =>
            KeyValuePair.Create(f, (IReadOnlyList<Vector2>?)fan.Faces[f].Corners.Select(c => uv(f, c)).ToArray()))));
        var mesh = rule switch
        {
            "plain" => fan,
            "mapped" => Mapped((_, c) => Plain(c)),
            "colour" => fan.WithStyle(FaceStyle.None.WithColour([0], "#C8503C")),
            "material" => fan.WithStyle(FaceStyle.None.WithMaterial([0], "oak")),
            "group" => fan.WithStyle(FaceStyle.None.WithGroup("g", [0])),
            "uv split at u" => Mapped((f, c) => f == 0 && c == 4 ? Plain(c) + new Vector2(0.1f, 0) : Plain(c)),
            "uv split at v" => Mapped((f, c) => c == 4 ? Plain(c) : Plain(c) + new Vector2(0.01f * f, 0)),
            "hard edge" => fan.WithShade(MeshShade.Of(ShadingMode.Smooth, [(0, 4)])),
            "seam" => fan.WithUvs(MeshUvs.None.WithSeams([(0, 4)], true)),
            "flip" => Star(),
            _ => throw new ArgumentOutOfRangeException(nameof(rule)),
        };
        Ok(Decimation.Decimate(mesh, 1e-3, null, null, out var report));
        Assert.Equal(facesAfter, report!.FacesAfter);
    }

    /// <summary>A flat 3 x 3 grid of vertices (id i + 3j at (i, 0, j)), each square two triangles; face 0 is (0, 4, 1).</summary>
    private static PolygonMesh Fan()
    {
        var vertices = new List<Vector3>();
        for (var j = 0; j < 3; j++)
            for (var i = 0; i < 3; i++) vertices.Add(new Vector3(i, 0, j));
        var faces = new List<int[]>();
        for (var j = 0; j < 2; j++)
            for (var i = 0; i < 2; i++)
            {
                var a = i + 3 * j;
                faces.Add([a, a + 4, a + 1]);
                faces.Add([a, a + 3, a + 4]);
            }
        return Make(vertices, faces);
    }

    /// <summary>A flat five-pointed star fanned from its centre (vertex 0): points 2 out, notches 0.4.</summary>
    private static PolygonMesh Star()
    {
        var vertices = new List<Vector3> { Vector3.Zero };
        for (var k = 0; k < 10; k++)
        {
            var (a, r) = (Math.PI * k / 5, k % 2 == 0 ? 2 : 0.4);
            vertices.Add(new Vector3((float)(r * Math.Cos(a)), 0, (float)(r * Math.Sin(a))));
        }
        return Make(vertices, Enumerable.Range(0, 10).Select(k => new[] { 0, 1 + (k + 1) % 10, 1 + k }));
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
