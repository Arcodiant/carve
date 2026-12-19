using System.Numerics;
using Carve.Core;
using Xunit;

namespace Carve.Core.Tests;

/// <summary>
/// The atomic edits (T-251): each atom's commit keeps the mesh healthy, carries every layer, hands out ids in call order,
/// and is byte-equal to the same change made by hand through <see cref="PolygonMesh.Edit"/> and <see cref="EditProvenance"/>.
/// </summary>
[Trait("Tier", "unit")]
public class MeshEditorTests
{
    /// <summary>A fixture: face 0 is the subject (its loop starts L0, L1, L2), face 1 a quad on edge L1-L2 whose two other vertices only it uses.</summary>
    public sealed record Fx(string Name, PolygonMesh Mesh, int L0, int L1, int L2, int Neighbour, int[] Private)
    {
        public override string ToString() => Name;
        public int N => Mesh.Vertices.Count;
        public int F => Mesh.Faces.Count;
        public Vector3 At(int v) => Mesh.Vertices[v];
        public Vector3 Normal => Vector3.Normalize(Vector3.Cross(At(L1) - At(L0), At(L2) - At(L0)));
        public Stencil Mean => Stencil.Of([(L0, 1), (L1, 1), (L2, 1)], 3);
    }

    private static readonly Quaternion Tilt = Quaternion.CreateFromAxisAngle(Vector3.Normalize(new Vector3(1, 2, 3)), 37 * MathF.PI / 180);

    private static Fx Build(string name, (float X, float Y)[] at, Face[] faces, bool turned, int[]? deleted = null)
    {
        var positions = at.Select(p => new Vector3(p.X, p.Y, 0)).Select(p => turned ? Vector3.Transform(p, Tilt) : p).ToArray();
        var mesh = PolygonMesh.Create(positions, faces, deleted).Mesh!;
        var live = mesh.LiveVertices.ToArray();
        var uvs = MeshUvs.None;
        foreach (var f in mesh.LiveFaces)
            uvs = uvs.WithFace(f, mesh.Faces[f].Corners.Select(v => new Vector2(at[v].X / 4, at[v].Y / 4)).ToArray());
        var s = faces[0].Loop;
        mesh = mesh
            .WithStyle(FaceStyle.None.WithColour([0], "#C8503C").WithMaterial([1], "oak").WithGroup("lid", [0, 1]))
            .WithWeights(VertexWeights.Of(live.Select(v => KeyValuePair.Create(v, new[] { new Influence(0, v % 2 == 0 ? 0.25 : 0.75), new Influence(1, v % 2 == 0 ? 0.75 : 0.25) }))))
            .WithShade(MeshShade.Of(ShadingMode.Smooth, [(s[0], s[1])]))
            .WithUvs(uvs.WithSeams([(s[0], s[1]), (s[1], s[2])], true))
            .WithTargets(MorphTargets.Of([MorphTarget.Of("Bulge", live.Select(v => KeyValuePair.Create(v, new Vector3(0, 0, 0.1f * (v + 1)))))]));
        return new Fx(turned ? name + " turned" : name, mesh, s[0], s[1], s[2], 1, faces[1].Loop.Where(v => !faces[0].Corners.Contains(v)).ToArray());
    }

    public static IEnumerable<Fx> Fixtures()
    {
        foreach (var turned in new[] { false, true })
        {
            yield return Build("quad", [(0, 0), (1, 0), (1, 1), (0, 1), (2, 0), (2, 1)], [new[] { 0, 1, 2, 3 }, new[] { 1, 4, 5, 2 }], turned);
            yield return Build("L", [(0, 0), (2, 0), (2, 1), (1, 1), (1, 2), (0, 2), (3, 0), (3, 1)],
                [new[] { 0, 1, 2, 3, 4, 5 }, new[] { 1, 6, 7, 2 }], turned);
            yield return Build("holed", [(0, 0), (3, 0), (3, 3), (0, 3), (1, 1), (1, 2), (2, 2), (2, 1), (4, 0), (4, 3)],
                [new Face([0, 1, 2, 3], [[4, 5, 6, 7]]), new[] { 1, 8, 9, 2 }], turned);
            yield return Build("tombstones", [(0, 0), (1, 0), (1, 1), (0, 1), (2, 0), (2, 1), (5, 5)],
                [new[] { 0, 1, 2, 3 }, new[] { 1, 4, 5, 2 }, Face.Deleted], turned, [6]);
        }
    }

