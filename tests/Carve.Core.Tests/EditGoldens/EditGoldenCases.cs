using System.Globalization;
using System.Numerics;
using Carve.Core;
using static Carve.Core.Tests.TestMeshes;

namespace Carve.Core.Tests.EditGoldens;

/// <summary>A fixture: a mesh with the skeleton and materials its layers need, so it is written as a one-mesh model.</summary>
internal sealed record Fixture(PolygonMesh Mesh, Skeleton? Skeleton = null, IReadOnlyList<Material>? Materials = null);

/// <summary>
/// T-252: the corpus. A case is a fixture, one edit call in Carve.Core with its arguments, and a name
/// (<c>operation__fixture</c>). Its output is pinned in EditGoldens/&lt;name&gt;.carve and .result.txt, written from the code
/// as it stood before the edits move onto the atoms (T-253, T-254). Never rewritten by those: a golden that must change
/// goes back to the person.
/// </summary>
internal static class EditGoldenCases
{
    /// <summary>The edit's result and, for the edits that report more than an <see cref="EditResult"/>, the rest as text.</summary>
    internal readonly record struct Outcome(EditResult Edit, string Extra = "");

    private sealed record Op(string Name, Func<PolygonMesh, Outcome> Run, string[] On);

    private static Dictionary<string, (Fixture, Func<PolygonMesh, Outcome>)>? _cases;

    public static IReadOnlyDictionary<string, (Fixture Fixture, Func<PolygonMesh, Outcome> Run)> Cases => _cases ??= Build();

    private static string Inv(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);

    private static Outcome O(EditResult e, string extra = "") => new(e, extra);

    private static readonly string[] Solid = ["box", "full", "turned", "tomb"];
    private static readonly string[] Solid2 = ["quad", "box", "lface", "full", "turned", "tomb"];
    private static readonly string[] Plain = ["quad", "box", "lface", "plate", "full", "turned", "tomb"];

    private static int F0(PolygonMesh m) => m.LiveFaces.First();
    private static int[] V(PolygonMesh m, int n) => [.. m.LiveVertices.Take(n)];
    private static (int A, int B) E0(PolygonMesh m) => (m.Faces[F0(m)].Corners[0], m.Faces[F0(m)].Corners[1]);
    private static Vector3 Mid(PolygonMesh m, int a, int b) => (m.Vertices[a] + m.Vertices[b]) / 2;

    private static Fixture Fx(IEnumerable<Vector3> vs, IEnumerable<Face> fs)
    {
        var made = PolygonMesh.Create(vs, fs);
        if (!made.Succeeded) throw new InvalidOperationException(string.Join("; ", made.Errors));
        return new(made.Mesh!);
    }

    private static Fixture Plates(int n)
    {
        var ring = Enumerable.Range(0, n).Select(i => (float)(2 * Math.PI * i / n)).ToArray();
        var vs = ring.Select(a => new Vector3(MathF.Cos(a), 0, MathF.Sin(a))).Concat(ring.Select(a => new Vector3(MathF.Cos(a), 1, MathF.Sin(a))));
        // The bottom faces down and the top up, so the bridge closes a solid.
        return Fx(vs, [new Face(Enumerable.Range(0, n)), new Face(Enumerable.Range(0, n).Reverse().Select(i => i + n))]);
    }

