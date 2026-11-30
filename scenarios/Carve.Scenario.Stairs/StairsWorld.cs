using System.Numerics;
using System.Text.Json;
using Carve.Debug;
using Carve.Scenario.Crate;
using Carve.Scenario.Cuts;
using Carve.Scenario.Shed;
using static Carve.Scenario.Shed.Checks;
using static Carve.Scenario.Cuts.CutsChecks;

namespace Carve.Scenario.Stairs;

/// <summary>
/// The staircase worked from its boxes, apart from the product: step i (1 to N) is the box from (i - 1) x going to i x going
/// along x, the floor to i x rise up, 0 to the width along z; the landing is a box of its own. Every pixel is predicted by a ray
/// test on those boxes (<see cref="Solid"/>) and T-82's light (<see cref="ColourRule"/>). <c>CARVE_STAIRS_BREAK</c> damages the
/// prediction (never the product): <c>steps-off-by-one</c>, <c>rise-ignored</c>, <c>landing-moved</c>, <c>wrong-setting</c>.
/// </summary>
internal static class StairsWorld
{
    public static readonly string? Break = Environment.GetEnvironmentVariable("CARVE_STAIRS_BREAK") is { Length: > 0 } b ? b : null;

    public const double Going = 0.28, Rise = 0.18, Width = 1.0;
    /// <summary>The landing's +X face stays the default grey: the colour rule reads a coloured +X face 2 or 3 too dark in a channel at three quarters, past <see cref="Checks.Exact"/> (measured for 3 colours), so none is claimed. B-8 (ColourRule predicts low-albedo faces too dark) is that fault: once it is fixed, colour this face again and add it to the coloured faces in <c>Stages</c>.</summary>
    public const int LandingGreyFace = 5;

    public const string LandingHex = "#4a7a9b";

    /// <summary>The landing: x from, x to, top, depth. Clear of the staircase at 12 steps (x to 3.36).</summary>
    public static readonly double[] LandingBox = [3.6, 4.4, 0.5, 1.0];

    /// <summary>The sample's own six faces of a box, outward.</summary>
    public static readonly int[][] BoxFaces = [[0, 3, 2, 1], [4, 5, 6, 7], [0, 1, 5, 4], [3, 7, 6, 2], [0, 4, 7, 3], [1, 2, 6, 5]];

    public static readonly double[] Side = [0, 0, 1];
    public static readonly double[] ThreeQuarter = [0.6, 0.35, 1];

    /// <summary>Frames of the 8-step views, kept for the reopened model to match byte for byte.</summary>
    public static readonly Dictionary<string, byte[]> Frames = [];

    public static string ScriptPath = "";

    public static double[][] Corners(double x0, double x1, double top, double deep) =>
        [[x0, 0, 0], [x1, 0, 0], [x1, top, 0], [x0, top, 0], [x0, 0, deep], [x1, 0, deep], [x1, top, deep], [x0, top, deep]];

    /// <summary>The staircase's meshes at <paramref name="steps"/>, and last the landing, as the product should hold them.</summary>
    public static (string Name, double[][] Vertices)[] Boxes(int steps)
    {
        if (Break == "wrong-setting" && steps == 8)
        {
            steps = 12;
        }

        var n = Break == "steps-off-by-one" ? steps + 1 : steps;
        var landing = Break == "landing-moved" ? LandingBox.Select((v, i) => i < 2 ? v + 0.3 : v).ToArray() : LandingBox;
        return
        [
            .. Enumerable.Range(1, n).Select(i => ("step" + i, Corners((i - 1) * Going, i * Going, Break == "rise-ignored" ? Rise : i * Rise, Width))),
            ("landing", Corners(landing[0], landing[1], landing[2], landing[3])),
        ];
    }

    public static Solid Expected(int steps)
    {
        var boxes = Boxes(steps);
        var vertices = boxes.SelectMany(b => b.Vertices.Select(v => new Vector3((float)v[0], (float)v[1], (float)v[2]))).ToArray();
        var faces = boxes.SelectMany((_, k) => BoxFaces.Select(f => (f.Select(v => v + (8 * k)).ToArray(), Array.Empty<int[]>()))).ToArray();
        return new Solid(vertices, faces);
    }

    /// <summary>get_mesh's vertices of one mesh.</summary>
    public static async Task<double[][]> ReadAsync(ScenarioDriver driver, string name)
    {
        var mesh = JsonDocument.Parse(await CallTextAsync(driver, "get_mesh", new { mesh = name })).RootElement;
        return [.. mesh.GetProperty("vertices").EnumerateArray().Select(v => v.GetProperty("at").EnumerateArray().Select(c => c.GetDouble()).ToArray())];
    }

    /// <summary>Every mesh of the expected model is in get_mesh at the expected vertices, and no step lies beyond it.</summary>
    public static async Task ModelIs(ScenarioDriver driver, int steps, string what)
    {
        var boxes = Boxes(steps);
        foreach (var (name, expected) in boxes)
        {
            var got = await ReadAsync(driver, name);
            Equal($"{what}: {name}'s vertices", true, got.Length == expected.Length && got.Zip(expected).All(p => p.First.Zip(p.Second).All(c => Math.Abs(c.First - c.Second) < 1e-5)));
        }

        var beyond = await driver.CallAsync("get_mesh", new { mesh = "step" + boxes.Length });
        Equal($"{what}: step{boxes.Length} does not exist", true, beyond.IsError is true);
    }