    /// <summary>One atom's change, made through the atoms and by hand.</summary>
    public sealed record Scenario(string Name, Action<MeshEditor, Fx> Atoms, Func<Fx, (MeshResult Result, EditProvenance Provenance)> Hand)
    {
        public override string ToString() => Name;
    }

    private static Face Rotated(Face f) => new(f.Loop.Skip(1).Append(f.Loop[0]), f.Holes);

    public static IEnumerable<Scenario> Scenarios()
    {
        yield return new("blend", (e, x) => e.AddFace(new[] { x.L1, x.L0, e.Blend(x.Mean, x.Mean.Apply(x.Mesh.Vertices) + x.Normal * 0.3f) },
                new FaceOrigin(0, CornerOriginKind.Vertex)),
            x => (x.Mesh.Edit(addedVertices: [x.Mean.Apply(x.Mesh.Vertices) + x.Normal * 0.3f], addedFaces: [new[] { x.L1, x.L0, x.N }]),
                new EditProvenance().Vertex(x.N, VertexOrigin.Blend(x.Mean)).Face(x.F, new FaceOrigin(0, CornerOriginKind.Vertex))));
        yield return new("offset", (e, x) => e.AddFace(new[] { x.L1, x.L0, e.Offset(x.L0, x.At(x.L0) + x.Normal * 0.25f) },
                new FaceOrigin(0, CornerOriginKind.None)),
            x => (x.Mesh.Edit(addedVertices: [x.At(x.L0) + x.Normal * 0.25f], addedFaces: [new[] { x.L1, x.L0, x.N }]),
                new EditProvenance().Vertex(x.N, VertexOrigin.Offset(x.L0)).Face(x.F, new FaceOrigin(0, CornerOriginKind.None))));
        var stencils = new FaceOrigin(0, CornerOriginKind.Stencils) { CornerStencils = [Stencil.Of(1), Stencil.Of(0), Stencil.Of([(0, 1), (1, 1), (2, 1)], 3)] };
        yield return new("add face", (e, x) => e.AddFace(new[] { x.L1, x.L0, e.Offset(x.L1, x.At(x.L1) + x.Normal * 0.2f) }, stencils),
            x => (x.Mesh.Edit(addedVertices: [x.At(x.L1) + x.Normal * 0.2f], addedFaces: [new[] { x.L1, x.L0, x.N }]),
                new EditProvenance().Vertex(x.N, VertexOrigin.Offset(x.L1)).Face(x.F, stencils)));
        static Vector3 Inward(Fx x) => x.At(x.L0) + (x.Mean.Apply(x.Mesh.Vertices) - x.At(x.L0)) * 0.1f;
        yield return new("place", (e, x) => e.Place(x.L0, Inward(x)),
            x => (x.Mesh.Edit(movedVertices: [KeyValuePair.Create(x.L0, Inward(x))]), new EditProvenance()));
        static Stencil Remade(Fx x) => Stencil.Of([(x.L0, 2), (x.L1, 1), (x.L2, 1)], 4);
        yield return new("place remade", (e, x) => e.Place(x.L0, Inward(x), Remade(x)),
            x => (x.Mesh.Edit(movedVertices: [KeyValuePair.Create(x.L0, Inward(x))]), new EditProvenance().Vertex(x.L0, VertexOrigin.Blend(Remade(x)))));
        static (Stencil, Vector3)[] Chain(Fx x, int a, int b, params float[] ts) =>
            ts.Select(t => (Stencil.Lerp(a, b, t), Vector3.Lerp(x.At(a), x.At(b), t))).ToArray();
        yield return new("split", (e, x) => e.Split(x.L0, x.L1, Chain(x, x.L0, x.L1, 1 / 3f, 2 / 3f)),
            x =>
            {
                var f = x.Mesh.Faces[0];
                Face cut = new(f.Loop.Take(1).Concat([x.N, x.N + 1]).Concat(f.Loop.Skip(1)), f.Holes);
                return (x.Mesh.Edit(reshapedFaces: [KeyValuePair.Create(0, cut)], addedVertices: Chain(x, x.L0, x.L1, 1 / 3f, 2 / 3f).Select(c => c.Item2)),
                    new EditProvenance().Vertex(x.N, VertexOrigin.Blend(Stencil.Lerp(x.L0, x.L1, 1 / 3f)))
                        .Vertex(x.N + 1, VertexOrigin.Blend(Stencil.Lerp(x.L0, x.L1, 2 / 3f)))
                        .Face(0, new FaceOrigin(0, CornerOriginKind.Vertex)).Split(x.L0, x.L1, [x.N, x.N + 1]));
            });
        // The shared edge, given from its higher end: in each face the chain follows that face's own order, after the edge's first end.
        yield return new("split shared", (e, x) => e.Split(x.L2, x.L1, Chain(x, x.L2, x.L1, 0.25f, 0.75f)),
            x =>
            {
                var f = x.Mesh.Faces[0];
                var n = x.Mesh.Faces[1];
                Face cut = new(f.Loop.Take(2).Concat([x.N + 1, x.N]).Concat(f.Loop.Skip(2)), f.Holes);
                Face other = new(n.Loop.Concat([x.N, x.N + 1]));
                return (x.Mesh.Edit(reshapedFaces: [KeyValuePair.Create(0, cut), KeyValuePair.Create(1, other)], addedVertices: Chain(x, x.L2, x.L1, 0.25f, 0.75f).Select(c => c.Item2)),
                    new EditProvenance().Vertex(x.N, VertexOrigin.Blend(Stencil.Lerp(x.L2, x.L1, 0.25f)))
                        .Vertex(x.N + 1, VertexOrigin.Blend(Stencil.Lerp(x.L2, x.L1, 0.75f)))
                        .Face(0, new FaceOrigin(0, CornerOriginKind.Vertex)).Face(1, new FaceOrigin(1, CornerOriginKind.Vertex)).Split(x.L2, x.L1, [x.N, x.N + 1]));
            });
        yield return new("remove", (e, x) => { e.RemoveFace(x.Neighbour); foreach (var v in x.Private) e.RemoveVertex(v); },
            x => (x.Mesh.Edit(deletedVertices: x.Private, deletedFaces: [x.Neighbour]), new EditProvenance()));
        yield return new("rewrite", (e, x) => e.Rewrite(0, Rotated(x.Mesh.Faces[0]), new FaceOrigin(0, CornerOriginKind.Vertex)),
            x => (x.Mesh.Edit(reshapedFaces: [KeyValuePair.Create(0, Rotated(x.Mesh.Faces[0]))]), new EditProvenance().Face(0, new FaceOrigin(0, CornerOriginKind.Vertex))));
        // RV-164: the no-origin overloads (decimate's collapsed triangles; a cap or a bridge's quad).
        yield return new("rewrite no origin", (e, x) => e.Rewrite(0, Rotated(x.Mesh.Faces[0])),
            x => (x.Mesh.Edit(reshapedFaces: [KeyValuePair.Create(0, Rotated(x.Mesh.Faces[0]))]), new EditProvenance()));
        yield return new("add face no origin", (e, x) => e.AddFace(new[] { x.L1, x.L0, e.Offset(x.L0, x.At(x.L0) + x.Normal * 0.25f) }),
            x => (x.Mesh.Edit(addedVertices: [x.At(x.L0) + x.Normal * 0.25f], addedFaces: [new[] { x.L1, x.L0, x.N }]),
                new EditProvenance().Vertex(x.N, VertexOrigin.Offset(x.L0))));
    }

