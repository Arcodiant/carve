using System.Numerics;
using Carve.Debug;
using Carve.Scenario.Crate;
using Carve.Scenario.Shed;
using static Carve.Scenario.Shed.Checks;
using static Carve.Scenario.Cuts.CutsChecks;
using Rgb = (int R, int G, int B);

namespace Carve.Scenario.Cuts;

/// <summary>
/// T-393: the bulged piece cut through x = 0 (<c>plane_cut</c> keeping below, capped) and seen edge-on from +x,
/// orthographic at 1024, so the cap's outline is the curve itself beside a straight edge: the CRT face's cap is thicker
/// in the middle than at the rim, the key top's cap dips in the middle under the straight far rim. Every pixel looked at is
/// worked from the predicted (uncut) solid, not from the product's cut: a ray along -x meets the cap where the first
/// surface it crosses at x &lt;= 0 faces away from it (the ray is then inside the solid at x = 0), and otherwise that
/// surface or nothing. The cap has no colour of its own (the product's default grey, <see cref="ColourRule.Grey"/>).
/// </summary>
internal static class Section
{
    public const int Pixels = 1024;

    /// <summary>What a ray meets: the cap, a face of the solid (its id), or nothing.</summary>
    public const int Cap = -3, Nothing = -1;

    public static readonly double[] View = [1, 0, 0];

    /// <summary>The frame's camera, framed on the cut piece's bounds as <c>render</c> frames the mesh it draws.</summary>
    public static Camera Camera(Vector3 min, Vector3 max) => new(min, max, ToVector(View), Pixels, orthographic: true);

    /// <summary>
    /// Cuts the current mesh through x = 0 keeping below (capped), takes the frame, and undoes the cut. The camera is framed
    /// on <paramref name="min"/> and <paramref name="max"/> (the whole piece's bounds) with x cut at 0, as render frames the cut piece.
    /// </summary>
    public static async Task<(ScenarioFrame Frame, Camera Camera, string Counts)> CaptureAsync(ScenarioDriver driver, string name, Vector3 min, Vector3 max)
    {
        var cut = await CallJsonAsync(driver, "plane_cut", new { point = new[] { 0, 0, 0 }, normal = new[] { 1, 0, 0 }, keep = "below" });
        if (cut.GetProperty("warnings").GetArrayLength() != 0) Note($"{name}: plane_cut warned: {cut.GetProperty("warnings")}");
        Equal($"{name}: the cut piece is closed (capped)", true, cut.GetProperty("closed").GetBoolean());
        var counts = $"{cut.GetProperty("vertices").GetInt32()} vertices, {cut.GetProperty("faces").GetInt32()} faces";
        var frame = await driver.CaptureAsync(name, new { direction = View, projection = "orthographic", size = Pixels });
        await CallJsonAsync(driver, "undo", new { });
        return (frame, Camera(min, max with { X = 0 }), counts);
    }

    /// <summary>The cap's pixel: the default grey, flat, facing +x, under the light of a view from +x.</summary>
    public static Rgb CapColour()
    {
        var lit = ColourRule.Lit(ColourRule.Grey.X, ColourRule.Grey.Y, ColourRule.Grey.Z, Vector3.UnitX, ToVector(View));
        return Srgb(lit[0], lit[1], lit[2]);
    }

    /// <summary>What the ray through pixel (<paramref name="x"/>, <paramref name="y"/>) meets in <paramref name="solid"/> cut at x = 0.</summary>
    public static int Cast(Solid solid, Camera camera, int x, int y)
    {
        var (o, d) = camera.Ray(x, y);
        var (best, nearest, inside) = (Nothing, float.MaxValue, false);
        for (var f = 0; f < solid.Faces.Length; f++)
        {
            if (solid.IsDeleted(f)) continue;
            var n = solid.Normal(f);
            var facing = Vector3.Dot(n, d);
            if (Math.Abs(facing) < 1e-9f) continue;
            var t = Vector3.Dot(solid.Vertices[solid.Faces[f].Loop[0]] - o, n) / facing;
            var p = o + t * d;
            // A hit within 1 micron of the cut is on its line (a lattice edge at x = 0), not past it.
            if (t <= 0 || t >= nearest || p.X > -1e-6f) continue;
            if (solid.Inside(solid.Faces[f].Loop, p, n) && !solid.Faces[f].Holes.Any(h => solid.Inside(h, p, n)))
            {
                (best, nearest, inside) = (f, t, facing > 0);
            }
        }

        return inside ? Cap : best;
    }

