using System.Numerics;
using System.Text.Json;
using Carve.Debug;
using Carve.Scenario.Cuts;
using Carve.Scenario.Shed;
using Carve.Scenario.Uvs;
using static Carve.Scenario.Cuts.CutsChecks;
using static Carve.Scenario.Shapes.ShapesChecks;
using static Carve.Scenario.Shed.Checks;

namespace Carve.Scenario.Shapes;

/// <summary>
/// T-215, the wheel and the barrel of M-10's sketch built from a cylinder through the tools (rotate, move, delete, extrude,
/// mirror, scale with <c>symmetric</c>, unwrap), each step's counts checked, then seen, saved, reopened, and compared by
/// content with <c>samples/wheel.carve</c> and <c>samples/barrel-turned.carve</c>. Every position is worked here apart from the
/// product (radius, ring and ring order, the extrude's mitred inset), and each frame is checked with T-213's shared rules.
/// One mesh is in the model while it is seen, so each build starts with <c>clear</c>. <c>CARVE_SHAPES_BREAK</c> <c>hub</c>
/// predicts the wheel unmirrored and <c>asym</c> the barrel with ring 3 unscaled.
/// </summary>
internal sealed class SamplesStage : IShapesStage
{
    private const int Size = 512, Gutter = 2;
    private const float WheelRadius = 0.35f, BarrelRadius = 0.36f;
    private const string WheelColour = "#C05050", BarrelColour = "#50A050", Total = "80 vertices, 66 faces";

    public static readonly List<string> Log = [];

    public async Task RunAsync(ScenarioDriver driver)
    {
        await WheelAsync(driver);
        await BarrelAsync(driver);
        File.WriteAllLines(Path.Combine(driver.RunFolder, "samples-silhouettes.txt"), Log);
    }

    // ---- The wheel ----

    private static Vector3[] WheelAt()
    {
        var hub = WheelRadius - 0.22f / MathF.Cos(MathF.PI / 16);
        static Vector3 At(float x, float r, int k) => new(x, r * MathF.Cos(2 * MathF.PI * k / 16), -r * MathF.Sin(2 * MathF.PI * k / 16));
        var v = new List<Vector3>();
        for (var k = 0; k < 16; k++) v.Add(At(0.06f, WheelRadius, k));
        for (var k = 0; k < 16; k++) v.Add(At(0, WheelRadius, k));
        for (var j = 0; j < 16; j++) v.Add(At(0.10f, hub, 15 - j));
        v.AddRange(v.Take(16).Select(p => p with { X = -p.X }));
        v.AddRange(v.Skip(32).Take(16).Select(p => p with { X = -p.X }));
        return [.. v];
    }

