using System.Numerics;

namespace Carve.Core;

/// <summary>
/// Solidify (M-14, T-313), written on <see cref="MeshEditor"/>'s atoms alone: a surface becomes a wall of even thickness.
/// </summary>
/// <remarks>
/// <para><b>Placement.</b> Along each face's own normal the wall spans <c>(offset - 1) / 2 * thickness</c> (the second shell)
/// to <c>(offset + 1) / 2 * thickness</c> (the original shell, whose ids stay), so -1 builds wholly against the normals
/// and 1 wholly along them. Each shell's faces lie in the plane of the original moved along its normal by exactly that
/// share (as <c>extrude</c> places a cap). A vertex goes where the moved planes of its faces meet: <c>v + P * share</c>
/// where <c>P = N+ * (sum of the distinct unit normals)</c>, <c>N = sum of n nT</c> over them and <c>N+</c> its pseudo-inverse
/// (eigenvalues under 1e-9 dropped). One plane gives <c>n</c>, two the line of their meeting, three their point, and more
/// the least-squares point. Normals within 1e-6 of equal are one plane.</para>
/// <para><b>Ids.</b> Every original vertex and face keeps its id, the original shell moved by its share. Appended: the second
/// shell's vertices (a one-term <see cref="MeshEditor.Blend"/> of each used vertex, in vertex order: an Offset would lose its weights), its faces in face order wound
/// the other way (<c>[c0, c(n-1), ..., c1]</c>), then one rim quad <c>[a, a', b', b]</c> per open edge in edge order
/// (a to b as its face runs it). <see cref="EditResult.MovedVertices"/> are the originals moved (none at offset -1),
/// <see cref="EditResult.NewVertices"/> the second shell's, <see cref="EditResult.NewFaces"/> its faces then the rims.</para>
/// <para><b>Layers.</b> A second-shell face copies its source's face values and corner values corner for corner; a rim takes
/// its face's values and is unmapped; the second shell's edges take their source edges' hard marks and seams; both long
/// edges of a rim are marked hard.</para>
/// </remarks>
public static class MeshSolidify
{
    /// <summary>Normals this close (dot above 1 less this) are one plane.</summary>
    private const double SamePlane = 1e-6;

    /// <summary>A corner whose planes leave a weaker direction than this would run far off along it.</summary>
    private const double TooParallel = 1e-4;

    public static EditResult Solidify(PolygonMesh mesh, float thickness, float offset)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        var errors = new List<MeshError>();
        if (!float.IsFinite(thickness) || thickness <= 0)
            errors.Add(new MeshError("thickness", MeshEdits.Invariant($"{thickness} is not a thickness: give a finite distance above 0")));
        if (!float.IsFinite(offset) || offset < -1 || offset > 1)
            errors.Add(new MeshError("offset", MeshEdits.Invariant($"{offset} is not an offset: give a number from -1 (inward) to 1 (outward)")));
        var live = mesh.LiveFaces.ToArray();
        if (live.Length == 0) errors.Add(new MeshError("faces", "the mesh has no faces to give a wall"));
        var topology = mesh.Topology;
        foreach (var f in live)
            if (mesh.Faces[f].HasHoles) errors.Add(new MeshError(MeshEdits.Invariant($"faces[{f}]"), "has holes: solidify does not wall a face with holes"));
        foreach (var e in topology.Edges)
            if (e.Faces.Count > 2 || (e.Faces.Count == 2 && !e.IsManifold))
                errors.Add(new MeshError(e.Name, MeshEdits.Invariant(
                    $"is on {e.Faces.Count} faces{(e.Faces.Count == 2 ? " that wind the same way along it" : "")}: solidify walls an edge on one face or on two that agree")));
        if (errors.Count > 0) return EditResult.Refused(errors);

        var verts = mesh.Vertices;
        var normal = new Dictionary<int, double[]>();
        foreach (var f in live)
        {
            var n = mesh.FaceNormal(f);
            if (n.LengthSquared() < 0.5f) errors.Add(new MeshError(MeshEdits.Invariant($"faces[{f}]"), "has no area, so no side to thicken"));
            normal[f] = [n.X, n.Y, n.Z];
        }
        if (errors.Count > 0) return EditResult.Refused(errors);

        // Each used vertex's move per unit of share (the rule above).
        var used = live.SelectMany(f => mesh.Faces[f].Loop).Distinct().Order().ToArray();
        var unit = new Dictionary<int, double[]>();
        foreach (var v in used)
        {
            var (u, weakest) = Mitre(topology.VertexFaces(v).Select(f => normal[f]).ToArray());
            if (weakest < TooParallel)
                errors.Add(new MeshError(MeshEdits.Invariant($"vertices[{v}]"), "its faces' planes are too near parallel to meet at a corner of the wall, which would run far off: no thickness fits here"));
            unit[v] = u;
        }
        if (errors.Count > 0) return EditResult.Refused(errors);

        float Outer(float t) => (offset + 1) / 2 * t;
        float Inner(float t) => (offset - 1) / 2 * t;
        Vector3 At(int v, float share) => share == 0 ? verts[v]
            : new Vector3((float)(verts[v].X + unit[v][0] * share), (float)(verts[v].Y + unit[v][1] * share), (float)(verts[v].Z + unit[v][2] * share));