    private static Fixture Full(bool turned, bool styledOnly = false)
    {
        var box = Cube();
        var vertices = turned
            ? box.Vertices.Select(v => Vector3.Transform(v, Quaternion.CreateFromAxisAngle(Vector3.Normalize(new Vector3(1, 2, 3)), 37f * MathF.PI / 180f))).ToArray()
            : [.. box.Vertices];
        var m = Fx(vertices, CubeFaces.Select(f => new Face(f))).Mesh;
        var style = FaceStyle.None.WithColour([0, 1], "#FF8800").WithColour([2], "#102030").WithMaterial([3, 4], "metal").WithGroup("lid", [0, 2, 5]).WithGroup("rest", [1, 3]);
        // Face 0 carries -0 at two corners joined by an edge, so that edge's midpoint is -0 by a sum and +0 by a sum from 0 (RV-62).
        MeshUvs uvs = MeshUvs.None.WithFaces(Enumerable.Range(0, 6).Select(f => KeyValuePair.Create(f, (IReadOnlyList<Vector2>?)(f == 0
            ? [new Vector2(-0f, 0f), new Vector2(-0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f)]
            : [new Vector2(0.1f * f, 0.25f), new Vector2(0.5f, 0.1f * f), new Vector2(0.75f, 0.9f), new Vector2(0.2f, 0.6f * f / 6)])))).WithSeams([(0, 1), (4, 5), (2, 6)], true);
        var weights = VertexWeights.Of(Enumerable.Range(0, 8).Select(v => KeyValuePair.Create(v, (Influence[])(v % 2 == 0 ? [new Influence(0, 1)] : [new Influence(0, 0.75), new Influence(1, 0.25)]))));
        var targets = MorphTargets.Of([MorphTarget.Of("lean", [KeyValuePair.Create(0, new Vector3(0.1f, 0, 0)), KeyValuePair.Create(7, new Vector3(0, 0.1f, -0.05f))])]);
        if (styledOnly) return new(m.WithStyle(style).WithShade(MeshShade.Of(ShadingMode.Smooth, [(0, 1), (1, 2), (3, 7)])).WithUvs(uvs), null, [new Material("metal", Metallic: 1f, Roughness: 0.25f)]);
        var layered = m.WithStyle(style).WithShade(MeshShade.Of(ShadingMode.Smooth, [(0, 1), (1, 2), (3, 7)])).WithUvs(uvs).WithWeights(weights).WithTargets(targets);
        var skeleton = Skeleton.Create([new BoneSpec("base", null, Vector3.Zero, Quaternion.Identity), new BoneSpec("joint", "base", new Vector3(0, 1, 0), Quaternion.Identity)]).Skeleton!;
        return new(layered, skeleton, [new Material("metal", Metallic: 1f, Roughness: 0.25f)]);
    }

