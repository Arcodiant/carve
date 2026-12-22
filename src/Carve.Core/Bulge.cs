using System.Numerics;
using static Carve.Core.MeshEdits;

namespace Carve.Core;

/// <summary>T-356: a bulge's profile. <see cref="Dome"/> meets the rim at an angle (a spherical cap on a round outline); <see cref="Smooth"/> meets it flat.</summary>
public enum BulgeProfile
{
    Dome,
    Smooth,
}

/// <summary>
/// What a bulge makes: its <see cref="Profile"/> and exactly one of <see cref="Depth"/> (metres, signed) or
/// <see cref="RimAngle"/> (degrees, signed). Positive moves along the axis (outward along the default axis, the patch's
/// normal; along a given axis as given, whichever way the faces face); negative moves against it.
/// </summary>
public sealed record BulgeShape(BulgeProfile Profile, double? Depth = null, double? RimAngle = null);

/// <summary>
/// One edge-connected patch of a bulge: its <see cref="Faces"/> (ascending), the unit <see cref="Axis"/> it moved along,
/// the signed <see cref="Depth"/> made at its deepest vertex (metres), the signed <see cref="RimAngle"/> of the continuous
/// surface where it leaves the rim (degrees; 0 for <see cref="BulgeProfile.Smooth"/>), its equivalent radius
/// <see cref="Radius"/> (2 sqrt(max u), exact for a disc), its <see cref="Vertices"/> (rim included), the
/// <see cref="Moved"/> ones off its rim, and the conjugate-gradient steps of its solve.
/// </summary>
public sealed record BulgePatch(IReadOnlyList<int> Faces, Vector3 Axis, double Depth, double RimAngle, double Radius, int Vertices,
    int Moved, int Iterations);

/// <summary>What a bulge did beside its edit: one <see cref="BulgePatch"/> per patch, in order of lowest face id, and its warnings.</summary>
public sealed record BulgeReport(IReadOnlyList<BulgePatch> Patches, IReadOnlyList<string> Warnings);

/// <summary>
/// T-356's bulge: each edge-connected patch of a face selection moves along one axis by a membrane solved over its
/// outline (-Δu = 1, u = 0 on the rim, cotangent Laplacian, lumped areas, conjugate gradient to a relative residual of
/// 1e-10), shaped by a profile to a signed depth at its deepest vertex or to a rim angle. The rim is never written, so
/// it is unmoved bit for bit. Only positions change; ids, faces, UVs and every other layer are kept.
/// </summary>
public static class Bulge
{
    /// <summary>The most vertices one call may bend (as <c>tessellate</c>'s budget); a selection over it is refused before any work.</summary>
    public const int Budget = 200_000;

    /// <summary>The conjugate-gradient stop: the residual's norm at most this times the right side's.</summary>
    public const double Tolerance = 1e-10;

    private const int MaxIterations = 100_000;