    public static TheoryData<Fx, Scenario> Cases()
    {
        var data = new TheoryData<Fx, Scenario>();
        foreach (var x in Fixtures()) foreach (var s in Scenarios()) data.Add(x, s);
        return data;
    }

    /// <summary>The Carve file of a model holding just <paramref name="mesh"/>, with the fixtures' material defined.</summary>
    private static string Bytes(PolygonMesh mesh) => CarveFile.Write(Model.Empty.WithMaterial(new Material("oak")).WithSkeleton(Bones).With("m", mesh));

    private static readonly Skeleton Bones = Skeleton.Create([new BoneSpec("root", null, Vector3.Zero, Quaternion.Identity), new BoneSpec("tip", "root", Vector3.UnitY, Quaternion.Identity)]).Skeleton!;

    private static EditResult Commit(Fx x, Scenario s, LayerRegistry? layers = null)
    {
        var editor = new MeshEditor(x.Mesh, layers);
        s.Atoms(editor, x);
        return editor.Commit();
    }

    [Theory, MemberData(nameof(Cases))]
    public void Each_atom_commits_with_no_new_health_problem(Fx x, Scenario s)
    {
        var result = Commit(x, s);
        Assert.True(result.Succeeded, string.Join("; ", result.Errors));
        var before = MeshHealth.Create(x.Mesh).Problems.Select(p => (p.Check, p.Element)).ToHashSet();
        Assert.DoesNotContain(MeshHealth.Create(result.Mesh!).Problems, p => !before.Contains((p.Check, p.Element)));
    }

