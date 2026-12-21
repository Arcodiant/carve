using System.Numerics;

namespace Carve.Core;

/// <summary>
/// Solidify (M-14, T-313), written on <see cref="MeshEditor"/>'s atoms alone: a surface becomes a wall of even thickness.
/// </summary>
/// <remarks>
/// <para><b>Placement.</b> Along each face's own normal the wall spans <c>(offset - 1) / 2 * thickness</c> (the second shell)
/// to <c>(offset + 1) / 2 * thickness</c> (the original shell, whose ids stay), so -1 builds wholly against the normals
/// and 1 wholly along them. Each shell's faces lie in the plane of the original moved along its normal by that share (as
/// <c>extrude</c> places a cap): exactly where at most three distinct planes meet at each corner, and approximately at a
/// corner of more (a pyramid's apex on an oblong base), whose moved planes need not meet in one point. A vertex goes where the moved planes of its faces meet: <c>v + P * share</c>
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

    /// <summary>A corner that moves more than this many times its share runs far off: two faces folded back to 0.81 degrees apart.</summary>
    private const double FarOff = 141.4;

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
        foreach (var v in live.SelectMany(f => mesh.Faces[f].Loop).Distinct().Order())
            if (!OneFan(topology, v))
                errors.Add(new MeshError(MeshEdits.Invariant($"vertices[{v}]"), MeshEdits.Invariant(
                    $"its {topology.VertexFaces(v).Count} faces form more than one fan round it: solidify walls a vertex only where its faces join edge to edge")));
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
            var u = Mitre(topology.VertexFaces(v).Select(f => normal[f]).ToArray());
            if (Math.Sqrt(u[0] * u[0] + u[1] * u[1] + u[2] * u[2]) > FarOff)
                errors.Add(new MeshError(MeshEdits.Invariant($"vertices[{v}]"), "its faces' planes are too near parallel to meet at a corner of the wall, which would run far off: no thickness fits here"));
            unit[v] = u;
        }
        if (errors.Count > 0) return EditResult.Refused(errors);

        float Outer(float t) => (offset + 1) / 2 * t;
        float Inner(float t) => (offset - 1) / 2 * t;
        Vector3 At(int v, float share) => share == 0 ? verts[v]
            : new Vector3((float)(verts[v].X + unit[v][0] * share), (float)(verts[v].Y + unit[v][1] * share), (float)(verts[v].Z + unit[v][2] * share));

        // A wall folds where an edge of a moved face turns back on itself, the face turns over, or a corner reaches a side not
        // next to it (RV-179). Corners move in proportion to the thickness, so an edge's run along its old direction is linear in
        // it, and the area along the old normal and a corner's side of a side's line quadratic: each face's first fold is
        // solved for, stopping 1e-6 short of it.
        (double At, string Why) Folds(int f, double perThickness)
        {
            var loop = mesh.Faces[f].Loop;
            var p = loop.Select(v => new[] { (double)verts[v].X - verts[loop[0]].X, (double)verts[v].Y - verts[loop[0]].Y, (double)verts[v].Z - verts[loop[0]].Z }).ToArray();
            var u = loop.Select(v => unit[v].Select(x => x * perThickness).ToArray()).ToArray();
            double Det(double[] a, double[] b) => normal[f][0] * (a[1] * b[2] - a[2] * b[1]) + normal[f][1] * (a[2] * b[0] - a[0] * b[2]) + normal[f][2] * (a[0] * b[1] - a[1] * b[0]);
            static double[] Sub(double[] a, double[] b) => [a[0] - b[0], a[1] - b[1], a[2] - b[2]];
            static double Dot(double[] a, double[] b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
            double edge = double.PositiveInfinity, a0 = 0, a1 = 0, a2 = 0, cross = double.PositiveInfinity;
            for (var i = 0; i < loop.Count; i++)
            {
                var j = (i + 1) % loop.Count;
                double length = 0, closing = 0;
                for (var x = 0; x < 3; x++)
                {
                    length += (p[j][x] - p[i][x]) * (p[j][x] - p[i][x]);
                    closing -= (p[j][x] - p[i][x]) * (u[j][x] - u[i][x]);
                }
                if (closing > 0) edge = Math.Min(edge, length / closing);
                a0 += Det(p[i], p[j]);
                a1 += Det(p[i], u[j]) + Det(u[i], p[j]);
                a2 += Det(u[i], u[j]);
                // Each other corner k meets side i-j's line where Det(side, k - i) is 0; it crosses the side if it is between i and j there.
                var (side, dSide) = (Sub(p[j], p[i]), Sub(u[j], u[i]));
                for (var k = 0; k < loop.Count; k++)
                {
                    if (k == i || k == j) continue;
                    var (to, dTo) = (Sub(p[k], p[i]), Sub(u[k], u[i]));
                    foreach (var t in PositiveRoots(Det(side, to), Det(side, dTo) + Det(dSide, to), Det(dSide, dTo)))
                    {
                        if (t >= cross) break;
                        double[] s = [side[0] + t * dSide[0], side[1] + t * dSide[1], side[2] + t * dSide[2]], r = [to[0] + t * dTo[0], to[1] + t * dTo[1], to[2] + t * dTo[2]];
                        var along = Dot(s, r);
                        if (along >= 0 && along <= Dot(s, s)) { cross = t; break; }
                    }
                }
            }
            // The smallest root above 0 of a0 + a1 t + a2 t^2, a0 > 0.
            var root = Math.Sqrt(a1 * a1 - 4 * a0 * a2) - a1;
            var over = root > 0 ? 2 * a0 / root : double.PositiveInfinity;
            var first = Math.Min(edge, Math.Min(over, cross));
            var why = over < 0.999 * edge && over <= cross ? "the face would turn over"
                : cross < edge ? "a corner of it would cross a side not next to it" : "an edge of it would turn back on itself";
            return (first * (1 - 1e-6), why);
        }
        var folds = live.SelectMany(f => new[] { (offset + 1.0) / 2, (offset - 1.0) / 2 }.Select(share => (Face: f, Fold: Folds(f, share)))).ToArray();
        // The solve is exact where a face moves in its own plane; where it does not (a corner of more than three planes, a
        // face not flat) the wall can still fold a little sooner, so the thickness named is one a build accepts, halved
        // down to it if need be (RV-179).
        float? named = null;
        float Fits() => named ??= Largest();
        float Largest()
        {
            var fits = RoundDown(Math.Min(folds.Min(x => x.Fold.At) * (1 - 1e-7), thickness));
            double lo = 0, hi = fits;
            if (Build(fits).Succeeded) return fits;
            for (var i = 0; i < 40 && hi - lo > 1e-5 * hi; i++)
                if (Build((float)((lo + hi) / 2)).Succeeded) lo = (lo + hi) / 2; else hi = (lo + hi) / 2;
            for (fits = RoundDown(lo); fits > 0 && !Build(fits).Succeeded;) fits = RoundDown(fits * 0.999);
            return fits;
        }
        foreach (var bad in folds.Where(x => thickness >= x.Fold.At).GroupBy(x => x.Face, x => x.Fold))
            errors.Add(new MeshError(MeshEdits.Invariant($"faces[{bad.Key}]"), MeshEdits.Invariant(
                $"a thickness of {thickness} folds the wall here ({bad.Min().Why}): the largest thickness that fits is {Fits()}")));
        if (errors.Count > 0) return EditResult.Refused(errors);

        var result = Build(thickness);
        if (result.Succeeded) return result;
        // A fold the solve missed is named by the input face whose copy (inner shell first, then rims) it is (RV-179).
        var copied = live.Concat(topology.Edges.Where(e => e.Faces.Count == 1).Select(e => e.Faces[0].Face)).ToArray();
        return EditResult.Refused([.. result.Errors.Select(e =>
            e.Element.StartsWith("faces[", StringComparison.Ordinal) && int.TryParse(e.Element[6..e.Element.IndexOf(']', StringComparison.Ordinal)], out var n)
                && n >= mesh.Faces.Count && n - mesh.Faces.Count < copied.Length
                ? new MeshError(MeshEdits.Invariant($"faces[{copied[n - mesh.Faces.Count]}]"), MeshEdits.Invariant(
                    $"a thickness of {thickness} folds the wall here (its copy, {e.Element}: {e.Message}): the largest thickness that fits is {Fits()}"))
                : e)]);

        EditResult Build(float thickness)
        {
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
    }

    /// <summary>The largest 4-significant-figure number not above <paramref name="x"/>.</summary>
    private static float RoundDown(double x)
    {
        if (x <= 0 || double.IsInfinity(x)) return 0;
        var scale = Math.Pow(10, 3 - Math.Floor(Math.Log10(x)));
        return (float)(Math.Floor(x * scale) / scale);
    }

    /// <summary>The roots above 0 of <paramref name="c0"/> + <paramref name="c1"/> t + <paramref name="c2"/> t^2, ascending.</summary>
    private static IEnumerable<double> PositiveRoots(double c0, double c1, double c2)
    {
        double[] roots;
        if (Math.Abs(c2) <= 1e-12 * (Math.Abs(c0) + Math.Abs(c1)))
            roots = c1 == 0 ? [] : [-c0 / c1];
        else
        {
            var d = c1 * c1 - 4 * c0 * c2;
            if (d < 0) return [];
            var q = -0.5 * (c1 + (c1 < 0 ? -1 : 1) * Math.Sqrt(d));
            roots = q == 0 ? [0] : [q / c2, c0 / q];
        }
        return roots.Where(t => t > 0 && double.IsFinite(t)).Order();
    }

    /// <summary>Whether the faces at <paramref name="v"/> join edge to edge round it, all from the first.</summary>
    private static bool OneFan(MeshTopology topology, int v)
    {
        var around = topology.VertexFaces(v);
        var reached = new HashSet<int> { around[0] };
        var next = new Stack<int>(reached);
        while (next.TryPop(out var f))
            foreach (var use in topology.FaceEdges(f).Where(e => e.Lo == v || e.Hi == v).SelectMany(e => e.Faces))
                if (reached.Add(use.Face)) next.Push(use.Face);
        return reached.Count == around.Count;
    }

    /// <summary>The move per unit share.</summary>
    private static double[] Mitre(IReadOnlyList<double[]> normals)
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
        for (var k = 0; k < 3; k++)
        {
            if (m[k, k] < 1e-9) continue;
            var along = (v[0, k] * sum[0] + v[1, k] * sum[1] + v[2, k] * sum[2]) / m[k, k];
            for (var i = 0; i < 3; i++) move[i] += along * v[i, k];
        }
        return move;
    }
}