    /// <summary>
    /// Bends <paramref name="faces"/>. <paramref name="axis"/> (normalised) is used for every patch; null gives each patch
    /// its own area-weighted face normal. <paramref name="report"/> is set when the edit succeeds.
    /// </summary>
    public static EditResult Apply(PolygonMesh mesh, IReadOnlyCollection<int> faces, BulgeShape shape, Vector3? axis, out BulgeReport? report)
    {
        report = null;
        var errors = new List<MeshError>();
        if (shape.Depth is not null && shape.RimAngle is not null)
            errors.Add(new MeshError("depth", "and rim_angle are both given: give exactly one"));
        else if (shape.Depth is null && shape.RimAngle is null)
            errors.Add(new MeshError("depth", "or rim_angle is needed: give exactly one"));
        if (shape.Depth is { } d)
        {
            if (!double.IsFinite(d)) errors.Add(new MeshError("depth", "is not finite"));
            else if (d == 0) errors.Add(new MeshError("depth", "is zero: nothing would change"));
        }
        if (shape.RimAngle is { } a)
        {
            if (!double.IsFinite(a)) errors.Add(new MeshError("rim_angle", "is not finite"));
            else if (a == 0) errors.Add(new MeshError("rim_angle", "is zero: nothing would change"));
            else if (Math.Abs(a) >= 90) errors.Add(new MeshError("rim_angle", Invariant($"{a:G6} is at or past ±90 degrees: a dome is at most a hemisphere")));
            if (shape.Profile == BulgeProfile.Smooth)
                errors.Add(new MeshError("rim_angle", "is not for profile smooth, which meets the rim flat; give depth, or profile dome"));
        }
        if (!Enum.IsDefined(shape.Profile)) errors.Add(new MeshError("profile", Invariant($"{(int)shape.Profile} is not dome or smooth")));
        Vector3D? given = null;
        if (axis is { } g)
        {
            if (!float.IsFinite(g.X) || !float.IsFinite(g.Y) || !float.IsFinite(g.Z)) errors.Add(new MeshError("axis", "is not finite"));
            else if (g == Vector3.Zero) errors.Add(new MeshError("axis", "is zero: it gives no direction"));
            else given = Unit(new Vector3D(g.X, g.Y, g.Z));
        }
        if (faces.Count == 0) errors.Add(new MeshError("faces", "is empty: nothing to bulge"));
        else errors.AddRange(UnknownElements(mesh, [], [], faces));
        if (errors.Count > 0) return EditResult.Refused(errors);

        var selected = new SortedSet<int>(faces);
        var count = selected.SelectMany(f => mesh.Faces[f].Corners).Distinct().Count();
        if (count > Budget)
            return EditResult.Refused([new MeshError("faces", Invariant($"hold {count:N0} vertices, over the budget of {Budget:N0} a bulge solves; select fewer faces"))]);

        var moved = new SortedDictionary<int, Vector3>();
        var patches = new List<BulgePatch>();
        var warnings = new List<string>();
        foreach (var patch in Patches(mesh, selected))
        {
            var done = Solve(mesh, patch, patches.Count, shape, given, moved, warnings, errors);
            if (done is not null) patches.Add(done);
        }
        if (errors.Count > 0) return EditResult.Refused(errors);

        var editor = new MeshEditor(mesh);
        foreach (var (v, to) in moved) editor.Place(v, to);
        var edited = editor.Commit();
        if (edited.Succeeded)
        {
            if (NonPlanar(edited.Mesh!, selected) is { } bent) warnings.Add(bent);
            report = new BulgeReport(patches, warnings);
        }
        return edited;
    }

    /// <summary>The selection's edge-connected patches, each ascending, in order of their lowest face.</summary>
    private static List<List<int>> Patches(PolygonMesh mesh, SortedSet<int> selected)
    {
        var parent = selected.ToDictionary(f => f, f => f);
        int Find(int f)
        {
            while (parent[f] != f) f = parent[f] = parent[parent[f]];
            return f;
        }
        foreach (var f in selected)
            foreach (var edge in mesh.Topology.FaceEdges(f))
                foreach (var use in edge.Faces)
                    if (use.Face != f && selected.Contains(use.Face))
                    {
                        int x = Find(f), y = Find(use.Face);
                        if (x != y) parent[Math.Max(x, y)] = Math.Min(x, y);
                    }
        return [.. selected.GroupBy(Find).Select(g => g.ToList()).OrderBy(g => g[0])];
    }