    [Theory, MemberData(nameof(Cases))]
    public void Each_atom_is_byte_equal_to_the_same_edit_made_by_hand(Fx x, Scenario s)
    {
        var (hand, provenance) = s.Hand(x);
        Assert.True(hand.Succeeded, string.Join("; ", hand.Errors));
        var expected = Bytes(LayerRegistry.Standard.Carry(x.Mesh, hand.Mesh!, provenance));
        Assert.Equal(expected, Bytes(Commit(x, s).Mesh!));
    }

    [Theory, MemberData(nameof(Cases))]
    public void The_same_atoms_twice_give_the_same_bytes(Fx x, Scenario s) =>
        Assert.Equal(Bytes(Commit(x, s).Mesh!), Bytes(Commit(x, s).Mesh!));

    [Fact]
    public void A_remade_vertex_differs_from_a_plain_place()
    {
        var x = Fixtures().First();
        var all = Scenarios().ToDictionary(s => s.Name);
        Assert.NotEqual(Bytes(Commit(x, all["place"]).Mesh!), Bytes(Commit(x, all["place remade"]).Mesh!));
    }

    /// <summary>A registry of the standard layers and four that record which rule ran on which element.</summary>
    private static LayerRegistry Recording(List<string> log) => LayerRegistry.Standard
        .With(new VertexLayer<int>("rv", 0, m => m.LiveVertices.ToDictionary(v => v, _ => 1), (_, m, _) => m,
            (VertexOrigin o, IReadOnlyDictionary<int, int> _, out int value) => { log.Add($"v create {o.Kind} {string.Join(",", o.Sources.Terms.Select(t => t.Element))}"); value = 1; return true; },
            (int v, VertexOrigin? o, int c, IReadOnlyDictionary<int, int> _, out int value) => { log.Add($"v move {v} {o?.Kind}"); value = c; return true; }))
        .With(new EdgeLayer<int>("re", 0, m => m.LiveFaces.SelectMany(f => Edges(m.Faces[f])).Distinct().ToDictionary(e => e, _ => 1), (_, m, _) => m,
            ((int Lo, int Hi) parent, int value, (int Lo, int Hi) piece, out int result) => { log.Add($"e split {parent.Lo}-{parent.Hi} {piece.Lo}-{piece.Hi}"); result = value; return true; }))
        .With(new FaceLayer<int>("rf", 0, m => m.LiveFaces.ToDictionary(f => f, _ => 1), (_, m, _) => m,
            (FaceOrigin o, IReadOnlyDictionary<int, int> _, out int value) => { log.Add($"f create from {o.Face}"); value = 1; return true; },
            (int f, FaceOrigin? o, int c, out int value) => { log.Add($"f reshape {f} {o?.Corners}"); value = c; return true; }))
        .With(new CornerLayer<int>("rc", 0, m => m.LiveFaces.ToDictionary(f => f, f => m.Faces[f].Corners.ToArray()), (_, m, _) => m,
            (IReadOnlyList<(int Value, double Weight)> terms, Stencil st, out int value) => { log.Add($"c combine {string.Join(",", terms.Select(t => t.Value))}"); value = 0; return true; },
            EqualityComparer<int>.Default,
            (int f, int c, int v, int current, out int value) => { log.Add($"c move {f}.{c} {v}"); value = current; return true; }));