    /// <summary>The model as get_mesh gives it, for a before and after comparison: the landing and steps 1 to <paramref name="steps"/>, and that no step lies beyond.</summary>
    public static async Task<string> Snapshot(ScenarioDriver driver, int steps)
    {
        var text = new List<string>();
        foreach (var name in Enumerable.Range(1, steps).Select(i => "step" + i).Append("landing"))
        {
            text.Add(await CallTextAsync(driver, "get_mesh", new { mesh = name }));
        }

        var beyond = await driver.CallAsync("get_mesh", new { mesh = "step" + (steps + 1) });
        text.Add(beyond.IsError is true ? "no step beyond" : "A STEP BEYOND");
        return string.Join("\n", text);
    }

    private static readonly float[] Steps = [0.12f, 0.37f, 0.63f, 0.88f];

    /// <summary>A grid on each of every box's six planes, and a grid of points about the whole model.</summary>
    private static (string Name, Vector3 At)[] Probes(IEnumerable<double[][]> boxes, Vector3 min, Vector3 max)
    {
        var probes = new List<(string, Vector3)>();
        var k = 0;
        foreach (var c in boxes)
        {
            k++;
            var (lo, hi) = (new Vector3((float)c[0][0], (float)c[0][1], (float)c[0][2]), new Vector3((float)c[6][0], (float)c[6][1], (float)c[6][2]));
            Vector3 At(float x, float y, float z) => lo + ((hi - lo) * new Vector3(x, y, z));
            probes.AddRange(Grid($"box {k} back", Steps, (u, v) => At(u, v, 0)));
            probes.AddRange(Grid($"box {k} front", Steps, (u, v) => At(u, v, 1)));
            probes.AddRange(Grid($"box {k} bottom", Steps, (u, v) => At(u, 0, v)));
            probes.AddRange(Grid($"box {k} top", Steps, (u, v) => At(u, 1, v)));
            probes.AddRange(Grid($"box {k} left", Steps, (u, v) => At(0, u, v)));
            probes.AddRange(Grid($"box {k} right", Steps, (u, v) => At(1, u, v)));
        }

        var (a, b) = (min - new Vector3(0.3f), max + new Vector3(0.3f));
        probes.AddRange(Grid("about the model", [0.02f, 0.25f, 0.5f, 0.75f, 0.98f], (u, v) => new Vector3(a.X + (u * (b.X - a.X)), a.Y + (v * (b.Y - a.Y)), 0.5f)));
        return [.. probes];
    }

    private static (int R, int G, int B) Pixel(double[] linear) => Srgb(linear[0], linear[1], linear[2]);

    private static (int R, int G, int B) GreyLit(Vector3 normal, Vector3 dir) =>
        Pixel(ColourRule.Lit(ColourRule.Grey.X, ColourRule.Grey.Y, ColourRule.Grey.Z, normal, dir));

    /// <summary>
    /// Captures the model from <paramref name="direction"/> and checks every probe pixel against the ray test on the boxes and
    /// the light of the face it meets (the steps' default grey, the landing's colour).
    /// </summary>
    public static async Task<ScenarioFrame> FrameAsync(ScenarioDriver driver, string name, int steps, double[] direction)
    {
        var frame = await driver.CaptureAsync(name, new { direction });
        var (solid, boxes) = (Expected(steps), Boxes(steps));
        var (min, max) = (solid.Vertices.Aggregate(Vector3.Min), solid.Vertices.Aggregate(Vector3.Max));
        var camera = new Camera(min, max, ToVector(direction), 512);
        var dir = Vector3.Normalize(ToVector(direction));
        var landing = boxes.Length - 1;
        Look(frame, camera, solid, Probes(boxes.Select(b => b.Vertices), min, max),
            f => f / 6 == landing && f % 6 != LandingGreyFace ? Lit(LandingHex, solid.Normal(f), dir) : GreyLit(solid.Normal(f), dir),
            [], name);
        if (direction[0] == 0)
        {
            Risers(frame, camera, solid, boxes.Length - 1, dir);
        }

        return frame;
    }

    /// <summary>
    /// The side view's steps counted from the pixels: a step is there where just under its tread's front edge the pixel is the
    /// front faces' shade and just above it is not. The count must be the steps.
    /// </summary>
    private static void Risers(ScenarioFrame frame, Camera camera, Solid solid, int steps, Vector3 dir)
    {
        var front = GreyLit(Vector3.UnitZ, dir);
        bool IsFront(Vector3 at)
        {
            var (x, y) = camera.Pixel(at);
            var p = frame.Pixel(x, y);
            return Math.Abs(p.R - front.R) <= Exact && Math.Abs(p.G - front.G) <= Exact && Math.Abs(p.B - front.B) <= Exact;
        }

        var counted = 0;
        for (var i = 0; i < steps; i++)
        {
            var (x, top) = ((solid.Vertices[8 * i].X + solid.Vertices[(8 * i) + 1].X) / 2, solid.Vertices[(8 * i) + 2].Y);
            if (IsFront(new Vector3(x, top - 0.04f, 1)) && !IsFront(new Vector3(x, top + 0.04f, 1)))
            {
                counted++;
            }
        }

        Equal($"{frame.Name}: the risers counted in the pixels", steps, counted);
    }
}
