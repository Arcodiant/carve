using System.Numerics;
using System.Text.Json;
using Carve.Debug;
using Carve.Scenario.Crate;
using Carve.Scenario.Shed;
using static Carve.Scenario.Shed.Checks;
using static Carve.Scenario.Cuts.CutsChecks;

namespace Carve.Scenario.Cuts;

/// <summary>What <c>CARVE_CUTS_BREAK</c> makes the scenario predict wrongly on purpose (scenario side only; the product is untouched).</summary>
internal enum BulgeBreak
{
    None,

    /// <summary><c>bulge-flat</c>: the patch predicted flat, as it was before the bulge.</summary>
    Flat,

    /// <summary><c>bulge-sign</c>: every offset of the patch predicted with its sign flipped.</summary>
    Sign,

    /// <summary><c>bulge-rim-moved</c> (<c>dish-rim-moved</c>): the rim vertex nearest the rim frame's target predicted moved 1 mm along the axis.</summary>
    RimMoved,
}

/// <summary>
/// The shared helpers of the bulge stages (T-358's CRT face, T-359's key top): the patch a <c>bulge</c> works on, what it
/// must and must not move, the break that predicts it wrongly, and the probes of the frames, each worked from
/// <c>get_mesh</c>'s geometry by the Cuts ray test (<see cref="Solid"/>). Nothing here is specific to a sample's size or colour.
/// </summary>
internal sealed class BulgePatch
{
    /// <summary>Every value of <c>CARVE_CUTS_BREAK</c> some Cuts stage reads: the bevel's, the CRT face's (<c>bulge-*</c>) and the key top's (<c>dish-*</c>).</summary>
    public static readonly string[] Names = ["bevel-mirror", "bevel-soft", "bulge-flat", "bulge-sign", "bulge-rim-moved", "dish-sign", "dish-rim-moved"];

    /// <summary>Notes a <c>CARVE_CUTS_BREAK</c> that no stage knows: a misspelt name would otherwise mean "no break" and a run that proves nothing.</summary>
    public static void CheckName()
    {
        if (Break is { Length: > 0 } name && !Names.Contains(name))
        {
            Note($"CARVE_CUTS_BREAK={name} is not a break of any Cuts stage: {string.Join(", ", Names)}");
        }
    }

    /// <summary>
    /// The one parse of <c>CARVE_CUTS_BREAK</c> (read once, <see cref="CutsChecks.Break"/>) for the two bulge stages: the CRT face's
    /// breaks (<c>bulge-flat</c>, <c>bulge-sign</c>, <c>bulge-rim-moved</c>) and the key top's (<c>dish-sign</c> predicts the dish as a
    /// dome, <c>dish-rim-moved</c> one rim vertex moved 1 mm).
    /// </summary>
    private static readonly (BulgeBreak Crt, BulgeBreak Dish) Parsed = Break switch
    {
        "bulge-flat" => (BulgeBreak.Flat, BulgeBreak.None),
        "bulge-sign" => (BulgeBreak.Sign, BulgeBreak.None),
        "bulge-rim-moved" => (BulgeBreak.RimMoved, BulgeBreak.None),
        "dish-sign" => (BulgeBreak.None, BulgeBreak.Sign),
        "dish-rim-moved" => (BulgeBreak.None, BulgeBreak.RimMoved),
        _ => (BulgeBreak.None, BulgeBreak.None),
    };

    /// <summary>The break the CRT face's stage predicts wrongly by, if any.</summary>
    public static BulgeBreak Selected => Parsed.Crt;

    /// <summary>The break the key top's stage predicts wrongly by, if any.</summary>
    public static BulgeBreak SelectedDish => Parsed.Dish;

    public Solid Before { get; }

    /// <summary>The faces of the group bulged.</summary>
    public HashSet<int> Faces { get; }

    /// <summary>The vertices of those faces, and those among them on a face outside the group (the rim, which does not move).</summary>
    public HashSet<int> Inside { get; }

    public HashSet<int> Rim { get; }

    public Vector3 Axis { get; }

    public double Depth { get; }

    /// <summary>Where the rim frame looks: <see cref="BulgeBreak.RimMoved"/> moves the rim vertex nearest it, one the frame shows.</summary>
    public Vector3 Focus { get; }