    private static IEnumerable<(int, int)> Edges(Face f) =>
        f.Holes.Prepend(f.Loop).SelectMany(l => l.Select((v, i) => (Math.Min(v, l[(i + 1) % l.Count]), Math.Max(v, l[(i + 1) % l.Count]))));

    [Theory]
    [InlineData("blend", "v create Blend 0,1,2", "f create from 0", "c combine 0,1,2")]
    [InlineData("offset", "v create Offset 0", "f create from 0")]
    [InlineData("add face", "v create Offset 1", "f create from 0", "c combine 1", "c combine 0", "c combine 0,1,2")]
    [InlineData("place", "v move 0 ", "c move 0.0 0")]
    [InlineData("place remade", "v move 0 Blend", "c move 0.0 0")]
    [InlineData("split", "v create Blend 0,1", "e split 0-1 0-6", "e split 0-1 6-7", "e split 0-1 1-7", "f reshape 0 Vertex", "c combine 0,1")]
    [InlineData("split shared", "e split 1-2 1-7", "e split 1-2 6-7", "e split 1-2 2-6", "f reshape 0 Vertex", "f reshape 1 Vertex")]
    [InlineData("rewrite", "f reshape 0 Vertex")]
    public void Every_layer_runs_its_rule_on_the_element_the_atom_names(string scenario, params string[] expected)
    {
        var log = new List<string>();
        var x = Fixtures().First();
        var result = Commit(x, Scenarios().Single(s => s.Name == scenario), Recording(log));
        Assert.True(result.Succeeded);
        foreach (var line in expected) Assert.Contains(line, log);
    }

    [Fact]
    public void A_removed_element_has_no_value_in_any_layer()
    {
        var log = new List<string>();
        var x = Fixtures().First();
        var mesh = Commit(x, Scenarios().Single(s => s.Name == "remove"), Recording(log)).Mesh!;
        Assert.Empty(log);
        Assert.False(mesh.Style!.Materials.ContainsKey(1));
        Assert.All(x.Private, v => Assert.DoesNotContain(v, mesh.Weights!.Vertices));
    }

    [Fact]
    public void A_stencil_naming_a_new_vertex_carries_its_weights_and_deltas()
    {
        // RV-164: the vertex layers once read only the values before the edit, so a new source added nothing.
        var x = Fixtures().First();
        var editor = new MeshEditor(x.Mesh);
        var a = editor.Blend(Stencil.Lerp(x.L0, x.L1, 0.5), (x.At(x.L0) + x.At(x.L1)) / 2);
        var b = editor.Blend(Stencil.Of(a), x.At(x.L0) + new Vector3(0, -0.5f, 0));
        var c = editor.Offset(a, x.At(x.L0) + new Vector3(0, 0, 1));
        editor.Place(x.L2, x.At(x.L2), remade: Stencil.Of(a));
        var result = editor.Commit();
        Assert.True(result.Succeeded, string.Join("; ", result.Errors));
        var mesh = result.Mesh!;
        var target = mesh.Targets!.All[0];
        Assert.Equal([new Influence(0, 0.5), new Influence(1, 0.5)], mesh.Weights!.Of(a));
        Assert.Equal(mesh.Weights.Of(a), mesh.Weights.Of(b));
        Assert.Equal(mesh.Weights.Of(a), mesh.Weights.Of(x.L2));
        Assert.False(mesh.Weights.Has(c)); // an offset vertex starts unweighted (the person, 2026-11-18)
        Assert.NotEqual(Vector3.Zero, target.DeltaOf(a));
        Assert.Equal(target.DeltaOf(a), target.DeltaOf(b));
        Assert.Equal(target.DeltaOf(a), target.DeltaOf(c));
        Assert.Equal(target.DeltaOf(a), target.DeltaOf(x.L2));
    }