    /// <summary>
    /// Solves one patch and adds its moved vertices to <paramref name="moved"/>; null (with an error added) when it is refused.
    /// </summary>
    private static BulgePatch? Solve(PolygonMesh mesh, List<int> faces, int index, BulgeShape shape, Vector3D? given,
        SortedDictionary<int, Vector3> moved, List<string> warnings, List<MeshError> errors)
    {
        var name = Invariant($"patch {index} (faces {Listed(faces)})");
        var inPatch = faces.ToHashSet();
        var vertices = faces.SelectMany(f => mesh.Faces[f].Corners).Distinct().Order().ToArray();

        // The rim: every corner of a live face outside the patch, and every vertex on an edge only one patch face uses.
        var rim = SelectionBorder.OutsideCorners(mesh, inPatch, vertices).ToHashSet();
        var boundary = new List<(int A, int B)>();
        var longest = 0.0;
        foreach (var f in faces)
            foreach (var edge in mesh.Topology.FaceEdges(f))
            {
                longest = Math.Max(longest, Vector3.Distance(mesh.Vertices[edge.Lo], mesh.Vertices[edge.Hi]));
                if (edge.Faces.Count(u => inPatch.Contains(u.Face)) != 1) continue;
                rim.Add(edge.Lo);
                rim.Add(edge.Hi);
                if (f == edge.Faces.First(u => inPatch.Contains(u.Face)).Face) boundary.Add((edge.Lo, edge.Hi));
            }

        var area3 = 0.0;
        var weighted = new Vector3D(0, 0, 0);
        foreach (var f in faces)
        {
            var fa = mesh.FaceArea(f);
            area3 += fa;
            var n = mesh.FaceNormal(f);
            weighted += new Vector3D(n.X, n.Y, n.Z) * fa;
        }
        if (rim.Count == 0)
        {
            errors.Add(new MeshError("faces", $"{name} is closed: it has no rim to hold fixed; leave a face out of the selection"));
            return null;
        }
        Vector3D axis;
        if (given is { } g) axis = g;
        else if (weighted.Length() > 1e-12 * area3 && double.IsFinite(weighted.Length())) axis = Unit(weighted);
        else
        {
            errors.Add(new MeshError("axis", $"is needed for {name}: its faces' normals cancel, so it has no normal to move along"));
            return null;
        }

        var local = new Dictionary<int, int>();
        for (var i = 0; i < vertices.Length; i++) local[vertices[i]] = i;
        var (e1, e2) = Basis(axis);
        (double X, double Y)[] p = [.. vertices.Select(v =>
        {
            var x = mesh.Vertices[v];
            var q = new Vector3D(x.X, x.Y, x.Z);
            return (X: q.Dot(e1), Y: q.Dot(e2));
        })];

        // The patch's projected triangles. A fold is a mix of orientations across the axis; a patch whose triangles all
        // turn the other way (an axis given against its faces) is not folded, so it is mirrored across the axis (x and y
        // swapped), which keeps every length and angle and so the membrane, and is bulged along the axis as given.
        var triangles = new List<(int I, int J, int K)>();
        var (ccw, cw) = (0, 0);
        foreach (var f in faces)
            foreach (var t in Triangulator.TriangulateFace(mesh, f))
            {
                var tri = (local[t.A], local[t.B], local[t.C]);
                triangles.Add(tri);
                var cross = Cross2(p, tri);
                if (Flat(p, tri, cross)) continue;
                if (cross > 0) ccw++;
                else cw++;
            }
        if (ccw > 0 && cw > 0)
        {
            errors.Add(new MeshError("axis", Invariant($"{name} folds over itself across the axis: {Math.Min(ccw, cw)} of its {ccw + cw} triangles face the other way from the rest; give an axis the whole patch faces, or select less")));
            return null;
        }
        if (cw > 0) p = [.. p.Select(q => (q.Y, q.X))];

        if (shape.RimAngle is not null && Reentrant(p, triangles, vertices, mesh.Vertices) is { } why)
        {
            errors.Add(new MeshError("rim_angle", $"cannot be held on {name}: {why}, where the rim's slope has no finite value and the angle would grow as the patch is tessellated finer; give depth"));
            return null;
        }

        // The cotangent Laplacian's edge weights and the lumped areas, on the patch's projected triangles.
        var weights = new Dictionary<(int, int), double>();
        var lumped = new double[vertices.Length];
        var area2 = 0.0;
        foreach (var (i, j, k) in triangles)
        {
            var cross = Cross2(p, (i, j, k));
            if (Flat(p, (i, j, k), cross)) continue; // edge-on across the axis: no area to carry
            area2 += cross / 2;
            for (var c = 0; c < 3; c++) lumped[c == 0 ? i : c == 1 ? j : k] += cross / 6;
            Cot(weights, i, j, k, p, cross);
            Cot(weights, j, k, i, p, cross);
            Cot(weights, k, i, j, p, cross);
        }
        if (!(area2 > 1e-6 * area3))
        {
            errors.Add(new MeshError("axis", $"{name} has no area across the axis (it lies along it); give an axis the patch faces"));
            return null;
        }

        var free = new List<int>();
        var unknown = new int[vertices.Length];
        for (var i = 0; i < vertices.Length; i++)
        {
            unknown[i] = rim.Contains(vertices[i]) ? -1 : free.Count;
            if (unknown[i] >= 0) free.Add(i);
        }

        var twoR = 2 * Math.Sqrt(area2 / Math.PI);
        if (free.Count == 0)
        {
            // No solve is possible, so 2R is the outline's 4A / P, exact for a disc.
            var perimeter = boundary.Sum(e => Math.Sqrt(Sq(p[local[e.A]].X - p[local[e.B]].X, p[local[e.A]].Y - p[local[e.B]].Y)));
            if (perimeter > 0) twoR = 4 * area2 / perimeter;
            errors.Add(new MeshError("faces", Invariant($"{name} has no vertex off its rim: tessellate it first, e.g. max_edge {twoR / 10:G3}")));
            return null;
        }

        var entries = new List<(int, int, double)>();
        foreach (var ((i, j), w) in weights)
        {
            int ui = unknown[i], uj = unknown[j];
            if (ui >= 0) entries.Add((ui, ui, w));
            if (uj >= 0) entries.Add((uj, uj, w));
            if (ui >= 0 && uj >= 0) entries.Add((ui, uj, -w));
        }
        var matrix = SparseSymmetric.FromEntries(free.Count, entries);
        var rhs = free.Select(i => lumped[i]).ToArray();
        var solved = ConjugateGradient.Solve(matrix, rhs, Tolerance, MaxIterations, out var iterations);
        var u = new double[vertices.Length];
        if (solved is not null)
            for (var k = 0; k < free.Count; k++) u[free[k]] = solved[k];
        var top = u.Max();
        if (solved is null || !(top > 0) || !double.IsFinite(top) || u.Any(x => !double.IsFinite(x)))
        {
            errors.Add(new MeshError("faces", $"{name} is too thin to solve across the axis; select a wider patch, or tessellate it"));
            return null;
        }
        var radius = 2 * Math.Sqrt(top);

        // The rim's steepest |grad û|, from the consistent boundary flux: (K u - b) at a rim vertex over half its rim edges' length.
        var reach = new double[vertices.Length];
        foreach (var (a, b) in boundary)
        {
            var half = Math.Sqrt(Sq(p[local[a]].X - p[local[b]].X, p[local[a]].Y - p[local[b]].Y)) / 2;
            reach[local[a]] += half;
            reach[local[b]] += half;
        }
        var flux = (double[])lumped.Clone();
        foreach (var ((i, j), w) in weights)
        {
            flux[i] += w * u[j];
            flux[j] += w * u[i];
        }
        var slope = Steepest(p, flux, reach, weights, unknown, Window) / top;

        double depth;
        if (shape.RimAngle is { } angle)
        {
            if (!(slope > 0))
            {
                errors.Add(new MeshError("rim_angle", $"cannot be read on {name}: its rim has no edge to leave by; give depth"));
                return null;
            }
            var t = Math.Tan(Math.Abs(angle) * Math.PI / 180);
            depth = Math.Sign(angle) * 2 * t * radius / (radius * slope + Math.Sqrt(radius * radius * slope * slope + 4 * t * t));
        }
        else depth = shape.Depth!.Value;

        var abs = Math.Abs(depth);
        if (shape.Profile == BulgeProfile.Dome && abs > radius)
        {
            errors.Add(new MeshError("depth", Invariant($"{depth:G6} is past a hemisphere on {name}: its largest dome depth is {radius:G6} m")));
            return null;
        }
        var rs = (radius * radius + depth * depth) / (2 * abs);
        double Offset(double h) => shape.Profile == BulgeProfile.Smooth
            ? depth * (3 * h * h - 2 * h * h * h)
            : Math.Sign(depth) * (Math.Sqrt(Math.Max(0, rs * rs - radius * radius * (1 - h))) - (rs - abs));
        var rimAngle = shape.Profile == BulgeProfile.Smooth ? 0.0
            : abs >= radius ? Math.Sign(depth) * 90.0
            : Math.Sign(depth) * Math.Atan(radius * radius * abs * slope / (radius * radius - depth * depth)) * 180 / Math.PI;

        var along = new Vector3((float)axis.X, (float)axis.Y, (float)axis.Z);
        foreach (var i in free)
        {
            var h = u[i] / top;
            var offset = h == 1 ? depth : Offset(h);
            var x = mesh.Vertices[vertices[i]];
            moved[vertices[i]] = new Vector3((float)(x.X + axis.X * offset), (float)(x.Y + axis.Y * offset), (float)(x.Z + axis.Z * offset));
        }

        if (longest > radius / 2)
            warnings.Add(Invariant($"{name} is coarse: its longest edge is {longest:G3} m, over a quarter of its width 2R = {2 * radius:G3} m (fewer than 4 edges across); tessellate it first, e.g. max_edge {2 * radius / 10:G3}"));
        return new BulgePatch(faces, along, depth, rimAngle, radius, vertices.Length, free.Count, iterations);
    }

