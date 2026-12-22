using System.Numerics;
using Xunit;
using static System.FormattableString;
using static Carve.Core.Tests.TestMeshes;

namespace Carve.Core.Tests;

/// <summary>
/// T-356's bulge: the disc against the spherical cap, the panel's rim angle across tessellations, the rim_angle round
/// trip, smooth, a turned panel, two patches, what is kept, undo, and every refusal and warning by its argument.
/// </summary>
[Trait("Tier", "unit")]
public class BulgeTests(ITestOutputHelper output)
{
    private const double DiscRadius = 0.009;
    private const double KeyDepth = -0.0007;
    private const double PanelDepth = 0.004;
    private static readonly Vector3 Up = Vector3.UnitY;

    /// <summary>A cylinder of radius 9 mm and 256 sides, its +y cap tessellated at 1 mm; the cap's pieces.</summary>
    private static (PolygonMesh Mesh, int[] Cap) Disc()
    {
        var (built, errors) = Primitives.Build(Primitives.Cylinder((float)DiscRadius, 0.004f, 256, 1, Vector3.Zero));
        Assert.True(built is not null, string.Join("; ", errors));
        return Tessellated(built!, Facing(built!, Up), 0.001);
    }

    /// <summary>A 0.30 x 0.02 x 0.225 slab, its +y face tessellated at <paramref name="maxEdge"/>; the face's pieces.</summary>
    private static (PolygonMesh Mesh, int[] Top) Panel(double maxEdge, bool bottomToo = false)
    {
        var (built, errors) = Primitives.Build(Primitives.Box(new Vector3(0.3f, 0.02f, 0.225f), Vector3.Zero));
        Assert.True(built is not null, string.Join("; ", errors));
        var faces = bottomToo ? [Facing(built!, Up), Facing(built!, -Up)] : new[] { Facing(built!, Up) };
        var mesh = Ok(Tessellation.Tessellate(built!, maxEdge, faces));
        return (mesh, [.. Pieces(mesh, faces[0])]);
    }

    private static (PolygonMesh, int[]) Tessellated(PolygonMesh mesh, int face, double maxEdge)
    {
        var result = Ok(Tessellation.Tessellate(mesh, maxEdge, [face]));
        return (result, [.. Pieces(result, face)]);
    }

    private static int Facing(PolygonMesh mesh, Vector3 n) => mesh.LiveFaces.Single(f => Vector3.Dot(mesh.FaceNormal(f), n) > 0.999f);

    /// <summary>The live faces facing the way <paramref name="face"/> does and touching it through other such faces.</summary>
    private static IEnumerable<int> Pieces(PolygonMesh mesh, int face)
    {
        var n = mesh.FaceNormal(face);
        return mesh.LiveFaces.Where(f => Vector3.Dot(mesh.FaceNormal(f), n) > 0.999f
            && Vector3.Dot(mesh.Vertices[mesh.Faces[f].Corners[0]] - mesh.Vertices[mesh.Faces[face].Corners[0]], n) is > -1e-6f and < 1e-6f);
    }

    private static (PolygonMesh Mesh, BulgeReport Report) Run(PolygonMesh mesh, IReadOnlyCollection<int> faces, BulgeShape shape, Vector3? axis = null)
    {
        var result = Bulge.Apply(mesh, faces, shape, axis, out var report);
        Assert.True(result.Succeeded, string.Join("; ", result.Errors));
        return (result.Mesh!, report!);
    }

    private static IEnumerable<int> VerticesOf(PolygonMesh mesh, IEnumerable<int> faces) => faces.SelectMany(f => mesh.Faces[f].Corners).Distinct();

    /// <summary>The patch's rim as the spec gives it: every corner of a live face outside it, and every vertex on an open edge of it.</summary>
    private static HashSet<int> Rim(PolygonMesh mesh, IReadOnlyCollection<int> faces)
    {
        var inside = faces.ToHashSet();
        var rim = mesh.LiveFaces.Where(f => !inside.Contains(f)).SelectMany(f => mesh.Faces[f].Corners).ToHashSet();
        foreach (var e in mesh.Topology.Edges)
            if (e.Faces.Count(u => inside.Contains(u.Face)) == 1) { rim.Add(e.Lo); rim.Add(e.Hi); }
        var mine = VerticesOf(mesh, faces).ToHashSet();
        return rim.Where(mine.Contains).ToHashSet();
    }

    private static (int, int, int) Bits(Vector3 v) => (BitConverter.SingleToInt32Bits(v.X), BitConverter.SingleToInt32Bits(v.Y), BitConverter.SingleToInt32Bits(v.Z));

    private static void RimUnmoved(PolygonMesh before, PolygonMesh after, IReadOnlyCollection<int> faces)
    {
        var rim = Rim(before, faces);
        Assert.NotEmpty(rim);
        foreach (var v in rim) Assert.Equal(Bits(before.Vertices[v]), Bits(after.Vertices[v]));
    }

    /// <summary>The spherical cap through a rim of radius <paramref name="r0"/> with depth <paramref name="d"/>, at distance r from its axis.</summary>
    private static double Cap(double r0, double d, double r)
    {
        var rs = (r0 * r0 + d * d) / (2 * Math.Abs(d));
        return Math.Sign(d) * (Math.Sqrt(rs * rs - r * r) - (rs - Math.Abs(d)));
    }

