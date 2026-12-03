using System.Numerics;
using Xunit;

namespace Carve.Core.Tests;

/// <summary>T-285: the prism's counts, closure, winding, UVs in metres and refusals.</summary>
[Trait("Tier", "unit")]
public sealed class PrismTests
{
    private static readonly Vector2[] L = [new(0, 0), new(2, 0), new(2, 1), new(1, 1), new(1, 2), new(0, 2)];
    private static readonly Vector2[] Hole = [new(0.2f, 0.2f), new(0.6f, 0.2f), new(0.6f, 0.6f), new(0.2f, 0.6f)];

    private static Vector2[] Sq(float x, float y, float s) => [new(x, y), new(x + s, y), new(x + s, y + s), new(x, y + s)];


    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void The_prism_is_closed_wound_as_asked_and_check_is_silent(bool inward, bool reversedGiven)
    {
        var outline = reversedGiven ? L.Reverse().ToArray() : L;
        var mesh = Prism.Build(outline, [Hole], 0.4f, inward);
        var health = MeshHealth.Create(mesh, [], mesh, inward, tiling: true);
        Assert.True(health.Problems.Count == 0, string.Join("|", health.Problems));
        // Metre UVs repeat a material rather than pack: the prism is marked tiling, so check says nothing of UV overlap (T-298).
        Assert.Empty(health.Warnings);
        var shell = Assert.Single(health.Shells);
        Assert.True(shell.Closed);
        Assert.Equal((inward ? -1 : 1) * (3 - 0.16) * 0.4, shell.SignedVolume!.Value, 1e-4);
        Assert.Equal(2 + 6 + 4, mesh.Faces.Count);
        Assert.Equal(inward ? -Vector3.UnitZ : Vector3.UnitZ, mesh.FaceNormal(0));
        Assert.Equal(inward ? Vector3.UnitZ : -Vector3.UnitZ, mesh.FaceNormal(1));
    }

    [Fact]
    public void An_unmarked_inward_prism_is_inside_out()
    {
        var health = MeshHealth.Create(Prism.Build(Sq(0, 0, 1), [], 1, true));
        Assert.Contains(health.Problems, p => p.ToString()!.Contains("inside-out"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Every_face_has_metre_UVs_that_read_unmirrored_with_one_area_sign(bool inward)
    {
        var mesh = Prism.Build(Sq(1, 2, 1), [], 0.5f, inward);
        for (var f = 0; f < mesh.Faces.Count; f++)
        {
            var uv = mesh.Uvs!.Of(f)!;
            Assert.True(UvArea.Signed(mesh.Faces[f], uv) < 0, $"face {f}");
            var v = mesh.Faces[f].Loop.Select(i => mesh.Vertices[i]).ToArray();
            for (var k = 0; k < 4; k++)
            {
                // Every UV edge is as long as its 3D edge (metres), so no face is stretched.
                Assert.Equal(Vector3.Distance(v[k], v[(k + 1) % 4]), Vector2.Distance(uv[k], uv[(k + 1) % 4]), 1e-5);
            }
        }

        var sign = inward ? -1 : 1;
        for (var k = 0; k < 4; k++)
        {
            var (a, b) = (mesh.Vertices[mesh.Faces[0].Loop[k]], mesh.Vertices[mesh.Faces[1].Loop[k]]);
            Assert.Equal(new Vector2(sign * a.X, -a.Y), mesh.Uvs!.Of(0)![k]);
            Assert.Equal(new Vector2(-sign * b.X, -b.Y), mesh.Uvs!.Of(1)![k]);
        }
    }

    private static string One(Vector2[] outline, Vector2[][]? holes = null, float depth = 1) => Assert.Single(Prism.Problems(outline, holes ?? [], depth));

    [Fact]
    public void Refusals_name_their_argument()
    {
        Assert.StartsWith("outline: 2 points", One([new(0, 0), new(1, 0)]));
        Assert.StartsWith("outline: point 2", One([new(0, 0), new(1, 0), new(0, 0), new(0, 1)]));
        Assert.StartsWith("outline: the points are all on one line", One([new(0, 0), new(1, 0), new(2, 0)]));
        Assert.StartsWith("outline: crosses itself", One([new(0, 0), new(2, 2), new(2, 0), new(0, 2)]));
        Assert.StartsWith("holes[0]: 2 points", One(Sq(0, 0, 4), [[new(1, 1), new(2, 2)]]));
        Assert.StartsWith("holes[0]: is not inside", One(Sq(0, 0, 4), [Sq(5, 5, 1)]));
        Assert.StartsWith("holes[0]: touches or crosses", One(Sq(0, 0, 4), [Sq(0, 1, 1)]));
        Assert.StartsWith("holes[0]: touches or crosses", One(Sq(0, 0, 4), [Sq(3.5f, 1, 1)]));
        Assert.StartsWith("holes[1]: overlaps or touches holes[0]", One(Sq(0, 0, 8), [Sq(1, 1, 2), Sq(3, 1, 1)]));
        Assert.StartsWith("holes[1]: overlaps", One(Sq(0, 0, 8), [Sq(1, 1, 4), Sq(2, 2, 1)]));
        Assert.StartsWith("depth: 0", One(Sq(0, 0, 1), null, 0));
        Assert.StartsWith("outline: 1025 points", One(Enumerable.Range(0, 1025).Select(i => new Vector2(MathF.Cos(i * 0.00613f), MathF.Sin(i * 0.00613f))).ToArray()));
        Assert.Empty(Prism.Problems(Sq(0, 0, 4), [Sq(1, 1, 1), Sq(2.5f, 1, 1)], 1));
    }

    [Fact]
    public void Near_degenerate_input_is_refused_naming_its_argument()
    {
        Vector2[] near = [new(0, 0), new(1e-30f, 0), new(1, 0), new(1, 1), new(0, 1)];
        Assert.Contains(Prism.Problems(near, [], 1), e => e.StartsWith("outline: point 1 [1E-30, 0] repeats an earlier point"));
        Assert.Throws<ArgumentOutOfRangeException>(() => Prism.Build(near, [], 1, false));
        Assert.Contains(Prism.Problems(Sq(0, 0, 1), [], 1e-30f), e => e.StartsWith("depth: "));
    }

    [Fact]
    public void A_prism_over_the_point_cap_is_refused_before_any_scan()
    {
        // 30,000 equal points would also be a repeat, a line and so on if the scans ran: only the cap is said.
        var many = Enumerable.Repeat(new Vector2(1, 1), 30_000).ToArray();
        Assert.Equal(["outline: 30000 points in the outline and holes; at most 1024"], Prism.Problems(many, [], 1));
    }

    [Fact]
    public void Every_edge_of_the_prism_is_a_seam_holes_included()
    {
        var mesh = Prism.Build(L, [Hole], 0.4f, false);
        foreach (var face in mesh.Faces)
            foreach (var loop in new[] { face.Loop }.Concat(face.Holes))
                for (var c = 0; c < loop.Count; c++)
                    Assert.True(mesh.Uvs!.IsSeam(loop[c], loop[(c + 1) % loop.Count]));
    }
}
