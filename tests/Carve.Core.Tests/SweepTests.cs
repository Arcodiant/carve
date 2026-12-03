using System.Numerics;
using Xunit;

namespace Carve.Core.Tests;

/// <summary>T-286: the sweep's counts, closure, winding, mitre, UVs in metres and refusals.</summary>
[Trait("Tier", "unit")]
public sealed class SweepTests
{
    private static readonly Vector2[] Square = [new(-0.1f, -0.1f), new(0.1f, -0.1f), new(0.1f, 0.1f), new(-0.1f, 0.1f)];
    private static readonly Vector2[] L = [new(0, 0), new(0.06f, 0), new(0.06f, 0.02f), new(0.02f, 0.02f), new(0.02f, 0.06f), new(0, 0.06f)];
    private static readonly Vector3[] Rect = [new(0, 0, 0), new(1.2f, 0, 0), new(1.2f, 0.8f, 0), new(0, 0.8f, 0)];
    private static readonly Vector3[] Bent = [new(0, 0, 0), new(0.25f, 0, 0), new(0.35f, 0, 0.2f), new(0.35f, 0, 0.45f)];
    private static readonly Vector3 Z = Vector3.UnitZ;

    private static double Shoelace(IReadOnlyList<Vector2> p) => Enumerable.Range(0, p.Count).Sum(c => (double)p[c].X * p[(c + 1) % p.Count].Y - (double)p[(c + 1) % p.Count].X * p[c].Y);