    public BulgePatch(Solid before, IEnumerable<int> faces, Vector3 axis, double depth, Vector3 focus)
    {
        (Before, Axis, Depth, Focus) = (before, axis, depth, focus);
        Faces = [.. faces];
        Inside = [.. Faces.SelectMany(f => before.Faces[f].Loop)];
        var outside = Enumerable.Range(0, before.Faces.Length).Where(f => !before.IsDeleted(f) && !Faces.Contains(f)).SelectMany(f => before.Faces[f].Loop).ToHashSet();
        Rim = [.. Inside.Where(outside.Contains)];
    }

    /// <summary>The mesh the scenario predicts after the bulge: <paramref name="after"/> as it is, or wrong on purpose by <paramref name="wrong"/>.</summary>
    public Solid Predicted(Solid after, BulgeBreak wrong)
    {
        var v = (Vector3[])after.Vertices.Clone();
        switch (wrong)
        {
            case BulgeBreak.Flat:
                foreach (var i in Inside.Where(i => !Rim.Contains(i))) v[i] = Before.Vertices[i];
                break;
            case BulgeBreak.Sign:
                foreach (var i in Inside.Where(i => !Rim.Contains(i))) v[i] = Before.Vertices[i] - (after.Vertices[i] - Before.Vertices[i]);
                break;
            case BulgeBreak.RimMoved:
                v[Rim.MinBy(i => Vector3.Distance(Before.Vertices[i], Focus))] += Axis * 0.001f;
                break;
        }

        // A new Solid, not `after with`: a record's copy carries FirstHit's cache of face normals, filled from the real bulge.
        return new Solid(v, after.Faces);
    }

    /// <summary>
    /// The numbers: the deepest vertex's offset along the axis is the depth within 1e-6 m, and every vertex outside the
    /// group and every rim vertex is where it was, bit for bit.
    /// </summary>
    public void Numbers(string what, Solid after)
    {
        Equal($"{what}: vertices", Before.Vertices.Length, after.Vertices.Length);
        var (deepest, moved) = (0.0, 0);
        for (var v = 0; v < Math.Min(Before.Vertices.Length, after.Vertices.Length); v++)
        {
            var (was, now) = (Before.Vertices[v], after.Vertices[v]);
            if (Inside.Contains(v) && !Rim.Contains(v))
            {
                var offset = Vector3.Dot(now - was, Axis);
                if (Math.Abs(offset) > Math.Abs(deepest))
                {
                    deepest = offset;
                }

                continue;
            }

            if (BitConverter.SingleToInt32Bits(was.X) != BitConverter.SingleToInt32Bits(now.X) || BitConverter.SingleToInt32Bits(was.Y) != BitConverter.SingleToInt32Bits(now.Y) || BitConverter.SingleToInt32Bits(was.Z) != BitConverter.SingleToInt32Bits(now.Z))
            {
                moved++;
                Note($"{what}: vertex {v} ({(Rim.Contains(v) ? "rim" : "outside the group")}) moved from {was} to {now}");
            }
        }

        if (Math.Abs(deepest - Depth) > 1e-6)
        {
            Note($"{what}: the deepest offset along the axis is {deepest:F7}, expected {Depth} within 1e-6");
        }
    }

    /// <summary>The faces of Core's <c>Primitives.Box</c>, which both samples are built on (<c>define_mesh</c>).</summary>
    public static readonly int[][] BoxFaces = [[0, 3, 2, 1], [4, 5, 6, 7], [0, 1, 5, 4], [3, 7, 6, 2], [0, 4, 7, 3], [1, 2, 6, 5]];

    /// <summary>Every vertex of <paramref name="actual"/> is where it is in <paramref name="expected"/> (after a reopen or an undo).</summary>
    public static void SameVertices(string what, Solid expected, Solid actual)
    {
        for (var v = 0; v < expected.Vertices.Length; v++)
        {
            Equal($"{what}: vertex {v}", expected.Vertices[v], actual.Vertices[v]);
        }
    }

    /// <summary>The sample is the file the scenario saved, byte for byte (the writer is deterministic), kept beside this assembly by the project file.</summary>
    public static void CompareSample(ScenarioDriver driver, string saved, string name)
    {
        var sample = Path.Combine(Path.GetDirectoryName(typeof(BulgePatch).Assembly.Location) ?? AppContext.BaseDirectory, name);
        if (!File.Exists(sample)) driver.Fail($"samples/{name} is missing: copy {saved} there");
        if (!File.ReadAllBytes(sample).AsSpan().SequenceEqual(File.ReadAllBytes(saved))) Note($"samples/{name} is not what the scenario builds: {saved} differs");
    }

