using System.Numerics;

namespace Carve.Core;

/// <summary>One rectangular opening of a wall, measured from the wall's left end and its floor; it cuts through the whole thickness.</summary>
public readonly record struct WallOpening(float X, float Y, float Width, float Height);

/// <summary>
/// T-284: a wall from x = 0 to <c>length</c>, y = 0 to <c>height</c>, z = -thickness/2 to +thickness/2, with rectangular openings.
/// A window (y above 0) is a hole in the front and back faces; a door (y = 0) is a notch in their outline and splits the bottom.
/// Every face is wound outward and its UVs are part-local metres, laid out as the glTF axes (u right, v down) see the face from
/// outside, so no face is mirrored. The face order is a public format (see the wall tool's description).
/// </summary>
public static class Wall
{
    public const int MaxOpenings = 64;

    private const float Relative = 1e-6f;

    private static string F(float x) => GeneratorSupport.F(x);

    /// <summary>Every reason the arguments are refused, each naming its argument; empty when the wall can be built.</summary>
    public static List<string> Problems(float length, float height, float thickness, IReadOnlyList<WallOpening> openings)
    {
        var errors = new List<string>();
        foreach (var (name, x) in new[] { ("length", length), ("height", height), ("thickness", thickness) })
            if (!(x > 0) || !float.IsFinite(x)) errors.Add($"{name}: {F(x)} is not above 0");
        if (openings.Count > MaxOpenings) errors.Add($"openings: {openings.Count} openings; at most {MaxOpenings}");
        // A side under a millionth of the longest is zero for the mesh (its faces would have no area).
        var small = Relative * Math.Max(length, Math.Max(height, thickness));
        if (errors.Count == 0)
            foreach (var (name, x) in new[] { ("length", length), ("height", height), ("thickness", thickness) })
                if (x <= small) errors.Add($"{name}: {F(x)} is under a millionth of the wall's longest side");
        var sized = errors.Count == 0;
        for (var i = 0; i < Math.Min(openings.Count, MaxOpenings); i++)
        {
            var o = openings[i];
            var at = $"openings[{i}]";
            if (!(o.Width > 0) || !(o.Height > 0) || !float.IsFinite(o.Width) || !float.IsFinite(o.Height))
                errors.Add($"{at}: width {F(o.Width)} and height {F(o.Height)} must be above 0");
            else if (!float.IsFinite(o.X) || !float.IsFinite(o.Y)) errors.Add($"{at}: x and y must be finite");
            else if (!sized) continue;
            // An opening touching an end of the wall would leave no wall beside it (a zero-width face), so it counts as leaving it.
            else if (o.Width <= small || o.Height <= small || o.Y > 0 && o.Y <= small) errors.Add($"{at}: width {F(o.Width)}, height {F(o.Height)} or y {F(o.Y)} is under a millionth of the wall's longest side");
            else if (o.X <= small || o.Y < 0 || o.X + o.Width >= length - small) errors.Add($"{at}: leaves the wall; x {F(o.X)} to {F(o.X + o.Width)} must be inside 0 to {F(length)} and y {F(o.Y)} not below 0");
            else if (o.Y + o.Height >= height - small) errors.Add($"{at}: reaches the top of the wall; y {F(o.Y)} to {F(o.Y + o.Height)} must be below the height {F(height)}");
        }
        if (errors.Count > 0) return errors;
        for (var i = 0; i < openings.Count; i++)
            for (var j = 0; j < i; j++)
            {
                var (a, b) = (openings[j], openings[i]);
                if (a.X + a.Width + small >= b.X && b.X + b.Width + small >= a.X && a.Y + a.Height + small >= b.Y && b.Y + b.Height + small >= a.Y)
                    errors.Add($"openings[{i}]: overlaps or touches openings[{j}]");
            }
        return errors;
    }