    [Fact]
    public void The_disc_domed_in_is_the_spherical_cap_through_its_rim_with_its_rim_unmoved()
    {
        var (disc, cap) = Disc();
        var (bent, report) = Run(disc, cap, new BulgeShape(BulgeProfile.Dome, Depth: KeyDepth));
        var patch = Assert.Single(report.Patches);
        Assert.Equal(KeyDepth, patch.Depth);
        Assert.True(Vector3.Distance(Up, patch.Axis) < 1e-6f);

        var worst = 0.0;
        var deepest = 0.0;
        foreach (var v in VerticesOf(disc, cap))
        {
            var x = disc.Vertices[v];
            var offset = (double)bent.Vertices[v].Y - x.Y;
            var r = Math.Min(DiscRadius, Math.Sqrt((double)x.X * x.X + (double)x.Z * x.Z));
            worst = Math.Max(worst, Math.Abs(offset - Cap(DiscRadius, KeyDepth, r)));
            if (Math.Abs(offset) > Math.Abs(deepest)) deepest = offset;
        }
        output.WriteLine($"disc: {patch.Vertices} vertices, R {patch.Radius:G6}, worst off the cap {worst / Math.Abs(KeyDepth):P3} of |d|, deepest {deepest:G9}, {patch.Iterations} CG steps");
        Assert.True(worst <= 0.005 * Math.Abs(KeyDepth), $"worst {worst / Math.Abs(KeyDepth):P3} of |d| off the cap");
        Assert.True(Math.Abs(deepest - KeyDepth) <= 1e-6, $"deepest {deepest}");
        RimUnmoved(disc, bent, cap);

        var rs = (DiscRadius * DiscRadius + KeyDepth * KeyDepth) / (2 * Math.Abs(KeyDepth));
        var analytic = -Math.Asin(DiscRadius / rs) * 180 / Math.PI;
        output.WriteLine($"disc rim angle {patch.RimAngle:G6} against the cap's {analytic:G6}");
        Assert.True(Math.Abs(patch.RimAngle - analytic) <= 0.01 * Math.Abs(analytic), $"rim angle {patch.RimAngle} against {analytic}");
    }

    [Fact]
    public void The_panel_domed_out_reaches_its_depth_with_its_rim_unmoved_and_reads_one_rim_angle_at_two_tessellations()
    {
        var angles = new List<double>();
        foreach (var maxEdge in new[] { 0.01, 0.0025 })
        {
            var (panel, top) = Panel(maxEdge);
            var (bent, report) = Run(panel, top, new BulgeShape(BulgeProfile.Dome, Depth: PanelDepth));
            var patch = Assert.Single(report.Patches);
            var deepest = VerticesOf(panel, top).Max(v => (double)bent.Vertices[v].Y - panel.Vertices[v].Y);
            output.WriteLine($"panel at {maxEdge}: {patch.Vertices} vertices, R {patch.Radius:G6}, rim angle {patch.RimAngle:G6}, deepest {deepest:G9}, {patch.Iterations} CG steps");
            Assert.True(Math.Abs(deepest - PanelDepth) <= 1e-6, $"deepest {deepest}");
            Assert.Empty(report.Warnings);
            RimUnmoved(panel, bent, top);
            angles.Add(patch.RimAngle);
        }
        Assert.True(Math.Abs(angles[0] - angles[1]) <= 0.01 * Math.Abs(angles[1]), $"rim angles {angles[0]} and {angles[1]}");
    }

    [Fact]
    public void A_rim_angle_call_reports_that_angle_and_the_depth_it_made()
    {
        var (panel, top) = Panel(0.01);
        var (bent, report) = Run(panel, top, new BulgeShape(BulgeProfile.Dome, RimAngle: 5));
        var patch = Assert.Single(report.Patches);
        Assert.True(Math.Abs(patch.RimAngle - 5) <= 0.01, $"rim angle {patch.RimAngle}");
        var deepest = VerticesOf(panel, top).Max(v => (double)bent.Vertices[v].Y - panel.Vertices[v].Y);
        Assert.True(Math.Abs(deepest - patch.Depth) <= 1e-6, $"deepest {deepest} against {patch.Depth}");

        // The depth it reports, given back as depth, reads the same angle.
        var (_, again) = Run(panel, top, new BulgeShape(BulgeProfile.Dome, Depth: patch.Depth));
        Assert.True(Math.Abs(again.Patches[0].RimAngle - 5) <= 0.01);

        var (disc, cap) = Disc();
        var (_, dished) = Run(disc, cap, new BulgeShape(BulgeProfile.Dome, RimAngle: -8));
        Assert.True(Math.Abs(dished.Patches[0].RimAngle + 8) <= 0.01, $"rim angle {dished.Patches[0].RimAngle}");
        Assert.True(dished.Patches[0].Depth < 0);
    }

    [Fact]
    public void Smooth_meets_the_rim_flat_and_reaches_its_depth()
    {
        var (panel, top) = Panel(0.0025);
        var (smooth, report) = Run(panel, top, new BulgeShape(BulgeProfile.Smooth, Depth: PanelDepth));
        Assert.Equal(0, report.Patches[0].RimAngle);
        var deepest = VerticesOf(panel, top).Max(v => (double)smooth.Vertices[v].Y - panel.Vertices[v].Y);
        Assert.True(Math.Abs(deepest - PanelDepth) <= 1e-6, $"deepest {deepest}");
        RimUnmoved(panel, smooth, top);
    }