    /// <summary>
    /// How far the interior vertices in a frame (6 to 505 px, exclusive) were dropped from where flat glass would put them, in pixels
    /// (how many, the least, the most; 0 and 0 if none), and how many rim vertices are in the frame.
    /// </summary>
    public (int Count, float Least, float Most, int RimPixels) RimDrop(Camera camera, Solid after)
    {
        var flat = Predicted(after, BulgeBreak.Flat);
        var drops = Inside.Where(v => !Rim.Contains(v)).Select(v => (camera.Project(after.Vertices[v]), camera.Project(flat.Vertices[v])))
            .Where(p => p.Item1.X is > 6 and < 505 && p.Item1.Y is > 6 and < 505).Select(p => Vector2.Distance(p.Item1, p.Item2)).ToArray();
        var rimPixels = Rim.Select(v => camera.Project(after.Vertices[v])).Count(p => p.X is > 6 and < 505 && p.Y is > 6 and < 505);
        return (drops.Length, drops.Length > 0 ? drops.Min() : 0, drops.Length > 0 ? drops.Max() : 0, rimPixels);
    }

    /// <summary>The first screen column (from the left) in <paramref name="row"/> where a ray meets the mesh, or -1.</summary>
    public static int Boundary(Solid solid, Camera camera, int row)
    {
        for (var x = 4; x < 508; x++)
        {
            var (o, d) = camera.Ray(x, row);
            if (solid.FirstHit(o, d) >= 0)
            {
                return x;
            }
        }

        return -1;
    }

    /// <summary>The first column (from the left) of <paramref name="row"/> whose pixel is not the background, or -1.</summary>
    public static int Boundary(ScenarioFrame frame, int row)
    {
        for (var x = 4; x < 508; x++)
        {
            if (!IsBackground(frame.Pixel(x, row)))
            {
                return x;
            }
        }

        return -1;
    }

    /// <summary>
    /// The silhouette at <paramref name="probes"/> (world points whose rows are looked at): the frame's first non-background
    /// column is the ray test's, within 1 pixel (the edge pixel is part covered). Returns the predicted columns.
    /// </summary>
    public static int[] Silhouette(ScenarioFrame frame, Camera camera, Solid predicted, IEnumerable<Vector3> probes, string what)
    {
        var columns = new List<int>();
        foreach (var at in probes)
        {
            var row = camera.Pixel(at).Y;
            var (want, got) = (Boundary(predicted, camera, row), Boundary(frame, row));
            columns.Add(want);
            if (want < 0 || got < 0 || Math.Abs(want - got) > 1)
            {
                Note($"{frame.Name}: {what}, row {row}: the silhouette starts at column {got}, the geometry predicts {want}");
            }
        }

        return [.. columns];
    }

    /// <summary>
    /// The wireframe: the midpoint of every edge in sight (the ray through its middle meets a face on one of its ends), drawn
    /// along its middle. A lattice edge (between two faces of <paramref name="lattice"/>) may be at 3 of 4 samples
    /// (<see cref="CutsChecks.ThreeQuarters"/>, M-45's ruling); every other edge keeps the plain <see cref="Checks.Line"/>.
    /// Returns how many lattice edges were checked, how many needed the allowance, and how many other edges were checked.
    /// </summary>
    public static (int Lattice, int Allowed, int Others) Wire(ScenarioFrame frame, Camera camera, Solid solid, HashSet<int> lattice, string what) =>
        Wire(frame, new View(camera.Project, camera.Pixel, camera.Ray), solid, lattice, what);