    /// <summary>How far along the rim, in lengths of the edges that leave it, the boundary flux is averaged each way.</summary>
    internal const double Window = 2;

    /// <summary>
    /// The smallest inward turn of the projected outline, in degrees, that counts as a re-entrant corner. A tessellated
    /// straight edge turns only by float noise and a rounded convex outline never turns inward.
    /// </summary>
    internal const double ReentrantTurn = 1;

    /// <summary>
    /// The float-grid rule (the person's ruling of 2026-12-21, RV-184): vertices are floats, so a vertex far from the origin
    /// sits on a grid of spacing s (the step from the largest absolute coordinate on the outline to the next float) and its
    /// position is only known to s. A turn at a vertex is therefore counted as inward only past the larger of
    /// <see cref="ReentrantTurn"/> and 2 s over the shorter of the two edges at the vertex, in radians. Near the origin that
    /// is far under 1 degree and the rule is unchanged; far out on a fine outline a small inward corner may go unread.
    /// </summary>
    internal static double GridSpacing(double largestCoordinate) =>
        MathF.BitIncrement((float)largestCoordinate) - (float)largestCoordinate;

    /// <summary>
    /// Why <c>rim_angle</c> cannot be held on a patch, or null when its projected outline is convex: one loop (no hole, no
    /// inner rim), each vertex on it with one edge in and one out, and no turn inward (clockwise, with the patch on the left of
    /// its counter-clockwise outline) past the larger of <see cref="ReentrantTurn"/> (1 degree) and the float-grid term, 2 s over
    /// the shorter of the vertex's two edges with s from <see cref="GridSpacing"/> at the outline's largest coordinate. At a
    /// re-entrant corner the membrane's slope is unbounded, so the steepest rim slope grows as the mesh refines; at a hole's rim
    /// it is set by the hole.
    /// </summary>
    private static string? Reentrant((double X, double Y)[] p, List<(int I, int J, int K)> triangles, int[] vertices, IReadOnlyList<Vector3> positions)
    {
        var uses = new Dictionary<(int, int), int>();
        foreach (var (i, j, k) in triangles)
            foreach (var (a, b) in new[] { (i, j), (j, k), (k, i) })
            {
                var key = a < b ? (a, b) : (b, a);
                uses[key] = uses.GetValueOrDefault(key) + 1;
            }
        var next = new Dictionary<int, int>();
        var into = new Dictionary<int, int>();
        foreach (var (i, j, k) in triangles)
            foreach (var (a, b) in new[] { (i, j), (j, k), (k, i) })
                if (uses[a < b ? (a, b) : (b, a)] == 1)
                {
                    if (!next.TryAdd(a, b)) return Invariant($"its outline touches itself at vertices[{vertices[a]}]");
                    if (!into.TryAdd(b, a)) return Invariant($"its outline touches itself at vertices[{vertices[b]}]");
                }
        foreach (var a in next.Keys)
            if (!into.ContainsKey(a)) return Invariant($"its outline touches itself at vertices[{vertices[a]}]");
        var loops = 0;
        var seen = new HashSet<int>();
        foreach (var start in next.Keys.Order())
        {
            if (!seen.Add(start)) continue;
            loops++;
            for (var a = next[start]; a != start; a = next[a]) seen.Add(a);
        }
        if (loops > 1) return "its outline has a hole (an inner rim)";
        var floor = ReentrantTurn * Math.PI / 180;
        var spacing = GridSpacing(next.Keys.Select(a => positions[vertices[a]]).Select(v => Math.Max(Math.Max(Math.Abs(v.X), Math.Abs(v.Y)), Math.Abs(v.Z))).DefaultIfEmpty(0).Max());
        foreach (var (a, b) in next.OrderBy(e => e.Key))
        {
            var z = into[a];
            double inX = p[a].X - p[z].X, inY = p[a].Y - p[z].Y, outX = p[b].X - p[a].X, outY = p[b].Y - p[a].Y;
            var turn = Math.Atan2(inX * outY - inY * outX, inX * outX + inY * outY);
            var shorter = Math.Min(Math.Sqrt(inX * inX + inY * inY), Math.Sqrt(outX * outX + outY * outY));
            var limit = Math.Max(floor, shorter > 0 ? 2 * spacing / shorter : 0);
            if (turn < -limit)
                return Invariant($"its outline turns inward by {-turn * 180 / Math.PI:G3} degrees at vertices[{vertices[a]}] (a re-entrant corner)");
        }
        return null;
    }

