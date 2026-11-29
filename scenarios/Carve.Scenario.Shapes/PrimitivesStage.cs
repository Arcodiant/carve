using System.Numerics;
using Carve.Debug;
using Carve.Scenario.Crate;
using Carve.Scenario.Cuts;
using Carve.Scenario.Shed;
using Carve.Scenario.Uvs;
using static Carve.Scenario.Cuts.CutsChecks;
using static Carve.Scenario.Shapes.ShapesChecks;
using static Carve.Scenario.Shed.Checks;

namespace Carve.Scenario.Shapes;

/// <summary>
/// T-213, the four primitives of T-209 built through <c>primitive</c> in a row along +X and seen: shaded from the front, from
/// the back left and from above, as a six-view sheet, in the wireframe with labels on the cylinder, in the checker look zoomed
/// on the cylinder and on the sphere, and in the <c>uvs</c> look of the cylinder and the box. Each kind has one face coloured
/// toward +X+Z. Every pixel asked about is worked from get_mesh's geometry (the ray test, <see cref="ColourRule"/>, the
/// checker and layout rules), and the counts, ids and islands from <see cref="ShapesPlan"/>.
/// </summary>
internal sealed class PrimitivesStage : IShapesStage
{
    private const int Size = 512, Gutter = 2;

    public async Task RunAsync(ScenarioDriver driver)
    {
        // 1. The four kinds: the report, get_mesh, the id order, the islands, check clean, one face coloured each.
        foreach (var k in ShapesPlan.Kinds)
        {
            var made = await CallJsonAsync(driver, "primitive", k.Args);
            Summary($"primitive {k.Name}", made, k.Vertices, k.Faces, true);
        }

        var scene = await Scene.ReadAsync(driver, [.. ShapesPlan.Kinds.Select(k => k.Name)]);
        var coloured = new Dictionary<int, string>();
        var (solid, offsets) = ShapesPlan.Union([.. scene.Meshes.Select(m => (m.Vertices, m.Faces))]);
        for (var i = 0; i < ShapesPlan.Kinds.Length; i++)
        {
            var (k, mesh) = (ShapesPlan.Kinds[i], scene.Meshes[i]);
            Equal($"{k.Name}: vertices in get_mesh", k.Vertices, mesh.Vertices.Length);
            Equal($"{k.Name}: faces in get_mesh", k.Faces, mesh.Faces.Length);
            Equal($"{k.Name}: islands", k.Islands, ShapesPlan.Islands(mesh.Faces, mesh.Seams));
            foreach (var (id, at) in ShapesPlan.Spots(k))
            {
                if (Vector3.Distance(mesh.Vertices[id], at) > 1e-4f)
                {
                    Note($"{k.Name}: vertex {id} is {mesh.Vertices[id]}, expected {at}");
                }
            }

            var check = await CallJsonAsync(driver, "check", new { mesh = k.Name });
            Equal($"{k.Name}: check warnings", 0, check.GetProperty("warnings").GetArrayLength());
            var face = ShapesPlan.ColouredFace(mesh.Vertices, mesh.Faces);
            await CallJsonAsync(driver, "set_colour", new { faces = new[] { face }, colour = k.Hex, mesh = k.Name });
            coloured[offsets[i] + ShapesPlan.Predicted(face)] = k.Hex;
        }

        var total = $"{scene.Meshes.Sum(m => m.Vertices.Length)} vertices, {scene.Meshes.Sum(m => m.Faces.Length)} faces";

        // 2. Shaded from the front, the back left and above.
        foreach (var (name, direction) in new[] { ("front", ShapesPlan.Front), ("back-left", ShapesPlan.BackLeft), ("top", ShapesPlan.Top) })
        {
            var frame = await driver.CaptureAsync($"primitives-{name}", new { direction = Arr(direction) });
            CaptionHas(frame, total);
            var camera = ShapesPlan.CameraOf(solid, ShapesPlan.Expected(direction), Size);
            var probes = ShapesPlan.Probes(solid);
            Look(frame, camera, solid, probes, ColourOf(coloured, solid, camera, Shades(frame, camera, solid, probes)), [], $"the four shapes from the {name}");
            // The coloured faces stand at +X+Z, so the front frame shows some; a camera turned to the far side shows none.
            if (Coloured(frame, camera, Size, solid, probes, coloured) == 0 && name == "front")
            {
                Note($"{frame.Name}: no coloured face faces the eye");
            }
        }

        // 3. The six-view sheet: tiles of 512 in two columns, each tile its own camera.
        var sheet = await driver.CaptureAsync("primitives-sheet", new { views = ShapesPlan.Sheet.Select(d => new { direction = Arr(d) }).ToArray(), columns = 2, size = Size });
        CaptionHas(sheet, total);
        for (var t = 0; t < ShapesPlan.Sheet.Length; t++)
        {
            var camera = ShapesPlan.CameraOf(solid, ShapesPlan.Expected(ShapesPlan.Sheet[t]), Size);
            var (left, top) = (t % 2 * (Size + Gutter), t / 2 * (Size + Gutter));
            var probes = ShapesPlan.Probes(solid);
            Tile(sheet, camera, Size, solid, probes, coloured, left, top, $"sheet tile {t}");
            Coloured(sheet, camera, Size, solid, probes, coloured, left, top);
        }

        await WireframeAsync(driver, solid, offsets, total);

        // 4. The checker look, zoomed on the cylinder and on the sphere.
        foreach (var name in new[] { "Cylinder", "Sphere" })
        {
            var mesh = scene[name];
            var cam = new Cam("front", ShapesPlan.Expected(ShapesPlan.Front), Size, UvsChecker.Fit(scene, mesh, ShapesPlan.Expected(ShapesPlan.Front), Size), (mesh.BoundsMin + mesh.BoundsMax) / 2);
            var frame = await driver.CaptureAsync($"primitives-checker-{name.ToLowerInvariant()}", new { direction = Arr(ShapesPlan.Front), zoom = (double)cam.Zoom, target = Arr(cam.Target), size = Size, mode = "checker" });
            CaptionHas(frame, "checker");
            var samples = UvsChecker.Sweep(driver, frame, scene, mesh, cam, name);
            UvsChecker.Need(driver, frame, name, scene, mesh, cam, samples, 2, false);
        }

        // 5. The layout look of the cylinder and the box.
        foreach (var name in new[] { "Cylinder", "Box" })
        {
            var mesh = scene[name];
            var turn = name == "Cylinder" && ShapesPlan.Is("uv");
            var layout = mesh.Uvs.ToDictionary(e => e.Key, e => (IReadOnlyList<Vector2>)(turn ? e.Value.Select(t => new Vector2(-t.Y, t.X)).ToArray() : e.Value));
            var frame = await driver.CaptureAsync($"primitives-uvs-{name.ToLowerInvariant()}", new { mode = "uvs", mesh = name });
            CaptionHas(frame, $"uvs {name}");
            var pixels = UvLayoutPixels.Of(layout.Values, Size);
            CrateUvLayout.Sweep(driver, frame, pixels, layout, null, false);
            CrateUvLayout.Origin(driver, frame, pixels, layout);
        }
    }

