using System.Numerics;

namespace Carve.Core;

/// <summary>Which bound of a mesh on one axis <see cref="Align"/> places by.</summary>
public enum AlignSide
{
    Min,
    Centre,
    Max,
}

/// <summary>
/// <c>align</c> (T-306): moves a whole mesh along one axis by the one offset that puts a bound of its own (min, centre or
/// max of the vertices its faces use, as the report's bounds) on a target value. The move is <see cref="MeshEdits.Move"/>
/// of every live vertex, so ids, layers and morph target deltas are kept as move keeps them. The offset is nudged by a
/// few float steps when that brings the bound closer to the target, so a min or max lands on it to the float.
/// </summary>
public static class Align
{
    public const string EmptyMessage = "the mesh has no faces, so it has no bounds to place by";

    /// <summary>The bound <paramref name="side"/> of <paramref name="mesh"/> on <paramref name="axis"/> (0 x, 1 y, 2 z), or null for a mesh with no faces.</summary>
    public static double? Bound(PolygonMesh mesh, int axis, AlignSide side)
    {
        var (min, max) = Extent(mesh, axis);
        if (min > max) return null;
        return side switch { AlignSide.Min => min, AlignSide.Max => max, _ => ((double)min + max) / 2 };
    }

    /// <summary>Moves <paramref name="mesh"/> so its bound <paramref name="side"/> on <paramref name="axis"/> is <paramref name="target"/>;
    /// <paramref name="offset"/> is the move made, zero (and the mesh unchanged) when it is there already.</summary>
    public static EditResult Place(PolygonMesh mesh, int axis, AlignSide side, double target, out Vector3 offset)
    {
        offset = Vector3.Zero;
        var (min, max) = Extent(mesh, axis);
        if (min > max) return EditResult.Refused([new MeshError("mesh", EmptyMessage)]);
        if (!double.IsFinite(target)) return EditResult.Refused([new MeshError("to", "the target is not finite")]);

        double After(float o) => side switch
        {
            AlignSide.Min => min + o,
            AlignSide.Max => max + o,
            _ => ((double)(min + o) + (max + o)) / 2,
        };
        // No move unless one lands strictly closer: an offset too small to change the bound would move nothing.
        var best = 0f;
        var step = (float)(target - Bound(mesh, axis, side)!.Value);
        for (var i = 0; i < 4; i++) step = MathF.BitDecrement(step);
        for (var i = 0; i < 9; i++, step = MathF.BitIncrement(step))
            if (Math.Abs(After(step) - target) < Math.Abs(After(best) - target)) best = step;

        if (best == 0) return EditResult.Made(mesh, [], [], []);
        var by = Vector3.Zero;
        by[axis] = best;
        offset = by;
        return MeshEdits.Move(mesh, mesh.LiveVertices, null, null, by);
    }

    /// <summary>
    /// Moves <paramref name="moving"/> so its bound <paramref name="side"/> on <paramref name="axis"/> is the bound
    /// <paramref name="toSide"/> of the model's mesh <paramref name="toMesh"/> on the same axis, plus <paramref name="gap"/>,
    /// each in its own mesh's coordinates. Refused, naming <c>to.mesh</c>: a name that is no mesh of the model, the moving
    /// mesh itself, or a mesh with no faces.
    /// </summary>
    public static EditResult PlaceAgainst(Model model, NamedMesh moving, int axis, AlignSide side, string toMesh, AlignSide toSide,
        double gap, out Vector3 offset)
    {
        offset = Vector3.Zero;
        if (toMesh == moving.Name)
            return EditResult.Refused([new MeshError("to.mesh", $"'{toMesh}' is the mesh being moved; name another mesh, or give to as a number")]);
        if (model.Find(toMesh) is not { } other)
            return EditResult.Refused([new MeshError("to.mesh", $"there is no mesh '{toMesh}'; the meshes are {string.Join(", ", model.Meshes.Select(m => m.Name))}")]);
        if (Bound(other, axis, toSide) is not { } bound)
            return EditResult.Refused([new MeshError("to.mesh", $"'{toMesh}': {EmptyMessage}")]);
        return Place(moving.Mesh, axis, side, bound + gap, out offset);
    }

    private static (float Min, float Max) Extent(PolygonMesh mesh, int axis)
    {
        float min = float.MaxValue, max = float.MinValue;
        foreach (var f in mesh.LiveFaces)
            foreach (var c in mesh.Faces[f].Corners)
            {
                var x = mesh.Vertices[c][axis];
                min = Math.Min(min, x);
                max = Math.Max(max, x);
            }
        return (min, max);
    }
}