    /// <summary>
    /// The wall as a mesh with UVs and every edge a seam. Faces: front (+z), back, top, the bottom pieces left to right, the left end, the
    /// right end, then each opening in order: its left jamb, right jamb, head and (a window only) sill. Throws <see cref="ArgumentOutOfRangeException"/>
    /// with <see cref="Problems"/> when the arguments are refused.
    /// </summary>
    public static PolygonMesh Build(float length, float height, float thickness, IReadOnlyList<WallOpening> openings)
    {
        if (Problems(length, height, thickness, openings) is { Count: > 0 } bad) throw new ArgumentOutOfRangeException(null, string.Join("; ", bad));
        var h = thickness / 2;
        var doors = Enumerable.Range(0, openings.Count).Where(i => openings[i].Y == 0).OrderBy(i => openings[i].X).ToList();

        // The front outline, then the back's copy of it (id + n), then each window's four corners, front then back.
        var outline = new List<Vector2> { new(0, 0) };
        var door = new Dictionary<int, int[]>(); // opening -> its four corners BL, TL, TR, BR
        foreach (var i in doors)
        {
            var o = openings[i];
            door[i] = [outline.Count, outline.Count + 1, outline.Count + 2, outline.Count + 3];
            outline.AddRange([new(o.X, 0), new(o.X, o.Height), new(o.X + o.Width, o.Height), new(o.X + o.Width, 0)]);
        }
        outline.AddRange([new(length, 0), new(length, height), new(0, height)]);
        var n = outline.Count;
        var vertices = outline.Select(p => new Vector3(p.X, p.Y, h)).Concat(outline.Select(p => new Vector3(p.X, p.Y, -h))).ToList();
        var corners = new Dictionary<int, (int[] Front, int[] Back)>();
        foreach (var i in Enumerable.Range(0, openings.Count))
        {
            if (door.TryGetValue(i, out var d)) { corners[i] = (d, [.. d.Select(c => c + n)]); continue; }
            var o = openings[i];
            var front = new int[4];
            var back = new int[4];
            var at = new[] { (o.X, o.Y), (o.X, o.Y + o.Height), (o.X + o.Width, o.Y + o.Height), (o.X + o.Width, o.Y) };
            for (var k = 0; k < 4; k++)
            {
                front[k] = vertices.Count;
                vertices.Add(new(at[k].Item1, at[k].Item2, h));
            }
            for (var k = 0; k < 4; k++)
            {
                back[k] = vertices.Count;
                vertices.Add(new(at[k].Item1, at[k].Item2, -h));
            }
            corners[i] = (front, back);
        }

        var faces = new List<Face>();
        var uvOf = new List<Func<Vector3, Vector2>>();
        void Add(Face face, Func<Vector3, Vector2> uv) { faces.Add(face); uvOf.Add(uv); }
        var windows = Enumerable.Range(0, openings.Count).Where(i => !door.ContainsKey(i)).ToList();
        // The front's holes run clockwise seen from +z: BL, TL, TR, BR. The back's are the reverse.
        Add(new(Enumerable.Range(0, n), windows.Select(i => (IEnumerable<int>)corners[i].Front)), p => new(p.X, -p.Y));
        Add(new(Enumerable.Range(0, n).Reverse().Select(i => i + n), windows.Select(i => (IEnumerable<int>)Enumerable.Reverse(corners[i].Back))), p => new(length - p.X, -p.Y));
        Add(new([2 * n - 1, n - 1, n - 2, 2 * n - 2]), p => new(p.X, p.Z));
        var left = 0;
        foreach (var i in doors.Append(-1))
        {
            var right = i < 0 ? n - 3 : door[i][0];
            Add(new([left, left + n, right + n, right]), p => new(p.X, -p.Z));
            if (i >= 0) left = door[i][3];
        }
        Add(new([0, n - 1, 2 * n - 1, n]), p => new(p.Z, -p.Y));
        Add(new([2 * n - 3, 2 * n - 2, n - 2, n - 3]), p => new(-p.Z, -p.Y));
        for (var i = 0; i < openings.Count; i++)
        {
            var (f, b) = corners[i];
            Add(new([b[0], b[1], f[1], f[0]]), p => new(-p.Z, -p.Y));
            Add(new([f[3], f[2], b[2], b[3]]), p => new(p.Z, -p.Y));
            Add(new([f[1], b[1], b[2], f[2]]), p => new(p.X, -p.Z));
            if (!door.ContainsKey(i)) Add(new([b[0], f[0], f[3], b[3]]), p => new(p.X, p.Z));
        }

        var made = PolygonMesh.Create(vertices, faces);
        if (made.Mesh is not { } mesh) throw new InvalidOperationException("the wall could not be built: " + string.Join("; ", made.Errors));
        var uvs = MeshUvs.None.WithFaces(faces.Select((face, k) =>
            KeyValuePair.Create(k, (IReadOnlyList<Vector2>?)face.Corners.Select(c => uvOf[k](vertices[c])).ToArray())));
        return GeneratorSupport.WithSeamedUvs(mesh, uvs, faces.SelectMany(face => new[] { face.Loop }.Concat(face.Holes)));
    }
}
