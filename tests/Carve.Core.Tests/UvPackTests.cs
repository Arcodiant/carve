using System.Numerics;
using Carve.Core;
using Xunit;

namespace Carve.Core.Tests;

/// <summary>The pack of several meshes' existing UV islands into one tile (T-349).</summary>
[Trait("Tier", "unit")]
public class UvPackTests
{
    private const double Tolerance = 1e-5; // of a relative density or area: float UVs at texel scale

    private static UvPackResult Ok((UvPackResult? Result, IReadOnlyList<MeshError> Errors) run)
    {
        Assert.Empty(run.Errors);
        Assert.Empty(run.Result!.NotFitted);
        return run.Result!;
    }

    private static string[] Refused(IReadOnlyList<NamedMesh> meshes, UvPackOptions? options = null)
    {
        var (result, errors) = UvPack.Run(meshes, options ?? new());
        Assert.Null(result);
        return [.. errors.Select(e => e.ToString())];
    }

    /// <summary>Separate w x h metre quads, one island each, with their UVs in the rectangle at (u, v) of size (du, dv).</summary>
    private static NamedMesh Quads(string name, params (float W, float H, float U, float V, float Du, float Dv)[] quads)
    {
        var mesh = TestMeshes.Make(
            quads.SelectMany((q, i) => new Vector3[] { new(0, 0, i), new(q.W, 0, i), new(q.W, q.H, i), new(0, q.H, i) }),
            quads.Select((_, i) => new[] { 4 * i, 4 * i + 1, 4 * i + 2, 4 * i + 3 }));
        return new(name, mesh.WithUvs(MeshUvs.None.WithFaces(quads.Select((q, i) => KeyValuePair.Create(i, (IReadOnlyList<Vector2>?)new Vector2[]
            { new(q.U, q.V + q.Dv), new(q.U + q.Du, q.V + q.Dv), new(q.U + q.Du, q.V), new(q.U, q.V) })))));
    }

    /// <summary>Real meshes: an unwrapped seamed barrel, and a cube with a box-like split at every edge.</summary>
    private static NamedMesh[] Real()
    {
        var barrel = Unwrap.Run(TestMeshes.SeamedBarrel()).Result!.Mesh;
        var cube = TestMeshes.Cube();
        cube = Unwrap.Run(cube.WithUvs(MeshUvs.None.WithSeams(cube.Topology.Edges.Select(e => (e.Lo, e.Hi)), true))).Result!.Mesh;
        return [new("barrel", barrel), new("cube", cube)];
    }

    private static double FaceDensity(PolygonMesh mesh, int f, int size)
    {
        double area = 0;
        foreach (var t in Triangulator.TriangulateFace(mesh, f))
            area += Vector3.Cross(mesh.Vertices[t.B] - mesh.Vertices[t.A], mesh.Vertices[t.C] - mesh.Vertices[t.A]).Length() / 2;
        return size * Math.Sqrt(Math.Abs(UvArea.Signed(mesh.Faces[f], mesh.Uvs!.Of(f)!)) / area);
    }

    /// <summary>Every pair of faces of different islands, across meshes, by the health check's own test.</summary>
    private static void AssertNoOverlap(UvPackResult result)
    {
        var again = Ok(UvPack.Run(result.Meshes, new UvPackOptions()));
        Assert.Equal(result.Islands.Count, again.Islands.Count);
        Assert.Empty(again.InputOverlaps);
    }

    /// <summary>The smallest gap, in texels, between two islands' rects, and between any island and the unit tile's edge.</summary>
    private static (double Between, double Edge) Gaps(UvPackResult result, int size)
    {
        double between = double.MaxValue, edge = double.MaxValue;
        var rects = result.Islands.Select(i => i.Rect).ToArray();
        for (var i = 0; i < rects.Length; i++)
        {
            var a = rects[i];
            edge = Math.Min(edge, Math.Min(Math.Min(a.U0, a.V0), Math.Min(1 - a.U1, 1 - a.V1)));
            for (var j = i + 1; j < rects.Length; j++)
            {
                var b = rects[j];
                between = Math.Min(between, Math.Max(Math.Max(b.U0 - a.U1, a.U0 - b.U1), Math.Max(b.V0 - a.V1, a.V0 - b.V1)));
            }
        }
        return (between * size, edge * size);
    }

