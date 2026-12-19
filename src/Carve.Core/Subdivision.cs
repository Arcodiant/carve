using System.Numerics;

namespace Carve.Core;

/// <summary>
/// One level of Catmull-Clark subdivision (D-6, Subdivide is a destructive edit), by D-1's id rules. Every new point is a
/// stencil, a weighted sum of this level's vertices, and the same stencil gives its position, its bone weights and its morph targets' deltas.
/// </summary>
/// <remarks>
/// <para><b>Ids.</b> Vertex <c>v</c> keeps its id and moves to its vertex point. Appended after it: one face point per face,
/// in face order, then one edge point per edge, in the edge table's order (by lower vertex id, then higher). Face
/// <c>f</c> with corners <c>c0..c(n-1)</c> becomes <c>n</c> quads, child <c>k</c> being
/// <c>[ck, edge point of ck-ck+1, face point, edge point of ck-1-ck]</c>, wound as the face was; child 0 keeps the id
/// <c>f</c> and children 1..n-1 are appended, face by face.</para>
/// <para><b>Sharp edges.</b> An edge is sharp when it is marked hard or is not a manifold edge of two faces wound
/// opposite ways: exactly the edges <see cref="Shading"/> does not smooth across, so an open edge is one. A sharp edge's
/// point is its midpoint, and its two halves are sharp in turn (a hard mark is carried to both halves). A vertex on no
/// sharp edge or one (a dart) takes the smooth rule, on exactly two the crease rule <c>(a + b + 6P) / 8</c> along them,
/// which on an open edge is the boundary rule, and on three or more it is a corner and stays. A vertex no face uses stays.</para>
/// </remarks>
internal static class Subdivision
{
    /// <summary>
    /// One level of Catmull-Clark subdivision of <paramref name="input"/> (a mesh with no holed face) as atomic edits (T-253):
    /// the mesh it makes, every layer carried, or the problems <see cref="PolygonMesh.Edit"/> found in it. A face point of a
    /// deleted face is made too, so ids run as the order above says; it is used by no face.
    /// </summary>
    internal static EditResult Once(PolygonMesh input, bool validate = true)
    {
        var verts = input.Vertices.ToArray();
        var faces = input.Faces.Select(f => f.IsDeleted ? [] : f.Loop.ToArray()).ToArray();
        var topology = input.Topology;
        var edges = topology.Edges;
        int v0 = verts.Length, f0 = faces.Length, e0 = edges.Count;
        var shade = input.Shade;

        var sharp = new bool[e0];
        var edgeIndex = new Dictionary<(int, int), int>(e0);
        var vertexEdges = new List<int>?[v0];
        for (var e = 0; e < e0; e++)
        {
            var edge = edges[e];
            edgeIndex[(edge.Lo, edge.Hi)] = e;
            sharp[e] = !edge.IsManifold || (shade?.IsHard(edge.Lo, edge.Hi) ?? false);
            (vertexEdges[edge.Lo] ??= []).Add(e);
            (vertexEdges[edge.Hi] ??= []).Add(e);
        }
        int EdgeOf(int a, int b) => edgeIndex[a < b ? (a, b) : (b, a)];

        // Stencils over this level's vertex ids: face points, then edge points, then vertex points.
        var facePoint = new Stencil[f0];
        for (var f = 0; f < f0; f++)
        {
            var s = new Stencil();
            foreach (var c in faces[f]) s.Add(c, 1.0 / faces[f].Length);
            facePoint[f] = s;
        }

        var edgePoint = new Stencil[e0];
        for (var e = 0; e < e0; e++)
        {
            var edge = edges[e];
            var s = new Stencil();
            if (sharp[e])
            {
                s.Add(edge.Lo, 0.5);
                s.Add(edge.Hi, 0.5);
            }
            else
            {
                s.Add(edge.Lo, 0.25);
                s.Add(edge.Hi, 0.25);
                s.Add(facePoint[edge.Faces[0].Face], 0.25);
                s.Add(facePoint[edge.Faces[1].Face], 0.25);
            }
            edgePoint[e] = s;
        }

        var vertexPoint = new Stencil[v0];
        for (var v = 0; v < v0; v++)
        {
            var s = new Stencil();
            var around = vertexEdges[v] ?? [];
            var creases = around.Where(e => sharp[e]).ToArray();
            if (around.Count == 0 || creases.Length > 2)
            {
                s.Add(v, 1);
            }
            else if (creases.Length == 2)
            {
                s.Add(v, 0.75);
                s.Add(edges[creases[0]].Other(v), 0.125);
                s.Add(edges[creases[1]].Other(v), 0.125);
            }
            else
            {
                // (F + 2R + (n - 3)P) / n, F the mean of the face points round v, R the mean of its edges' midpoints.
                double n = around.Count;
                var vertexFaces = topology.VertexFaces(v);
                foreach (var f in vertexFaces) s.Add(facePoint[f], 1.0 / (vertexFaces.Count * n));
                foreach (var e in around)
                {
                    s.Add(v, 1.0 / (around.Count * n));
                    s.Add(edges[e].Other(v), 1.0 / (around.Count * n));
                }
                s.Add(v, (n - 3) / n);
            }
            vertexPoint[v] = s;
        }

        // Vertex points move (and are re-made as their stencil), then face points and each edge's point are appended, in id
        // order; an edge's point is recorded as splitting the edge, and the quads rewrite its faces.
        var editor = new MeshEditor(input);
        for (var v = 0; v < v0; v++)
            if (!input.IsVertexDeleted(v)) editor.Place(v, vertexPoint[v].Apply(verts), vertexPoint[v]);
        for (var f = 0; f < f0; f++) editor.Blend(facePoint[f], facePoint[f].Apply(verts));
        for (var e = 0; e < e0; e++)
            editor.SplitVertices(edges[e].Lo, edges[e].Hi, [(edgePoint[e], edgePoint[e].Apply(verts))]);

        // Face f with corners c0..c(n-1) becomes n quads; child k takes the face's colour and groups and its corners
        // [k, (k + k+1) / 2, the mean, (k-1 + k) / 2] over the face's own corners, so UVs are linear in their face and never
        // depend on the positions' stencils. A midpoint sums from its first corner and the mean from 0, so a negative zero
        // lands where it did (RV-62).
        for (var f = 0; f < f0; f++)
        {
            var loop = faces[f];
            var n = loop.Length;
            if (n == 0) continue; // a tombstone keeps its slot; its face point is used by nothing
            var mean = new Stencil(n);
            for (var c = 0; c < n; c++) mean.Add(c, 1);
            for (var k = 0; k < n; k++)
            {
                var next = new Stencil(2, sumsFromFirst: true);
                next.Add(k, 1);
                next.Add((k + 1) % n, 1);
                var previous = new Stencil(2, sumsFromFirst: true);
                previous.Add((k + n - 1) % n, 1);
                previous.Add(k, 1);
                var origin = new FaceOrigin(f, CornerOriginKind.Stencils) { CornerStencils = [Stencil.Of(k), next, mean, previous] };
                var quad = new Face(new[] { loop[k], v0 + f0 + EdgeOf(loop[k], loop[(k + 1) % n]), v0 + f, v0 + f0 + EdgeOf(loop[(k + n - 1) % n], loop[k]) });
                if (k == 0) editor.Rewrite(f, quad, origin);
                else editor.AddFace(quad, origin);
            }
        }
        return editor.Commit(null, null, null, validate);
    }
}
