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
/// T-284, <c>wall</c>: a 4 x 2.5 x 0.3 wall with a window (0.6, 1.0, 1.0 x 1.2) and a door (2.6, 0.0, 0.9 x 2.1). Its counts, the outward
/// normal and the metre UV of every face are worked here from the tool's description alone (the face order is a public format);
/// it is seen shaded from the front, the back left and above, in the wireframe, and in the checker look from the front (front face) and the
/// back left (back face), where the checker cell each pixel shows is the one the UV of that point names. <c>check</c> says
/// nothing but the metre UVs' overlap (front and back share the metre range). Breaks: <c>wall-winding</c> predicts every
/// face wound inward, <c>wall-uv-mirror</c> predicts the back's u as x (not length - x); each must fail.
/// </summary>
internal sealed class WallStage : IShapesStage
{
    private const int Size = 512;
    private const float Length = 4, Height = 2.5f, Thickness = 0.3f;

    private static readonly object[] Openings = [new { x = 0.6, y = 1.0, width = 1.0, height = 1.2 }, new { x = 2.6, y = 0.0, width = 0.9, height = 2.1 }];

    /// <summary>The faces in the tool's order: front, back, top, the two bottom pieces, left end, right end, window (left, right, head, sill), door (left, right, head).</summary>
    private static readonly Vector3[] Outward =
    [
        Vector3.UnitZ, -Vector3.UnitZ, Vector3.UnitY, -Vector3.UnitY, -Vector3.UnitY, -Vector3.UnitX, Vector3.UnitX,
        Vector3.UnitX, -Vector3.UnitX, -Vector3.UnitY, Vector3.UnitY, Vector3.UnitX, -Vector3.UnitX, -Vector3.UnitY,
    ];

    /// <summary>The metre UV of a point on face <paramref name="f"/>: u right and v down seen from outside.</summary>
    private static Vector2 Uv(int f, Vector3 p) => f switch
    {
        0 => new(p.X, -p.Y),
        1 => new(ShapesPlan.Is("wall-uv-mirror") ? p.X : Length - p.X, -p.Y),
        2 or 10 => new(p.X, p.Z),
        3 or 4 or 9 or 13 => new(p.X, -p.Z),
        5 or 8 or 12 => new(p.Z, -p.Y),
        _ => new(-p.Z, -p.Y), // 6, 7, 11
    };

    public async Task RunAsync(ScenarioDriver driver)
    {
        await CallJsonAsync(driver, "clear", new { });
        var made = await CallJsonAsync(driver, "wall", new { name = "Wall", length = Length, height = Height, thickness = Thickness, openings = Openings });
        Summary("wall", made, 24, 14, true);
        var solid = await Solid.ReadAsync(driver);

        // Every face is wound outward: its Newell normal is the one the description names.
        var sign = ShapesPlan.Is("wall-winding") ? -1 : 1;
        for (var f = 0; f < Outward.Length; f++)
        {
            if (Vector3.Dot(solid.Normal(f), Outward[f] * sign) < 0.99f)
            {
                Note($"wall: face {f}'s normal is {solid.Normal(f)}, expected {Outward[f] * sign}");
            }
        }

        // The UVs are the metre formulas of the description, corner by corner.
        var mesh = await CallJsonAsync(driver, "get_mesh", new { mesh = "Wall" });
        var mapped = 0;
        foreach (var entry in mesh.GetProperty("uvs").EnumerateArray())
        {
            var f = entry.GetProperty("face").GetInt32();
            var uv = entry.GetProperty("uv").EnumerateArray().Select(p => new Vector2(p[0].GetSingle(), p[1].GetSingle())).ToArray();
            mapped++;
            for (var k = 0; k < solid.Faces[f].Loop.Length; k++)
            {
                var want = Uv(f, solid.Vertices[solid.Faces[f].Loop[k]]);
                if (Vector2.Distance(uv[k], want) > 1e-4f)
                {
                    Note($"wall: face {f} corner {k} has uv {uv[k]}, expected {want}");
                }
            }
        }

        Equal("wall: faces with UVs", 14, mapped);

        // check: front and back share the metre range, so every face overlaps another; nothing else is said.
        var warnings = (await CallJsonAsync(driver, "check", new { mesh = "Wall" })).GetProperty("warnings").EnumerateArray().Select(w => w.ToString()).ToArray();
        if (warnings.Length == 0 || warnings.Any(w => !w.Contains("overlap")))
        {
            Note($"wall: check should warn of UV overlap and of nothing else, got [{string.Join("; ", warnings)}]");
        }

        foreach (var (name, direction) in new[] { ("front", ShapesPlan.Front), ("back-left", ShapesPlan.BackLeft), ("top", ShapesPlan.Top) })
        {
            var frame = await driver.CaptureAsync($"wall-{name}", new { direction = Arr(direction) });
            Shaded(frame, direction, solid, [], false, $"the wall from the {name}", Probes);
        }

        var wire = await driver.CaptureAsync("wall-wireframe", new { direction = Arr(ShapesPlan.Front), mode = "wireframe" });
        Wireframe(wire, ShapesPlan.Front, solid, [], false, "the wall in the wireframe", Probes);

        // The checker look: the front face from the front, the back face from the back left.
        foreach (var (name, direction, face) in new[] { ("front", ShapesPlan.Front, 0), ("back-left", ShapesPlan.BackLeft, 1) })
        {
            var frame = await driver.CaptureAsync($"wall-checker-{name}", new { direction = Arr(direction), mode = "checker" });
            CaptionHas(frame, "checker");
            Checker(frame, ShapesPlan.CameraOf(solid, ShapesPlan.Expected(direction), Size), solid, face);
        }

        await CallJsonAsync(driver, "clear", new { });
    }

    /// <summary>A lattice of points in and round the wall; the ray test names what each shows (a face, or the background where a ray meets nothing).</summary>
    private static (string Name, Vector3 At)[] Probes(Solid solid) =>
        [.. Enumerable.Range(-1, 19).SelectMany(i => Enumerable.Range(-1, 13).SelectMany(j => new[] { -0.15f, 0, 0.15f }.Select(z => ("probe", new Vector3(i * 0.25f, j * 0.25f, z)))))];

    /// <summary>
    /// The centre of every third cell of the checker over <paramref name="face"/> (cells are an eighth of a metre in these UVs): the pixel there,
    /// where the ray test surely shows the face, is the hue of the column the UV names (white at cell (0, 0)).
    /// </summary>
    private static void Checker(ScenarioFrame frame, Camera camera, Solid solid, int face)
    {
        var z = face == 0 ? Thickness / 2 : -Thickness / 2;
        var samples = 0;
        for (var k = 0; k < 32; k += 3)
        {
            for (var m = 0; m < 20; m += 3)
            {
                var p = new Vector3((k + 0.5f) / 8, (m + 0.5f) / 8, z);
                var (x, y) = camera.Pixel(p);
                if (y < 32 || solid.Seen(camera, frame.Width, x, y) != face)
                {
                    continue;
                }

                samples++;
                var uv = Uv(face, p);
                var (column, row) = ((int)MathF.Floor(uv.X * 8) & 7, (int)MathF.Floor(uv.Y * 8) & 7);
                var px = frame.Pixel(x, y);
                var (ok, expected, nearest) = CheckerColours.Judge(px.R, px.G, px.B, true, column, row);
                if (!ok)
                {
                    Note($"{frame.Name}: face {face} at {p} (pixel {x}, {y}) should show {expected}, shows column {nearest}");
                }
            }
        }

        if (samples < 30)
        {
            Note($"{frame.Name}: only {samples} checker samples on face {face}");
        }
    }
}
