using System.Numerics;

namespace Carve.Core;

/// <summary>
/// What a convex hull makes of a mesh (T-328, moved here by B-52): its distinct points, whether it spans a volume and whether
/// it is its own hull. Engine-free queries, as <see cref="MeshReport"/>'s; <c>check</c> and <c>get_parts</c> report them.
/// </summary>
public static class Hull
{
    /// <summary>Empyrean's hull limit (ConvexHullCollider.MaxHullPoints, Physics 0.129.0).</summary>
    public const int MaxPoints = 256;

    /// <summary>The mesh's distinct points: the vertices its faces use, compared exactly.</summary>
    public static Vector3[] Points(PolygonMesh mesh) =>
        [.. mesh.LiveFaces.SelectMany(f => mesh.Faces[f].Corners).Distinct().Select(i => mesh.Vertices[i]).Distinct()];

    /// <summary>
    /// The hull rules' tolerance: <see cref="PolygonMesh.PlanarityTolerance"/> of the points' bounding-box diagonal, as the
    /// planarity warning measures a face (the Core's existing tolerance, so no new number).
    /// </summary>
    private static float Limit(Vector3[] points) =>
        points.Length == 0 ? 0 : PolygonMesh.PlanarityTolerance * (points.Aggregate(points[0], Vector3.Max) - points.Aggregate(points[0], Vector3.Min)).Length();

    /// <summary>
    /// Whether the mesh is its own hull: no point lies in front of any face's plane by more than the limit, or, with every face
    /// wound inward, none behind one (<paramref name="inward"/>). The engine's hull takes the points alone, so winding does not
    /// change it. Each face's normal is taken relative to its loop's first point, so it holds far from the origin.
    /// </summary>
    public static bool Convex(PolygonMesh mesh, out bool inward)
    {
        var points = Points(mesh);
        var limit = Limit(points);
        bool outwardHolds = true, inwardHolds = true;
        foreach (var f in mesh.LiveFaces)
        {
            var loop = mesh.Faces[f].Loop;
            var (x, y, z) = PolygonMesh.NewellVector(mesh.Vertices, loop);
            var normal = new Vector3((float)x, (float)y, (float)z);
            if (normal.Length() < 1e-12f) continue;
            normal = Vector3.Normalize(normal);
            var origin = mesh.Vertices[loop[0]];
            foreach (var p in points)
            {
                var d = Vector3.Dot(normal, p - origin);
                if (d > limit) outwardHolds = false;
                if (d < -limit) inwardHolds = false;
            }
            if (!outwardHolds && !inwardHolds) break;
        }
        inward = !outwardHolds && inwardHolds;
        return outwardHolds || inwardHolds;
    }

    /// <summary>Whether the points span no volume: fewer than 4, or all within the limit of one plane.</summary>
    public static bool Flat(Vector3[] points)
    {
        if (points.Length < 4) return true;
        var limit = Limit(points);
        var a = points[0];
        var b = points.MaxBy(p => (p - a).LengthSquared());
        var c = points.MaxBy(p => Vector3.Cross(b - a, p - a).LengthSquared());
        var n = Vector3.Cross(b - a, c - a);
        if (n.Length() < 1e-12f) return true;
        n = Vector3.Normalize(n);
        return points.All(p => Math.Abs(Vector3.Dot(n, p - a)) <= limit);
    }
}