        // A wall folds where an edge of a moved face turns back on itself (a face past its own collapse): the first thickness
        // at which that happens is found by bisection, shortcut: it assumes the faces fold once, going up from 0.
        bool Turns(int f, float share)
        {
            var loop = mesh.Faces[f].Loop;
            for (var i = 0; i < loop.Count; i++)
            {
                int a = loop[i], b = loop[(i + 1) % loop.Count];
                var was = verts[b] - verts[a];
                if (Vector3.Dot(At(b, share) - At(a, share), was) <= 1e-6f * was.LengthSquared()) return true;
            }
            return false;
        }
        List<int> Folded(float t) => [.. live.Where(f => Turns(f, Outer(t)) || Turns(f, Inner(t)))];
        var bad = Folded(thickness);
        if (bad.Count > 0)
        {
            float lo = 0, hi = thickness;
            for (var i = 0; i < 40; i++)
            {
                var mid = (lo + hi) / 2;
                if (Folded(mid).Count == 0) lo = mid; else hi = mid;
            }
            var fits = RoundDown(lo);
            foreach (var f in bad)
                errors.Add(new MeshError(MeshEdits.Invariant($"faces[{f}]"), MeshEdits.Invariant(
                    $"a thickness of {thickness} folds the wall here (an edge of it would turn back on itself): the largest thickness that fits is {fits}")));
            return EditResult.Refused(errors);
        }

        var editor = new MeshEditor(mesh);
        if (Outer(thickness) != 0) foreach (var v in used) editor.Place(v, At(v, Outer(thickness)));
        var inner = used.ToDictionary(v => v, v => editor.Blend(Stencil.Of(v), At(v, Inner(thickness))));
        foreach (var f in live)
        {
            var face = mesh.Faces[f];
            var stencils = new List<Stencil>();
            var loop = new int[face.Loop.Count];
            for (var j = 0; j < loop.Length; j++)
            {
                var i = j == 0 ? 0 : loop.Length - j;
                stencils.Add(Stencil.Of(i));
                loop[j] = inner[face.Loop[i]];
            }
            editor.AddFace(new Face(loop), new FaceOrigin(f, CornerOriginKind.Stencils) { CornerStencils = stencils });
        }
        foreach (var e in topology.Edges) editor.EdgeFrom(inner[e.Lo], inner[e.Hi], [(e.Lo, e.Hi)]);
        foreach (var e in topology.Edges.Where(e => e.Faces.Count == 1))
        {
            var (a, b) = e.Faces[0].LoToHi ? (e.Lo, e.Hi) : (e.Hi, e.Lo);
            editor.AddFace(new Face([a, inner[a], inner[b], b]), new FaceOrigin(e.Faces[0].Face, CornerOriginKind.None));
            editor.MarkEdge(a, b);
            editor.MarkEdge(inner[a], inner[b]);
        }
        return editor.Commit();
    }

    /// <summary>The largest 4-significant-figure number not above <paramref name="x"/>.</summary>
    private static float RoundDown(float x)
    {
        if (x <= 0) return 0;
        var scale = Math.Pow(10, 3 - Math.Floor(Math.Log10(x)));
        return (float)(Math.Floor(x * scale) / scale);
    }

    /// <summary>The move per unit share, and the weakest direction the planes fix (1 for one plane; small when two are near parallel).</summary>
    private static (double[] Move, double Weakest) Mitre(IReadOnlyList<double[]> normals)
    {
        var planes = new List<double[]>();
        foreach (var n in normals)
            if (!planes.Any(p => p[0] * n[0] + p[1] * n[1] + p[2] * n[2] > 1 - SamePlane)) planes.Add(n);
        var m = new double[3, 3];
        var sum = new double[3];
        foreach (var p in planes)
            for (var i = 0; i < 3; i++)
            {
                sum[i] += p[i];
                for (var j = 0; j < 3; j++) m[i, j] += p[i] * p[j];
            }
        var v = new double[3, 3] { { 1, 0, 0 }, { 0, 1, 0 }, { 0, 0, 1 } };
        for (var sweep = 0; sweep < 12; sweep++)
            foreach (var (p, q) in new[] { (0, 1), (0, 2), (1, 2) })
            {
                if (m[p, q] == 0) continue;
                var theta = (m[q, q] - m[p, p]) / (2 * m[p, q]);
                var t = (theta >= 0 ? 1 : -1) / (Math.Abs(theta) + Math.Sqrt(theta * theta + 1));
                var c = 1 / Math.Sqrt(t * t + 1);
                var s = t * c;
                for (var k = 0; k < 3; k++)
                {
                    (m[k, p], m[k, q]) = (c * m[k, p] - s * m[k, q], s * m[k, p] + c * m[k, q]);
                    (v[k, p], v[k, q]) = (c * v[k, p] - s * v[k, q], s * v[k, p] + c * v[k, q]);
                }
                for (var k = 0; k < 3; k++) (m[p, k], m[q, k]) = (c * m[p, k] - s * m[q, k], s * m[p, k] + c * m[q, k]);
            }
        var move = new double[3];
        var weakest = double.MaxValue;
        for (var k = 0; k < 3; k++)
        {
            if (m[k, k] < 1e-9) continue;
            weakest = Math.Min(weakest, m[k, k]);
            var along = (v[0, k] * sum[0] + v[1, k] * sum[1] + v[2, k] * sum[2]) / m[k, k];
            for (var i = 0; i < 3; i++) move[i] += along * v[i, k];
        }
        return (move, weakest);
    }
}
