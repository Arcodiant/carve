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
    public void A_collapse_two_rings_from_the_last_one_is_still_made()
    {
        // A flat 5 x 3 grid: 6 and 8 are its free vertices (7 is pinned by a hard edge), and a UV split at every other
        // neighbour of 8 leaves 8 only the collapse onto 7. 6 goes first, onto 0, and that re-prices 0's ring, 7 in it;
        // 8, outside it and its cost unchanged, must still follow.
        var grid = Grid(5, 3).WithShade(MeshShade.Of(ShadingMode.Smooth, [(7, 12)]));
        var mesh = Mapped(grid, (f, c) => new Vector2(grid.Vertices[c].X, grid.Vertices[c].Z) / 4 + (c is 2 or 3 or 9 or 13 or 14 ? new Vector2(0.01f * f, 0) : Vector2.Zero));
        var after = Ok(Decimation.Decimate(mesh, 1e-3, null, null, out var report));
        Assert.True(after.IsVertexDeleted(6));
        Assert.True(after.IsVertexDeleted(8), "8 onto 7 was dropped");
        Assert.Equal(12, report!.FacesAfter);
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
    public void A_valence_three_vertex_whose_far_triangle_is_unselected_is_kept()
    {
        // Vertex 3's three faces are selected; collapsing it onto 0 would land face 3 on face 0, which is not.
        var tetra = Make([new(0, 0, 0), new(1, 0, 0), new(0, 1, 0), new(0, 0, 1)], [[0, 2, 1], [0, 1, 3], [0, 3, 2], [1, 2, 3]]);
        var mesh = Ok(Decimation.Decimate(tetra, null, 1, [1, 2, 3], out var report));
        Assert.Equal(3, report!.FacesAfter);
        Assert.All(Enumerable.Range(0, 4), v => Assert.False(mesh.IsVertexDeleted(v)));
        Assert.Equal(tetra.Faces.Select(f => f.Corners), mesh.LiveFaces.Select(f => mesh.Faces[f].Corners));
        var sets = mesh.LiveFaces.Select(f => string.Join(",", mesh.Faces[f].Corners.Order())).ToList();
        Assert.Equal(sets.Count, sets.Distinct().Count());
    }

    [Fact]
    public void A_vertex_where_two_closed_fans_meet_is_kept()
    {
        // Two octahedra touching at vertex 0, the upper one narrow so 0 could go onto its rim without turning the lower
        // one's faces over: every edge is shared by two selected triangles, but 0's faces are two fans.
        var vertices = new List<Vector3> { Vector3.Zero };
        var faces = new List<int[]>();
        Vector3[] axes = [Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitZ];
        foreach (var (dy, width) in new[] { (1f, 0.2f), (-1f, 1f) })
        {
            var centre = new Vector3(0, dy, 0);
            var id = new int[6];
            for (var i = 0; i < 6; i++)
                if (centre + axes[i] == Vector3.Zero) id[i] = 0;
                else { id[i] = vertices.Count; vertices.Add(centre + axes[i] * new Vector3(width, 1, width)); }
            foreach (var sx in new[] { 0, 1 })
                foreach (var sy in new[] { 2, 3 })
                    foreach (var sz in new[] { 4, 5 })
                        faces.Add((sx + sy + sz) % 2 == 0 ? [id[sx], id[sy], id[sz]] : [id[sx], id[sz], id[sy]]);
        }
        // Every edge off 0 is hard, so 0 is the one vertex that could go.
        var hard = faces.SelectMany(f => new[] { (f[0], f[1]), (f[1], f[2]), (f[2], f[0]) }).Where(e => e.Item1 != 0 && e.Item2 != 0);
        var octahedra = Make(vertices, faces).WithShade(MeshShade.Of(ShadingMode.Smooth, hard));
        var mesh = Ok(Decimation.Decimate(octahedra, null, 1, null, out var report));
        Assert.False(mesh.IsVertexDeleted(0));
        Assert.Equal(16, report!.FacesAfter);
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
        var fan = Grid(3, 3);
        Vector2 Plain(int c) => new(fan.Vertices[c].X / 4, fan.Vertices[c].Z / 4);
        var mesh = rule switch
        {
            "plain" => fan,
            "mapped" => Mapped(fan, (_, c) => Plain(c)),
            "colour" => fan.WithStyle(FaceStyle.None.WithColour([0], "#C8503C")),
            "material" => fan.WithStyle(FaceStyle.None.WithMaterial([0], "oak")),
            "group" => fan.WithStyle(FaceStyle.None.WithGroup("g", [0])),
            "uv split at u" => Mapped(fan, (f, c) => f == 0 && c == 4 ? Plain(c) + new Vector2(0.1f, 0) : Plain(c)),
            "uv split at v" => Mapped(fan, (f, c) => c == 4 ? Plain(c) : Plain(c) + new Vector2(0.01f * f, 0)),
            "hard edge" => fan.WithShade(MeshShade.Of(ShadingMode.Smooth, [(0, 4)])),
            "seam" => fan.WithUvs(MeshUvs.None.WithSeams([(0, 4)], true)),
            "flip" => Star(),
            _ => throw new ArgumentOutOfRangeException(nameof(rule)),
        };
        Ok(Decimation.Decimate(mesh, 1e-3, null, null, out var report));
        Assert.Equal(facesAfter, report!.FacesAfter);
    }

    /// <summary>A flat grid of vertices (id i + columns * j at (i, 0, j)), each square two triangles; on 3 x 3 face 0 is (0, 4, 1).</summary>
    private static PolygonMesh Grid(int columns, int rows)
    {
        var vertices = new List<Vector3>();
        for (var j = 0; j < rows; j++)
            for (var i = 0; i < columns; i++) vertices.Add(new Vector3(i, 0, j));
        var faces = new List<int[]>();
        for (var j = 0; j < rows - 1; j++)
            for (var i = 0; i < columns - 1; i++)
            {
                var a = i + columns * j;
                faces.Add([a, a + columns + 1, a + 1]);
                faces.Add([a, a + columns, a + columns + 1]);
            }
        return Make(vertices, faces);
    }

    /// <summary><paramref name="mesh"/> with each face's corner c mapped to uv(face, c).</summary>
    private static PolygonMesh Mapped(PolygonMesh mesh, Func<int, int, Vector2> uv) => mesh.WithUvs(MeshUvs.None.WithFaces(mesh.LiveFaces.Select(f =>
        KeyValuePair.Create(f, (IReadOnlyList<Vector2>?)mesh.Faces[f].Corners.Select(c => uv(f, c)).ToArray()))));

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

/// <summary>RV-126: decimate near the 200,000-vertex budget finishes well inside a minute.</summary>
[Trait("Tier", "regression")]
public class DecimateTimingTests
{
    [Fact]
    public void A_decimate_near_the_budget_takes_well_under_a_minute()
    {
        // M-42's slab top at max_edge 0.01, displaced by the detail field (flat over half the top, where every collapse costs 0),
        // at tolerance 0.01: 270 s in Release when equal costs went to the lowest id and one vertex took in a growing fan, 9 s after.
        var slab = Ok(Tessellation.Tessellate(DetailSlab(), 0.01, [0]));
        var group = slab.Style!.FacesOf(DetailGroup)!.ToArray();
        var dense = Ok(Displacement.Displace(slab, null, new FieldSource(DetailField(), "detail"), 0.4f, 0.5f, null, out _, group, pinBorder: true));
        Assert.InRange(dense.LiveVertices.Count(), 150_000, Tessellation.Budget);

        var clock = System.Diagnostics.Stopwatch.StartNew();
        var mesh = Ok(Decimation.Decimate(dense, 0.01, null, group, out var report));
        clock.Stop();
        Assert.True(report!.FacesAfter < report.FacesBefore / 3, $"{report.FacesBefore} -> {report.FacesAfter}");
        Assert.True(report.LargestError <= 0.01);
        Assert.Null(report.Warning);
        Assert.True(MeshReport.Create(mesh).Closed);
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(60), $"{report.FacesBefore} -> {report.FacesAfter} faces in {clock.Elapsed.TotalSeconds:F1} s");
    }
}