    private static async Task WheelAsync(ScenarioDriver driver)
    {
        await CallJsonAsync(driver, "clear", new { });
        var unmirrored = ShapesPlan.Is("hub");
        Summary("wheel: primitive", await CallJsonAsync(driver, "primitive", new { kind = "cylinder", name = "Wheel", radius = 0.35, height = 0.06, segments = 16, rings = 1 }), 32, 18, true);
        Summary("wheel: rotate", await CallJsonAsync(driver, "rotate", new { mesh = "Wheel", faces = Enumerable.Range(0, 18).ToArray(), axis = "z", angle = 90, pivot = new[] { 0, 0, 0 } }), 32, 18, true);
        Summary("wheel: move", await CallJsonAsync(driver, "move", new { mesh = "Wheel", vertices = Enumerable.Range(0, 32).ToArray(), by = new[] { 0.03, 0, 0 } }), 32, 18, true);
        Summary("wheel: delete", await CallJsonAsync(driver, "delete", new { mesh = "Wheel", faces = new[] { 17 } }), 32, 17, false);
        Summary("wheel: extrude", await CallJsonAsync(driver, "extrude", new { mesh = "Wheel", faces = new[] { 16 }, distance = 0.04, inset = 0.22 }), 48, 33, false);
        Summary("wheel: mirror", await CallJsonAsync(driver, "mirror", new { mesh = "Wheel", axis = "x" }), unmirrored ? 48 : 80, unmirrored ? 33 : 66, true);
        await CallJsonAsync(driver, "unwrap", new { mesh = "Wheel" });
        Equal("wheel: check warnings", 0, (await CallJsonAsync(driver, "check", new { mesh = "Wheel" })).GetProperty("warnings").GetArrayLength());

        var solid = await ReadAsync(driver, WheelAt(), 80);
        var mirrored = Enumerable.Range(0, solid.Faces.Length).Where(f => solid.Faces[f].Loop.Any(v => v >= 48)).ToArray();
        Equal("wheel: mirrored faces", 33, mirrored.Length);
        var face = ColouredFace(solid);
        var coloured = new Dictionary<int, string> { [face] = WheelColour };
        await CallJsonAsync(driver, "set_colour", new { mesh = "Wheel", faces = new[] { face }, colour = WheelColour });

        var frames = new Dictionary<string, (ScenarioFrame Frame, object Args)>();
        foreach (var (name, direction, needsColour) in new[] { ("front", new Vector3(0, 0, 1), false), ("side", new Vector3(1, 0, 0), true), ("three-quarter", new Vector3(1, 0.5f, 1), true) })
        {
            frames[name] = await ShadedAsync(driver, $"wheel-{name}", direction, solid, coloured, needsColour);
        }

        var edges = solid.Edges(mirrored);
        var back = new Vector3(-1, 0.5f, 1);
        await WireframeAsync(driver, "wheel-wireframe", back, "Wheel", solid, edges);
        await CheckerAsync(driver, "wheel-checker", "Wheel", new Vector3(1, 0.5f, 1));
        await SheetAsync(driver, "wheel-sheet", "Wheel", solid, coloured);
        await SaveAndCompareAsync(driver, "Wheel", "wheel.carve", frames["three-quarter"]);
    }

    // ---- The barrel ----

    private static Vector3[] BarrelAt(float[] rings)
    {
        var v = new List<Vector3>();
        for (var i = 0; i < 5; i++)
        {
            for (var k = 0; k < 16; k++)
            {
                var r = BarrelRadius * rings[i];
                v.Add(new(r * MathF.Cos(2 * MathF.PI * k / 16), -0.5f + 0.25f * i, -r * MathF.Sin(2 * MathF.PI * k / 16)));
            }
        }

        return [.. v];
    }

    private static async Task BarrelAsync(ScenarioDriver driver)
    {
        await CallJsonAsync(driver, "clear", new { });
        Summary("barrel: primitive", await CallJsonAsync(driver, "primitive", new { kind = "cylinder", name = "Barrel", radius = 0.36, height = 1, segments = 16, rings = 4 }), 80, 66, true);
        Summary("barrel: scale ring 2", await CallJsonAsync(driver, "scale", new { mesh = "Barrel", vertices = Enumerable.Range(32, 16).ToArray(), by = new[] { 1.17, 1, 1.17 } }), 80, 66, true);

        var pure = new Vector3(0, 0, 1);
        var beforeSolid = await ReadAsync(driver, BarrelAt([1, 1, 1.17f, 1, 1]), 80);
        await BulgeAsync(driver, "barrel-bulge-before", pure, beforeSolid, []);

        Summary("barrel: scale ring 1, symmetric y", await CallJsonAsync(driver, "scale", new { mesh = "Barrel", vertices = Enumerable.Range(16, 16).ToArray(), by = new[] { 1.06, 1, 1.06 }, symmetric = "y" }), 80, 66, true);
        await CallJsonAsync(driver, "unwrap", new { mesh = "Barrel" });
        Equal("barrel: check warnings", 0, (await CallJsonAsync(driver, "check", new { mesh = "Barrel" })).GetProperty("warnings").GetArrayLength());

        var solid = await ReadAsync(driver, BarrelAt([1, 1.06f, 1.17f, ShapesPlan.Is("asym") ? 1 : 1.06f, 1]), 80);
        var face = ColouredFace(solid);
        var coloured = new Dictionary<int, string> { [face] = BarrelColour };
        await CallJsonAsync(driver, "set_colour", new { mesh = "Barrel", faces = new[] { face }, colour = BarrelColour });
        await BulgeAsync(driver, "barrel-bulge-after", pure, solid, coloured);

        var frames = new Dictionary<string, (ScenarioFrame Frame, object Args)>();
        foreach (var (name, direction, needsColour) in new[] { ("front", new Vector3(0, 0.3f, 1), true), ("top", new Vector3(0, 1, 0), false), ("three-quarter", new Vector3(1, 0.5f, 1), true) })
        {
            frames[name] = await ShadedAsync(driver, $"barrel-{name}", direction, solid, coloured, needsColour);
        }

        (int Lo, int Hi)[] rings = [.. new[] { 1, 3 }.SelectMany(r => Enumerable.Range(0, 16).Select(k => (16 * r + Math.Min(k, (k + 1) % 16), 16 * r + Math.Max(k, (k + 1) % 16))))];
        await WireframeAsync(driver, "barrel-wireframe", new Vector3(0.6f, 0.5f, 1), "Barrel", solid, rings);
        await CheckerAsync(driver, "barrel-checker", "Barrel", new Vector3(0, 0.3f, 1));
        await SheetAsync(driver, "barrel-sheet", "Barrel", solid, coloured);
        await SaveAndCompareAsync(driver, "Barrel", "barrel-turned.carve", frames["front"]);
    }

