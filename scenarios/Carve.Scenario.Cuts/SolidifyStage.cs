using System.Numerics;
using System.Text.Json;
using Carve.Debug;
using Carve.Scenario.Crate;
using Carve.Scenario.Shed;
using static Carve.Scenario.Shed.Checks;
using static Carve.Scenario.Cuts.CutsChecks;
using static Carve.Scenario.Cuts.CutsLook;

namespace Carve.Scenario.Cuts;

/// <summary>
/// T-316, solidify: the mudguard strip (T-314: radius 0.46, 15 to 165 degrees in 8 quads, z -0.11 to 0.18) made a wall of
/// thickness 0.03 at offset 1 (the original shell moved out to 0.49, the copy left on 0.46: 36 vertices, 34 faces, rims 16 to
/// 33) and seen from above the front-left (a three-quarter view; the elevation keeps the quads off grazing, where the light model misses by 3), in the
/// wireframe and smooth with the lip hard, then undone and refused at thickness 0; then three copies at offsets -1, 0 and 1
/// side by side along x, seen end-on in orthographic projection, each wall's inner and outer radius read off the pixels.
/// Every pixel is worked from get_mesh's positions; the radii are the spec's. Break switches (<c>CARVE_CUTS_BREAK</c>):
/// <c>solidify-inward</c> predicts offset -1 for 1, <c>solidify-soft-lip</c> predicts the lip soft, <c>solidify-flat</c> colours the strip as T-316 did (one dark olive) and the three copies alike, so the contrast floor must fail;
/// B-37: <c>solidify-soft-frame</c> draws the smooth frame with the lip marked soft, <c>solidify-swapped</c> swaps the copy's colours after the call, as a product that miscopied them would.
/// </summary>
internal sealed class SolidifyStage : ICutsStage
{
    private const double Radius = 0.46, Thickness = 0.03, Z0 = -0.11, Z1 = 0.18;
    /// <summary>The light model is a first-order fit of the sky within 0.009 in linear light (ColourRule.SkyLight); on the inner shell, whose faces point down, it misses a dark olive by up to 4 levels in blue (measured), so those faces are held to 5.</summary>
    private const int Downward = 5;
    /// <summary>T-374: the quads alternate a light and a dark colour (one flat olive strip read 5 on the luma); the spec's wall gives each copy its original's colour and each rim its neighbour's, and get_mesh must say the same (B-37).</summary>
    private static readonly string[] Quad = ["#E8D878", "#5E8A3A"];
    private static readonly double[] Direction = [-0.8, 1.2, 1];

    /// <summary>B-37: the colours of the three copies seen end-on, at offsets -1, 0 and 1: their end faces share one normal, so only colour tells them apart.</summary>
    private static readonly string[] Copies = Break == "solidify-flat" ? ["#4B5320", "#4B5320", "#4B5320"] : ["#E8D878", "#5E8A3A", "#3D7FD9"];

    private static string QuadColour(int k) => Break == "solidify-flat" ? "#4B5320" : Quad[k % 2];

    private static double[][] Strip(double shift) => Enumerable.Range(0, 9).SelectMany(k =>
    {
        var a = (15 + 18.75 * k) * Math.PI / 180;
        var (x, y) = (Math.Round(Radius * Math.Cos(a), 4) + shift, Math.Round(Radius * Math.Sin(a), 4));
        return new[] { new[] { x, y, Z0 }, [x, y, Z1] };
    }).ToArray();

    private static readonly int[][] Faces = Enumerable.Range(0, 8).Select(k => new[] { 2 * k, 2 * k + 2, 2 * k + 3, 2 * k + 1 }).ToArray();

    /// <summary>The original shell's and the copy's radius at <paramref name="offset"/> (T-314: 1 moves the original out, -1 the copy in, 0 splits the wall).</summary>
    private static (double Original, double Copy) Radii(int offset) => offset switch
    {
        1 => (Radius + Thickness, Radius),
        0 => (Radius + Thickness / 2, Radius - Thickness / 2),
        _ => (Radius, Radius - Thickness),
    };

