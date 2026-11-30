using System.Globalization;
using System.Numerics;

namespace Carve.Core;

/// <summary>A generated shape: the vertex list, the face loops (counter-clockwise from outside) and the seam edges, nothing else.</summary>
public sealed record PrimitiveShape(IReadOnlyList<Vector3> Vertices, IReadOnlyList<int[]> Faces, IReadOnlyList<(int A, int B)> Seams);

/// <summary>
/// T-209: box, cylinder, cone and UV sphere generators, axis +Y, centred on <c>centre</c>. The id order of each kind is a public
/// format (see the primitive tool's description); a bad size, radius, height or count throws <see cref="ArgumentOutOfRangeException"/>; trig is in double from k / segments turns, rounded to float once.
/// </summary>
public static class Primitives
{
    public const int MinSegments = 3, MaxSegments = 256, MinRings = 1, MaxRings = 256, MinSphereRings = 2;

    /// <summary>Why a box extent (named by its axis, "x", "y" or "z") is refused, or null.</summary>
    public static string? ExtentProblem(string axis, float extent) =>
        extent > 0 ? null : $"the {axis} extent {extent.ToString(CultureInfo.InvariantCulture)} is not above 0";

    /// <summary>Why a radius or height is refused, or null: it must be above 0.</summary>
    public static string? PositiveProblem(float x) => x > 0 ? null : $"{x.ToString(CultureInfo.InvariantCulture)} is not above 0";

    /// <summary>Why a segment or ring count outside <paramref name="min"/> to <paramref name="max"/> is refused, or null.</summary>
    public static string? CountProblem(int x, int min, int max) => x >= min && x <= max ? null : $"{x} is out of range; it must be {min} to {max}";

    private static void Require(params string?[] problems)
    {
        if (problems.Where(p => p is not null).ToList() is { Count: > 0 } bad) throw new ArgumentOutOfRangeException(null, string.Join("; ", bad));
    }

    private static readonly int[][] CubeFaces = [[0, 3, 2, 1], [4, 5, 6, 7], [0, 1, 5, 4], [3, 7, 6, 2], [0, 4, 7, 3], [1, 2, 6, 5]];

    /// <summary>The unit cube's vertex order of define_mesh (vertices 0 to 3 the z = 0 side, 4 to 7 the z = 1 side, each (x, y) at (0,0), (1,0), (1,1), (0,1)) and its faces; every edge a seam.</summary>
    public static PrimitiveShape Box(Vector3 size, Vector3 centre)
    {
        Require(ExtentProblem("x", size.X), ExtentProblem("y", size.Y), ExtentProblem("z", size.Z));
        var vertices = Enumerable.Range(0, 8).Select(i => Place(centre, ((i & 3) is 1 or 2 ? 1 : 0) - 0.5, size.X, ((i >> 1) & 1) - 0.5, size.Y, ((i >> 2) & 1) - 0.5, size.Z)).ToList();
        var seams = CubeFaces.SelectMany(f => f.Select((v, k) => (v, f[(k + 1) % f.Length]))).Select(e => e.v < e.Item2 ? e : (e.Item2, e.v)).Distinct().ToList();
        return new(vertices, CubeFaces, seams);
    }

    /// <summary>Rings 0..rings from the bottom, each of segments vertices; the sides, then the bottom cap and the top cap as n-gons.</summary>
    public static PrimitiveShape Cylinder(float radius, float height, int segments, int rings, Vector3 centre)
    {
        Require(PositiveProblem(radius), PositiveProblem(height), CountProblem(segments, MinSegments, MaxSegments), CountProblem(rings, MinRings, MaxRings));
        var n = segments;
        var vertices = new List<Vector3>();
        for (var i = 0; i <= rings; i++) AddRing(vertices, centre, radius, Level(height, i, rings), n);
        var faces = Bands(n, rings);
        faces.Add([.. Enumerable.Range(0, n).Reverse()]);
        faces.Add([.. Enumerable.Range(n * rings, n)]);
        var seams = Enumerable.Range(0, rings).Select(i => (n * i, n * (i + 1))).Concat(Ring(0, n)).Concat(Ring(n * rings, n)).ToList();
        return new(vertices, faces, seams);
    }