    // ---- Shared ----

    /// <summary>The product's faces at the positions worked here; the product's own positions must agree with them within 1e-4.</summary>
    private static async Task<Solid> ReadAsync(ScenarioDriver driver, Vector3[] predicted, int count)
    {
        var product = await Solid.ReadAsync(driver);
        Equal("vertices in get_mesh", count, product.Vertices.Length);
        for (var i = 0; i < Math.Min(predicted.Length, product.Vertices.Length); i++)
        {
            if (Vector3.Distance(product.Vertices[i], predicted[i]) > 1e-4f)
            {
                Note($"vertex {i} is {product.Vertices[i]}, expected {predicted[i]}");
            }
        }

        // The hub break: the wheel predicted unmirrored, so its mirrored half is no face.
        return ShapesPlan.Is("hub") ? new Solid(predicted, [.. product.Faces.Select(f => f.Loop.Any(v => v >= 48) ? (Array.Empty<int>(), Array.Empty<int[]>()) : f)]) : new Solid(predicted, product.Faces);
    }

    /// <summary>The live face whose normal is nearest +X+Z (the first within 0.001 of the best), so a mirrored or upside-down camera puts it in the wrong place.</summary>
    private static int ColouredFace(Solid solid)
    {
        var want = Vector3.Normalize(new Vector3(1, 0, 1));
        var live = Enumerable.Range(0, solid.Faces.Length).Where(f => !solid.IsDeleted(f)).ToArray();
        var best = live.Max(f => Vector3.Dot(Vector3.Normalize(solid.Normal(f)), want));
        return live.First(f => Vector3.Dot(Vector3.Normalize(solid.Normal(f)), want) >= best - 1e-3f);
    }

    private static (string Name, Vector3 At)[] Probes(Solid solid)
    {
        var probes = new List<(string, Vector3)>();
        for (var f = 0; f < solid.Faces.Length; f++)
        {
            if (solid.IsDeleted(f)) continue;
            var loop = solid.Faces[f].Loop;
            var centre = loop.Aggregate(Vector3.Zero, (sum, v) => sum + solid.Vertices[v]) / loop.Length;
            probes.Add(($"face {f}", centre));
            probes.Add(($"face {f}", Vector3.Lerp(solid.Vertices[loop[0]], centre, 0.6f)));
        }

        var used = solid.Faces.Where(f => f.Loop.Length > 0).SelectMany(f => f.Loop).Distinct().Select(v => solid.Vertices[v]).ToArray();
        var (lo, hi) = (used.Aggregate(Vector3.Min) - new Vector3(0.1f), used.Aggregate(Vector3.Max) + new Vector3(0.1f));
        foreach (var x in new[] { lo.X, hi.X })
        foreach (var y in new[] { lo.Y, hi.Y })
        foreach (var z in new[] { lo.Z, hi.Z })
        {
            probes.Add(("outside", new Vector3(x, y, z)));
        }

        return [.. probes];
    }

