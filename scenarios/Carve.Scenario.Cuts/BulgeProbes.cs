using System.Numerics;
using System.Text.Json;
using Carve.Debug;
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

    /// <summary><c>bulge-rim-moved</c>: one rim vertex predicted moved 1 mm along the axis.</summary>
    RimMoved,
}

/// <summary>
/// The shared helpers of the bulge stages (T-358's CRT face, T-359's key top): the patch a <c>bulge</c> works on, what it
/// must and must not move, the break that predicts it wrongly, and the probes of the frames, each worked from
/// <c>get_mesh</c>'s geometry by the Cuts ray test (<see cref="Solid"/>). Nothing here is specific to a sample's size or colour.
/// </summary>
internal sealed class BulgePatch
{
    /// <summary>The breaks, by the value of <c>CARVE_CUTS_BREAK</c>.</summary>
    public static BulgeBreak Selected { get; } = Environment.GetEnvironmentVariable("CARVE_CUTS_BREAK") switch
    {
        "bulge-flat" => BulgeBreak.Flat,
        "bulge-sign" => BulgeBreak.Sign,
        "bulge-rim-moved" => BulgeBreak.RimMoved,
        _ => BulgeBreak.None,
    };

    public Solid Before { get; }

    /// <summary>The faces of the group bulged.</summary>
    public HashSet<int> Faces { get; }

    /// <summary>The vertices of those faces, and those among them on a face outside the group (the rim, which does not move).</summary>
    public HashSet<int> Inside { get; }

    public HashSet<int> Rim { get; }

    public Vector3 Axis { get; }

    public double Depth { get; }

    public BulgePatch(Solid before, IEnumerable<int> faces, Vector3 axis, double depth)
    {
        (Before, Axis, Depth) = (before, axis, depth);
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
                v[Rim.Min()] += Axis * 0.001f;
                break;
        }

        return after with { Vertices = v };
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

        var (nLattice, allowed, others) = (0, 0, 0);
        foreach (var ((lo, hi), faces) in uses)
        {
            var (a, b) = (solid.Vertices[lo], solid.Vertices[hi]);
            var (from, to) = (camera.Project(Vector3.Lerp(a, b, 0.3f)), camera.Project(Vector3.Lerp(a, b, 0.7f)));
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

    /// <summary>A camera as three functions: where a point lands, the pixel it lands in, and the ray through a pixel.</summary>
    public sealed record View(Func<Vector3, Vector2> Project, Func<Vector3, (int X, int Y)> Pixel, Func<int, int, (Vector3 Origin, Vector3 Direction)> Ray);

    /// <summary>
    /// <c>render</c>'s zoom as its docs say it: the camera stays where the unzoomed frame puts it and is turned to look at
    /// <paramref name="target"/>, the field of view narrowed by <paramref name="zoom"/> (the shed's <see cref="Camera"/> moves its eye with the target instead).
    /// </summary>
    public static View Aimed(Vector3 min, Vector3 max, Vector3 direction, Vector3 target, float zoom)
    {
        var eye = new Camera(min, max, direction, 512).Eye;
        var f = Vector3.Normalize(target - eye);
        var right = Vector3.Normalize(Vector3.Cross(f, Vector3.UnitY));
        var up = Vector3.Cross(right, f);
        var tan = MathF.Tan(0.3f) / zoom;
        Vector2 Project(Vector3 p)
        {
            var v = p - eye;
            var z = Vector3.Dot(v, f);
            return new Vector2((Vector3.Dot(v, right) / (z * tan) + 1) / 2 * 512, (1 - Vector3.Dot(v, up) / (z * tan)) / 2 * 512);
        }

        return new View(Project, p => { var v = Project(p); return ((int)MathF.Floor(v.X), (int)MathF.Floor(v.Y)); }, (x, y) =>
        {
            var (nx, ny) = ((x + 0.5f) / 512 * 2 - 1, 1 - (y + 0.5f) / 512 * 2);
            return (eye, Vector3.Normalize(f + nx * tan * right + ny * tan * up));
        });
    }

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
}
