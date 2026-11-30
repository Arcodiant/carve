using System.Numerics;
using Xunit;

namespace Carve.Core.Tests;

/// <summary>T-211: <see cref="MirrorPlane"/> and <see cref="MeshMirror"/>.</summary>
[Trait("Tier", "unit")]
public class MirrorTests
{
    private static readonly MirrorPlane X0 = new(0, 0);

    private static PolygonMesh HalfCube() => TestMeshes.Ok(MeshDelete.Delete(TestMeshes.Cube(), null, [4]));

    private static void Refused(EditResult r, string phrase)
    {
        Assert.False(r.Succeeded);
        Assert.Contains(r.Errors, e => e.ToString().Contains(phrase, StringComparison.Ordinal));
    }

    [Fact]
    public void The_plane_reflects_and_finds_its_own_vertices_within_a_hundredth_of_a_millimetre()
    {
        var plane = new MirrorPlane(1, 2);
        Assert.Equal(new Vector3(1, 3, 4), plane.Reflect(new(1, 1, 4)));
        Assert.True(plane.OnPlane(new(5, 2.000009f, 5)));
        Assert.False(plane.OnPlane(new(5, 2.0001f, 5)));
        Assert.NotNull(new MirrorPlane(3, 0).Problem);
        Assert.NotNull(new MirrorPlane(0, float.NaN).Problem);
    }

    [Fact]
    public void A_half_cube_mirrors_into_a_closed_box_with_the_four_plane_vertices_welded()
    {
        var half = HalfCube();
        var result = MeshMirror.Mirror(half, null, X0);
        var mesh = TestMeshes.Ok(result);
        Assert.Equal([0, 3, 4, 7], MeshMirror.Welded(half, null, X0));
        Assert.Equal(12, mesh.Vertices.Count);
        Assert.Equal(10, mesh.LiveFaceCount);
        Assert.Equal([8, 9, 10, 11], result.NewVertices);
        Assert.Equal([6, 7, 8, 9, 10], result.NewFaces);
        Assert.True(MeshReport.Create(mesh).Closed);
        Assert.Empty(MeshReport.Create(mesh).Warnings);
        // New vertices are reflections in ascending source order: the source ids 4..7 of the cube are the x = 1 ones.
        Assert.Equal(new Vector3(-1, 0, 0), mesh.Vertices[8]);
        foreach (var f in result.NewFaces)
            Assert.All(mesh.Faces[f].Corners, v => Assert.True(new[] { 0, 3, 4, 7 }.Contains(v) || v >= 8));
    }

    [Fact]
    public void A_copy_reverses_its_loop_from_the_first_corner()
    {
        var mesh = TestMeshes.Ok(MeshMirror.Mirror(HalfCube(), [0], X0));
        var source = mesh.Faces[0].Loop;
        var copy = mesh.Faces[mesh.Faces.Count - 1].Loop;
        Assert.Equal(source.Count, copy.Count);
        // c0 maps to the copy's first corner, then the rest run backwards.
        Assert.Equal(mesh.Vertices[source[0]] * new Vector3(-1, 1, 1), mesh.Vertices[copy[0]]);
        for (var j = 1; j < source.Count; j++)
            Assert.Equal(mesh.Vertices[source[source.Count - j]] * new Vector3(-1, 1, 1), mesh.Vertices[copy[j]]);
    }

    [Fact]
    public void An_asymmetric_tilted_shape_mirrors_at_a_non_zero_plane_and_faces_outward()
    {
        // A wedge off the axes, one edge on the plane z = 2.
        Vector3[] v = [new(0, 0, 2), new(3, 1, 2), new(3, 1, 5), new(0, 0, 3), new(1, 4, 2.5f)];
        var mesh = TestMeshes.Make(v, [[0, 1, 2, 3], [0, 3, 4], [1, 4, 2], [0, 4, 1], [3, 2, 4]]);
        var plane = new MirrorPlane(2, 2);
        var made = TestMeshes.Ok(MeshMirror.Mirror(mesh, [0, 1, 2, 4], plane));
        Assert.Equal(new Vector3(3, 1, -1), made.Vertices[5]);
        Assert.Equal(new Vector3(0, 0, 1), made.Vertices[6]);
        // Vertices 0 and 1 are on z = 2 and welded: no new vertex for them.
        Assert.Equal(8, made.Vertices.Count);
        Assert.Equal([0, 1], MeshMirror.Welded(mesh, [0, 1, 2, 4], plane));
        // Each copy faces away from its source: its normal is the source's reflected.
        for (var k = 0; k < 4; k++)
        {
            var src = new[] { 0, 1, 2, 4 }[k];
            Assert.Equal(Vector3.Dot(Normal(made, src), Vector3.UnitZ) * -1, Vector3.Dot(Normal(made, 5 + k), Vector3.UnitZ), 1e-4);
            Assert.Equal(Normal(made, src).Y, Normal(made, 5 + k).Y, 1e-4);
        }
    }

    private static Vector3 Normal(PolygonMesh mesh, int face)
    {
        var c = mesh.Faces[face].Loop;
        var sum = Vector3.Zero;
        for (var i = 0; i < c.Count; i++) sum += Vector3.Cross(mesh.Vertices[c[i]], mesh.Vertices[c[(i + 1) % c.Count]]);
        return Vector3.Normalize(sum);
    }