    /// <summary>The wireframe from the front, face labels on the cylinder: the labels where the cylinder's faces turned to the eye are, and the fill between every edge.</summary>
    private static async Task WireframeAsync(ScenarioDriver driver, Solid solid, int[] offsets, string total)
    {
        var frame = await driver.CaptureAsync("primitives-wireframe", new { direction = Arr(ShapesPlan.Front), mode = "wireframe", labels = "faces", mesh = "Cylinder" });
        CaptionHas(frame, total);
        CaptionHas(frame, "wireframe");
        var camera = ShapesPlan.CameraOf(solid, ShapesPlan.Expected(ShapesPlan.Front), Size);
        Vector3 Centre(int f) => solid.Faces[f].Loop.Aggregate(Vector3.Zero, (sum, v) => sum + solid.Vertices[v]) / solid.Faces[f].Loop.Length;
        var cylinder = Enumerable.Range(offsets[1], offsets[2] - offsets[1]).Where(f => Vector3.Dot(solid.Normal(f), Vector3.Normalize(camera.Eye - Centre(f))) > 0.25f).ToArray();
        var labels = cylinder.Select(f => camera.Project(Centre(f))).ToArray();
        var probes = ShapesPlan.Probes(solid).Where(p => labels.All(l => Vector2.Distance(l, (Vector2)camera.Project(p.At)) > 24)).ToArray();
        var lines = solid.Edges().Select(e => (camera.Project(solid.Vertices[e.Lo]), camera.Project(solid.Vertices[e.Hi]))).ToArray();
        Look(frame, camera, solid, probes, _ => Fill, lines, "the four shapes in the wireframe");
        // The shared line rule (Shed's Line: the closest pixel of the stretch within 10/255 of Edge), on stretches of the
        // facing edges that are long enough, clear of the cylinder's labels and not near axis-aligned on the screen (a stretch is a fifth of the edge, so under 5 px across leaves under 1 px of shift): a line is about
        // two pixels wide, so one that keeps one sub-pixel offset along its length peaks at 182 to 237 and never meets Edge.
        foreach (var (lo, hi) in solid.FacingEdges(camera.Eye - (solid.Vertices.Aggregate(Vector3.Zero, (s, v) => s + v) / solid.Vertices.Length)))
        {
            var (a, b) = (solid.Vertices[lo], solid.Vertices[hi]);
            var (pa, pb) = (camera.Project(a), camera.Project(b));
            if (Vector2.Distance(pa, pb) < 24 || Math.Abs(pa.X - pb.X) < 5 || Math.Abs(pa.Y - pb.Y) < 5 || labels.Any(l => Vector2.Distance(l, (pa + pb) / 2) < 24))
            {
                continue;
            }

            foreach (var (from, to) in new[] { (0.1f, 0.3f), (0.3f, 0.5f), (0.5f, 0.7f), (0.7f, 0.9f) })
            {
                Line(frame, camera.Project(Vector3.Lerp(a, b, from)), camera.Project(Vector3.Lerp(a, b, to)), Edge, $"edge {lo}-{hi}, {from:0.0} to {to:0.0} along it");
            }
        }
        foreach (var f in cylinder)
        {
            if (!WhiteIn(frame, IdBox(camera.Project(Centre(f)), f - offsets[1], true)))
            {
                Note($"{frame.Name}: the label of cylinder face {f - offsets[1]} is not at its centre {camera.Project(Centre(f))}");
            }
        }
    }
}