    /// <summary>
    /// Smooth is d (3û² − 2û³) of the same membrane as the dome, at every vertex: û is read back from the dome's offsets by
    /// inverting its formula, so a profile flat at the rim but not at the top (d û²), or with any rim slope, fails here.
    /// </summary>
    [Fact]
    public void Smooth_is_the_flat_ended_cubic_of_the_domes_membrane_at_every_vertex()
    {
        var (panel, top) = Panel(0.01);
        var (smooth, _) = Run(panel, top, new BulgeShape(BulgeProfile.Smooth, Depth: PanelDepth));
        var (dome, report) = Run(panel, top, new BulgeShape(BulgeProfile.Dome, Depth: PanelDepth));
        var r = report.Patches[0].Radius;
        var rs = (r * r + PanelDepth * PanelDepth) / (2 * PanelDepth);
        var worst = 0.0;
        foreach (var v in VerticesOf(panel, top))
        {
            var offset = (double)dome.Vertices[v].Y - panel.Vertices[v].Y;
            var h = 1 - (rs * rs - Math.Pow(offset + rs - PanelDepth, 2)) / (r * r);
            var want = PanelDepth * (3 * h * h - 2 * h * h * h);
            worst = Math.Max(worst, Math.Abs((double)smooth.Vertices[v].Y - panel.Vertices[v].Y - want));
        }
        output.WriteLine($"smooth against d (3û² − 2û³): worst {worst / PanelDepth:P4} of d");
        // Positions are floats near 0.1 m (a step of 7.5e-9 m); the inversion amplifies the dome's rounding by at most dû/d(offset).
        Assert.True(worst <= 1e-4 * PanelDepth, $"worst {worst / PanelDepth:P4} of d");
    }

    /// <summary>
    /// Smooth meets the rim flat: the steepest slope of an edge leaving the rim falls in step with the edge length as the mesh
    /// refines (halving each time it does), and stays under 3 |d| (1.1 g)² L, where g is the rim slope of û the dome reads
    /// (|d| (3û² − 2û³) over an edge of length L from the rim, with û at its inner end at most 1.1 g L: the 10 % is the
    /// most a single rim vertex's flux read over the windowed one, 9 % on the disc). The dome's stays at its rim angle's.
    /// </summary>
    [Fact]
    public void Smooth_meets_the_rim_flat_its_rim_slope_falling_with_the_edge_length()
    {
        var slopes = new List<double>();
        foreach (var maxEdge in new[] { 0.01, 0.005, 0.0025 })
        {
            var (panel, top) = Panel(maxEdge);
            var (smooth, _) = Run(panel, top, new BulgeShape(BulgeProfile.Smooth, Depth: PanelDepth));
            var (dome, report) = Run(panel, top, new BulgeShape(BulgeProfile.Dome, Depth: PanelDepth));
            var patch = report.Patches[0];
            var (r, t) = (patch.Radius, Math.Tan(patch.RimAngle * Math.PI / 180));
            var g = t * (r * r - PanelDepth * PanelDepth) / (r * r * PanelDepth);
            var rim = Rim(panel, top);
            var inside = top.ToHashSet();
            var leaving = panel.Topology.Edges.Where(e => rim.Contains(e.Lo) != rim.Contains(e.Hi) && e.Faces.Any(u => inside.Contains(u.Face))).ToList();
            double Slope(PolygonMesh bent, MeshEdge e) =>
                Math.Abs((double)bent.Vertices[e.Lo].Y - panel.Vertices[e.Lo].Y - bent.Vertices[e.Hi].Y + panel.Vertices[e.Hi].Y)
                / Vector3.Distance(panel.Vertices[e.Lo], panel.Vertices[e.Hi]);
            var longest = leaving.Max(e => (double)Vector3.Distance(panel.Vertices[e.Lo], panel.Vertices[e.Hi]));
            var (s, d) = (leaving.Max(e => Slope(smooth, e)), leaving.Max(e => Slope(dome, e)));
            var bound = 3 * PanelDepth * Math.Pow(1.1 * g, 2) * longest;
            output.WriteLine($"at {maxEdge}: smooth {s:G4} (bound {bound:G4}, L {longest:G4}, g {g:G4}), dome {d:G4} against tan(rim angle) {t:G4}");
            Assert.True(s <= bound, $"at {maxEdge}: smooth {s} over {bound}");
            Assert.True(d > 0.8 * t, $"at {maxEdge}: dome {d} against {t}");
            slopes.Add(s);
        }
        for (var i = 1; i < slopes.Count; i++)
            Assert.True(slopes[i] <= 0.6 * slopes[i - 1], $"smooth's rim slope {slopes[i]} after {slopes[i - 1]}: not falling with the edge");
    }