    private static Camera CameraOf(Solid solid, Vector3 direction) => ShapesPlan.CameraOf(solid, ShapesPlan.Expected(direction), Size);

    private static async Task<(ScenarioFrame, object)> ShadedAsync(ScenarioDriver driver, string name, Vector3 direction, Solid solid, Dictionary<int, string> coloured, bool needsColour)
    {
        var args = new { direction = Arr(direction) };
        var frame = await driver.CaptureAsync(name, args);
        CaptionHas(frame, Total);
        var camera = CameraOf(solid, direction);
        var probes = Probes(solid);
        Look(frame, camera, solid, probes, ColourOf(coloured, solid, camera, Shades(frame, camera, solid, probes)), [], name);
        // The coloured face stands at +X+Z: a camera turned to the far side shows none.
        if (Coloured(frame, camera, Size, solid, probes, coloured) == 0 && needsColour)
        {
            Note($"{frame.Name}: no coloured face faces the eye");
        }

        return (frame, args);
    }

    /// <summary>
    /// The barrel from the front before and after the symmetric scale, the silhouette probed on both sides at ring 1 and ring 3
    /// (y = -0.25 and 0.25) half way between the radius before (0.36) and after (0.3816), so the pair tells one from the other on each side.
    /// </summary>
    private static async Task BulgeAsync(ScenarioDriver driver, string name, Vector3 direction, Solid solid, Dictionary<int, string> coloured)
    {
        var frame = await driver.CaptureAsync(name, new { direction = Arr(direction) });
        CaptionHas(frame, Total);
        var camera = CameraOf(solid, direction);
        var probes = Probes(solid).Concat(new[] { -1f, 1 }.SelectMany(s => new[] { -0.25f, 0.25f }.Select(y => ($"silhouette x {s * 0.3708f} y {y}", new Vector3(s * 0.3708f, y, 0))))).ToArray();
        Look(frame, camera, solid, probes, ColourOf(coloured, solid, camera, Shades(frame, camera, solid, probes)), [], name);
        foreach (var y in new[] { -0.25f, 0.25f })
        {
            var row = camera.Pixel(new Vector3(0, y, 0)).Y;
            var xs = Enumerable.Range(0, Size).Where(x => !IsBackground(frame.Pixel(x, row))).ToArray();
            Log.Add($"{name}\ty {y}\trow {row}\tfirst {xs.FirstOrDefault()}\tlast {xs.LastOrDefault()}\twidth {xs.LastOrDefault() - xs.FirstOrDefault()}");
        }
    }

    private static bool NearAxis(Vector2 a, Vector2 b)
    {
        var angle = MathF.Atan2(Math.Abs(b.Y - a.Y), Math.Abs(b.X - a.X));
        var limit = MathF.Atan(5f / 24);
        return angle < limit || angle > MathF.PI / 2 - limit;
    }