    /// <summary>As above, through any <see cref="View"/>. A lattice edge is any edge used by a face of <paramref name="lattice"/>.</summary>
    public static (int Lattice, int Allowed, int Others) Wire(ScenarioFrame frame, View camera, Solid solid, HashSet<int> lattice, string what)
    {
        var uses = new Dictionary<(int, int), List<int>>();
        for (var f = 0; f < solid.Faces.Length; f++)
        {
            if (solid.IsDeleted(f))
            {
                continue;
            }

            var loop = solid.Faces[f].Loop;
            for (var k = 0; k < loop.Length; k++)
            {
                var (a, b) = (loop[k], loop[(k + 1) % loop.Length]);
                var key = (Math.Min(a, b), Math.Max(a, b));
                if (!uses.TryGetValue(key, out var list))
                {
                    uses[key] = list = [];
                }

                list.Add(f);
            }
        }

        var (low, high) = Bounds(solid);
        var radius = (high - low).Length() / 2;
        var (nLattice, allowed, others) = (0, 0, 0);
        foreach (var ((lo, hi), faces) in uses)
        {
            var (a, b) = (solid.Vertices[lo], solid.Vertices[hi]);
            // The wireframe draws each edge lifted along the mean of its faces' normals (LookMeshes.Lifted, LineLift in drawn units);
            // at zoom 8 that is whole pixels, and it is why the shed's Camera missed the rim frame by about 1.5 px.
            var mean = faces.Aggregate(Vector3.Zero, (sum, f) => sum + solid.Normal(f));
            var lift = mean.Length() < 1e-6f ? Vector3.Zero : Vector3.Normalize(mean) * LineLift * radius;
            var (from, to) = (camera.Project(Vector3.Lerp(a, b, 0.3f) + lift), camera.Project(Vector3.Lerp(a, b, 0.7f) + lift));
            var (mx, my) = camera.Pixel(Vector3.Lerp(a, b, 0.5f));
            if (new[] { from.X, from.Y, to.X, to.Y, mx, my }.Any(c => c < 6 || c > 505))
            {
                continue;
            }

            var (o, d) = camera.Ray(mx, my);
            var hit = solid.FirstHit(o, d);
            if (hit < 0 || !(faces.Contains(hit) || solid.Faces[hit].Loop.Contains(lo) || solid.Faces[hit].Loop.Contains(hi)))
            {
                continue;
            }

            if (faces.Any(lattice.Contains))
            {
                nLattice++;
                var (full, part) = (Closest(frame, from, to, Edge), Closest(frame, from, to, ThreeQuarters));
                if (full.Off > 10)
                {
                    allowed++;
                    if (part.Off > 10)
                    {
                        Note($"{frame.Name}: {what}: the lattice edge {lo}-{hi}, {from} to {to}: the closest pixel to {Edge} or {ThreeQuarters} is {full.P} at ({full.X}, {full.Y})");
                    }
                }
            }
            else
            {
                others++;
                Line(frame, from, to, Edge, $"{what}: the edge {lo}-{hi}");
            }
        }

        return (nLattice, allowed, others);
    }

    /// <summary><c>LookMeshes.LineLift</c>: how far the wireframe lifts an edge off its faces, in drawn units (half the box's diagonal is 1).</summary>
    public const float LineLift = 0.004f;

    /// <summary>A camera as three functions: where a point lands, the pixel it lands in, and the ray through a pixel.</summary>
    public sealed record View(Func<Vector3, Vector2> Project, Func<Vector3, (int X, int Y)> Pixel, Func<int, int, (Vector3 Origin, Vector3 Direction)> Ray);

    /// <summary>get_mesh's UVs by face: one pair per corner in loop order.</summary>
    public static async Task<Dictionary<int, Vector2[]>> ReadUvsAsync(ScenarioDriver driver)
    {
        var got = JsonDocument.Parse(await CallTextAsync(driver, "get_mesh", new { })).RootElement;
        return got.GetProperty("uvs").EnumerateArray().ToDictionary(u => u.GetProperty("face").GetInt32(),
            u => u.GetProperty("uv").EnumerateArray().Select(p => new Vector2(p[0].GetSingle(), p[1].GetSingle())).ToArray());
    }

    /// <summary>get_mesh's uvs, colours and groups, as written, to compare before and after a bulge (and after a save and reopen).</summary>
    public static async Task<string> DressingAsync(ScenarioDriver driver)
    {
        var got = JsonDocument.Parse(await CallTextAsync(driver, "get_mesh", new { })).RootElement;
        return got.GetProperty("uvs").GetRawText() + got.GetProperty("colours").GetRawText() + got.GetProperty("groups").GetRawText();
    }

    /// <summary><c>check</c> is silent: no problem and no warning.</summary>
    public static async Task SilentAsync(ScenarioDriver driver, string what)
    {
        var check = await CallJsonAsync(driver, "check", new { });
        foreach (var key in new[] { "problems", "warnings" })
        {
            if (check.TryGetProperty(key, out var list))
            {
                Equal($"{what}: check {key}", 0, list.GetArrayLength());
            }
        }
    }

    /// <summary>The bounds of the mesh's vertices, as <see cref="Camera"/> frames them.</summary>
    public static (Vector3 Min, Vector3 Max) Bounds(Solid solid) =>
        (solid.Vertices.Aggregate(Vector3.Min), solid.Vertices.Aggregate(Vector3.Max));

