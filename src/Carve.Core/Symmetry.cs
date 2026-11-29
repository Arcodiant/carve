using System.Globalization;
using System.Numerics;

namespace Carve.Core;

/// <summary>
/// Symmetric editing (T-212): pairs vertices across a <see cref="MirrorPlane"/> by position. The + side of the plane leads.
/// </summary>
public static class Symmetry
{
    /// <summary>
    /// The listed vertices closed under partners. <c>Lead</c> is each listed vertex taken as its + side (or on-plane) self,
    /// <c>Follow</c> maps each − side vertex that follows to the + side partner whose edit it mirrors.
    /// </summary>
    public sealed record Closure(SortedSet<int> Lead, SortedDictionary<int, int> Follow);

    private static float Get(Vector3 v, int axis) => axis switch { 0 => v.X, 1 => v.Y, _ => v.Z };

    /// <summary>
    /// Pairs every live vertex in <paramref name="listed"/>: its partner is the one live vertex within
    /// <see cref="MirrorPlane.Tolerance"/> of its reflection. Every vertex with no partner, or with two, is named in the errors.
    /// </summary>
    public static (Closure? Closure, List<MeshError> Errors) Close(PolygonMesh mesh, IEnumerable<int> listed, MirrorPlane plane)
    {
        var errors = new List<MeshError>();
        var lead = new SortedSet<int>();
        var follow = new SortedDictionary<int, int>();
        foreach (var v in listed)
        {
            var p = mesh.Vertices[v];
            if (plane.OnPlane(p)) { lead.Add(v); continue; }
            var partners = Partners(mesh, plane, v);
            if (partners.Count != 1)
            {
                errors.Add(new MeshError($"vertices[{v}]", partners.Count == 0
                    ? $"vertex {v} has no mirror partner across {PlaneName(plane)}: no vertex lies at its reflection"
                    : Invariant($"vertex {v} has {partners.Count} mirror partner candidates across {PlaneName(plane)} ({string.Join(", ", partners)}): which one is ambiguous")));
                continue;
            }
            var w = partners[0];
            if (Partners(mesh, plane, w).Count != 1)
            {
                errors.Add(new MeshError($"vertices[{v}]", $"vertex {v}'s partner {w} is ambiguous across {PlaneName(plane)}: another vertex lies at {w}'s reflection too"));
                continue;
            }
            var (plus, minus) = Get(p, plane.Axis) > plane.At ? (v, w) : (w, v);
            lead.Add(plus);
            follow[minus] = plus;
        }
        // A − side vertex whose partner leads is a follower, listed or not; a listed one maps to the same pair.
        return errors.Count > 0 ? (null, errors) : (new Closure(lead, follow), errors);
    }

    // shortcut: brute force over every vertex per listed one, O(n * m); build a spatial hash if meshes of 100k vertices matter.
    private static List<int> Partners(PolygonMesh mesh, MirrorPlane plane, int v)
    {
        var target = plane.Reflect(mesh.Vertices[v]);
        var found = new List<int>();
        for (var w = 0; w < mesh.Vertices.Count; w++)
            if (w != v && !mesh.IsVertexDeleted(w) && Vector3.Distance(mesh.Vertices[w], target) <= MirrorPlane.Tolerance)
                found.Add(w);
        return found;
    }

    private static string PlaneName(MirrorPlane plane) => $"the {MirrorPlane.AxisNames[plane.Axis]} = {plane.At.ToString(CultureInfo.InvariantCulture)} plane";

    private static string Invariant(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);
}
