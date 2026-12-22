using System.Numerics;

namespace Carve.Scenario.Cuts;

/// <summary>
/// T-316: where a round's arc and its strips' normals are, worked from the circle alone (no product code). A bevelled edge
/// of a right-angled box has two faces with outward normals n1 (the face that runs lo to hi) and n2; its arc is the circle of
/// radius w about the line w(n1 + n2) inside the edge, from the rim on n1's face (angle 0) to the rim on n2's (angle pi/2),
/// cut into k equal angles (T-312). <c>CARVE_CUTS_BREAK=rounds-bezier</c> predicts a quadratic Bezier through the same rims,
/// its control point the sharp edge, instead.
/// </summary>
internal static class RoundsPlan
{
    /// <summary>The section coordinates (along n1, along n2), in units of the width, of arc point <paramref name="s"/> of <paramref name="k"/>.</summary>
    public static (double A, double B) Section(int s, int k, bool bezier)
    {
        var t = (double)s / k;
        return bezier
            ? ((1 - t) * (1 - t) + 2 * t * (1 - t), 2 * t * (1 - t) + t * t)
            : (Math.Cos(t * Math.PI / 2), Math.Sin(t * Math.PI / 2));
    }

    /// <summary>The outward normal of strip quad <paramref name="j"/> (0 next to n1's face), square to the edge: the chord's perpendicular.</summary>
    public static Vector3 StripNormal(Vector3 n1, Vector3 n2, int j, int k, bool bezier)
    {
        var (a0, b0) = Section(j, k, bezier);
        var (a1, b1) = Section(j + 1, k, bezier);
        var chord = (float)(a1 - a0) * n1 + (float)(b1 - b0) * n2;
        var normal = Vector3.Cross(chord, Vector3.Cross(n1, n2));
        return Vector3.Normalize(Vector3.Dot(normal, n1 + n2) < 0 ? -normal : normal);
    }

    /// <summary>How far a point is, in the section square to the edge, from arc point <paramref name="s"/>: the point's section coordinates less the circle's, in widths.</summary>
    public static double Off(Vector3 point, Vector3 onEdge, Vector3 axis, Vector3 n1, Vector3 n2, float w, int s, int k, bool bezier)
    {
        var q = point - (onEdge - w * (n1 + n2));
        q -= Vector3.Normalize(axis) * Vector3.Dot(q, Vector3.Normalize(axis));
        var (a, b) = Section(s, k, bezier);
        return Math.Max(Math.Abs(Vector3.Dot(q, n1) / w - a), Math.Abs(Vector3.Dot(q, n2) / w - b));
    }
}