    private static (double Original, double Copy) Predicted(int offset) => Break == "solidify-inward" && offset == 1 ? Radii(-1) : Radii(offset);

    public async Task RunAsync(ScenarioDriver driver)
    {
        await CallJsonAsync(driver, "define_mesh", new { vertices = Strip(0), faces = Faces });
        for (var parity = 0; parity < 2; parity++) { await CallJsonAsync(driver, "set_colour", new { faces = Enumerable.Range(0, 8).Where(k => k % 2 == parity).ToArray(), colour = QuadColour(parity) }); }
        var dir = ToVector(Direction);
        var hex = Enumerable.Range(0, 8).ToDictionary(k => k, QuadColour);
        async Task ColoursAsync(string what)
        {
            var got = (await CallJsonAsync(driver, "get_mesh", new { })).GetProperty("colours").EnumerateArray()
                .SelectMany(c => c.GetProperty("faces").EnumerateArray().Select(f => (Face: f.GetInt32(), Colour: c.GetProperty("colour").GetString()!)));
            SameList($"{what}: each face's colour, the spec's against get_mesh's", hex.OrderBy(c => c.Key).Select(c => $"{c.Key} {c.Value}"), got.OrderBy(c => c.Face).Select(c => $"{c.Face} {c.Colour}"));
        }

        double Albedo(int f) => ColourRule.Linear(Convert.ToInt32(hex[f][3..5], 16));

        Solid? current = null;
        async Task<(ScenarioFrame, Camera, (string, Vector3)[])> SeeAsync(string name, bool flat = true)
        {
            var solid = current!;
            await ColoursAsync(name);
            var camera = CameraOf(solid, Direction);
            var frame = await driver.CaptureAsync(name, new { direction = Direction });
            Equal($"{name}: the caption", $"512x512, direction (-0.8, 1.2, 1), {Counts(solid)}", frame.Caption);
            var probes = Probes(solid, Direction, null, new Vector3(0, 0.3f, 0.04f), 0.5f);
            Looked(frame, camera, solid, probes, flat ? f => Shade(hex.GetValueOrDefault(f), solid.Normal(f), dir) : _ => null, [], name, within: f => solid.Normal(f).Y < -0.1f ? Downward : Exact);
            Contrast(frame, camera, solid);
            return (frame, camera, probes);
        }

        // 1. Before.
        current = await Solid.ReadAsync(driver);
        var kept = await CallTextAsync(driver, "get_mesh", new { });
        var (before, _, _) = await SeeAsync("solidify-before");

        // 2. The wall: the answer's counts, the rims, and every vertex where the spec puts it.
        var made = await CallJsonAsync(driver, "solidify", new { thickness = Thickness, offset = 1 });
        Summary("solidify", made, 36, 34, true);
        Equal("solidify: the rims", 18, made.GetProperty("rims").GetProperty("count").GetInt32());
        var real = await Solid.ReadAsync(driver);
        var (outer, inner) = Predicted(1);
        for (var v = 0; v < 36; v++)
        {
            var p = real.Vertices[v];
            var want = v < 18 ? outer : inner;
            var r = Math.Sqrt(p.X * p.X + p.Y * p.Y);
            if (Math.Abs(r - want) > 1e-3 || Math.Abs(p.Z - ((v % 2) == 0 ? Z0 : Z1)) > 1e-4)
            {
                Note($"solidify: vertex {v} is at radius {r:0.0000}, z {p.Z:0.0000}; the spec puts it at {want:0.0000}, z {((v % 2) == 0 ? Z0 : Z1)}");
            }
        }

        // The colours are the spec's: copy 8 + k has quad k's, a rim (16 to 33) that of the quad it borders.
        for (var k = 0; k < 8; k++) { hex[8 + k] = QuadColour(k); }
        for (var r = 16; r < 34; r++) { hex[r] = QuadColour(Enumerable.Range(0, 8).Single(k => real.Edges([r]).Intersect(real.Edges([k])).Any())); }
        if (Break == "solidify-swapped")
        {
            for (var parity = 0; parity < 2; parity++) { await CallJsonAsync(driver, "set_colour", new { faces = Enumerable.Range(8, 8).Where(k => k % 2 == parity).ToArray(), colour = Quad[1 - parity] }); }
        }

        // The pixels' geometry is the spec's: each vertex moved to the predicted radius.
        current = new Solid(real.Vertices.Select((p, v) =>
        {
            var r = Math.Sqrt(p.X * p.X + p.Y * p.Y);
            var want = (float)(v < 18 ? outer : inner);
            return r < 1e-6 ? p : new Vector3((float)(p.X / r * want), (float)(p.Y / r * want), p.Z);
        }).ToArray(), real.Faces);
        var (_, ac, ap) = await SeeAsync("solidify-after");
        var wire = await driver.CaptureAsync("solidify-wire", new { direction = Direction, mode = "wireframe", highlight = new { faces = Enumerable.Range(8, 26).ToArray() } });
        Wire(wire, ac, current, Direction, ap, Enumerable.Range(8, 26).ToArray(), "512x512, direction (-0.8, 1.2, 1), wireframe, highlight 26 faces, 36 vertices, 34 faces");

        // 3. Smooth: the lip, where a rim meets a shell, is hard and is a crease; the rest of a shell is not.
        var rims = Enumerable.Range(16, 18).ToArray();
        var shells = Enumerable.Range(0, 16).ToArray();
        var lip = rims.SelectMany(r => shells.SelectMany(s => real.Edges([r]).Intersect(real.Edges([s])))).Distinct().Select(e => $"{e.Lo}-{e.Hi}").Order().ToArray();
        var shaded = await CallJsonAsync(driver, "set_shading", new { shading = "smooth" });
        SameList("the hard edges are the 36 of the lip", Break == "solidify-soft-lip" ? [] : lip,
            shaded.GetProperty("hard_edges").EnumerateArray().Select(e => $"{Math.Min(e[0].GetInt32(), e[1].GetInt32())}-{Math.Max(e[0].GetInt32(), e[1].GetInt32())}").Order());
        if (Break == "solidify-soft-frame")
        {
            await CallJsonAsync(driver, "mark_edges", new { edges = lip.Select(e => e.Split('-').Select(int.Parse).ToArray()).ToArray(), hard = false });
        }

        var (smooth, sc, _) = await SeeAsync("solidify-smooth", flat: false);
        await SmoothAsync(driver, smooth, shaded, Direction);
        double Worst(IEnumerable<(int A, int B)> pairs) => pairs.SelectMany(p => StepAcross(smooth, sc, current!, Direction, p.A, p.B, Albedo(p.A), Albedo(p.B))).DefaultIfEmpty(-1).Max();
        var lipStep = Worst(rims.SelectMany(r => Enumerable.Range(0, 8).Where(s => real.Edges([r]).Intersect(real.Edges([s])).Any()).Select(s => (s, r))));
        var shellStep = Worst(Enumerable.Range(0, 7).Select(s => (s, s + 1)));
        Console.Error.WriteLine($"STEP solidify-smooth: lip {lipStep:0.000}, between shell quads {shellStep:0.000} (light ratio off 1)");
        Equal("the lip was measured", true, lipStep >= 0);
        Equal("the edges between shell quads were measured", true, shellStep >= 0);
        Equal($"the lip is a crease ({lipStep:0.000}) and a shell is not ({shellStep:0.000})", true, lipStep > 0.1 && shellStep < 0.1);

        // 4. Undo: shading, then the wall; the frame is the frame before, byte for byte. Thickness 0 is refused and changes nothing.
        if (Break == "solidify-soft-frame") { await CallJsonAsync(driver, "undo", new { }); }
        Equal("undo: the shading", "set_shading", (await CallJsonAsync(driver, "undo", new { })).GetProperty("undone").GetString());
        if (Break == "solidify-swapped") { await CallJsonAsync(driver, "undo", new { }); await CallJsonAsync(driver, "undo", new { }); }
        Equal("undo: the wall", "solidify", (await CallJsonAsync(driver, "undo", new { })).GetProperty("undone").GetString());
        var undone = await driver.CaptureAsync("solidify-undone", new { direction = Direction });
        driver.AssertBytesEqual("solidify-undone is solidify-before", before.Pixels, undone.Pixels);
        Equal("undo: the mesh is as it was", kept, await CallTextAsync(driver, "get_mesh", new { }));
        await ExpectToolErrorAsync(driver, "solidify", new { thickness = 0, offset = 1 }, "thickness");
        Equal("refused: the mesh is as it was", kept, await CallTextAsync(driver, "get_mesh", new { }));

        // 5. Three copies at offsets -1, 0 and 1, 1.2 apart along x, seen end-on: each wall's radii where the spec puts them.
        var shifts = new[] { -1.2, 0, 1.2 };
        var names = new[] { "mesh", "centre", "right" };
        for (var i = 0; i < 3; i++)
        {
            await CallJsonAsync(driver, "define_mesh", new { name = names[i], vertices = Strip(shifts[i]), faces = Faces });
            await CallJsonAsync(driver, "solidify", new { mesh = names[i], thickness = Thickness, offset = i - 1 });
            await CallJsonAsync(driver, "set_colour", new { mesh = names[i], colour = Copies[i], faces = new { where = "all" } });
        }

        var meshes = new List<Solid>();
        foreach (var n in names) { meshes.Add(await Solid.ReadAsync(driver, n)); }
        var all = meshes.SelectMany(m => m.Vertices).ToArray();
        var camera = new Camera(all.Aggregate(Vector3.Min), all.Aggregate(Vector3.Max), Vector3.UnitZ, 512, orthographic: true);
        var ends = await driver.CaptureAsync("solidify-offsets", new { direction = new[] { 0, 0, 1 }, projection = "orthographic" });
        Size(ends, 512, 512);
        Corners(ends);

        // Every pixel surely on a copy's end faces is that copy's colour, and the frame has the contrast to tell the three apart.
        var row = new Solid(all, [.. meshes.SelectMany((m, i) => m.Faces.Select(f => (f.Loop.Select(v => v + meshes.Take(i).Sum(b => b.Vertices.Length)).ToArray(), f.Holes)))]);
        var copyOf = meshes.SelectMany((m, i) => m.Faces.Select(_ => i)).ToArray();
        var endOn = new[] { 0.0, 0, 1 };
        Looked(ends, camera, row, Probes(row, endOn, null, new Vector3(0, 0.3f, (float)Z1), 1.8f), f => Shade(Copies[copyOf[f]], row.Normal(f), Vector3.UnitZ), [], "solidify-offsets");
        Contrast(ends, camera, row);
        for (var i = 0; i < 3; i++)
        {
            var (o, c) = Predicted(i - 1);
            var (top, bottom) = (camera.Project(new Vector3((float)shifts[i], (float)o, (float)Z1)), camera.Project(new Vector3((float)shifts[i], (float)c, (float)Z1)));
            var x = (int)MathF.Floor(top.X);
            var band = Enumerable.Range(0, 512).Where(y => !IsBackground(ends.Pixel(x, y))).ToArray();
            Equal($"offset {i - 1}: the column at the copy's middle holds one band", true, band.Length > 0 && band[^1] - band[0] + 1 == band.Length);
            if (band.Length == 0) { continue; }

            var (gotTop, gotBottom) = (band[0], band[^1] + 1);
            Console.Error.WriteLine($"OFFSETS offset {i - 1}: band {gotTop}..{gotBottom}, predicted {top.Y:0.0}..{bottom.Y:0.0}");
            Equal($"offset {i - 1}: the outer radius {o:0.000} at pixel row {top.Y:0.0}", true, Math.Abs(gotTop - top.Y) <= 1);
            Equal($"offset {i - 1}: the inner radius {c:0.000} at pixel row {bottom.Y:0.0}", true, Math.Abs(gotBottom - bottom.Y) <= 1);
        }

        await CallJsonAsync(driver, "delete_mesh", new { mesh = "centre" });
        await CallJsonAsync(driver, "delete_mesh", new { mesh = "right" }); // later stages start from one mesh
    }
}
