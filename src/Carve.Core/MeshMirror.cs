using System.Numerics;

namespace Carve.Core;

/// <summary>
/// <c>mirror</c> (T-211): copies faces across a <see cref="MirrorPlane"/>, welded to the originals on the plane.
/// </summary>
/// <remarks>
/// <para><b>Vertices.</b> A vertex of the copied faces on the plane is reused (its id and position kept: welded).
/// Every other vertex of them gets a new vertex at its reflection, appended in ascending source-id order after the mesh's
/// last id, tombstones included.</para>
/// <para><b>Faces.</b> Each copy is appended in ascending source-face order, its loop reversed from its first corner,
/// <c>[c0, c(n-1), ..., c1]</c>, and each hole too, so it faces out. A face lying wholly in the plane is refused.</para>
/// <para><b>Layers.</b> A new vertex comes from its source, a new face takes its source's face values with its corners
/// mapped onto the reversed order (so UVs follow their corners), and seams and hard edges are copied onto the mirrored edges.</para>
/// </remarks>
public static class MeshMirror
{
    /// <summary>The faces to copy, ascending: <paramref name="faces"/> without repeats, or every live face when null.</summary>
    private static int[] Sources(PolygonMesh mesh, IReadOnlyCollection<int>? faces) =>
        faces is null ? [.. mesh.LiveFaces] : [.. faces.Distinct().Order()];

    /// <summary>The vertices on the plane that the copied live faces use, ascending: what <see cref="Mirror"/> welds.</summary>
    public static IReadOnlyList<int> Welded(PolygonMesh mesh, IReadOnlyCollection<int>? faces, MirrorPlane plane) =>
        [.. Sources(mesh, faces).Where(f => mesh.FaceProblem(f) is null).SelectMany(f => mesh.Faces[f].Corners)
            .Distinct().Where(v => plane.OnPlane(mesh.Vertices[v])).Order()];

    public static EditResult Mirror(PolygonMesh mesh, IReadOnlyCollection<int>? faces, MirrorPlane plane)
    {
        var errors = new List<MeshError>();
        if (plane.Problem is { } bad) errors.Add(new MeshError("plane", bad));
        var sources = Sources(mesh, faces);
        if (faces is not null && sources.Length == 0) errors.Add(new MeshError("faces", "nothing to mirror: list at least one face, or leave faces out to mirror them all"));
        errors.AddRange(MeshEdits.UnknownElements(mesh, [], [], sources));
        if (mesh.Weights is { IsEmpty: false })
            errors.Add(new MeshError("weights", "the mesh has vertex weights: mirror neither swaps a bone for its opposite nor reflects weights, so mirror a mesh without weights"));
        if (mesh.Targets is { Count: > 0 })
            errors.Add(new MeshError("targets", "the mesh has morph targets: mirror does not reflect their deltas, so mirror a mesh without targets"));
        if (errors.Count > 0) return EditResult.Refused(errors);

        foreach (var f in sources)
            if (mesh.Faces[f].Corners.All(v => plane.OnPlane(mesh.Vertices[v])))
                errors.Add(new MeshError(MeshEdits.Invariant($"faces[{f}]"), "lies wholly in the mirror plane, so its copy would sit on it: delete it first"));
        if (errors.Count > 0) return EditResult.Refused(errors);

        // Each vertex of the copied faces to its mirrored id; a welded vertex to itself.
        var map = new SortedDictionary<int, int>();
        var added = new List<Vector3>();
        var provenance = new EditProvenance();
        foreach (var v in sources.SelectMany(f => mesh.Faces[f].Corners).Distinct().Order())
        {
            if (plane.OnPlane(mesh.Vertices[v])) { map[v] = v; continue; }
            map[v] = mesh.Vertices.Count + added.Count;
            provenance.Vertex(map[v], VertexOrigin.Blend(Stencil.Of(v)));
            added.Add(plane.Reflect(mesh.Vertices[v]));
        }

        var copies = new List<Face>();
        foreach (var f in sources)
        {
            var face = mesh.Faces[f];
            var stencils = new List<Stencil>();
            int[] Reverse(IReadOnlyList<int> ring, int offset)
            {
                var copy = new int[ring.Count];
                for (var j = 0; j < ring.Count; j++)
                {
                    var i = j == 0 ? 0 : ring.Count - j;
                    stencils.Add(Stencil.Of(offset + i));
                    copy[j] = map[ring[i]];
                }
                return copy;
            }
            var loop = Reverse(face.Loop, 0);
            var offset = face.Loop.Count;
            var holes = new List<int[]>();
            foreach (var hole in face.Holes)
            {
                holes.Add(Reverse(hole, offset));
                offset += hole.Count;
            }
            provenance.Face(mesh.Faces.Count + copies.Count, new FaceOrigin(f, CornerOriginKind.Stencils) { CornerStencils = stencils });
            copies.Add(new Face(loop, holes));

            foreach (var ring in face.Holes.Prepend(face.Loop))
                for (var i = 0; i < ring.Count; i++)
                {
                    int a = ring[i], b = ring[(i + 1) % ring.Count];
                    if (map[a] != a || map[b] != b) provenance.CopyEdge(Key(map[a], map[b]), Key(a, b));
                }
        }

        var result = mesh.Edit(addedVertices: added, addedFaces: copies);
        return EditResult.From(mesh, result, [], Enumerable.Range(mesh.Vertices.Count, added.Count).ToArray(),
            Enumerable.Range(mesh.Faces.Count, copies.Count).ToArray(), [], provenance: provenance);
    }

    private static (int Lo, int Hi) Key(int a, int b) => (Math.Min(a, b), Math.Max(a, b));
}