    [Fact]
    public void Ids_are_given_in_call_order_after_every_slot_tombstones_too()
    {
        var x = Fixtures().Single(f => f.Name == "tombstones");
        var e = new MeshEditor(x.Mesh);
        var a = e.Offset(0, new Vector3(0, 0, 1));
        var chain = e.Split(2, 1, [(Stencil.Lerp(2, 1, 0.25), new Vector3(1, 0.75f, 0)), (Stencil.Lerp(2, 1, 0.75), new Vector3(1, 0.25f, 0))]);
        var b = e.Blend(Stencil.Of(3), new Vector3(0, 1, 1));
        var f1 = e.AddFace(new[] { 1, 0, a }, new FaceOrigin(0, CornerOriginKind.None));
        var f2 = e.AddFace(new[] { 0, 3, b, a }, new FaceOrigin(0, CornerOriginKind.None));
        e.Place(3, new Vector3(0, 1.1f, 0));
        e.Place(0, new Vector3(0, -0.1f, 0));
        Assert.Equal([7, 8, 9, 10], [a, .. chain, b]);
        Assert.Equal((3, 4), (f1, f2));
        var result = e.Commit();
        Assert.True(result.Succeeded, string.Join("; ", result.Errors));
        Assert.Equal([0, 3], result.MovedVertices);
        Assert.Equal([7, 8, 9, 10], result.NewVertices);
        Assert.Equal([3, 4], result.NewFaces);
        Assert.Same(DeletedElements.None, result.Deleted);
        Assert.Equal([0, 1, 9, 8, 2, 3], result.Mesh!.Faces[0].Loop);
        Assert.Equal([1, 4, 5, 2, 8, 9], result.Mesh.Faces[1].Loop);
    }

    [Fact]
    public void Commit_reports_removals_and_the_edits_own_extras()
    {
        var x = Fixtures().First();
        var e = new MeshEditor(x.Mesh);
        e.RemoveFace(1);
        foreach (var v in x.Private) e.RemoveVertex(v);
        ExtrudedFace[] extruded = [new(0, 0, [], [])];
        SplitFace[] split = [new(0, [0])];
        var result = e.Commit(extruded, split);
        Assert.Equal([4, 5], result.Deleted.Vertices);
        Assert.Equal([1], result.Deleted.Faces);
        Assert.Same(extruded, result.Extruded);
        Assert.Same(split, result.Split);
    }

    [Fact]
    public void Commit_refuses_through_the_meshs_validation_remapped_by_element()
    {
        var e = new MeshEditor(Fixtures().First().Mesh);
        e.RemoveVertex(0);
        var result = e.Commit(remap: err => new MeshError("remapped " + err.Element, err.Message));
        Assert.False(result.Succeeded);
        Assert.NotEmpty(result.Errors);
        Assert.All(result.Errors, err => Assert.StartsWith("remapped ", err.Element));
        Assert.Empty(result.NewVertices);
    }

    private static MeshEditor Editor() => new(Fixtures().Single(f => f.Name == "tombstones").Mesh);