    [Fact]
    public void A_face_with_a_hole_has_its_hole_reversed_too()
    {
        Vector3[] v = [new(0, 0, 0), new(4, 0, 0), new(4, 4, 0), new(0, 4, 0), new(1, 1, 0), new(3, 1, 0), new(3, 3, 0), new(1, 3, 0)];
        var holed = PolygonMesh.Create(v, [new Face([0, 1, 2, 3], [[4, 7, 6, 5]])]).Mesh!;
        var made = TestMeshes.Ok(MeshMirror.Mirror(holed, null, new MirrorPlane(2, -1)));
        var copy = made.Faces[1];
        Assert.Equal([8, 11, 10, 9], copy.Loop.ToArray());
        Assert.Equal([12, 13, 14, 15], copy.Holes[0].ToArray());
        Assert.Equal(new Vector3(1, 1, -2), made.Vertices[12]);
    }

    [Fact]
    public void New_ids_follow_the_tombstones()
    {
        var cube = TestMeshes.Cube();
        var deleted = TestMeshes.Ok(MeshDelete.Delete(cube, null, [4, 0]));
        var made = MeshMirror.Mirror(deleted, [1], X0);
        Assert.True(made.Succeeded);
        Assert.Equal(deleted.Vertices.Count, made.NewVertices[0]);
        Assert.Equal(deleted.Faces.Count, made.NewFaces[0]);
        Assert.Equal(deleted.Faces.Count + 1, made.Mesh!.Faces.Count);
    }

    [Fact]
    public void Mirroring_twice_copies_the_copy_and_stays_closed()
    {
        var once = TestMeshes.Ok(MeshMirror.Mirror(HalfCube(), null, X0));
        var floor = once.LiveFaces.Where(f => once.Faces[f].Corners.All(v => once.Vertices[v].Y == 0)).ToArray();
        var open = TestMeshes.Ok(MeshDelete.Delete(once, null, floor));
        var twice = TestMeshes.Ok(MeshMirror.Mirror(open, null, new MirrorPlane(1, 0)));
        Assert.True(twice.Vertices.Count > once.Vertices.Count);
        Assert.Equal(2 * open.LiveFaceCount, twice.LiveFaceCount);
    }

    [Fact]
    public void Colours_groups_uvs_and_seams_follow_to_the_copies()
    {
        var half = HalfCube();
        var uv = half.Faces[0].Loop.Select((_, i) => new Vector2(i, i * 0.5f)).ToArray();
        half = half
            .WithStyle(FaceStyle.None.WithColour([0], "#C8503C").WithMaterial([1], "iron").WithGroup("side", [0, 1]))
            .WithUvs(MeshUvs.None.WithFace(0, uv).WithSeams([(0, 1)], true))
            .WithShade(MeshShade.Of(ShadingMode.Flat, [(2, 3)]));
        var made = TestMeshes.Ok(MeshMirror.Mirror(half, null, X0));
        var copy = 6; // source face 0 is the first live face, copied first (after the tombstone at 4)
        Assert.Equal("#C8503C", made.Style!.ColourOf(copy));
        Assert.Equal("iron", made.Style.MaterialOf(copy + 1));
        Assert.Contains(copy, made.Style.FacesOf("side")!);
        // Corner j of the copy has the UV of source corner 0, n-1, ..., 1.
        var mapped = made.Uvs!.Of(copy)!;
        Assert.Equal(uv[0], mapped[0]);
        for (var j = 1; j < uv.Length; j++) Assert.Equal(uv[uv.Length - j], mapped[j]);
        // Seam 0-1 and hard edge 2-3 reach the mirrored edges 0-8 and 3-9 (1 and 2 mirror to 8 and 9).
        Assert.Contains(((int, int))(0, 8), made.Uvs.Seams);
        Assert.Contains(((int, int))(3, 9), made.HardEdges);
    }

    [Fact]
    public void Every_refusal_names_its_problem_and_changes_nothing()
    {
        var cube = TestMeshes.Cube();
        Refused(MeshMirror.Mirror(HalfCube(), [99], X0), "99");
        Refused(MeshMirror.Mirror(cube, null, new MirrorPlane(5, 0)), "axis 5");
        Refused(MeshMirror.Mirror(cube, null, new MirrorPlane(0, float.PositiveInfinity)), "at");
        // After deleting the x = 0 cube face... the face itself, in the plane, is refused, naming it.
        Refused(MeshMirror.Mirror(cube, null, X0), "faces[4]");
        Refused(MeshMirror.Mirror(HalfCube(), [4], X0), "deleted");
        var weighed = cube.WithWeights(VertexWeights.Of(new Dictionary<int, Influence[]> { [0] = [new Influence(0, 1)] }));
        Refused(MeshMirror.Mirror(weighed, [0], X0), "weights");
    }

    [Fact]
    public void An_explicit_empty_faces_list_is_refused_naming_faces()
    {
        var r = MeshMirror.Mirror(HalfCube(), [], X0);
        Refused(r, "nothing to mirror");
        Assert.Contains(r.Errors, e => e.Element == "faces");
    }

    [Fact]
    public void A_mesh_with_morph_targets_is_refused()
    {
        var targeted = HalfCube().WithTargets(MorphTargets.Of([MorphTarget.Of("Bulge", [KeyValuePair.Create(6, new Vector3(0, 0.2f, 0))])]));
        Refused(MeshMirror.Mirror(targeted, null, X0), "morph targets");
    }
}
