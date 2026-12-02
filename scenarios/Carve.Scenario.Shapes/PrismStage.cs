using System.Numerics;
using System.Text.Json;
using Carve.Debug;
using Carve.Scenario.Crate;
using Carve.Scenario.Cuts;
using Carve.Scenario.Shed;
using static Carve.Scenario.Cuts.CutsChecks;
using static Carve.Scenario.Shapes.ShapesChecks;
using static Carve.Scenario.Shapes.TurnMirrorChecks;
using static Carve.Scenario.Shed.Checks;

namespace Carve.Scenario.Shapes;

/// <summary>
/// T-285, <c>prism</c>: an L-shaped outline with two holes of different sizes, depth 0.4, and a 0.8 x 1.0 x 0.4 box made with <c>inward</c>.
/// Counts, the outward (or, inward, the inward) normal and the metre UV of every face are worked here from the tool's description alone;
/// the L is seen shaded from the front, the back left and above, in the wireframe, and in the checker look (the z = depth cap from the
/// front, the z = 0 cap from the back left), where the checker cell each pixel shows is the one the UV of that point names. The box is seen
/// shaded from the front and the back left, where its near faces are culled so each view shows its inside walls; <c>check</c> reports no
/// problem on it. Breaks: <c>prism-cap-mirror</c> predicts the z = 0 cap's u as x (not -x), <c>prism-inward-unflagged</c> makes the box
/// without the interior flag, so <c>check</c> must report inside-out; each must fail.
/// </summary>
internal sealed class PrismStage : IShapesStage
{
    private const int Size = 512;
    private const float Depth = 0.4f;

    private static readonly float[][] Outline = [[0, 0], [2, 0], [2, 1], [1, 1], [1, 2], [0, 2]];
    private static readonly float[][][] Holes = [[[0.2f, 0.2f], [0.2f, 0.6f], [0.6f, 0.6f], [0.6f, 0.2f]], [[1.2f, 0.2f], [1.2f, 0.5f], [1.8f, 0.5f], [1.8f, 0.2f]]];
    private static readonly float[][] Box = [[0, 0], [0.8f, 0], [0.8f, 1], [0, 1]];

    /// <summary>The loops as the description's order has them: the outline counter-clockwise, each hole clockwise.</summary>
    private static readonly float[][][] Loops = [Outline, .. Holes];

    private static Vector2 P(float[] p) => new(p[0], p[1]);

    /// <summary>The expected (outward) normal and metre UV rule of face <c>f</c>: 0 the z = depth cap, 1 the z = 0 cap, then one side per loop edge.</summary>
    private static (Vector3 Normal, Func<Vector3, Vector2> Uv) Expect(float[][][] loops, int f, bool inward)
    {
        var flip = inward ? -1 : 1;
        if (f == 0) return (Vector3.UnitZ * flip, p => new(flip * p.X, -p.Y));
        if (f == 1) return (-Vector3.UnitZ * flip, p => new((ShapesPlan.Is("prism-cap-mirror") ? 1 : -1) * flip * p.X, -p.Y));
        var edge = f - 2;
        var loop = 0;
        while (edge >= loops[loop].Length) { edge -= loops[loop].Length; loop++; }
        var l = loops[loop];
        var (a, b) = (P(l[edge]), P(l[(edge + 1) % l.Length]));
        var d = Vector2.Normalize(b - a);
        var along = Enumerable.Range(0, edge).Sum(i => Vector2.Distance(P(l[i]), P(l[i + 1])));
        var whole = Enumerable.Range(0, l.Length).Sum(i => Vector2.Distance(P(l[i]), P(l[(i + 1) % l.Length])));
        // Outward is to the right of a counter-clockwise edge, and (holes being clockwise) into the hole.
        return (new Vector3(d.Y, -d.X, 0) * flip, p =>
        {
            var u = along + Vector2.Distance(new(p.X, p.Y), a);
            return new(inward ? whole - u : u, -p.Z);
        });
    }

