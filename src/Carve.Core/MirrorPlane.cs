using System.Numerics;

namespace Carve.Core;

/// <summary>
/// An axis plane (T-211): <see cref="Axis"/> 0, 1 or 2 (x, y, z) and <see cref="At"/>, the plane's place along it, in the
/// mesh's own space. <c>mirror</c> reflects across it; T-212's symmetric editing finds partners across it.
/// </summary>
public readonly record struct MirrorPlane(int Axis, float At)
{
    /// <summary>How far from the plane a vertex may be, in metres, and still be on it.</summary>
    public const float Tolerance = 1e-5f;

    public static string[] AxisNames { get; } = ["x", "y", "z"];

    /// <summary>The problem with this plane, or null.</summary>
    public string? Problem => Axis is < 0 or > 2 ? $"axis {Axis}: expected 0, 1 or 2 (x, y or z)"
        : !float.IsFinite(At) ? "at: expected a finite number" : null;

    private static float Get(Vector3 v, int axis) => axis switch { 0 => v.X, 1 => v.Y, _ => v.Z };

    /// <summary>The reflection of <paramref name="v"/>: its coordinate on the axis becomes <c>2 * At - c</c>.</summary>
    public Vector3 Reflect(Vector3 v)
    {
        var c = 2 * At - Get(v, Axis);
        return Axis switch { 0 => v with { X = c }, 1 => v with { Y = c }, _ => v with { Z = c } };
    }

    /// <summary>Whether <paramref name="v"/> is within <see cref="Tolerance"/> of the plane.</summary>
    public bool OnPlane(Vector3 v) => Math.Abs(Get(v, Axis) - At) <= Tolerance;
}