    private static void AssertSound(PolygonMesh mesh, bool interior, bool outwardSolid = true)
    {
        var health = MeshHealth.Create(mesh, [], mesh, interior, tiling: true);
        Assert.True(health.Problems.Count == 0, string.Join("|", health.Problems));
        // Metre UVs repeat a material rather than pack: the sweep is marked tiling, so check says nothing of UV overlap (T-298).
        Assert.Empty(health.Warnings);
        var shell = Assert.Single(health.Shells);
        Assert.True(shell.Closed);
        Assert.True(shell.ConsistentWinding);
        Assert.Equal(outwardSolid, shell.SignedVolume!.Value > 0);
        // Never mirrored: every face's UVs run against its winding, v down.
        for (var f = 0; f < mesh.Faces.Count; f++)
            Assert.True(Shoelace(mesh.Uvs!.Of(f)!) < 0, $"face {f} is mirrored");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_closed_frame_is_closed_wound_either_way_and_mitred_to_the_volume_of_its_centreline(bool inward)
    {
        var mesh = Sweep.Build(Square, Rect, true, Z, inward);
        AssertSound(mesh, inward, !inward);
        Assert.Equal(16, mesh.Faces.Count);
        Assert.Equal(16, mesh.Vertices.Count);
        // A symmetric profile about the centreline: the mitre keeps its thickness, so the volume is area x length (0.04 x 4).
        Assert.Equal(0.04 * 4, Math.Abs(MeshHealth.Create(mesh, [], mesh, inward).Shells[0].SignedVolume!.Value), 1e-4);
        // Each ring is on the bisecting plane of its corner.
        var plane = Vector3.Normalize(Vector3.UnitX + Vector3.UnitY);
        for (var j = 0; j < 4; j++) Assert.Equal(0, Vector3.Dot(mesh.Vertices[4 + j] - Rect[1], plane), 1e-4);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void An_open_handle_is_capped_closed_and_wound_either_way(bool inward)
    {
        var octagon = Enumerable.Range(0, 8).Select(i => new Vector2(0.02f * MathF.Cos(i * MathF.PI / 4), 0.02f * MathF.Sin(i * MathF.PI / 4))).ToArray();
        var mesh = Sweep.Build(octagon, Bent, false, Vector3.UnitY, inward);
        AssertSound(mesh, inward, !inward);
        Assert.Equal(3 * 8 + 2, mesh.Faces.Count);
        Assert.Equal(4 * 8, mesh.Vertices.Count);
        Assert.Equal(8, mesh.Faces[^1].Loop.Count);
    }

    [Fact]
    public void A_concave_cap_is_one_face_and_an_L_swept_open_is_sound()
    {
        var mesh = Sweep.Build(L, Bent, false, Vector3.UnitY, false);
        AssertSound(mesh, false);
        Assert.Equal(6, mesh.Faces[^2].Loop.Count);
    }

    [Fact]
    public void The_metre_UVs_are_the_distance_round_the_outline_and_along_the_centreline()
    {
        var mesh = Sweep.Build(Square, Rect, true, Z, false);
        var all = Enumerable.Range(0, mesh.Faces.Count).SelectMany(f => mesh.Uvs!.Of(f)!).ToArray();
        Assert.Equal(0.8f, all.Max(p => p.X), 1e-4f); // the outline's perimeter
        Assert.Equal(4f, all.Max(p => p.Y), 1e-4f); // the closed path's length
        Assert.Equal(0f, all.Min(p => p.Y), 1e-4f);
        Assert.Equal(0.2f, mesh.Uvs!.Of(0)![1].X - mesh.Uvs!.Of(0)![0].X, 1e-4f);
    }

    [Fact]
    public void Up_decides_the_side_so_a_path_in_the_xz_plane_swept_with_up_y_is_not_the_same_as_up_z()
    {
        var a = Sweep.Build(L, Bent, false, Vector3.UnitY, false);
        var b = Sweep.Build(L, Bent, false, Vector3.UnitY + Vector3.UnitX * 0.01f, false);
        Assert.NotEqual(a.Vertices[1], Sweep.Build(L, Bent, false, -Vector3.UnitY, false).Vertices[1]);
        // The end ring sits square on the last segment (along +z), so outline point (0.06, 0) is 0.06 along that segment's tangent x up.
        foreach (var up in new[] { Vector3.UnitY, -Vector3.UnitY, Vector3.UnitY + Vector3.UnitX * 0.01f })
        {
            var end = Sweep.Build(L, Bent, false, up, false).Vertices[3 * L.Length + 1];
            var side = Vector3.Normalize(Vector3.Cross(Vector3.UnitZ, Vector3.Normalize(up)));
            Assert.True(Vector3.Distance(Bent[3] + 0.06f * side, end) < 1e-5f, $"up {up}: {end}");
        }
        // A tilted up pitches the corners; the split must still give a closed, sound mesh.
        AssertSound(b, false);
    }

    public static TheoryData<string, string> Refusals => new()
    {
        { "square", "outline: 2 points" },
        { "line", "outline: degenerate" },
        { "bowtie", "outline: edges 0 and 2 cross" },
        { "repeat", "outline[1]: repeats outline[0]" },
        { "one", "path: 1 points; at least 2" },
        { "two-closed", "path: 2 points; at least 3 when closed" },
        { "same", "path[1]: repeats path[0]" },
        { "parallel", "path[1]: the segment to path[2] is parallel to up" },
        { "turn", "path[1]: the corner turns 150 degrees; at most 135" },
        { "many", "path: 1025 points; at most 1024" },
        { "zero-up", "up: must be" },
    };

    [Theory]
    [MemberData(nameof(Refusals))]
    public void A_refusal_names_its_argument(string what, string text)
    {
        var (outline, path, closed, up) = what switch
        {
            "square" => (Square[..2], Rect, true, Vector3.UnitZ),
            "line" => ([new Vector2(0, 0), new(1, 0), new(2, 0)], Rect, true, Vector3.UnitZ),
            "bowtie" => ([new Vector2(0, 0), new(2, 0), new(2, 2), new(1, -2)], Rect, true, Vector3.UnitZ),
            "repeat" => ([new Vector2(0, 0), new(0, 0), new(1, 0), new(0, 1)], Rect, true, Vector3.UnitZ),
            "one" => (Square, Rect[..1], false, Vector3.UnitZ),
            "two-closed" => (Square, Rect[..2], true, Vector3.UnitZ),
            "same" => (Square, new[] { Rect[0], Rect[0], Rect[1] }, false, Vector3.UnitZ),
            "parallel" => (Square, new[] { Rect[0], Rect[1], Rect[1] + Vector3.UnitZ }, false, Vector3.UnitZ),
            "turn" => (Square, new[] { Vector3.Zero, new Vector3(1, 0, 0), new Vector3(1 - MathF.Cos(MathF.PI / 6), MathF.Sin(MathF.PI / 6), 0) }, false, Vector3.UnitZ),
            "many" => (Square, Enumerable.Range(0, 1025).Select(i => new Vector3(i, 0, 0)).ToArray(), false, Vector3.UnitZ),
            _ => (Square, Rect, true, Vector3.Zero),
        };
        var errors = Sweep.Problems(outline, path, closed, up);
        Assert.True(errors.Any(e => e.StartsWith(text)), string.Join("|", errors));
        Assert.Throws<ArgumentOutOfRangeException>(() => Sweep.Build(outline, path, closed, up, false));
    }

    [Fact]
    public void A_corner_of_exactly_135_degrees_is_allowed_and_a_straight_run_is_fine()
    {
        var angle = MathF.PI * 135 / 180;
        var path = new[] { Vector3.Zero, new Vector3(1, 0, 0), new Vector3(1, 0, 0) + new Vector3(MathF.Cos(angle), 0, MathF.Sin(angle)) };
        Assert.Empty(Sweep.Problems(Square, path, false, Vector3.UnitY));
        Assert.Empty(Sweep.Problems(Square, [Vector3.Zero, Vector3.UnitX, 2 * Vector3.UnitX], false, Vector3.UnitY));
    }

    /// <summary>A U-bend in the xz plane (heading 0, then turned, then turned again), the middle segment <paramref name="segment"/> long.</summary>
    private static Vector3[] UBend(float turnDegrees, float segment)
    {
        Vector3 Dir(float heading) => new(MathF.Cos(heading * MathF.PI / 180), 0, MathF.Sin(heading * MathF.PI / 180));
        var p1 = Vector3.UnitX;
        var p2 = p1 + segment * Dir(turnDegrees);
        return [Vector3.Zero, p1, p2, p2 + Dir(2 * turnDegrees)];
    }

    [Theory]
    [InlineData(135, 0.3f)]
    [InlineData(90, 0.05f)]
    public void A_segment_too_short_for_its_mitres_is_refused_naming_its_first_point(float turn, float segment)
    {
        var path = UBend(turn, segment);
        Assert.Contains(Sweep.Problems(Square, path, false, Vector3.UnitY), e => e.StartsWith("path[1]: the segment to path[2] is") && e.Contains("too short for the mitres"));
        Assert.Throws<ArgumentOutOfRangeException>(() => Sweep.Build(Square, path, false, Vector3.UnitY, false));
    }

    [Theory]
    [InlineData(135)]
    [InlineData(90)]
    public void The_needed_length_is_exact_just_over_it_builds_with_check_silent_and_just_under_is_refused(float turn)
    {
        // The square is 0.2 wide, so its inside edge travels 0.1 x tan(half the turn) at each end of the middle segment.
        var need = 2 * 0.1f * MathF.Tan(turn * MathF.PI / 360);
        var over = UBend(turn, need * 1.001f);
        Assert.Empty(Sweep.Problems(Square, over, false, Vector3.UnitY));
        AssertSound(Sweep.Build(Square, over, false, Vector3.UnitY, false), false);
        var under = Sweep.Problems(Square, UBend(turn, need * 0.999f), false, Vector3.UnitY);
        Assert.Contains(under, e => e.StartsWith("path[1]: the segment to path[2] is") && e.Contains($"needs more than {GeneratorSupport.F(need)}"));
    }

    [Fact]
    public void Near_degenerate_input_is_refused_by_Problems_and_never_reaches_Build_to_throw()
    {
        // The review's four: a path point 1e-25 from the last, one 1e-20 off a bend, an outline with a point repeated to 1e-30.
        var nearPath = new[] { Vector3.Zero, new Vector3(1e-25f, 0, 0), Vector3.UnitX };
        Assert.Contains(Sweep.Problems(Square, nearPath, false, Vector3.UnitY), e => e.StartsWith("path[1]: repeats path[0]"));
        Assert.Throws<ArgumentOutOfRangeException>(() => Sweep.Build(Square, nearPath, false, Vector3.UnitY, false));
        var nearBend = new[] { Vector3.Zero, new Vector3(1e-20f, 0, 0), new Vector3(1, 0, 1) };
        Assert.Contains(Sweep.Problems(Square, nearBend, false, Vector3.UnitY), e => e.StartsWith("path[1]: repeats path[0]"));
        Vector2[] nearOutline = [new(0, 0), new(1e-30f, 0), new(1, 0), new(1, 1), new(0, 1)];
        Assert.Contains(Sweep.Problems(nearOutline, Rect, true, Z), e => e.StartsWith("outline[1]: repeats outline[0]"));
        Vector2[] tiny = [new(0, 0), new(1e-20f, 0), new(1e-20f, 1e-20f)];
        Assert.Contains(Sweep.Problems(tiny, Rect, true, Z), e => e.StartsWith("outline: far smaller than the path"));
    }

    [Fact]
    public void The_end_cap_reads_upright_from_outside_as_prisms_z0_cap_and_the_start_cap_does()
    {
        var octagon = Enumerable.Range(0, 8).Select(i => new Vector2(0.02f * MathF.Cos(i * MathF.PI / 4), 0.02f * MathF.Sin(i * MathF.PI / 4)) + new Vector2(0.01f, 0)).ToArray();
        foreach (var inward in new[] { false, true })
        {
            var mesh = Sweep.Build(octagon, Bent, false, Vector3.UnitY, inward);
            AssertSound(mesh, inward, !inward);
            // The outward start cap (facing back along the path) is (x, -y); the end cap, facing on, is half a turn from (x, y): (-x, -y). Inward swaps them.
            var (start, end) = (mesh.Faces.Count - 2, mesh.Faces.Count - 1);
            foreach (var (f, mirroredX) in new[] { (start, inward), (end, !inward) })
                for (var c = 0; c < 8; c++)
                {
                    var v = mesh.Faces[f].Loop[c] % 8;
                    Assert.Equal(new Vector2((mirroredX ? -1 : 1) * octagon[v].X, -octagon[v].Y), mesh.Uvs!.Of(f)![c]);
                }
        }
    }

    private static readonly Vector2[] BigL = [new(0, 0), new(0.1f, 0), new(0.1f, 0.02f), new(0.02f, 0.02f), new(0.02f, 0.06f), new(0, 0.06f)];

    [Fact]
    public void A_corner_that_turns_and_pitches_gives_triangles_where_a_side_would_be_non_planar_and_check_is_silent()
    {
        Vector3[] path = [new(0, 0, 0), new(1, 0, 0), new(1.5f, 1, 0), new(1.5f, 2, 0.3f)];
        Assert.Empty(Sweep.Problems(BigL, path, false, Z));
        var mesh = Sweep.Build(BigL, path, false, Z, false);
        AssertSound(mesh, false);
        var sideFaces = mesh.Faces.Take(mesh.Faces.Count - 2).ToArray();
        Assert.All(sideFaces, f => Assert.InRange(f.Loop.Count, 3, 4));
        Assert.Contains(sideFaces, f => f.Loop.Count == 3);
        // Planar quads stay quads: the first segment's six sides have no corner to bend them.
        Assert.All(mesh.Faces.Take(6), f => Assert.Equal(4, f.Loop.Count));
        // The two triangles of a split quad are consecutive and split from its first corner to its third.
        var t = Array.FindIndex(sideFaces, f => f.Loop.Count == 3);
        var shared = mesh.Faces[t].Loop.Intersect(mesh.Faces[t + 1].Loop).ToArray();
        Assert.Equal(2, shared.Length);
        Assert.Equal(BigL.Length + 1, shared.Max() - shared.Min()); // ring a's point j to ring b's point j + 1
    }

    [Fact]
    public void Corners_that_pitch_so_the_rings_twist_across_each_other_are_refused_naming_the_segment_RV_137()
    {
        // RV-137's path: every ring point is still ahead along each segment, so the length rule passes, but a side quad of the
        // segment from path[1] would be a bowtie, and Build threw "face is self-intersecting".
        Vector3[] path = [new(0, 0, 0), new(-0.3909818f, 0.02538343f, 0.47179565f), new(-0.3209718f, 0.01641418f, 0.52389514f), new(-0.38803834f, -0.058132045f, 0.474025f)];
        var problems = Sweep.Problems(L, path, false, Vector3.UnitY);
        Assert.All(problems, p => Assert.Contains("twist across each other", p));
        Assert.Equal(["path[1]: the segment to path[2]", "path[2]: the segment to path[3]"], problems.Select(p => p[..31]));
        Assert.Throws<ArgumentOutOfRangeException>(() => Sweep.Build(L, path, false, Vector3.UnitY, false));
    }

    [Fact]
    public void A_long_segment_between_pitched_corners_can_twist_too_and_is_refused_naming_its_first_point()
    {
        // Two of the randomized check's paths, each refused only for the twist; the length rule alone accepted both.
        foreach (var path in new Vector3[][]
        {
            [new(0f, 0f, 0f), new(0.0066907075f, -0.20401879f, -0.1558027f), new(0.0049840445f, -0.59807336f, 0.1568374f), new(-0.03248848f, -0.81300545f, -0.019633919f)],
            [new(0f, 0f, 0f), new(0.074227795f, -0.11452218f, 0.031963963f), new(-0.23236607f, -0.075555466f, -0.10957876f), new(-0.18640573f, 0.3156153f, -0.103442594f)],
        })
        {
            var problem = Assert.Single(Sweep.Problems(L, path, false, Vector3.UnitY));
            Assert.StartsWith("path[1]: the segment to path[2] is", problem);
            Assert.Contains("twist across each other", problem);
            Assert.Throws<ArgumentOutOfRangeException>(() => Sweep.Build(L, path, false, Vector3.UnitY, false));
        }
    }

    [Fact]
    public void A_plain_bent_path_gives_only_quads()
    {
        var mesh = Sweep.Build(L, Bent, false, Vector3.UnitY, false);
        Assert.All(mesh.Faces.Take(mesh.Faces.Count - 2), f => Assert.Equal(4, f.Loop.Count));
    }

    [Fact]
    public void The_outline_and_the_vertex_count_are_capped_and_a_huge_outline_is_refused_at_once()
    {
        var big = Enumerable.Range(0, 30_000).Select(i => new Vector2(i, 0)).ToArray();
        // Refused on its count alone: no quadratic scan runs over it.
        Assert.Equal(["outline: 30000 points; at most 1024"], Sweep.Problems(big, Rect, true, Z));
        var round = Enumerable.Range(0, 300).Select(i => new Vector2(MathF.Cos(i * MathF.Tau / 300), MathF.Sin(i * MathF.Tau / 300))).ToArray();
        var path = Enumerable.Range(0, 1000).Select(i => new Vector3(i, 0, 0)).ToArray();
        Assert.Contains(Sweep.Problems(round, path, false, Vector3.UnitY), e => e.StartsWith("outline and path: 300 outline points x 1000 path points is 300000 vertices; at most 200000"));
        Assert.Empty(Sweep.Problems(round[..100], path, false, Vector3.UnitY));
    }

    [Fact]
    public void Every_edge_of_the_sweep_is_a_seam()
    {
        foreach (var mesh in new[] { Sweep.Build(Square, Rect, true, Z, false), Sweep.Build(L, Bent, false, Vector3.UnitY, true) })
            foreach (var face in mesh.Faces)
                for (var c = 0; c < face.Loop.Count; c++)
                    Assert.True(mesh.Uvs!.IsSeam(face.Loop[c], face.Loop[(c + 1) % face.Loop.Count]));
    }
}