    public async Task RunAsync(ScenarioDriver driver)
    {
        await CallJsonAsync(driver, "clear", new { });
        var made = await CallJsonAsync(driver, "prism", new { name = "Beam", outline = Outline, holes = Holes, depth = Depth });
        Summary("prism", made, 2 * (6 + 4 + 4), 2 + 6 + 4 + 4, true);
        var solid = await Solid.ReadAsync(driver);
        await VerifyAsync(driver, "Beam", solid, Loops, false);
        var warnings = (await CallJsonAsync(driver, "check", new { mesh = "Beam" })).GetProperty("warnings").EnumerateArray().Select(w => w.ToString()).ToArray();
        if (warnings.Any(w => !w.Contains("overlap")))
        {
            Note($"prism: check should warn of nothing but UV overlap, got [{string.Join("; ", warnings)}]");
        }

        foreach (var (name, direction) in new[] { ("front", ShapesPlan.Front), ("back-left", ShapesPlan.BackLeft), ("top", ShapesPlan.Top) })
        {
            var frame = await driver.CaptureAsync($"prism-{name}", new { direction = Arr(direction) });
            Shaded(frame, direction, solid, [], false, $"the prism from the {name}", s => Lattice(2.25f, 2.25f));
        }

        var head = Vector3.UnitZ; // head-on, so no facing wall of a hole is partly hidden by the cap in front of it
        var wire = await driver.CaptureAsync("prism-wireframe", new { direction = Arr(head), mode = "wireframe" });
        Wireframe(wire, head, solid, [], false, "the prism in the wireframe", s => Lattice(2.25f, 2.25f));

        foreach (var (name, direction, face) in new[] { ("front", ShapesPlan.Front, 0), ("back-left", ShapesPlan.BackLeft, 1) })
        {
            var frame = await driver.CaptureAsync($"prism-checker-{name}", new { direction = Arr(direction), mode = "checker" });
            CaptionHas(frame, "checker");
            Checker(frame, ShapesPlan.CameraOf(solid, ShapesPlan.Expected(direction), Size), solid, face);
        }

        // The inward box, marked interior (or, under the break, not): its near faces are culled.
        await CallJsonAsync(driver, "clear", new { });
        await CallJsonAsync(driver, "prism", new { name = "Alcove", outline = Box, depth = Depth, inward = true });
        if (ShapesPlan.Is("prism-inward-unflagged"))
        {
            var built = await Solid.ReadAsync(driver);
            await CallJsonAsync(driver, "define_mesh", new { name = "Alcove", vertices = built.Vertices.Select(v => new[] { v.X, v.Y, v.Z }).ToArray(), faces = built.Faces.Select(f => f.Loop).ToArray() });
        }

        var inside = await Solid.ReadAsync(driver);
        if (!ShapesPlan.Is("prism-inward-unflagged")) // the redefined mesh has no UVs; the break is about the flag alone
        {
            await VerifyAsync(driver, "Alcove", inside, [Box], true);
        }

        var check = await CallJsonAsync(driver, "check", new { mesh = "Alcove" });
        if (check.GetProperty("problems").GetArrayLength() != 0)
        {
            Note($"prism: check should answer no problems on the inward box, got {check.GetProperty("problems")}");
        }

        foreach (var (name, direction) in new[] { ("front", ShapesPlan.Front), ("back-left", ShapesPlan.BackLeft) })
        {
            var frame = await driver.CaptureAsync($"prism-inward-{name}", new { direction = Arr(direction) });
            Shaded(frame, direction, inside, [], false, $"the inward box from the {name}", s => Lattice(1f, 1.2f));
        }

        await CallJsonAsync(driver, "clear", new { });
    }

    /// <summary>Every face is wound as the description says and each corner's UV is the description's metre formula.</summary>
    private static async Task VerifyAsync(ScenarioDriver driver, string name, Solid solid, float[][][] loops, bool inward)
    {
        var faces = 2 + loops.Sum(l => l.Length);
        Equal($"prism {name}: faces", faces, solid.Faces.Length);
        for (var f = 0; f < faces; f++)
        {
            var (normal, _) = Expect(loops, f, inward);
            if (Vector3.Dot(solid.Normal(f), normal) < 0.99f)
            {
                Note($"prism {name}: face {f}'s normal is {solid.Normal(f)}, expected {normal}");
            }
        }

        var mesh = await CallJsonAsync(driver, "get_mesh", new { mesh = name });
        var mapped = 0;
        foreach (var entry in mesh.GetProperty("uvs").EnumerateArray())
        {
            var f = entry.GetProperty("face").GetInt32();
            var uv = entry.GetProperty("uv").EnumerateArray().Select(p => new Vector2(p[0].GetSingle(), p[1].GetSingle())).ToArray();
            var corners = solid.Faces[f].Loop.Concat(solid.Faces[f].Holes.SelectMany(h => h)).ToArray();
            mapped++;
            Equal($"prism {name}: face {f} corners with UVs", corners.Length, uv.Length);
            for (var k = 0; k < Math.Min(corners.Length, uv.Length); k++)
            {
                var want = Expect(loops, f, inward).Uv(solid.Vertices[corners[k]]);
                if (Vector2.Distance(uv[k], want) > 1e-4f)
                {
                    Note($"prism {name}: face {f} corner {k} has uv {uv[k]}, expected {want}");
                }
            }
        }

        Equal($"prism {name}: faces with UVs", faces, mapped);
    }

    /// <summary>A lattice of points in and round the prism; the ray test names what each shows (a face, or the background where a ray meets nothing).</summary>
    private static (string Name, Vector3 At)[] Lattice(float width, float height) =>
        [.. Enumerable.Range(-1, (int)(width / 0.25f) + 3).SelectMany(i => Enumerable.Range(-1, (int)(height / 0.25f) + 3).SelectMany(j => new[] { -0.1f, 0.2f, 0.5f }.Select(z => ("probe", new Vector3(i * 0.25f, j * 0.25f, z)))))];

    /// <summary>
    /// The centre of every other cell of the checker over <paramref name="face"/> (cells are an eighth of a metre in these UVs): the pixel there,
    /// where the ray test surely shows the face, is the hue of the column the UV names (white at cell (0, 0)).
    /// </summary>
    private static void Checker(ScenarioFrame frame, Camera camera, Solid solid, int face)
    {
        var z = face == 0 ? Depth : 0;
        var uvOf = Expect(Loops, face, false).Uv;
        var samples = 0;
        for (var k = 0; k < 16; k += 2)
        {
            for (var m = 0; m < 16; m += 2)
            {
                var p = new Vector3((k + 0.5f) / 8, (m + 0.5f) / 8, z);
                var (x, y) = camera.Pixel(p);
                if (y < 32 || solid.Seen(camera, frame.Width, x, y) != face)
                {
                    continue;
                }

                samples++;
                var uv = uvOf(p);
                var (column, row) = ((int)MathF.Floor(uv.X * 8) & 7, (int)MathF.Floor(uv.Y * 8) & 7);
                var px = frame.Pixel(x, y);
                var (ok, expected, nearest) = CheckerColours.Judge(px.R, px.G, px.B, true, column, row);
                if (!ok)
                {
                    Note($"{frame.Name}: face {face} at {p} (pixel {x}, {y}) should show {expected}, shows column {nearest}");
                }
            }
        }

        if (samples < 20)
        {
            Note($"{frame.Name}: only {samples} checker samples on face {face}");
        }
    }
}