    private static Fixture Sample(string file)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(dir.FullName, "samples", file))) dir = dir.Parent!;
        var folder = Path.Combine(dir.FullName, "samples");
        var model = CarveFile.Read(File.ReadAllText(Path.Combine(folder, file)), folder).Model!;
        return new(model.Meshes[0].Mesh, model.Skeleton, model.Materials);
    }

    private static Dictionary<string, Fixture> Fixtures() => new()
    {
        ["quad"] = Fx([new(0, 0, 0), new(1, 0, 0), new(1, 1, 0), new(0, 1, 0)], [new Face([0, 1, 2, 3])]),
        ["box"] = new(Cube()),
        ["lface"] = Fx([new(0, 0, 0), new(2, 0, 0), new(2, 1, 0), new(1, 1, 0), new(1, 2, 0), new(0, 2, 0)], [new Face([0, 1, 2, 3, 4, 5])]),
        ["plate"] = Fx([new(0, 0, 0), new(4, 0, 0), new(4, 4, 0), new(0, 4, 0), new(1, 1, 0), new(1, 3, 0), new(3, 3, 0), new(3, 1, 0)], [new Face([0, 1, 2, 3], [[4, 5, 6, 7]])]),
        ["tomb"] = new(Ok(MeshDelete.Delete(Cube(), [7], null))),
        ["full"] = Full(false),
        ["turned"] = Full(true),
        ["styled"] = Full(false, true),
        ["grid32"] = new(Grid(3, 2)),
        ["grid22"] = new(Grid(2, 2)),
        ["plates4"] = Plates(4),
        ["plates6"] = Plates(6),
        ["dais"] = new(Dais()),
        ["gatehouse"] = Sample("gatehouse.carve"),
        ["arm"] = Sample("arm.carve"),
    };

    private static List<Op> Ops()
    {
        var up = new Vector3(0.1f, 0.2f, -0.3f);
        var tilted = new Vector3(1, 2, 3);
        return
        [
            new("move_vertices", m => O(MeshEdits.Move(m, V(m, 2), null, null, up)), [.. Plain, "gatehouse", "arm"]),
            new("move_edges", m => O(MeshEdits.Move(m, null, [E0(m)], null, up)), Plain),
            new("move_faces", m => O(MeshEdits.Move(m, null, null, [F0(m)], up)), [.. Plain, "gatehouse"]),
            new("move_symmetric", m => O(MeshEdits.Move(m, V(m, 1), null, null, up, new MirrorPlane(0, 0.5f))), ["box", "full"]),
            new("rotate_vertices", m => O(MeshEdits.Rotate(m, V(m, 3), null, null, tilted, 31, new Vector3(0.5f, 0.5f, 0.5f))), [.. Solid2, "gatehouse"]),
            new("rotate_faces_targets", m => O(MeshEdits.Rotate(m, null, null, [F0(m)], Vector3.UnitY, 45, null, true)), Solid),
            new("scale_vertices", m => O(MeshEdits.Scale(m, V(m, 4), null, null, new Vector3(1.5f, 0.5f, 2))), [.. Solid2, "gatehouse"]),
            new("scale_faces_targets", m => O(MeshEdits.Scale(m, null, null, [F0(m)], new Vector3(2, 1, 0.5f), null, true)), Solid),
            new("extrude_straight", m => O(MeshEdits.Extrude(m, [F0(m)], 0.4f)), [.. Plain, "gatehouse"]),
            new("extrude_inset", m => O(MeshEdits.Extrude(m, [F0(m)], 0.2f, 0.15f)), Solid2),
            new("extrude_recess_two", m => O(MeshEdits.Extrude(m, m.LiveFaces.Take(2), -0.1f, 0.05f)), ["box", "full", "turned", "tomb"]),
            new("extrude_holed", m => O(MeshEdits.Extrude(m, [m.LiveFaces.First(f => m.Faces[f].Holes.Count > 0)], 0.5f)), ["plate", "dais"]),
            new("displace_noise", m => O(Displacement.Displace(m, null, new NoiseSource(7, 0.5, 2), 0.1f, 0.5f, null, out _)), ["box", "full", "turned", "tomb", "grid32"]),
            new("displace_pinned_face", m => O(Displacement.Displace(m, null, new NoiseSource(3, 1, 1), 0.05f, 0, Vector3.UnitY, out _, [.. m.LiveFaces], true)), ["grid32", "grid22"]),
            new("displace_face_axis", m => O(Displacement.Displace(m, null, new NoiseSource(3, 1, 1), 0.05f, 0, Vector3.UnitY, out _, [F0(m)])), ["box", "full", "lface"]),
            new("subdivide_1", m => O(MeshEdits.Subdivide(m, 1)), [.. Solid2, "arm"]),
            new("subdivide_2", m => O(MeshEdits.Subdivide(m, 2)), ["quad", "box", "full", "turned", "arm"]),
            new("subdivide_3", m => O(MeshEdits.Subdivide(m, 3)), ["quad", "box", "full"]),
            new("plane_cut_caps", m => Cut(m, PlaneKeep.Both, true), [.. Solid, "gatehouse"]),
            new("plane_cut_open_above", m => Cut(m, PlaneKeep.Above, false), [.. Solid, "gatehouse"]),
            new("loop_cut", m => Loop(m, [0.5]), ["box", "full", "turned", "tomb", "grid32"]),
            new("loop_cut_two", m => Loop(m, [0.25, 0.75]), ["box", "full", "turned", "grid22"]),
            new("knife", m => Knife1(m), ["box", "full", "turned", "tomb", "grid32", "quad"]),
            new("tessellate", m => O(Tessellation.Tessellate(m, 0.4)), ["box", "full", "turned", "tomb", "lface", "plate", "gatehouse"]),
            new("tessellate_face", m => O(Tessellation.Tessellate(m, 0.3, [F0(m)])), ["box", "full", "lface", "plate"]),
            new("merge_faces", m => Merge(m, [0, 1]), ["grid32", "grid22"]),
            new("merge_four", m => Merge(m, [0, 1, 2, 3]), ["grid22", "grid32"]),
            new("bridge", m => O(Bridge.Join(m, [.. Enumerable.Range(0, m.Vertices.Count / 2)], [.. Enumerable.Range(m.Vertices.Count / 2, m.Vertices.Count / 2)])), ["plates4", "plates6"]),
            new("delete_vertex", m => O(MeshDelete.Delete(m, [m.LiveVertices.Last()], null)), ["box", "full", "turned", "grid32", "gatehouse"]),
            new("delete_face", m => O(MeshDelete.Delete(m, null, [F0(m)])), ["box", "full", "turned", "grid32", "gatehouse"]),
            new("mirror_all", m => O(MeshMirror.Mirror(m, null, new MirrorPlane(0, 0))), ["quad", "lface", "plate", "grid32", "gatehouse"]),
            new("mirror_face", m => O(MeshMirror.Mirror(m, [F0(m)], new MirrorPlane(0, 0))), ["box", "styled", "tomb", "grid32", "lface"]),
            // RV-164: decimate and the height flips (displace with refine), moved onto the atoms in T-254, written after the move.
            new("decimate_tolerance", m => Decimate(m, 0.05, null), ["full", "turned"]),
            new("decimate_max_faces", m => Decimate(m, null, 40), ["full", "turned"]),
            new("displace_refine", m => Refined(m), ["full", "turned"]),

            // Refusals: each EditResult.Refused path pinned once.
            new("refuse_move_zero", m => O(MeshEdits.Move(m, V(m, 1), null, null, Vector3.Zero)), ["box"]),
            new("refuse_move_unknown_vertex", m => O(MeshEdits.Move(m, [99], null, null, up)), ["box"]),
            new("refuse_rotate_zero_axis", m => O(MeshEdits.Rotate(m, V(m, 1), null, null, Vector3.Zero, 10)), ["box"]),
            new("refuse_scale_zero", m => O(MeshEdits.Scale(m, V(m, 1), null, null, new Vector3(0, 1, 1))), ["box"]),
            new("refuse_extrude_no_faces", m => O(MeshEdits.Extrude(m, [], 1)), ["box"]),
            new("refuse_extrude_deleted_face", m => O(MeshEdits.Extrude(m, [m.Faces.Select((f, i) => (f, i)).First(t => t.f.IsDeleted).i], 1)), ["tomb"]),
            new("refuse_displace_unknown_vertex", m => O(Displacement.Displace(m, [99], new NoiseSource(1, 1, 1), 0.1f, 0, null, out _)), ["box"]),
            new("refuse_subdivide_levels", m => O(MeshEdits.Subdivide(m, 0)), ["box"]),
            new("refuse_plane_cut_normal", m => Cut(m, PlaneKeep.Both, true, Vector3.Zero), ["box"]),
            new("refuse_plane_cut_misses", m => Cut(m, PlaneKeep.Both, true, null, 9), ["box"]),
            new("refuse_loop_cut_not_edge", m => Loop(m, [0.5], (0, 6)), ["box"]),
            new("refuse_loop_cut_at", m => Loop(m, [1.5]), ["box"]),
            new("refuse_knife_one_point", m => { var r = Knife.Cut(m, [Vector3.Zero]); return O(r.Edit); }, ["box"]),
            new("refuse_tessellate_max_edge", m => O(Tessellation.Tessellate(m, 0)), ["box"]),
            new("refuse_merge_one_face", m => Merge(m, [0]), ["grid22"]),
            new("refuse_merge_apart", m => Merge(m, [0, 2]), ["grid32"]),
            new("refuse_subdivide_holes", m => O(MeshEdits.Subdivide(m, 1)), ["plate"]),
            new("refuse_extrude_inset_holes", m => O(MeshEdits.Extrude(m, [0], 0.2f, 0.1f)), ["plate"]),
            new("refuse_mirror_layers", m => O(MeshMirror.Mirror(m, null, new MirrorPlane(0, 0))), ["full"]),
            new("refuse_scale_breaks_hole", m => O(MeshEdits.Scale(m, V(m, 4), null, null, new Vector3(1.5f, 0.5f, 2))), ["plate"]),
            new("refuse_delete_every_face", m => O(MeshDelete.Delete(m, null, [0])), ["plate"]),
            new("refuse_bridge_same_loop", m => O(Bridge.Join(m, [0, 1, 2, 3], [0, 1, 2, 3])), ["plates4"]),
            new("refuse_delete_nothing", m => O(MeshDelete.Delete(m, null, null)), ["box"]),
            new("refuse_mirror_axis", m => O(MeshMirror.Mirror(m, null, new MirrorPlane(5, 0))), ["box"]),
        ];
    }

    // A plane through the middle of the mesh's first live face's vertices, across x.
    private static Outcome Cut(PolygonMesh m, PlaneKeep keep, bool fill, Vector3? normal = null, float at = 0)
    {
        var centre = m.LiveVertices.Select(v => m.Vertices[v]).Aggregate(Vector3.Zero, (a, b) => a + b) / m.LiveVertices.Count();
        var r = PlaneCut.Cut(m, centre + new Vector3(at, 0, 0), normal ?? Vector3.Normalize(new Vector3(1, 0.3f, 0.1f)), keep, fill);
        return O(r.Edit, Inv($"warnings: {string.Join(" | ", r.Warnings)}\ncut_edges: {string.Join(" ", r.CutEdges.Select(e => $"{e.Lo}-{e.Hi}"))}"));
    }

    private static Outcome Loop(PolygonMesh m, double[] at, (int A, int B)? edge = null)
    {
        var r = LoopCut.Cut(m, edge ?? E0(m), at);
        return O(r.Edit, $"ring: {string.Join(" ", r.Ring)}");
    }

    private static Outcome Knife1(PolygonMesh m)
    {
        var c = m.Faces[F0(m)].Corners;
        var r = Knife.Cut(m, [Mid(m, c[0], c[1]), Mid(m, c[2], c[3])]);
        return O(r.Edit, $"edges: {string.Join(" ", r.Edges.Select(e => $"{e.From}>{e.To}"))}");
    }

    // The mesh tessellated first, so decimate has triangles to thin.
    private static Outcome Decimate(PolygonMesh m, double? tolerance, int? maxFaces)
    {
        var r = Decimation.Decimate(Ok(Tessellation.Tessellate(m, 0.4)), tolerance, maxFaces, null, out var report);
        return O(r, report is null ? "" : Inv($"faces: {report.FacesBefore} > {report.FacesAfter}\nlargest_error: {report.LargestError:R}\nwarning: {report.Warning}"));
    }

    private static Outcome Refined(PolygonMesh m)
    {
        var r = Displacement.Displace(m, null, new NoiseSource(7, 0.5, 2), 0.1f, 0.5f, null, out var report, [.. m.LiveFaces], refine: new Refinement(0.01, 0.4, 0.05));
        return O(r, report is null ? "" : Inv($"largest: {report.Largest:R}\nover_tolerance: {report.OverTolerance}\nwarnings: {string.Join(" | ", report.Warnings)}"));
    }

    private static Outcome Merge(PolygonMesh m, int[] faces)
    {
        var r = FaceMerge.Merge(m, faces, out var warnings);
        return O(r, $"warnings: {string.Join(" | ", warnings)}");
    }

    private static Dictionary<string, (Fixture, Func<PolygonMesh, Outcome>)> Build()
    {
        var fixtures = Fixtures();
        var cases = new Dictionary<string, (Fixture, Func<PolygonMesh, Outcome>)>(StringComparer.Ordinal);
        foreach (var op in Ops())
            foreach (var f in op.On)
                cases[$"{op.Name}__{f}"] = (fixtures[f], op.Run);
        return cases;
    }
}