    /// <summary>
    /// A 40 x 40 grid on the plane through <paramref name="centre"/> facing the eye, reaching <paramref name="radius"/> on every side:
    /// the bounds' centre and half diagonal for a whole view, the target and a zoomed share of it for a zoomed one.
    /// </summary>
    public static (string, Vector3)[] Plane(Vector3 centre, float radius, Vector3 toEye)
    {
        var n = Vector3.Normalize(toEye);
        var right = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, n));
        var up = Vector3.Cross(n, right);
        var steps = Enumerable.Range(0, 40).Select(i => (i / 39f * 2 - 1) * radius).ToArray();
        return [.. Grid("the plane", steps, (u, v) => centre + right * u + up * v)];
    }

    /// <summary>
    /// The checker's control: the same check on UVs mirrored in u (a column's hue where another's is) must note failures. Returns how many.
    /// </summary>
    public static int CheckerControl(ScenarioFrame frame, Camera camera, Solid solid, int[] faces, Dictionary<int, Vector2[]> uvs)
    {
        var mirrored = uvs.ToDictionary(p => p.Key, p => p.Value.Select(u => new Vector2(0.5f - u.X, u.Y)).ToArray());
        var failed = Noted(() => Checker(frame, camera, solid, faces, mirrored));
        if (failed == 0) Note($"{frame.Name}: the checker held with its UVs mirrored: the check cannot tell a wrong prediction");
        return failed;
    }

    /// <summary>
    /// The checker look of the faces <paramref name="faces"/> (a patch whose UVs lie in the left half of the unit square, 4 columns by
    /// 8 rows of cells): five samples in each cell in sight, each in its column's hue, and the cells' centres alternate in light.
    /// Returns the samples tested, the cells and the light-over-dark pairs found.
    /// </summary>
    public static (int Tested, int Cells, int Pairs) Checker(ScenarioFrame frame, Camera camera, Solid solid, int[] faces, Dictionary<int, Vector2[]> uvs)
    {
        // A point of the patch at a UV, found in the triangle whose UVs hold it.
        (int Face, Vector3 At)? At(Vector2 uv)
        {
            foreach (var f in faces)
            {
                var (loop, t) = (solid.Faces[f].Loop, uvs[f]);
                var (d, e) = (t[1] - t[0], t[2] - t[0]);
                var det = d.X * e.Y - d.Y * e.X;
                if (Math.Abs(det) < 1e-12f) continue;
                var q = uv - t[0];
                var (s, r) = ((q.X * e.Y - q.Y * e.X) / det, (d.X * q.Y - d.Y * q.X) / det);
                if (s < 0 || r < 0 || s + r > 1) continue;
                var (a, b, c) = (solid.Vertices[loop[0]], solid.Vertices[loop[1]], solid.Vertices[loop[2]]);
                return (f, a + s * (b - a) + r * (c - a));
            }

            return null;
        }

        var centres = new Dictionary<(int, int), (int X, int Y)>();
        int tested = 0, cells = 0;
        for (var column = 0; column < 4; column++)
        for (var row = 0; row < 8; row++)
        {
            foreach (var (fu, fv) in new[] { (0.5f, 0.5f), (0.3f, 0.3f), (0.7f, 0.3f), (0.3f, 0.7f), (0.7f, 0.7f) })
            {
                if (At(new Vector2((column + fu) / 8, (row + fv) / 8)) is not { } hit) continue;
                var (x, y) = camera.Pixel(hit.At);
                var (o, d) = camera.Ray(x, y);
                if (solid.FirstHit(o, d) != hit.Face) continue;
                var p = frame.Pixel(x, y);
                var (ok, expected, nearest) = CheckerColours.Judge(p.R, p.G, p.B, true, column, row);
                tested++;
                if (!ok) Note($"{frame.Name}: the patch at uv ({(column + fu) / 8:F3}, {(row + fv) / 8:F3}), pixel ({x}, {y}) is {p}: expected {expected}, the nearest hue is column {nearest}");
                if (fu == 0.5f) { centres[(column, row)] = (x, y); cells++; }
            }
        }

        var pairs = 0;
        foreach (var ((column, row), light) in centres.Where(c => (c.Key.Item1 + c.Key.Item2) % 2 == 0))
        {
            if (!centres.TryGetValue((column, row + 1), out var dark)) continue;
            pairs++;
            var (lp, dp) = (frame.Pixel(light.X, light.Y), frame.Pixel(dark.X, dark.Y));
            if (CheckerColours.Value(lp.R, lp.G, lp.B) <= CheckerColours.Value(dp.R, dp.G, dp.B))
                Note($"{frame.Name}: the light cell ({column}, {row}) at {light} is {lp}, no brighter than the dark cell below it at {dark}, {dp}");
        }

        return (tested, cells, pairs);
    }
}