    [Fact]
    public void Two_meshes_share_one_tile_at_one_density_with_no_overlap()
    {
        var input = Real();
        var result = Ok(UvPack.Run(input, new()));
        Assert.Equal(["barrel", "cube"], result.Meshes.Select(m => m.Name));
        Assert.Equal(3 + 6, result.Islands.Count);
        Assert.NotEmpty(result.InputOverlaps); // both were unwrapped into the whole square
        Assert.Contains(result.InputOverlaps, p => p.A.Mesh == "barrel" && p.B.Mesh == "cube");
        Assert.DoesNotContain(result.InputOverlaps, p => p.A.Mesh == p.B.Mesh);
        AssertNoOverlap(result);
        Assert.All(result.Islands, i => Assert.Equal(1, i.Density / result.Density, Tolerance));
        for (var f = 0; f < 6; f++) Assert.Equal(1, FaceDensity(result.Meshes[1].Mesh, f, 1024) / result.Density, 1e-4);

        // Occupancy is the faces' UV area, and only the UVs changed: seams, geometry and the input meshes are as they were.
        var filled = result.Meshes.Sum(m => m.Mesh.LiveFaces.Sum(f => Math.Abs(UvArea.Signed(m.Mesh.Faces[f], m.Mesh.Uvs!.Of(f)!))));
        Assert.Equal(filled, result.Occupancy, Tolerance);
        Assert.InRange(result.Occupancy, 0.4, 1);
        Assert.Equal(input[0].Mesh.Uvs!.Seams, result.Meshes[0].Mesh.Uvs!.Seams);
        Assert.Equal(input[0].Mesh.Vertices, result.Meshes[0].Mesh.Vertices);
        Assert.Equal(result.Islands.Select(i => (i.Mesh, i.LowestFace)), result.Islands.OrderBy(i => i.Mesh == "cube").ThenBy(i => i.LowestFace).Select(i => (i.Mesh, i.LowestFace)));
    }

    [Fact]
    public void Two_runs_are_bit_identical()
    {
        var (a, b) = (Ok(UvPack.Run(Real(), new())), Ok(UvPack.Run(Real(), new())));
        Assert.Equal(a.Islands, b.Islands);
        Assert.Equal(a.InputOverlaps, b.InputOverlaps);
        Assert.Equal((a.Occupancy, a.Density), (b.Occupancy, b.Density));
        for (var m = 0; m < 2; m++)
            foreach (var f in a.Meshes[m].Mesh.LiveFaces)
                Assert.Equal(a.Meshes[m].Mesh.Uvs!.Of(f)!, b.Meshes[m].Mesh.Uvs!.Of(f)!);
    }

    [Fact]
    public void Keep_holds_the_ratios_even_does_not()
    {
        // The same 1 m square at 0.4 and at 0.1 UV units: 4 to 1 in density.
        NamedMesh[] input = [Quads("a", (1, 1, 0, 0, 0.4f, 0.4f)), Quads("b", (1, 1, 0, 0, 0.1f, 0.1f))];
        var keep = Ok(UvPack.Run(input, new() { Density = UvPackDensity.Keep }));
        Assert.Equal(4, keep.Islands[0].Density / keep.Islands[1].Density, Tolerance);
        Assert.Equal(4, FaceDensity(keep.Meshes[0].Mesh, 0, 1024) / FaceDensity(keep.Meshes[1].Mesh, 0, 1024), 1e-4);
        Assert.Equal(Math.Sqrt((Math.Pow(keep.Islands[0].Density, 2) + Math.Pow(keep.Islands[1].Density, 2)) / 2), keep.Density, 1e-6);
        AssertNoOverlap(keep);

        var even = Ok(UvPack.Run(input, new()));
        Assert.Equal(1, even.Islands[0].Density / even.Islands[1].Density, Tolerance);
    }