    private static double Cross2((double X, double Y)[] p, (int I, int J, int K) t) =>
        (p[t.J].X - p[t.I].X) * (p[t.K].Y - p[t.I].Y) - (p[t.J].Y - p[t.I].Y) * (p[t.K].X - p[t.I].X);

    /// <summary>A triangle edge-on across the axis: its area under 1e-12 of its longest side squared.</summary>
    private static bool Flat((double X, double Y)[] p, (int I, int J, int K) t, double cross)
    {
        var scale = Math.Max(Math.Max(Sq(p[t.J].X - p[t.I].X, p[t.J].Y - p[t.I].Y), Sq(p[t.K].X - p[t.J].X, p[t.K].Y - p[t.J].Y)),
            Sq(p[t.I].X - p[t.K].X, p[t.I].Y - p[t.K].Y));
        return Math.Abs(cross) <= 1e-12 * scale;
    }

    /// <summary>
    /// The steepest |grad u| over the rim: at each rim vertex on a rim edge, the boundary flux of the rim vertices within
    /// <paramref name="window"/> times the mean length of the edges leaving the rim, over their share of rim length. A single
    /// vertex's flux is exact only on the whole; averaged over a few elements it is the gradient's (on a disc, exactly).
    /// </summary>
    private static double Steepest((double X, double Y)[] p, double[] flux, double[] reach, Dictionary<(int, int), double> weights,
        int[] unknown, double window)
    {
        var (sum, count) = (0.0, 0);
        foreach (var (i, j) in weights.Keys)
            if ((unknown[i] < 0) != (unknown[j] < 0))
            {
                sum += Math.Sqrt(Sq(p[i].X - p[j].X, p[i].Y - p[j].Y));
                count++;
            }
        var w = count > 0 ? window * sum / count : 0;
        var on = Enumerable.Range(0, p.Length).Where(i => unknown[i] < 0 && reach[i] > 0).ToList();
        if (!(w > 0)) return on.Select(i => flux[i] / reach[i]).DefaultIfEmpty(0).Max();
        (long, long) Cell(int i) => ((long)Math.Floor(p[i].X / w), (long)Math.Floor(p[i].Y / w));
        var grid = on.GroupBy(Cell).ToDictionary(g => g.Key, g => g.ToList());
        var steepest = 0.0;
        foreach (var i in on)
        {
            var (cx, cy) = Cell(i);
            var (f, r) = (0.0, 0.0);
            for (var dx = -1; dx <= 1; dx++)
                for (var dy = -1; dy <= 1; dy++)
                    if (grid.TryGetValue((cx + dx, cy + dy), out var near))
                        foreach (var j in near)
                            if (Sq(p[i].X - p[j].X, p[i].Y - p[j].Y) <= w * w)
                            {
                                f += flux[j];
                                r += reach[j];
                            }
            steepest = Math.Max(steepest, f / r);
        }
        return steepest;
    }

