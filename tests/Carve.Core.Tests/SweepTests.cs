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
        var health = MeshHealth.Create(mesh, [], mesh, interior);
        Assert.True(health.Problems.Count == 0, string.Join("|", health.Problems));
        // Metre UVs repeat a material rather than pack: the caps share the outline's metres with the sides (and each other), so UV overlap is the only warning (as wall's).
        Assert.All(health.Warnings, w => Assert.Equal(MeshWarningKind.UvOverlap, w.Kind));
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
        Assert.Equal(a.Faces.Count, b.Faces.Count);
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
}