    [Fact]
    public void A_fixed_density_is_exact_or_lists_what_does_not_fit()
    {
        NamedMesh[] input = [Quads("a", (1, 1, 0, 0, 1, 1), (0.25f, 0.25f, 0, 0, 1, 1)), Quads("b", (1, 1, 0, 0, 1, 1))];
        var fits = Ok(UvPack.Run(input, new() { Density = UvPackDensity.Fixed(500) }));
        Assert.Equal(500, fits.Density);
        Assert.All(fits.Islands, i => Assert.Equal(500, i.Density, 1e-3));
        Assert.Equal(500.0 / 1024, fits.Islands[0].Rect.U1 - fits.Islands[0].Rect.U0, 1e-6);

        // Two 1 m squares side by side need 2 d + 3 x 4 <= 1024: 506.
        var (result, errors) = UvPack.Run(input, new() { Density = UvPackDensity.Fixed(600) });
        Assert.Equal("density: 1 of 3 islands cannot be placed at 600 texels per metre, size 1024 and a gutter of 4; the largest density that fits is 506",
            Assert.Single(errors).ToString());
        Assert.Equal([new UvPackIslandId("b", 0)], result!.NotFitted);
        Assert.Empty(result.Meshes);
        Assert.Empty(result.Islands);
        Assert.Equal((0, 600), (result.Occupancy, result.Density));
        Assert.Equal(3, result.InputOverlaps.Count);
        Assert.Equal(506, Ok(UvPack.Run(input, new() { Density = UvPackDensity.Fixed(506) })).Density);
    }

    [Fact]
    public void A_share_group_stays_stacked_and_turns_as_one()
    {
        // Tall in UV, stacked with an offset; b's surface is larger, so its density decides.
        NamedMesh[] input = [Quads("a", (0.2f, 0.5f, 0.125f, 0, 0.25f, 1)), Quads("b", (0.5f, 2, 0, 0, 0.25f, 1), (1, 1, 0, 0, 1, 1))];
        UvPackOptions options = new() { Share = [[new("a", 0), new("b", 0)]] };
        var result = Ok(UvPack.Run(input, options));
        Assert.Equal([true, true, false], result.Islands.Select(i => i.Shared));
        Assert.Equal([90, 90, 0], result.Islands.Select(i => i.Turn));
        Assert.Equal(result.Density, result.Islands[1].Density, 1e-3);
        Assert.True(result.Islands[0].Density > result.Density);

        // The quarter turn (u, v) -> (-v, u) and one scale take every corner of both from where it was.
        var scale = (result.Islands[1].Rect.U1 - result.Islands[1].Rect.U0) / 1.0;
        for (var m = 0; m < 2; m++)
            for (var c = 0; c < 4; c++)
            {
                var (was, origin) = (input[m].Mesh.Uvs!.Of(0)![c], input[1].Mesh.Uvs!.Of(0)![0]);
                var moved = result.Meshes[m].Mesh.Uvs!.Of(0)![c] - result.Meshes[1].Mesh.Uvs!.Of(0)![0];
                Assert.Equal(-(was.Y - origin.Y) * scale, moved.X, 1e-6);
                Assert.Equal((was.X - origin.X) * scale, moved.Y, 1e-6);
            }

        // Only the pairs outside the group are overlaps, and the common half of the stack is counted once.
        Assert.Equal([(new("a", 0), new("b", 1)), (new("b", 0), new("b", 1))], result.InputOverlaps);
        var loose = result.Islands[2].Rect;
        Assert.Equal(scale * scale * (0.25 + 0.25 - 0.125) + (loose.U1 - loose.U0) * (loose.V1 - loose.V0), result.Occupancy, Tolerance);

        // Without the share they part.
        var apart = Ok(UvPack.Run(input, new()));
        AssertNoOverlap(apart);
        Assert.Equal(3, apart.InputOverlaps.Count);
    }