    /// <summary>Adds half the cotangent at <paramref name="k"/> to edge (i, j)'s weight.</summary>
    private static void Cot(Dictionary<(int, int), double> weights, int i, int j, int k, (double X, double Y)[] p, double cross)
    {
        var dot = (p[i].X - p[k].X) * (p[j].X - p[k].X) + (p[i].Y - p[k].Y) * (p[j].Y - p[k].Y);
        var key = i < j ? (i, j) : (j, i);
        weights[key] = weights.GetValueOrDefault(key) + dot / cross / 2;
    }

    private static double Sq(double x, double y) => x * x + y * y;

    private static Vector3D Unit(Vector3D a) => a * (1 / a.Length());

    private static Vector3D Cross(Vector3D a, Vector3D b) => new(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);

    /// <summary>Two unit vectors across <paramref name="n"/>, (e1, e2, n) right-handed.</summary>
    private static (Vector3D, Vector3D) Basis(Vector3D n)
    {
        var helper = Math.Abs(n.X) <= Math.Abs(n.Y) && Math.Abs(n.X) <= Math.Abs(n.Z) ? new Vector3D(1, 0, 0)
            : Math.Abs(n.Y) <= Math.Abs(n.Z) ? new Vector3D(0, 1, 0) : new Vector3D(0, 0, 1);
        var e1 = Unit(Cross(helper, n));
        return (e1, Cross(n, e1));
    }