    /// <summary>As <see cref="Cast"/>, or -2 unless the pixel's eight neighbours meet the same (as <see cref="Solid.SeenNarrow"/>).</summary>
    public static int Sure(Solid solid, Camera camera, int x, int y)
    {
        var first = Cast(solid, camera, x, y);
        foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (-1, -1), (1, -1), (-1, 1) })
        {
            if (Cast(solid, camera, x + dx, y + dy) != first) return -2;
        }

        return first;
    }

    /// <summary>A line of pixels scanned across the curve: along a row (<paramref name="across"/> the row's y) or down a column.</summary>
    public sealed record Scan(string Name, bool Rows, int Line)
    {
        public (int X, int Y) At(int s) => Rows ? (s, Line) : (Line, s);
    }

    /// <summary>
    /// The cap's first pixel along each scan, predicted from <paramref name="solid"/>: where the scan, from the frame's
    /// edge, first meets the cap.
    /// A lone pixel does not count: a ray that meets the far slope exactly on an edge between two triangles can pass
    /// through both (the even-odd rule, worked in floats, puts the point outside each), reach the far side from within and
    /// read as the cap; so the cap starts where three pixels running read it.
    /// Each pixel is cast once and the run counted as the scan goes (T-393's time: the same pixel, three casts fewer).
    /// </summary>
    public static int[] Predicted(Solid solid, Camera camera, Scan[] scans) => scans.Select(scan =>
    {
        var run = 0;
        for (var r = 4; r <= Pixels - 4; r++)
        {
            run = Cast(solid, camera, scan.At(r).X, scan.At(r).Y) == Cap ? run + 1 : 0;
            if (run == 3) return r - 2;
        }

        return -1;
    }).ToArray();

    /// <summary>The cap's first pixel along each scan in the frame: the first pixel nearer the cap's colour than the pixel's luma is to <paramref name="beyond"/>'s.</summary>
    public static int[] Found(ScenarioFrame frame, Scan[] scans, Rgb beyond)
    {
        var (cap, other) = (Luma(CapColour()), Luma(beyond));
        return scans.Select(scan => Enumerable.Range(4, Pixels - 8).FirstOrDefault(s =>
        {
            var (x, y) = scan.At(s);
            var p = frame.Pixel(x, y);
            var l = Luma((p.R, p.G, p.B));
            return Math.Abs(l - cap) < Math.Abs(l - other);
        }, -1)).ToArray();
    }

    public static double Luma(Rgb c) => (0.2126 * c.R) + (0.7152 * c.G) + (0.0722 * c.B);

    /// <summary>
    /// The section frame held to <paramref name="solid"/>: along each scan the cap starts at the predicted pixel within 1
    /// (the edge pixel is part covered), and the sure pixels from 12 before it to 12 after it are their colour: the cap's,
    /// the background's, or <paramref name="faceColour"/>'s for a face of the solid beyond the cut. Returns the pixels held.
    /// </summary>
    public static int Check(ScenarioFrame frame, Camera camera, Solid solid, Scan[] scans, Rgb beyond, Func<int, Vector3, Rgb?> faceColour, string what)
    {
        Size(frame, Pixels, Pixels);
        var (want, got) = (Predicted(solid, camera, scans), Found(frame, scans, beyond));
        var held = 0;
        for (var i = 0; i < scans.Length; i++)
        {
            if (want[i] < 0 || got[i] < 0 || Math.Abs(want[i] - got[i]) > 1)
            {
                Note($"{frame.Name}: {what}: along {scans[i].Name} the cap starts at pixel {got[i]}, the geometry puts it at {want[i]}");
                continue;
            }

            for (var s = want[i] - 12; s <= want[i] + 12; s++)
            {
                var (x, y) = scans[i].At(s);
                var seen = Sure(solid, camera, x, y);
                if (seen == -2) continue;
                held++;
                if (seen == Nothing)
                {
                    Background(frame, (x, y), $"{what}: along {scans[i].Name}, pixel {s}, which a ray meets nowhere");
                }
                else if (seen == Cap)
                {
                    Colour(frame, (x, y), CapColour(), Exact, $"{what}: along {scans[i].Name}, pixel {s}, the cap");
                }
                else
                {
                    var (o, d) = camera.Ray(x, y);
                    var n = solid.Normal(seen);
                    var hit = o + d * (Vector3.Dot(solid.Vertices[solid.Faces[seen].Loop[0]] - o, n) / Vector3.Dot(n, d));
                    if (faceColour(seen, hit) is { } colour) Colour(frame, (x, y), colour, Exact, $"{what}: along {scans[i].Name}, pixel {s}, face {seen}");
                }
            }
        }

        if (held < 10 * scans.Length) Note($"{frame.Name}: {what}: only {held} pixels by the cap's edge were sure");
        return held;
    }

    /// <summary>
    /// The legibility of the curve in numbers: how many pixels the cap's edge moves along the scans (the curve against a
    /// straight edge: the predicted edge's spread across them), and the luma step from what lies beyond the edge to the
    /// cap. The curve must move at least 8 pixels (the floor T-358 and T-359 gave the flat controls) and the step must be at
    /// least <see cref="CutsChecks.ContrastFloor"/>.
    /// </summary>
    public static (int Curve, double Step) Legible(ScenarioFrame frame, Camera camera, Solid solid, Scan[] scans, Rgb beyond)
    {
        var edge = Predicted(solid, camera, scans).Where(s => s >= 0).ToArray();
        var curve = edge.Length == 0 ? 0 : edge.Max() - edge.Min();
        var step = Math.Abs(Luma(CapColour()) - Luma(beyond));
        Console.Error.WriteLine($"SECTION {frame.Name}: the cap's edge moves {curve} px along the curve (floor 8), cap against beyond {step:F0} luma (floor {ContrastFloor})");
        if (curve < 8) Note($"{frame.Name}: the cap's edge moves only {curve} pixels along the curve: the section does not show it");
        if (step < ContrastFloor) Note($"{frame.Name}: the cap stands only {step:F0} luma from what lies beyond it, under {ContrastFloor}");
        return (curve, step);
    }
}