    [Fact]
    public void Rotate_false_never_turns()
    {
        NamedMesh[] input = [Quads("a", (0.25f, 1, 0, 0, 0.25f, 1), (1, 0.25f, 0, 0, 1, 0.25f))];
        Assert.Equal([90, 0], Ok(UvPack.Run(input, new())).Islands.Select(i => i.Turn));
        var kept = Ok(UvPack.Run(input, new() { Rotate = false }));
        Assert.Equal([0, 0], kept.Islands.Select(i => i.Turn));
        Assert.True(kept.Islands[0].Rect.V1 - kept.Islands[0].Rect.V0 > 3 * (kept.Islands[0].Rect.U1 - kept.Islands[0].Rect.U0));
    }

    [Fact]
    public void A_uv_split_cuts_an_island_without_a_seam_and_a_seam_without_a_split_does_not()
    {
        var grid = TestMeshes.Grid(2, 1);
        var mapped = Unwrap.Run(grid).Result!.Mesh;
        Assert.Equal(2, Assert.Single(Ok(UvPack.Run([new("g", mapped)], new())).Islands).FaceCount);
        var shared = mapped.Topology.Edges.Single(e => e.Faces.Count == 2);
        var seamed = mapped.WithUvs(mapped.Uvs!.WithSeams([(shared.Lo, shared.Hi)], true));
        Assert.Single(Ok(UvPack.Run([new("g", seamed)], new())).Islands);

        // One end moved by the smallest step a float has is a split.
        var uv = mapped.Uvs!.Of(1)!.ToArray();
        var corner = mapped.Faces[1].CornerOf(shared.Lo);
        uv[corner].X = MathF.BitIncrement(uv[corner].X);
        var split = mapped.WithUvs(mapped.Uvs.WithFace(1, uv));
        Assert.Empty(split.Uvs!.Seams);
        Assert.Equal([0, 1], Ok(UvPack.Run([new("g", split)], new())).Islands.Select(i => i.LowestFace));
    }

    [Theory]
    [InlineData(1024, 4)]
    [InlineData(256, 4)]
    [InlineData(256, 0)]
    [InlineData(1000, 7)]
    public void The_gutter_is_exact_in_texels(int size, int gutter)
    {
        var result = Ok(UvPack.Run([.. Real(), Quads("q", (1, 1, 0, 0, 1, 1), (0.3f, 0.7f, 0, 0, 1, 1))], new() { Size = size, Gutter = gutter }));
        var (between, edge) = Gaps(result, size);
        Assert.InRange(between, gutter - 2 * UvPack.Slack, gutter + 1);
        Assert.InRange(edge, gutter - 2 * UvPack.Slack, gutter + 1);
        Assert.All(result.Islands, i =>
        {
            Assert.Equal(Math.Round(i.Rect.U0 * (double)size), i.Rect.U0 * (double)size, 1e-3);
            Assert.Equal(Math.Round(i.Rect.V0 * (double)size), i.Rect.V0 * (double)size, 1e-3);
        });

        // Islands of whole texels leave the gutter and nothing more: two of 100 texels, side by side.
        var two = Ok(UvPack.Run([Quads("q", (1, 1, 0, 0, 1, 1), (1, 1, 0, 0, 1, 1))], new() { Size = size, Gutter = gutter, Density = UvPackDensity.Fixed(100) }));
        Assert.Equal(gutter, Gaps(two, size).Between, 2e-3);
        Assert.Equal(gutter, Gaps(two, size).Edge, 2e-3);
    }