    /// <summary>The warning when selected faces of four or more corners left their planes, naming them as check does.</summary>
    private static string? NonPlanar(PolygonMesh mesh, SortedSet<int> selected)
    {
        var many = selected.Where(f => mesh.Faces[f].Corners.Count >= 4).Select(f => $"faces[{f}]").ToHashSet();
        if (many.Count == 0) return null;
        var bent = MeshReport.Create(mesh).NonPlanarFaces.Where(w => many.Contains(w.Element)).ToList();
        if (bent.Count == 0) return null;
        return "faces of four or more corners went off their planes: " + string.Join("; ", MeshWarningGroups.Lines(bent))
            + "; tessellate them first so every face stays flat";
    }

    private static string Listed(IReadOnlyList<int> ids) =>
        string.Join(", ", ids.Take(10)) + (ids.Count > 10 ? Invariant($" and {ids.Count - 10} more") : "");
}

/// <summary>A selection's border, shared by displace's <c>pin_border</c> and bulge's rim.</summary>
internal static class SelectionBorder
{
    /// <summary>Every corner of a live face outside <paramref name="faces"/>.</summary>
    public static IEnumerable<int> OutsideCorners(PolygonMesh mesh, IEnumerable<int> faces)
    {
        var inside = faces as IReadOnlySet<int> ?? faces.ToHashSet();
        return mesh.LiveFaces.Where(f => !inside.Contains(f)).SelectMany(f => mesh.Faces[f].Corners);
    }

    /// <summary>Those of <paramref name="candidates"/> that are a corner of a live face outside <paramref name="faces"/>.</summary>
    public static IEnumerable<int> OutsideCorners(PolygonMesh mesh, IReadOnlySet<int> faces, IEnumerable<int> candidates) =>
        candidates.Where(v => mesh.Topology.VertexFaces(v).Any(f => !faces.Contains(f) && !mesh.Faces[f].IsDeleted));
}