    [Fact]
    public void A_turned_panel_gives_the_same_offsets_along_its_axis()
    {
        var (panel, top) = Panel(0.01);
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI / 6) * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 6);
        var turned = panel.WithVertices([.. panel.Vertices.Select(v => Vector3.Transform(v, turn))]);
        var shape = new BulgeShape(BulgeProfile.Dome, Depth: PanelDepth);
        var (plain, _) = Run(panel, top, shape);
        var (bent, report) = Run(turned, top, shape);
        var axis = Vector3.Transform(Up, turn);
        Assert.True(Vector3.Distance(axis, report.Patches[0].Axis) < 1e-5f);
        foreach (var v in VerticesOf(panel, top))
        {
            var want = (double)plain.Vertices[v].Y - panel.Vertices[v].Y;
            var got = (double)Vector3.Dot(bent.Vertices[v] - turned.Vertices[v], axis);
            Assert.True(Math.Abs(want - got) <= 1e-4 * PanelDepth, $"vertices[{v}]: {got} against {want}");
        }
    }

    [Fact]
    public void Two_patches_each_get_their_own_axis_and_the_depth()
    {
        var (panel, top) = Panel(0.02, bottomToo: true);
        var bottom = Pieces(panel, Facing(Primitives.Build(Primitives.Box(new Vector3(0.3f, 0.02f, 0.225f), Vector3.Zero)).Mesh!, -Up)).ToArray();
        Assert.NotEmpty(bottom);
        var (bent, report) = Run(panel, [.. top, .. bottom], new BulgeShape(BulgeProfile.Dome, Depth: PanelDepth));
        Assert.Equal(2, report.Patches.Count);
        var axes = report.Patches.Select(p => p.Axis.Y).Order().ToArray();
        Assert.True(axes[0] < -0.9999f && axes[1] > 0.9999f);
        foreach (var p in report.Patches)
        {
            var deepest = VerticesOf(panel, p.Faces).Max(v => (double)Vector3.Dot(bent.Vertices[v] - panel.Vertices[v], p.Axis));
            Assert.True(Math.Abs(deepest - PanelDepth) <= 1e-6, $"deepest {deepest}");
            Assert.Equal(PanelDepth, p.Depth);
        }
    }

    [Fact]
    public void Ids_faces_and_every_layer_are_kept_and_only_positions_change()
    {
        var (panel, top) = Panel(0.02);
        var styled = panel
            .WithStyle(FaceStyle.None.WithGroup("glass", top).WithColour(top, "#336699").WithMaterial(top.Take(3), "glass"))
            .WithWeights(VertexWeights.Of(VerticesOf(panel, top).Select(v => KeyValuePair.Create(v, new[] { new Influence(0, 1) }))));
        var (bent, _) = Run(styled, top, new BulgeShape(BulgeProfile.Dome, Depth: PanelDepth));
        Assert.Equal(styled.Vertices.Count, bent.Vertices.Count);
        Assert.Equal(styled.Faces.Count, bent.Faces.Count);
        for (var f = 0; f < styled.Faces.Count; f++)
        {
            Assert.Equal(styled.Faces[f].Loop, bent.Faces[f].Loop);
            Assert.Equal(styled.Faces[f].Holes.Count, bent.Faces[f].Holes.Count);
            Assert.Equal(styled.Uvs!.Of(f), bent.Uvs!.Of(f));
        }
        Assert.NotEmpty(styled.Uvs!.Seams);
        Assert.Equal(styled.Uvs.Seams, bent.Uvs!.Seams);
        Assert.Equal(styled.Style!.Colours, bent.Style!.Colours);
        Assert.Equal(styled.Style.Materials, bent.Style.Materials);
        Assert.Equal(styled.Style.Groups.Select(g => (g.Name, string.Join(",", g.Faces))), bent.Style.Groups.Select(g => (g.Name, string.Join(",", g.Faces))));
        for (var v = 0; v < styled.Vertices.Count; v++) Assert.Equal(styled.Weights!.Of(v), bent.Weights!.Of(v));
        Assert.Equal(CarveFile.Write(styled.WithStyle(null).WithWeights(null)), CarveFile.Write(bent.WithStyle(null).WithWeights(null).WithVertices(styled.Vertices)));
    }

    [Fact]
    public void The_edit_is_one_result_and_leaves_the_mesh_it_was_given_as_it_was_so_undo_restores_it_bit_for_bit()
    {
        var (panel, top) = Panel(0.02);
        var before = CarveFile.Write(panel);
        var positions = panel.Vertices.Select(Bits).ToArray();
        var result = Bulge.Apply(panel, top, new BulgeShape(BulgeProfile.Dome, Depth: PanelDepth), null, out _);
        Assert.True(result.Succeeded);
        Assert.Equal(VerticesOf(panel, top).Except(Rim(panel, top)).Order(), result.MovedVertices);
        Assert.Empty(result.NewVertices);
        Assert.Empty(result.NewFaces);
        Assert.Equal(before, CarveFile.Write(panel));
        Assert.Equal(positions, panel.Vertices.Select(Bits));
    }

    public static TheoryData<string, string> Refusals() => new()
    {
        { "empty", "faces" },
        { "unknown", "faces[100000]" },
        { "dead", "faces[0]" },
        { "both", "depth" },
        { "neither", "depth" },
        { "depth zero", "depth" },
        { "depth nan", "depth" },
        { "depth infinite", "depth" },
        { "rim_angle zero", "rim_angle" },
        { "rim_angle nan", "rim_angle" },
        { "rim_angle 90", "rim_angle" },
        { "rim_angle -95", "rim_angle" },
        { "rim_angle smooth", "rim_angle" },
        { "past a hemisphere", "depth" },
        { "no vertex off the rim", "faces" },
        { "axis zero", "axis" },
        { "axis nan", "axis" },
        { "closed", "faces" },
        { "normals cancel", "axis" },
        { "axis along the patch", "axis" },
        { "profile undefined", "profile" },
        { "rim_angle with no rim edge", "rim_angle" },
    };

    [Theory]
    [MemberData(nameof(Refusals))]
    public void Each_refusal_names_its_argument_and_changes_nothing(string rule, string element)
    {
        var (panel, top) = Panel(0.05);
        var mesh = panel;
        IReadOnlyCollection<int> faces = top;
        var shape = new BulgeShape(BulgeProfile.Dome, Depth: PanelDepth);
        Vector3? axis = null;
        switch (rule)
        {
            case "empty": faces = []; break;
            case "unknown": faces = [100000]; break;
            case "dead": mesh = Ok(MeshDelete.Delete(panel, null, [0])); faces = [0]; break;
            case "both": shape = shape with { RimAngle = 5 }; break;
            case "neither": shape = shape with { Depth = null }; break;
            case "depth zero": shape = shape with { Depth = 0 }; break;
            case "depth nan": shape = shape with { Depth = double.NaN }; break;
            case "depth infinite": shape = shape with { Depth = double.PositiveInfinity }; break;
            case "rim_angle zero": shape = new(BulgeProfile.Dome, RimAngle: 0); break;
            case "rim_angle nan": shape = new(BulgeProfile.Dome, RimAngle: double.NaN); break;
            case "rim_angle 90": shape = new(BulgeProfile.Dome, RimAngle: 90); break;
            case "rim_angle -95": shape = new(BulgeProfile.Dome, RimAngle: -95); break;
            case "rim_angle smooth": shape = new(BulgeProfile.Smooth, RimAngle: 5); break;
            case "past a hemisphere": shape = shape with { Depth = -1 }; break;
            case "no vertex off the rim":
                mesh = Primitives.Build(Primitives.Box(new Vector3(0.3f, 0.02f, 0.225f), Vector3.Zero)).Mesh!;
                faces = [Facing(mesh, Up)];
                break;
            case "axis zero": axis = Vector3.Zero; break;
            case "axis nan": axis = new Vector3(float.NaN, 0, 0); break;
            case "closed": faces = [.. mesh.LiveFaces]; break;
            case "normals cancel":
                mesh = Primitives.Build(Primitives.Cylinder(0.1f, 0.2f, 16, 4, Vector3.Zero)).Mesh!;
                faces = [.. mesh.LiveFaces.Where(f => Math.Abs(mesh.FaceNormal(f).Y) < 0.01f)];
                break;
            case "axis along the patch": axis = Vector3.UnitX; break;
            case "profile undefined": shape = shape with { Profile = (BulgeProfile)7 }; break;
            case "rim_angle with no rim edge":
                (mesh, faces) = DoubledFan();
                shape = new(BulgeProfile.Dome, RimAngle: 10);
                break;
        }
        var before = CarveFile.Write(mesh);
        var result = Bulge.Apply(mesh, faces, shape, axis, out var report);
        Assert.False(result.Succeeded);
        Assert.Null(report);
        output.WriteLine($"{rule}: {string.Join("; ", result.Errors)}");
        Assert.Contains(result.Errors, e => e.Element == element);
        Assert.Equal(before, CarveFile.Write(mesh));
        // The box's top has no solve, so 2R is its 4A / P = 4 (0.3 x 0.225) / 1.05 and the max_edge is a tenth of it.
        if (rule == "no vertex off the rim") Assert.Contains(result.Errors, e => e.Message.Contains(Invariant($"tessellate it first, e.g. max_edge {4 * 0.3 * 0.225 / 1.05 / 10:G3}")));
        if (rule == "rim_angle with no rim edge") Assert.Contains(result.Errors, e => e.Message.Contains("its rim has no edge to leave by; give depth"));
        if (rule == "profile undefined") Assert.Contains(result.Errors, e => e.Message == "7 is not dome or smooth");
        if (rule == "past a hemisphere") Assert.Contains(result.Errors, e => e.Message.Contains("largest dome depth is"));
    }

    [Fact]
    public void A_selection_over_the_budget_is_refused_before_any_work()
    {
        var grid = Grid(450, 450);
        Assert.True(grid.Vertices.Count > Bulge.Budget);
        var result = Bulge.Apply(grid, [.. grid.LiveFaces], new BulgeShape(BulgeProfile.Dome, Depth: 0.01), null, out _);
        var error = Assert.Single(result.Errors);
        Assert.Equal("faces", error.Element);
        Assert.Contains("200,000", error.Message);
    }

    [Fact]
    public void A_coarse_patch_is_bulged_with_a_warning_naming_tessellate_and_a_max_edge()
    {
        var (panel, top) = Panel(0.1);
        var (_, report) = Run(panel, top, new BulgeShape(BulgeProfile.Dome, Depth: PanelDepth));
        var warning = Assert.Single(report.Warnings);
        output.WriteLine(warning);
        Assert.Contains("is coarse", warning);
        Assert.Contains("tessellate it first, e.g. max_edge", warning);
    }

    /// <summary>
    /// The spec's numbers: coarse when the longest edge is over a quarter of 2R, and the warning's max_edge is 2R/10. Square
    /// grids of 0.25 m quads, 2 to 6 across: the smaller ones are coarse and the larger not, each by those numbers.
    /// </summary>
    [Fact]
    public void The_coarse_warning_is_given_past_a_quarter_of_2R_and_names_2R_over_10()
    {
        var (coarse, fine) = (0, 0);
        foreach (var n in new[] { 2, 3, 4, 5, 6 })
        {
            var grid = Grid(n, n);
            var (_, report) = Run(grid, [.. grid.LiveFaces], new BulgeShape(BulgeProfile.Dome, Depth: 0.01));
            var patch = Assert.Single(report.Patches);
            var twoR = 2 * patch.Radius;
            const double longest = 0.25;
            var warnings = report.Warnings.Where(w => w.Contains("coarse")).ToList(); // the quads' non-planar warning aside
            output.WriteLine($"{n} x {n}: 2R {twoR:G6}, {string.Join("; ", warnings)}");
            if (longest > twoR / 4)
            {
                coarse++;
                var warning = Assert.Single(warnings);
                Assert.Contains(Invariant($"its longest edge is {longest:G3} m, over a quarter of its width 2R = {twoR:G3} m"), warning);
                Assert.Contains(Invariant($"tessellate it first, e.g. max_edge {twoR / 10:G3}"), warning);
            }
            else
            {
                fine++;
                Assert.Empty(warnings);
            }
        }
        Assert.True(coarse > 0 && fine > 0, $"{coarse} coarse and {fine} not: the grids do not straddle the threshold");
    }

    [Fact]
    public void A_patch_whose_triangles_face_both_ways_across_the_axis_is_refused_as_folded()
    {
        var grid = Grid(4, 4);
        var flipped = grid.Faces.Select((f, i) => i == 5 ? f.Loop.Reverse().ToArray() : f.Loop.ToArray()).ToList();
        var mesh = Make(grid.Vertices, flipped);
        var result = Bulge.Apply(mesh, [.. mesh.LiveFaces], new BulgeShape(BulgeProfile.Dome, Depth: 0.01), Vector3.UnitZ, out var report);
        Assert.Null(report);
        var error = Assert.Single(result.Errors);
        output.WriteLine(error.ToString());
        Assert.Equal("axis", error.Element);
        Assert.Contains("folds over itself across the axis: 2 of its 32 triangles face the other way from the rest", error.Message);
    }

    [Fact]
    public void An_axis_given_against_the_faces_bends_the_patch_along_the_axis_as_given()
    {
        var (panel, top) = Panel(0.01);
        var (down, reportDown) = Run(panel, top, new BulgeShape(BulgeProfile.Dome, Depth: PanelDepth), -Up);
        var (dished, reportDished) = Run(panel, top, new BulgeShape(BulgeProfile.Dome, Depth: -PanelDepth), Up);
        var (patchDown, patchDished) = (Assert.Single(reportDown.Patches), Assert.Single(reportDished.Patches));
        Assert.Equal(-Up, patchDown.Axis);
        Assert.Equal(PanelDepth, patchDown.Depth);
        Assert.Equal(patchDished.RimAngle, -patchDown.RimAngle, 1e-9);
        foreach (var v in VerticesOf(panel, top))
        {
            var (a, b) = ((double)down.Vertices[v].Y - panel.Vertices[v].Y, (double)dished.Vertices[v].Y - panel.Vertices[v].Y);
            Assert.True(Math.Abs(a - b) <= 1e-4 * PanelDepth, $"vertices[{v}]: {a} against {b}");
        }
        Assert.True(VerticesOf(panel, top).Min(v => (double)down.Vertices[v].Y - panel.Vertices[v].Y) < -0.999 * PanelDepth);
        RimUnmoved(panel, down, top);

        // A rim_angle call reads the same way: along the given axis, signed like depth.
        var (_, angled) = Run(panel, top, new BulgeShape(BulgeProfile.Dome, RimAngle: 5), -Up);
        Assert.True(Math.Abs(angled.Patches[0].RimAngle - 5) <= 0.01 && angled.Patches[0].Depth > 0);
    }

    [Fact]
    public void Two_patches_facing_opposite_ways_under_one_axis_both_move_along_it()
    {
        var (panel, top) = Panel(0.02, bottomToo: true);
        var bottom = Pieces(panel, Facing(Primitives.Build(Primitives.Box(new Vector3(0.3f, 0.02f, 0.225f), Vector3.Zero)).Mesh!, -Up)).ToArray();
        var (bent, report) = Run(panel, [.. top, .. bottom], new BulgeShape(BulgeProfile.Dome, Depth: PanelDepth), Up);
        Assert.Equal(2, report.Patches.Count);
        foreach (var p in report.Patches)
        {
            Assert.Equal(Up, p.Axis);
            Assert.Equal(PanelDepth, p.Depth);
            var deepest = VerticesOf(panel, p.Faces).Max(v => (double)bent.Vertices[v].Y - panel.Vertices[v].Y);
            Assert.True(Math.Abs(deepest - PanelDepth) <= 1e-6, $"deepest {deepest}");
            RimUnmoved(panel, bent, p.Faces);
        }
    }

    /// <summary>An 8 x 8 grid of 0.25 m quads with the faces <paramref name="cut"/> (by column and row) left out.</summary>
    private static (PolygonMesh, int[]) GridWithout(int n, Func<int, int, bool> cut)
    {
        var grid = Grid(n, n);
        return (grid, [.. grid.LiveFaces.Where(f => !cut(f % n, f / n))]);
    }

    public static TheoryData<string> NonConvex() => ["L", "hole"];

    [Theory]
    [MemberData(nameof(NonConvex))]
    public void Rim_angle_is_refused_on_an_outline_with_a_reentrant_corner_or_a_hole_and_depth_is_not(string outline)
    {
        var (mesh, faces) = outline == "L" ? GridWithout(8, (i, j) => i >= 4 && j >= 4) : GridWithout(20, (i, j) => i is 9 or 10 && j is 9 or 10);
        var before = CarveFile.Write(mesh);
        var result = Bulge.Apply(mesh, faces, new BulgeShape(BulgeProfile.Dome, RimAngle: 10), null, out var report);
        Assert.Null(report);
        var error = Assert.Single(result.Errors);
        output.WriteLine(error.ToString());
        Assert.Equal("rim_angle", error.Element);
        Assert.StartsWith("cannot be held on patch 0 (faces 0, 1, 2", error.Message);
        Assert.Contains(outline == "L" ? "a re-entrant corner" : "a hole (an inner rim)", error.Message);
        Assert.EndsWith("give depth", error.Message);
        Assert.Equal(before, CarveFile.Write(mesh));
        Run(mesh, faces, new BulgeShape(BulgeProfile.Dome, Depth: 0.1));
    }

    /// <summary>A 5 x 5 grid with cells (2,2) and (3,3) left out: the two holes meet at one vertex,
    /// so the one edge-connected patch's outline passes through it twice.</summary>
    [Fact]
    public void Rim_angle_is_refused_on_an_outline_that_touches_itself_at_a_vertex_and_depth_is_not()
    {
        var (mesh, faces) = GridWithout(5, (i, j) => (i == 2 && j == 2) || (i == 3 && j == 3));
        var before = CarveFile.Write(mesh);
        var result = Bulge.Apply(mesh, faces, new BulgeShape(BulgeProfile.Dome, RimAngle: 10), null, out var report);
        Assert.Null(report);
        var error = Assert.Single(result.Errors);
        output.WriteLine(error.ToString());
        Assert.Equal("rim_angle", error.Element);
        Assert.StartsWith("cannot be held on patch 0", error.Message);
        Assert.Contains("its outline touches itself at vertices[", error.Message);
        Assert.EndsWith("give depth", error.Message);
        Assert.Equal(before, CarveFile.Write(mesh));
        Run(mesh, faces, new BulgeShape(BulgeProfile.Dome, Depth: 0.1));
    }

    [Fact]
    public void Rim_angle_is_held_on_a_convex_square_the_disc_and_the_panel_at_every_tessellation()
    {
        var square = Grid(8, 8);
        Assert.True(Math.Abs(Run(square, [.. square.LiveFaces], new BulgeShape(BulgeProfile.Dome, RimAngle: 10)).Report.Patches[0].RimAngle - 10) <= 0.01);
        var (disc, cap) = Disc();
        Assert.True(Math.Abs(Run(disc, cap, new BulgeShape(BulgeProfile.Dome, RimAngle: 10)).Report.Patches[0].RimAngle - 10) <= 0.01);
        foreach (var maxEdge in new[] { 0.05, 0.01, 0.0025 })
        {
            var (panel, top) = Panel(maxEdge);
            Assert.True(Math.Abs(Run(panel, top, new BulgeShape(BulgeProfile.Dome, RimAngle: 10)).Report.Patches[0].RimAngle - 10) <= 0.01);
        }
    }

    private static PolygonMesh Translated(PolygonMesh mesh, float distance) =>
        mesh.WithVertices([.. mesh.Vertices.Select(v => v + new Vector3(distance, 0, distance))]);

    /// <summary>The float-grid rule (RV-184): far from the origin the vertices' own rounding turns a fine round outline by
    /// more than 1 degree, so a turn counts only past 2 s over the shorter edge; a real corner still does.</summary>
    [Theory]
    [InlineData(100f)]
    [InlineData(1000f)]
    public void The_disc_is_held_far_from_the_origin_and_an_L_is_still_refused(float distance)
    {
        var (disc, cap) = Disc();
        var far = Run(Translated(disc, distance), cap, new BulgeShape(BulgeProfile.Dome, RimAngle: 10));
        Assert.True(Math.Abs(far.Report.Patches[0].RimAngle - 10) <= 0.01);

        var (grid, faces) = GridWithout(8, (i, j) => i >= 4 && j >= 4);
        var result = Bulge.Apply(Translated(grid, distance), faces, new BulgeShape(BulgeProfile.Dome, RimAngle: 10), null, out var report);
        Assert.Null(report);
        Assert.Contains("a re-entrant corner", Assert.Single(result.Errors).Message);
    }

    /// <summary>
    /// The size of the float-grid allowance: a 4 x 4 grid of 0.5 mm cells at 100 m has an allowance 2 s over the edge well past
    /// 1 degree, so the 1 degree floor alone would refuse its rounding noise (the disc below), and an inward corner of 6
    /// degrees, a few times the allowance, is still refused. A spacing 1000 times too large or a factor of 200 for 2 would hold
    /// the corner; a spacing or factor too small would refuse the disc.
    /// </summary>
    [Fact]
    public void The_float_grid_allowance_is_2_s_over_the_shorter_edge()
    {
        const float far = 100, cell = 0.0005f, turn = 6;
        var (disc, cap) = Disc();
        var discFar = Translated(disc, far);
        var shortest = cap.SelectMany(f => discFar.Faces[f].Loop.Zip(discFar.Faces[f].Loop.Skip(1).Append(discFar.Faces[f].Loop[0])))
            .Min(e => Vector3.Distance(discFar.Vertices[e.First], discFar.Vertices[e.Second]));
        var spacing = Bulge.GridSpacing(discFar.Vertices.Max(v => Math.Max(Math.Abs(v.X), Math.Max(Math.Abs(v.Y), Math.Abs(v.Z)))));
        Assert.True(2 * spacing / shortest * 180 / Math.PI > 1.5, "the disc's allowance is not past the 1 degree floor");
        Assert.True(Math.Abs(Run(discFar, cap, new BulgeShape(BulgeProfile.Dome, RimAngle: 10)).Report.Patches[0].RimAngle - 10) <= 0.01);

        var grid = Grid(4, 4);
        var small = grid.WithVertices([.. grid.Vertices.Select(v => v * (cell / 0.25f))]);
        var allowance = 2 * Bulge.GridSpacing(far + 4 * cell) / cell * 180 / Math.PI;
        Assert.InRange(allowance, 1.5, turn / 2);
        var push = (float)(cell * Math.Tan(turn / 2 * Math.PI / 180));
        var bent = small.WithVertices([.. small.Vertices.Select((v, i) => i == 2 ? v + new Vector3(0, push, 0) : v)]);
        var result = Bulge.Apply(Translated(bent, far), [.. bent.LiveFaces], new BulgeShape(BulgeProfile.Dome, RimAngle: 10), null, out _);
        Assert.False(result.Succeeded);
        Assert.Contains("a re-entrant corner", result.Errors.Single().Message);
    }

    /// <summary>
    /// The threshold, 1 degree: a 4 x 4 grid whose bottom middle vertex is pushed in so the outline turns inward there by
    /// 0.5 degrees is held, and by 2 degrees is refused.
    /// </summary>
    [Theory]
    [InlineData(0.5, true)]
    [InlineData(2.0, false)]
    public void An_inward_turn_counts_as_a_reentrant_corner_past_one_degree(double turn, bool held)
    {
        var grid = Grid(4, 4);
        var push = (float)(0.25 * Math.Tan(turn / 2 * Math.PI / 180));
        var mesh = grid.WithVertices([.. grid.Vertices.Select((v, i) => i == 2 ? v + new Vector3(0, push, 0) : v)]);
        var result = Bulge.Apply(mesh, [.. mesh.LiveFaces], new BulgeShape(BulgeProfile.Dome, RimAngle: 10), null, out _);
        output.WriteLine(result.Succeeded ? "held" : string.Join("; ", result.Errors));
        Assert.Equal(held, result.Succeeded);
        if (!held) Assert.Contains("turns inward by 2 degrees at vertices[2] (a re-entrant corner)", result.Errors.Single().Message);
    }

    /// <summary>A fan of four triangles about a middle vertex, laid twice with the same winding, and a triangle outside touching
    /// one corner: every fan edge is used twice, so the patch's rim is that corner alone and has no edge to leave by.</summary>
    private static (PolygonMesh, IReadOnlyCollection<int>) DoubledFan()
    {
        Vector3[] v = [new(0, 0, 0), new(1, 0, 0), new(1, 1, 0), new(0, 1, 0), new(0.5f, 0.5f, 0), new(-1, 0, 0), new(-1, -1, 0)];
        int[][] fan = [[0, 1, 4], [1, 2, 4], [2, 3, 4], [3, 0, 4]];
        return (Make(v, [.. fan, .. fan, [0, 6, 5]]), [0, 1, 2, 3, 4, 5, 6, 7]);
    }

    [Fact]
    public void Faces_of_four_corners_bent_off_their_planes_are_named_as_check_names_them()
    {
        var grid = Grid(4, 4);
        var (_, report) = Run(grid, [.. grid.LiveFaces], new BulgeShape(BulgeProfile.Smooth, Depth: 0.1));
        var warning = Assert.Single(report.Warnings);
        output.WriteLine(warning);
        Assert.Contains("not planar", warning);
        Assert.Contains("faces[", warning);
        Assert.Contains("tessellate", warning);
    }

    [Theory]
    [InlineData(1e-3f)]
    [InlineData(1e-5f)]
    [InlineData(1e-7f)]
    public void A_very_thin_patch_solves_its_dome_refused_past_a_hemisphere_and_smooth_bent(float width)
    {
        // A 1 m strip, a fan of four triangles about a middle vertex, closed by a second fan below.
        Vector3[] v = [new(0, 0, 0), new(1, 0, 0), new(1, width, 0), new(0, width, 0), new(0.5f, width / 2, 0)];
        int[][] f = [[0, 1, 4], [1, 2, 4], [2, 3, 4], [3, 0, 4], [0, 3, 2, 1]];
        var mesh = Make(v, f);
        var result = Bulge.Apply(mesh, [0, 1, 2, 3], new BulgeShape(BulgeProfile.Dome, Depth: 0.004), null, out _);
        output.WriteLine(result.Succeeded ? "bent" : string.Join("; ", result.Errors));
        var smooth = Bulge.Apply(mesh, [0, 1, 2, 3], new BulgeShape(BulgeProfile.Smooth, Depth: 0.004), null, out _);
        output.WriteLine("smooth: " + (smooth.Succeeded ? "bent" : string.Join("; ", smooth.Errors)));
        // Every width PolygonMesh accepts (it refuses these faces as zero area from about 1e-9) solves: a dome of 4 mm is past
        // its hemisphere, named on depth, and smooth bends. "Too thin to solve" guards a solve that fails, which none here does.
        var error = Assert.Single(result.Errors);
        Assert.Equal("depth", error.Element);
        Assert.Contains("is past a hemisphere on patch 0", error.Message);
        Assert.True(smooth.Succeeded, string.Join("; ", smooth.Errors));
    }
}