    [Fact]
    public void Into_bounds_the_pack()
    {
        var result = Ok(UvPack.Run(Real(), new() { Into = (0.5, 0.25, 1, 0.75) }));
        Assert.All(result.Islands, i => Assert.True(i.Rect.U0 >= 0.5 + 4 / 1024.0 - 1e-6 && i.Rect.V0 >= 0.25 + 4 / 1024.0 - 1e-6
            && i.Rect.U1 <= 1 - 4 / 1024.0 + 1e-6 && i.Rect.V1 <= 0.75 - 4 / 1024.0 + 1e-6, $"{i}"));
        Assert.InRange(result.Occupancy, 0.4, 1);
        AssertNoOverlap(result);
    }

    [Fact]
    public void No_island_is_mirrored()
    {
        // One quad mapped flipped on purpose, both tall enough to turn: each keeps its sign.
        NamedMesh[] input = [.. Real(), Quads("q", (0.5f, 1, 0, 0, 0.5f, 1), (0.5f, 1, 0.5f, 0, -0.5f, 1))];
        var result = Ok(UvPack.Run(input, new()));
        Assert.Contains(result.Islands, i => i.Turn == 90);
        for (var m = 0; m < input.Length; m++)
            foreach (var f in input[m].Mesh.LiveFaces)
                Assert.Equal(Math.Sign(UvArea.Signed(input[m].Mesh.Faces[f], input[m].Mesh.Uvs!.Of(f)!)),
                    Math.Sign(UvArea.Signed(input[m].Mesh.Faces[f], result.Meshes[m].Mesh.Uvs!.Of(f)!)));
        Assert.True(UvArea.Signed(input[2].Mesh.Faces[1], result.Meshes[2].Mesh.Uvs!.Of(1)!) > 0);
    }

    [Fact]
    public void A_holed_face_joins_and_counts_by_its_hole_corners_too()
    {
        // The dais has holed faces; one planar projection maps every face, so edges join wherever the UVs agree.
        var dais = TestMeshes.Dais();
        Assert.Contains(dais.Faces, f => f.HasHoles);
        var mapped = dais.WithUvs(MeshUvs.None.WithFaces(dais.LiveFaces.Select(f => KeyValuePair.Create(f,
            (IReadOnlyList<Vector2>?)dais.Faces[f].Corners.Select(v => new Vector2(dais.Vertices[v].X + 0.3f * dais.Vertices[v].Y, dais.Vertices[v].Z + 0.2f * dais.Vertices[v].Y)).ToArray()))));
        var island = Assert.Single(Ok(UvPack.Run([new("dais", mapped)], new())).Islands);
        Assert.Equal(dais.LiveFaceCount, island.FaceCount);
    }

    [Fact]
    public void A_mesh_given_twice_counts_once_and_a_tiling_mark_is_cleared()
    {
        var wall = Quads("wall", (1, 1, 0, 0, 1, 1), (1, 1, 0, 0, 1, 1)) with { Tiling = true, Interior = true };
        var other = Quads("other", (1, 1, 0, 0, 1, 1));
        var result = Ok(UvPack.Run([wall, other, wall], new()));
        Assert.Equal(["wall", "other"], result.Meshes.Select(m => m.Name));
        Assert.Equal(3, result.Islands.Count);
        Assert.Equal(["wall"], result.TilingCleared);
        Assert.Equal((false, true), (result.Meshes[0].Tiling, result.Meshes[0].Interior));
        Assert.Empty(result.InputOverlaps); // a tiling mesh's UVs share a range on purpose
        AssertNoOverlap(result);
    }