    /// <summary>The rings narrowing linearly (rings 0..rings-1), the apex last; the top band triangles, then the base cap as an n-gon.</summary>
    public static PrimitiveShape Cone(float radius, float height, int segments, int rings, Vector3 centre)
    {
        Require(PositiveProblem(radius), PositiveProblem(height), CountProblem(segments, MinSegments, MaxSegments), CountProblem(rings, MinRings, MaxRings));
        var n = segments;
        var vertices = new List<Vector3>();
        for (var i = 0; i < rings; i++) AddRing(vertices, centre, radius * (1 - (double)i / rings), Level(height, i, rings), n);
        var apex = n * rings;
        vertices.Add(Place(centre, 0, 0, 0.5, height, 0, 0));
        var faces = Bands(n, rings - 1);
        var top = n * (rings - 1);
        for (var k = 0; k < n; k++) faces.Add([top + k, top + (k + 1) % n, apex]);
        faces.Add([.. Enumerable.Range(0, n).Reverse()]);
        var seams = Enumerable.Range(0, rings - 1).Select(i => (n * i, n * (i + 1))).Append((top, apex)).Concat(Ring(0, n)).ToList();
        return new(vertices, faces, seams);
    }

    /// <summary>The south pole (vertex 0), rings - 1 latitude rings south to north, the north pole last; fans and quad bands.</summary>
    public static PrimitiveShape Sphere(float radius, int segments, int rings, Vector3 centre)
    {
        Require(PositiveProblem(radius), CountProblem(segments, MinSegments, MaxSegments), CountProblem(rings, MinSphereRings, MaxRings));
        var n = segments;
        var vertices = new List<Vector3> { Place(centre, 0, 0, -1, radius, 0, 0) };
        for (var j = 1; j < rings; j++)
        {
            var phi = Math.PI * j / rings;
            AddRing(vertices, centre, radius * Math.Sin(phi), -radius * Math.Cos(phi), n);
        }
        var north = vertices.Count;
        vertices.Add(Place(centre, 0, 0, 1, radius, 0, 0));
        var faces = new List<int[]>();
        for (var k = 0; k < n; k++) faces.Add([0, 1 + (k + 1) % n, 1 + k]);
        for (var j = 0; j < rings - 2; j++)
            for (var k = 0; k < n; k++)
            {
                var a = 1 + n * j;
                faces.Add([a + k, a + (k + 1) % n, a + n + (k + 1) % n, a + n + k]);
            }
        var last = 1 + n * (rings - 2);
        for (var k = 0; k < n; k++) faces.Add([last + k, last + (k + 1) % n, north]);
        var seams = new List<(int, int)> { (0, 1) };
        for (var j = 0; j < rings - 2; j++) seams.Add((1 + n * j, 1 + n * (j + 1)));
        seams.Add((last, north));
        return new(vertices, faces, seams);
    }

    /// <summary>The shape as a mesh, seams marked and unwrapped with Unwrap's defaults; the errors Core names if it cannot be built.</summary>
    public static (PolygonMesh? Mesh, IReadOnlyList<MeshError> Errors) Build(PrimitiveShape shape)
    {
        var made = PolygonMesh.Create(shape.Vertices, shape.Faces);
        if (made.Mesh is not { } mesh) return (null, made.Errors);
        var (result, errors) = Unwrap.Run(mesh.WithUvs(MeshUvs.None.WithSeams(shape.Seams, true)));
        return (result?.Mesh, errors);
    }

    private static Vector3 Place(Vector3 centre, double x, double sx, double y, double sy, double z, double sz) =>
        new((float)(centre.X + x * sx), (float)(centre.Y + y * sy), (float)(centre.Z + z * sz));

    private static double Level(float height, int i, int rings) => -height / 2.0 + (double)height * i / rings;

    private static void AddRing(List<Vector3> vertices, Vector3 centre, double radius, double y, int n)
    {
        for (var k = 0; k < n; k++)
        {
            var a = 2 * Math.PI * k / n;
            vertices.Add(new((float)(centre.X + radius * Math.Cos(a)), (float)(centre.Y + y), (float)(centre.Z - radius * Math.Sin(a))));
        }
    }

    private static List<int[]> Bands(int n, int rings)
    {
        var faces = new List<int[]>();
        for (var i = 0; i < rings; i++)
            for (var k = 0; k < n; k++) faces.Add([n * i + k, n * i + (k + 1) % n, n * (i + 1) + (k + 1) % n, n * (i + 1) + k]);
        return faces;
    }

    private static IEnumerable<(int, int)> Ring(int first, int n) => Enumerable.Range(0, n).Select(k => (first + k, first + (k + 1) % n));
}
