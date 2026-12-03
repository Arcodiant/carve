using System.Numerics;
using Xunit;

namespace Carve.Core.Tests;

/// <summary>T-284: the wall's counts, closure, winding, UVs in metres and refusals.</summary>
[Trait("Tier", "unit")]
public sealed class WallTests
{
    private static readonly WallOpening Window = new(0.6f, 1, 1, 1.2f), Door = new(2.6f, 0, 0.9f, 2.1f);

    public static TheoryData<int> Shapes => new() { 0, 1, 2, 3 };

    private static WallOpening[] Of(int shape) => shape switch { 0 => [], 1 => [Window], 2 => [Door], _ => [Window, Door] };

    [Theory]
    [MemberData(nameof(Shapes))]
    public void The_wall_is_closed_wound_outward_with_the_volume_of_the_solid_and_check_is_silent(int shape)
    {
        var openings = Of(shape);
        var mesh = Wall.Build(4, 2.5f, 0.3f, openings);
        var health = MeshHealth.Create(mesh, [], mesh, false, tiling: true);
        Assert.True(health.Problems.Count == 0, string.Join("|", health.Problems));
        // Metre UVs repeat a material rather than pack, so the wall is marked tiling and check skips UV overlap (T-298); untagged, it warns.
        Assert.Empty(health.Warnings);
        Assert.NotEmpty(MeshHealth.Create(mesh).Warnings);
        var shell = Assert.Single(health.Shells);
        Assert.True(shell.Closed);
        Assert.True(shell.ConsistentWinding);
        Assert.Equal(4 * 2.5 * 0.3 - openings.Sum(o => o.Width * o.Height * 0.3), shell.SignedVolume!.Value, 1e-4);
        // Faces: front, back, top, one bottom piece per gap, two ends, then three or four per opening.
        var doors = openings.Count(o => o.Y == 0);
        Assert.Equal(3 + (doors + 1) + 2 + openings.Length * 4 - doors, mesh.Faces.Count);
        Assert.Equal(Vector3.UnitZ, mesh.FaceNormal(0));
        Assert.Equal(-Vector3.UnitZ, mesh.FaceNormal(1));
        Assert.Equal(Vector3.UnitY, mesh.FaceNormal(2));
    }

    [Theory]
    [MemberData(nameof(Shapes))]
    public void No_face_has_mirrored_UVs_and_the_front_and_back_read_in_metres(int shape)
    {
        var mesh = Wall.Build(4, 2.5f, 0.3f, Of(shape));
        for (var f = 0; f < mesh.Faces.Count; f++)
            Assert.True(UvArea.Signed(mesh.Faces[f], mesh.Uvs!.Of(f)!) < 0, $"face {f}");
        var (front, back) = (mesh.Uvs!.Of(0)!, mesh.Uvs.Of(1)!);
        for (var k = 0; k < front.Count; k++)
        {
            var p = mesh.Vertices[mesh.Faces[0].Corners[k]];
            Assert.Equal(new Vector2(p.X, -p.Y), front[k]);
        }
        for (var k = 0; k < back.Count; k++)
        {
            var p = mesh.Vertices[mesh.Faces[1].Corners[k]];
            Assert.Equal(new Vector2(4 - p.X, -p.Y), back[k]);
        }
    }

    [Fact]
    public void A_window_is_a_hole_and_a_door_is_a_notch()
    {
        var mesh = Wall.Build(4, 2.5f, 0.3f, [Window, Door]);
        Assert.Single(mesh.Faces[0].Holes);
        Assert.Equal(8, mesh.Faces[0].Loop.Count);
        Assert.Equal(8 * 2 + 8, mesh.Vertices.Count);
        Assert.Equal(new Vector3(0.6f, 1, 0.15f), mesh.Vertices[mesh.Faces[0].Holes[0][0]]);
    }

    [Theory]
    [InlineData(0, "length")]
    [InlineData(-1, "length")]
    [InlineData(float.NaN, "length")]
    public void A_bad_size_is_refused_naming_the_argument(float length, string name) =>
        Assert.StartsWith(name + ":", Assert.Single(Wall.Problems(length, 2, 0.3f, [])));

    [Fact]
    public void Each_refusal_names_its_opening()
    {
        string One(params WallOpening[] o) => Assert.Single(Wall.Problems(4, 2.5f, 0.3f, o));
        Assert.StartsWith("openings[1]: width", One(Window, new WallOpening(2, 1, 0, 1)));
        Assert.StartsWith("openings[0]: leaves the wall", One(new WallOpening(3.5f, 1, 1, 1)));
        Assert.StartsWith("openings[0]: leaves the wall", One(new WallOpening(1, -0.1f, 1, 1)));
        Assert.StartsWith("openings[0]: reaches the top", One(new WallOpening(1, 1, 1, 1.5f)));
        Assert.StartsWith("openings[1]: overlaps or touches openings[0]", One(Window, new WallOpening(1.6f, 1, 1, 1)));
        Assert.StartsWith("openings[1]: overlaps or touches openings[0]", One(Window, new WallOpening(0.8f, 1.5f, 0.2f, 0.2f)));
        Assert.Empty(Wall.Problems(4, 2.5f, 0.3f, [Window, new WallOpening(1.6001f, 1, 1, 1)]));
        Assert.Empty(Wall.Problems(4, 2.5f, 0.3f, [new WallOpening(1, 0.1f, 1, 1), new WallOpening(1, 1.5f, 1, 0.5f)]));
        Assert.StartsWith("openings:", Assert.Single(Wall.Problems(100, 2.5f, 0.3f, Enumerable.Range(0, 65).Select(i => new WallOpening(1 + i, 1, 0.5f, 1)).ToArray())));
        Assert.Empty(Wall.Problems(100, 2.5f, 0.3f, Enumerable.Range(0, 64).Select(i => new WallOpening(1 + i, 1, 0.5f, 1)).ToArray()));
    }

    [Fact]
    public void A_side_or_opening_under_a_millionth_of_the_wall_is_refused_naming_it()
    {
        Assert.Contains(Wall.Problems(4, 2.5f, 1e-30f, []), e => e.StartsWith("thickness: "));
        Assert.Throws<ArgumentOutOfRangeException>(() => Wall.Build(4, 2.5f, 1e-30f, []));
        Assert.Contains(Wall.Problems(4, 2.5f, 0.3f, [new(1, 1, 1e-30f, 1)]), e => e.StartsWith("openings[0]: "));
    }

    [Fact]
    public void Every_edge_of_the_wall_is_a_seam_openings_included()
    {
        var mesh = Wall.Build(4, 2.5f, 0.3f, [Window, Door]);
        foreach (var face in mesh.Faces)
            foreach (var loop in new[] { face.Loop }.Concat(face.Holes))
                for (var c = 0; c < loop.Count; c++)
                    Assert.True(mesh.Uvs!.IsSeam(loop[c], loop[(c + 1) % loop.Count]));
    }
}