    [Fact]
    public void Options_out_of_range_are_refused()
    {
        NamedMesh[] a = [Quads("a", (1, 1, 0, 0, 1, 1))];
        Assert.Equal(["size: 15 is out of range; it must be 16 to 8192 texels"], Refused(a, new() { Size = 15 }));
        Assert.Equal(["size: 8193 is out of range; it must be 16 to 8192 texels"], Refused(a, new() { Size = 8193 }));
        Assert.Equal(["gutter: -1 is out of range; it must be at least 0 and less than a quarter of size (256)"], Refused(a, new() { Gutter = -1 }));
        Assert.Equal(["gutter: 256 is out of range; it must be at least 0 and less than a quarter of size (256)"], Refused(a, new() { Gutter = 256 }));
        Ok(UvPack.Run(a, new() { Gutter = 255 }));
        Assert.Equal(["into: every value must be a finite number"], Refused(a, new() { Into = (0, 0, double.NaN, 1) }));
        Assert.Equal(["into: [0.5, 0, 0.5, 1] has no area; u1 must exceed u0 and v1 exceed v0"], Refused(a, new() { Into = (0.5, 0, 0.5, 1) }));
        Assert.Equal(["density: 0 is not a density; it must be 'even', 'keep' or a finite number of texels per metre greater than 0"], Refused(a, new() { Density = UvPackDensity.Fixed(0) }));
        Assert.Single(Refused(a, new() { Density = UvPackDensity.Fixed(double.PositiveInfinity) }));
        Assert.Equal(["size: 1 island cannot be placed at size 16 with a gutter of 3, at any density; give a larger size, a smaller gutter or a larger into"],
            Refused(a, new() { Size = 16, Gutter = 3, Into = (0, 0, 0.25, 1) }));
    }

    [Fact]
    public void Meshes_that_cannot_be_packed_are_refused()
    {
        var a = Quads("a", (1, 1, 0, 0, 1, 1), (1, 1, 0, 0, 1, 1));
        Assert.Equal(["meshes: the list is empty; name the meshes to pack"], Refused([]));
        Assert.Equal(["meshes['deck'].faces[1]: no UVs; unwrap or project_uvs first"],
            Refused([a, a with { Name = "deck", Mesh = a.Mesh.WithUvs(a.Mesh.Uvs!.WithFace(1, null)) }]));
        Assert.Equal(["meshes['line'].faces[0]: the island of 1 face has no UV extent: its UVs all lie on one point or one line; unwrap or project_uvs it again"],
            Refused([a, Quads("line", (1, 1, 0, 0, 1, 0))]));
    }

    [Fact]
    public void Shares_that_name_nothing_or_too_little_are_refused()
    {
        var a = Quads("a", (1, 1, 0, 0, 1, 1), (1, 1, 0, 0, 1, 1), (1, 1, 0, 0, 1, 1));
        var g = new NamedMesh("g", Unwrap.Run(TestMeshes.Grid(2, 1)).Result!.Mesh);
        string[] Share(IReadOnlyList<IReadOnlyList<UvPackFace>> groups) => Refused([a, g], new() { Share = groups });
        Assert.Equal(["share[0][1].mesh: no mesh named 'x' in the pack; its meshes are a, g"], Share([[new("a", 0), new("x", 0)]]));
        Assert.Equal(["share[0][1].face: mesh 'a': face 3 is not a face of the mesh, which has 3"], Share([[new("a", 0), new("a", 3)]]));
        Assert.Equal(["share[1][1]: the island of meshes['a'].faces[0] is already in share[0]; an island goes in one group"],
            Share([[new("a", 0), new("a", 1)], [new("a", 2), new("a", 0)]]));
        // Two faces of one island are the one island, in one group or in two.
        Assert.Equal(["share[0]: names 1 island; a share group needs at least 2"], Share([[new("g", 0), new("g", 1)]]));
        Assert.Equal(["share[1][1]: the island of meshes['g'].faces[1] is already in share[0]; an island goes in one group"],
            Share([[new("a", 0), new("g", 0)], [new("a", 2), new("g", 1)]]));
        Assert.Equal(["share[0]: names 0 islands; a share group needs at least 2"], Share([[]]));

        var deleted = TestMeshes.Ok(MeshDelete.Delete(a.Mesh, null, [2]));
        Assert.Equal(["share[0][1].face: mesh 'a': face 2 is deleted"], Refused([new("a", deleted)], new() { Share = [[new("a", 0), new("a", 2)]] }));
    }
}