    private static async Task WireframeAsync(ScenarioDriver driver, string name, Vector3 direction, string meshName, Solid solid, (int Lo, int Hi)[] highlighted)
    {
        var frame = await driver.CaptureAsync(name, new { direction = Arr(direction), mode = "wireframe", mesh = meshName, highlight = new { edges = highlighted.Select(e => new[] { e.Lo, e.Hi }).ToArray() } });
        CaptionHas(frame, Total);
        CaptionHas(frame, "wireframe");
        var camera = CameraOf(solid, direction);
        var lines = solid.Edges().Select(e => (camera.Project(solid.Vertices[e.Lo]), camera.Project(solid.Vertices[e.Hi]))).ToArray();
        Look(frame, camera, solid, Probes(solid), _ => Fill, lines, name);
        // The shared line rule (T-213): stretches of the facing edges that are long enough and not near axis-aligned on the screen, orange where highlighted, else Edge.
        var centre = solid.Vertices.Aggregate(Vector3.Zero, (s, v) => s + v) / solid.Vertices.Length;
        var set = highlighted.ToHashSet();
        int orange = 0, plain = 0, skipped = 0, litFifths = 0, edgesSkipped = 0;
        var litRings = new HashSet<int>();
        foreach (var (lo, hi) in solid.FacingEdges(camera.Eye - centre))
        {
            var (a, b) = (solid.Vertices[lo], solid.Vertices[hi]);
            var (pa, pb) = (camera.Project(a), camera.Project(b));
            if (Vector2.Distance(pa, pb) < 24 || Math.Abs(pa.X - pb.X) < 5 || Math.Abs(pa.Y - pb.Y) < 5)
            {
                continue;
            }

            var lit = set.Contains((lo, hi));
            var checkedFifths = 0;
            foreach (var (from, to) in new[] { (0.1f, 0.3f), (0.3f, 0.5f), (0.5f, 0.7f), (0.7f, 0.9f) })
            {
                var (qa, qb) = (camera.Project(Vector3.Lerp(a, b, from)), camera.Project(Vector3.Lerp(a, b, to)));
                // Within atan(5/24) (T-213's own 5 px over 24 px) of a screen axis: anti-aliasing keeps one sub-pixel offset, as on T-213's box edges.
                if (NearAxis(qa, qb))
                {
                    skipped++;
                    continue;
                }

                checkedFifths++;
                Line(frame, qa, qb, lit ? Orange : Edge, $"{(lit ? "highlighted" : "plain")} edge {lo}-{hi}, {from:0.0} to {to:0.0} along it");
            }

            if (checkedFifths == 0)
            {
                edgesSkipped++;
                if (!NearAxis(pa, pb)) Note($"{frame.Name}: edge {lo}-{hi} qualifies whole but no fifth of it was checked");
            }
            else if (lit)
            {
                litFifths += checkedFifths;
                litRings.Add(lo / 16);
            }

            if (lit) orange++; else plain++;
        }

        Log.Add($"{name}\tedges skipped {edgesSkipped}\tfifths skipped {skipped}\thighlighted fifths checked {litFifths}");
        if (litFifths == 0)
        {
            Note($"{frame.Name}: no highlighted stretch was checked");
        }

        if (name == "barrel-wireframe")
        {
            foreach (var ring in new[] { 1, 3 }.Where(r => !litRings.Contains(r)))
            {
                Note($"{frame.Name}: no checked orange stretch on ring {ring}");
            }
        }

        if (orange < 4 || plain < 4)
        {
            Note($"{frame.Name}: only {orange} highlighted and {plain} plain edges were long enough to check");
        }
    }

    /// <summary>A live mesh from get_mesh as <see cref="SceneMesh"/>: deleted slots dropped, so face ids (and the UVs' keys) count the live faces.</summary>
    private static async Task<SceneMesh> LiveAsync(ScenarioDriver driver, string name)
    {
        var raw = await CallJsonAsync(driver, "get_mesh", new { mesh = name });
        var all = raw.GetProperty("faces").EnumerateArray().ToArray();
        var live = Enumerable.Range(0, all.Length).Where(f => all[f].ValueKind != JsonValueKind.Null).ToArray();
        var vertices = raw.GetProperty("vertices").EnumerateArray().Select(v => v.ValueKind == JsonValueKind.Null ? Vector3.Zero : new Vector3(v.GetProperty("at")[0].GetSingle(), v.GetProperty("at")[1].GetSingle(), v.GetProperty("at")[2].GetSingle())).ToArray();
        var faces = live.Select(f => all[f].GetProperty("vertices").EnumerateArray().Select(x => x.GetInt32()).ToArray()).ToArray();
        var uvs = new Dictionary<int, Vector2[]>();
        foreach (var entry in raw.GetProperty("uvs").EnumerateArray())
        {
            uvs[Array.IndexOf(live, entry.GetProperty("face").GetInt32())] = entry.GetProperty("uv").EnumerateArray().Select(p => new Vector2(p[0].GetSingle(), p[1].GetSingle())).ToArray();
        }

        var seams = raw.TryGetProperty("seams", out var s) ? s.EnumerateArray().Select(p => (p[0].GetInt32(), p[1].GetInt32())).ToArray() : [];
        return new SceneMesh(name, vertices, faces, uvs, seams, raw);
    }