    [Fact] public void Blend_refuses_an_unknown_source() => Assert.Throws<ArgumentException>(() => Editor().Blend(Stencil.Of(99), default));
    [Fact] public void Blend_refuses_a_tombstone_source() => Assert.Throws<ArgumentException>(() => Editor().Blend(Stencil.Of(6), default));
    [Fact] public void Offset_refuses_a_removed_source()
    {
        var e = Editor();
        e.RemoveVertex(3);
        Assert.Throws<ArgumentException>(() => e.Offset(3, default));
    }
    [Fact] public void Place_refuses_an_unknown_vertex() => Assert.Throws<ArgumentException>(() => Editor().Place(-1, default));
    [Fact] public void Place_refuses_a_new_vertex()
    {
        var e = Editor();
        Assert.Throws<ArgumentException>(() => e.Place(e.Offset(0, default), default));
    }
    [Fact] public void Place_refuses_a_vertex_placed_twice()
    {
        var e = Editor();
        e.Place(0, default);
        Assert.Throws<ArgumentException>(() => e.Place(0, Vector3.One, Stencil.Of(1)));
    }
    [Fact] public void Place_refuses_a_remade_stencil_over_an_unknown_source() => Assert.Throws<ArgumentException>(() => Editor().Place(0, default, Stencil.Of(42)));
    [Fact] public void AddFace_refuses_an_unknown_vertex() => Assert.Throws<ArgumentException>(() => Editor().AddFace(new[] { 0, 1, 42 }, new FaceOrigin(0, CornerOriginKind.None)));
    [Fact] public void AddFace_refuses_a_tombstone_origin() => Assert.Throws<ArgumentException>(() => Editor().AddFace(new[] { 0, 1, 2 }, new FaceOrigin(2, CornerOriginKind.None)));
    [Fact] public void Rewrite_refuses_a_face_rewritten_twice()
    {
        var e = Editor();
        e.Rewrite(0, new[] { 1, 2, 3, 0 }, new FaceOrigin(0, CornerOriginKind.Vertex));
        Assert.Throws<ArgumentException>(() => e.Rewrite(0, new[] { 2, 3, 0, 1 }, new FaceOrigin(0, CornerOriginKind.Vertex)));
    }
    [Fact] public void Rewrite_refuses_an_unknown_face() =>
        Assert.Throws<ArgumentException>(() => Editor().Rewrite(99, new[] { 1, 2, 3, 0 }, new FaceOrigin(0, CornerOriginKind.Vertex)));
    [Fact] public void Rewrite_with_no_origin_refuses_a_face_rewritten_twice()
    {
        var e = Editor();
        e.Rewrite(0, new[] { 1, 2, 3, 0 });
        Assert.Throws<ArgumentException>(() => e.Rewrite(0, new[] { 2, 3, 0, 1 }, new FaceOrigin(0, CornerOriginKind.Vertex)));
    }
    [Fact] public void Rewrite_with_no_origin_refuses_an_unknown_face() => Assert.Throws<ArgumentException>(() => Editor().Rewrite(99, new[] { 1, 2, 3, 0 }));
    [Fact] public void Rewrite_with_no_origin_refuses_an_unknown_vertex() => Assert.Throws<ArgumentException>(() => Editor().Rewrite(0, new[] { 1, 2, 42, 0 }));
    [Fact] public void AddFace_with_no_origin_refuses_an_unknown_vertex() => Assert.Throws<ArgumentException>(() => Editor().AddFace(new[] { 0, 1, 42 }));
    [Fact] public void An_unchecked_commit_refuses_a_removal()
    {
        // RV-164: the unchecked path makes no tombstone, so it must not report one.
        var e = Editor();
        e.RemoveFace(0);
        Assert.Throws<InvalidOperationException>(() => e.Commit(null, null, null, validate: false));
    }
    [Fact] public void RemoveVertex_refuses_a_new_vertex()
    {
        var e = Editor();
        Assert.Throws<ArgumentException>(() => e.RemoveVertex(e.Offset(0, default)));
    }
    [Fact] public void Rewrite_refuses_a_removed_face()
    {
        var e = Editor();
        e.RemoveFace(0);
        Assert.Throws<ArgumentException>(() => e.Rewrite(0, new[] { 1, 2, 3, 0 }, new FaceOrigin(0, CornerOriginKind.Vertex)));
    }
    [Fact] public void Split_refuses_a_pair_that_is_not_an_edge() =>
        Assert.Throws<ArgumentException>(() => Editor().Split(0, 2, [(Stencil.Lerp(0, 2, 0.5), default)]));
    [Fact] public void Split_refuses_an_edge_split_already()
    {
        var e = Editor();
        e.Split(0, 1, [(Stencil.Lerp(0, 1, 0.5), default)]);
        Assert.Throws<ArgumentException>(() => e.Split(1, 0, [(Stencil.Lerp(1, 0, 0.5), default)]));
    }
    [Fact] public void Split_refuses_an_empty_chain() => Assert.Throws<ArgumentException>(() => Editor().Split(0, 1, []));
    [Fact] public void RemoveFace_refuses_a_tombstone() => Assert.Throws<ArgumentException>(() => Editor().RemoveFace(2));
    [Fact] public void RemoveFace_refuses_a_new_face()
    {
        var e = Editor();
        Assert.Throws<ArgumentException>(() => e.RemoveFace(e.AddFace(new[] { 0, 1, 2 }, new FaceOrigin(0, CornerOriginKind.None))));
    }
    [Fact] public void RemoveVertex_refuses_an_unknown_vertex() => Assert.Throws<ArgumentException>(() => Editor().RemoveVertex(7));
}
