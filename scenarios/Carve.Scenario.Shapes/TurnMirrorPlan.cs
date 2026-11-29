using System.Numerics;
using Carve.Scenario.Cuts;

namespace Carve.Scenario.Shapes;

/// <summary>
/// What the turn and mirror stages (T-214) expect, worked from T-210's and T-211's rules alone and from the mesh as it stood
/// before the step: the turned and scaled positions, the ids a mirror creates, welds and reflects, the probes a frame is
/// checked at. It uses no driver, so a Core test (<c>TurnMirrorGeometry</c>) works every number before any frame is taken.
/// </summary>
internal static class TurnMirrorPlan
{
    public static readonly Vector3 BlockSize = new(1, 0.6f, 0.8f), HalfSize = new(1, 0.6f, 0.8f), HalfCentre = new(0.5f, 0.3f, 0);

    /// <summary>The arm is the +x face (box face 5) extruded 0.8 with an inset of 0.2; the elbow is that face's centre.</summary>
    public const float ArmLength = 0.8f, ArmInset = 0.2f;

    public static readonly Vector3 Elbow = new(0.5f, 0, 0), Axis = new(1, 1, 0), By = new(1, 0.5f, 2);

    /// <summary>The Half's +z face (box face 1) extruded 0.3, inset 0.15.</summary>
    public const float KnobLength = 0.3f, KnobInset = 0.15f;

    public const double Angle = 30;

    public static readonly Vector3 BackRight = new(1, 0.4f, -1), ThreeQuarter = new(0.6f, 0.5f, 1);

    /// <summary>The CARVE_SHAPES_BREAK=turn-sign break predicts the turn at -30 degrees.</summary>
    public static double PredictedAngle => ShapesPlan.Is("turn-sign") ? -Angle : Angle;

    /// <summary>The CARVE_SHAPES_BREAK=pivot break predicts the turn about the origin.</summary>
    public static Vector3 PredictedPivot(Vector3 pivot) => ShapesPlan.Is("pivot") ? Vector3.Zero : pivot;

    public static Vector3[] Turned(Vector3[] vertices, IEnumerable<int> moved, Vector3 pivot)
    {
        var r = Matrix4x4.CreateFromAxisAngle(Vector3.Normalize(Axis), (float)(PredictedAngle * Math.PI / 180));
        var at = PredictedPivot(pivot);
        var result = (Vector3[])vertices.Clone();
        foreach (var v in moved)
        {
            result[v] = at + Vector3.Transform(vertices[v] - at, r);
        }

        return result;
    }

    public static Vector3[] Scaled(Vector3[] vertices, IEnumerable<int> moved, Vector3 pivot)
    {
        var result = (Vector3[])vertices.Clone();
        foreach (var v in moved)
        {
            result[v] = pivot + (vertices[v] - pivot) * By;
        }

        return result;
    }

    /// <summary>The face whose outward normal looks most toward +z (the first of those within 0.001): seen from the front.</summary>
    public static int ZFace(Vector3[] vertices, int[][] faces)
    {
        var solid = new Solid(vertices, [.. faces.Select(f => (f, Array.Empty<int[]>()))]);
        var scores = Enumerable.Range(0, faces.Length).Select(f => faces[f].Length == 0 ? -2 : solid.Normal(f).Z).ToArray();
        return Array.FindIndex(scores, s => s >= scores.Max() - 1e-3f);
    }

    /// <summary>The face whose centre is furthest along +x: the arm's end.</summary>
    public static int ArmFace(Vector3[] vertices, int[][] faces) =>
        Enumerable.Range(0, faces.Length).Where(f => faces[f].Length > 0).MaxBy(f => faces[f].Sum(v => vertices[v].X));

    /// <summary>What <c>mirror</c> makes of a mesh (T-211's id rule): the ids it welds, creates, and where, and the new faces' loops.</summary>
    public sealed record Mirrored(int[] Welded, int[] NewVertices, Dictionary<int, Vector3> At, int[] NewFaces, int[][] Loops, int[] Sources);

    /// <summary>
    /// Every live face (a deleted one has an empty loop) is copied; its on-plane vertices are reused and each other gets the
    /// next id after the last slot, ascending by source, at its reflection; the copies take the next face ids in source order,
    /// loops [c0, c(n-1), ..., c1]. CARVE_SHAPES_BREAK=weld predicts nothing welded, mirror-order the created ids descending.
    /// </summary>
    public static Mirrored Mirror(Vector3[] vertices, int[][] faces, int axis, float at)
    {
        float Coord(Vector3 v) => axis switch { 0 => v.X, 1 => v.Y, _ => v.Z };
        var live = Enumerable.Range(0, faces.Length).Where(f => faces[f].Length > 0).ToArray();
        var used = live.SelectMany(f => faces[f]).Distinct().Order().ToArray();
        var welded = ShapesPlan.Is("weld") ? [] : used.Where(v => Math.Abs(Coord(vertices[v]) - at) <= 1e-5f).ToArray();
        var made = used.Except(welded).ToArray();
        var ids = Enumerable.Range(vertices.Length, made.Length).ToArray();
        if (ShapesPlan.Is("mirror-order"))
        {
            ids = [.. ids.Reverse()];
        }

        var map = welded.ToDictionary(v => v, v => v);
        var where = new Dictionary<int, Vector3>();
        for (var k = 0; k < made.Length; k++)
        {
            map[made[k]] = ids[k];
            var p = vertices[made[k]];
            where[ids[k]] = axis switch { 0 => p with { X = 2 * at - p.X }, 1 => p with { Y = 2 * at - p.Y }, _ => p with { Z = 2 * at - p.Z } };
        }

        var newFaces = Enumerable.Range(faces.Length, live.Length).ToArray();
        if (ShapesPlan.Is("mirror-order"))
        {
            newFaces = [.. newFaces.Reverse()];
        }

        var loops = live.Select(f => new[] { faces[f][0] }.Concat(faces[f].Skip(1).Reverse()).Select(v => map[v]).ToArray()).ToArray();
        return new(welded, [.. ids], where, newFaces, loops, live);
    }

    /// <summary>
    /// Two points on each live face (its centre, and 60% of the way from its first corner to the centre), then a grid of
    /// points over the bounds grown by a tenth: wherever a ray meets nothing the frame must be the background, which a camera
    /// on the far side of an asymmetric shape fails.
    /// </summary>
    public static (string Name, Vector3 At)[] Probes(Solid solid)
    {
        var probes = new List<(string, Vector3)>();
        for (var f = 0; f < solid.Faces.Length; f++)
        {
            var loop = solid.Faces[f].Loop;
            if (loop.Length == 0)
            {
                continue;
            }

            var centre = loop.Aggregate(Vector3.Zero, (sum, v) => sum + solid.Vertices[v]) / loop.Length;
            probes.Add(($"face {f}", centre));
            probes.Add(($"face {f}", Vector3.Lerp(solid.Vertices[loop[0]], centre, 0.6f)));
        }

        var live = solid.Faces.Where(f => f.Loop.Length > 0).SelectMany(f => f.Loop).Distinct().Select(v => solid.Vertices[v]).ToArray();
        var (min, max) = (live.Aggregate(Vector3.Min), live.Aggregate(Vector3.Max));
        var grow = (max - min) * 0.1f;
        (min, max) = (min - grow, max + grow);
        for (var i = 0; i < 7; i++)
        for (var j = 0; j < 7; j++)
        for (var k = 0; k < 7; k++)
        {
            probes.Add(("grid", min + (max - min) * new Vector3(i, j, k) / 6));
        }

        return [.. probes];
    }
}