    private static async Task CheckerAsync(ScenarioDriver driver, string name, string meshName, Vector3 direction)
    {
        var mesh = await LiveAsync(driver, meshName);
        var scene = new Scene([mesh]);
        var cam = new Cam("front", direction, Size, UvsChecker.Fit(scene, mesh, direction, Size), (mesh.BoundsMin + mesh.BoundsMax) / 2);
        var frame = await driver.CaptureAsync(name, new { direction = Arr(direction), zoom = (double)cam.Zoom, target = Arr(cam.Target), size = Size, mode = "checker" });
        CaptionHas(frame, "checker");
        var samples = UvsChecker.Sweep(driver, frame, scene, mesh, cam, meshName);
        UvsChecker.Need(driver, frame, meshName, scene, mesh, cam, samples, 2, false);
    }

    private static async Task SheetAsync(ScenarioDriver driver, string name, string meshName, Solid solid, Dictionary<int, string> coloured)
    {
        var sheet = await driver.CaptureAsync(name, new { views = ShapesPlan.Sheet.Select(d => new { direction = Arr(d) }).ToArray(), columns = 2, size = Size });
        CaptionHas(sheet, Total);
        for (var t = 0; t < ShapesPlan.Sheet.Length; t++)
        {
            var camera = CameraOf(solid, ShapesPlan.Sheet[t]);
            var (left, top) = (t % 2 * (Size + Gutter), t / 2 * (Size + Gutter));
            var probes = Probes(solid);
            Tile(sheet, camera, Size, solid, probes, coloured, left, top, $"{meshName} sheet tile {t}");
            Coloured(sheet, camera, Size, solid, probes, coloured, left, top);
        }
    }

    /// <summary>Saves the model to the run folder, reopens it (the same frame, byte for byte), then compares its mesh by content with the sample copied beside the scenario.</summary>
    private static async Task SaveAndCompareAsync(ScenarioDriver driver, string meshName, string sample, (ScenarioFrame Frame, object Args) seen)
    {
        var work = Path.Combine(driver.RunFolder, "work");
        Directory.CreateDirectory(work);
        var saved = Path.Combine(work, sample);
        await CallTextAsync(driver, "save", new { path = saved });
        var was = await Content(driver, meshName);
        await CallJsonAsync(driver, "open", new { path = saved });
        var again = await driver.CaptureAsync($"{seen.Frame.Name}-reopened", seen.Args);
        driver.AssertBytesEqual($"{seen.Frame.Name}, after save and open", seen.Frame.Pixels, again.Pixels);
        Equal($"{meshName}: get_mesh after save and open", was, await Content(driver, meshName));
        await CallJsonAsync(driver, "open", new { path = Path.Combine(Path.GetDirectoryName(typeof(SamplesStage).Assembly.Location) ?? AppContext.BaseDirectory, sample) });
        if (was != await Content(driver, meshName))
        {
            Note($"the saved {meshName}'s vertices, faces, UVs and seams differ from samples/{sample}'s mesh");
        }
    }

    private static async Task<string> Content(ScenarioDriver driver, string meshName)
    {
        var raw = await CallJsonAsync(driver, "get_mesh", new { mesh = meshName });
        return string.Join("|", new[] { "vertices", "faces", "uvs", "seams" }.Select(k => raw.TryGetProperty(k, out var p) ? p.GetRawText() : "-"));
    }
}
