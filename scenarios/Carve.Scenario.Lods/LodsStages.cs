using System.Numerics;
using System.Text.Json;
using System.Text.RegularExpressions;
using Carve.Debug;
using Carve.Rover;
using Carve.Scenario.Parts;
using Carve.Scenario.Shed;
using static Carve.Rover.RoverLodsSpec;
using static Carve.Scenario.Shed.Checks;

namespace Carve.Scenario.Lods;

/// <summary>The scenario's stages (T-331), each judged against <see cref="LodsWorld"/>, the geometry placed and cut apart from the product.</summary>
internal static partial class LodsStages
{
    private const int Size = 512, Far = 256;
    private static readonly Vector3 Front = new(1.6f, 1.2f, 2.2f);
    private static readonly Vector3 BackLeft = new(-1, 0.6f, -1);
    private static readonly Vector3 MastView = new(1, 1.5f, 0.5f);

    /// <summary>The luma of the lightest sure face pixel less the darkest is at least this (M-42; the stone room's floor, <c>RoomLook.ContrastFloor</c>).</summary>
    private const int ContrastFloor = 25;

    private static readonly string Here = Path.GetDirectoryName(typeof(LodsScenario).Assembly.Location)!;

    private static float[] Floats(Vector3 v) => [v.X, v.Y, v.Z];

    private static object CutArguments(CutSpec c)
    {
        var args = new Dictionary<string, object>();
        if (c.Part is not null) args["part"] = c.Part;
        if (c.Depth is { } d) args["depth"] = d;
        if (c.Level is { } l) args["level"] = l;
        if (c.Drop) args["drop"] = true;
        return args;
    }

    // ---- 1. build ---------------------------------------------------------------------------------------------------

    /// <summary>
    /// Open the rover, refine it to level 2 (the 24-sided wheel with its boss and lug ring, the cab's two windows), keep level 2, define the
    /// three LODs and the collision level; hold <c>get_parts</c> to the spec's triangles and budgets and <c>check</c> silent.
    /// </summary>
    public static async Task<LodsWorld> BuildAsync(ScenarioDriver driver)
    {
        Environment.SetEnvironmentVariable("CARVE_PARTS_BREAK", LodsBreak.Value == "mirror" ? "mirror" : null);
        await CallTextAsync(driver, "open", new { path = Path.Combine(Here, "rover.carve") });
        var before = (await CallJsonAsync(driver, "get_parts", new { })).GetProperty("parts").EnumerateArray().ToArray();
        SameList("the opened rover's parts, in pre-order", RoverSpec.Tree.Select(p => p.Name), before.Select(p => p.GetProperty("name").GetString()!));
        foreach (var part in before.Where(p => p.GetProperty("geometry").GetBoolean()))
            SameList($"the opened rover's levels of {part.GetProperty("name")}", (RoverSpec.RefinedParts.Contains(part.GetProperty("name").GetString()!) ? [0, 1] : new[] { 0 }).Select(n => n.ToString()),
                part.GetProperty("levels").EnumerateArray().Select(n => n.GetInt32().ToString()));

        await CallJsonAsync(driver, "define_mesh", new { name = "Wheel_FL", vertices = Wheel24.Positions.Select(Floats), faces = Wheel24.Faces });
        foreach (var cut in Edits)
            await CallJsonAsync(driver, "extrude", new { mesh = cut.Part, faces = new[] { cut.Face }, distance = cut.Distance, inset = cut.Inset });
        foreach (var paint in RoverLodsSpec.Paint)
            await CallJsonAsync(driver, "set_colour", new { mesh = paint.Part, faces = paint.Faces, colour = paint.Colour });
        await CallJsonAsync(driver, "keep_level", new { level = 2, parts = RefinedParts });
        foreach (var lod in LodList)
            await CallJsonAsync(driver, "define_lod", new { lod = lod.Lod, budget = lod.Budget, cuts = lod.Cuts.Select(CutArguments) });
        await CallJsonAsync(driver, "set_collision", new { level = CollisionLevel });

        var world = await LodsWorld.ReadAsync(driver);
        CheckLevel2(world);
        await CheckPartsAsync(driver, world);
        foreach (var part in RoverSpec.GeometryParts) await CheckSilentAsync(driver, part);
        return world;
    }

    /// <summary>The level 2 meshes are what the spec says: their counts, their colours, and each level kept as agreed.</summary>
    private static void CheckLevel2(LodsWorld world)
    {
        var wheel = world.Live("Wheel_FL");
        Equal("Wheel_FL: faces live", WheelFaces, wheel.LiveFaceCount);
        Equal("Wheel_FL: vertices live", 144, wheel.LiveVertexCount);
        for (var f = 0; f < WheelFaces; f++)
            Equal($"Wheel_FL face {f}'s colour", BossRimFaces.Contains(f) ? RoverSpec.LightGrey : RoverSpec.DarkGrey, wheel.Colours[f]);
        var cab = world.Live("Cab");
        Equal("Cab: faces live", CabFaces, cab.LiveFaceCount);
        for (var f = 0; f < CabFaces; f++)
            Equal($"Cab face {f}'s colour", GlassFaces.Contains(f) ? Glass : RoverSpec.Sand, cab.Colours[f]);
        foreach (var name in RoverSpec.GeometryParts)
        {
            Equal($"{name}: its live mesh is its newest kept level", true, world.Level(name, 2) is { } l2 ? l2.Faces.SequenceEqual(world.Live(name).Faces, new IntArrays()) : true);
            Equal($"{name}: level 2 kept", RefinedParts.Contains(name), world.Level(name, 2) is not null);
        }
    }

    private sealed class IntArrays : IEqualityComparer<int[]>
    {
        public bool Equals(int[]? x, int[]? y) => x!.SequenceEqual(y!);

        public int GetHashCode(int[] obj) => obj.Length;
    }

    /// <summary><c>get_parts</c>' LODs hold the spec's triangles and budgets (and those the draws count here), and its collision the eight convex parts.</summary>
    private static async Task CheckPartsAsync(ScenarioDriver driver, LodsWorld world)
    {
        var parts = await CallJsonAsync(driver, "get_parts", new { });
        var lods = parts.GetProperty("lods").EnumerateArray().ToArray();
        Equal("get_parts: the number of LODs", LodList.Length, lods.Length);
        foreach (var (spec, got) in LodList.Zip(lods))
        {
            var what = $"get_parts LOD {spec.Lod}";
            Equal($"{what}: lod", spec.Lod, got.GetProperty("lod").GetInt32());
            Equal($"{what}: budget", spec.Budget, got.GetProperty("budget").GetInt32());
            Equal($"{what}: triangles", spec.Triangles, got.GetProperty("triangles").GetInt32());
            Equal($"{what}: triangles of the geometry placed and cut here", spec.Triangles, LodsWorld.Triangles(world.Draw(null, spec.Lod)));
            Equal($"{what}: over_budget", false, got.GetProperty("over_budget").GetBoolean());
            Equal($"{what}: cuts", spec.Cuts.Length, got.GetProperty("cuts").GetArrayLength());
        }

        var collision = parts.GetProperty("collision");
        Equal("get_parts: the collision level", CollisionLevel, collision.GetProperty("level").GetInt32());
        var held = collision.GetProperty("parts").EnumerateArray().ToArray();
        Equal("get_parts: the collision parts", CollisionParts, held.Length);
        SameList("get_parts: the collision parts' names", RoverSpec.Tree.Where(p => RoverSpec.GeometryParts.Contains(p.InstanceOf ?? p.Name)).Select(p => p.Name), held.Select(p => p.GetProperty("part").GetString()!));
        foreach (var part in held)
        {
            var name = part.GetProperty("part").GetString();
            var points = part.GetProperty("points").GetInt32();
            if (points > CollisionMostPoints) Note($"get_parts: {name} has {points} collision points, over {CollisionMostPoints}");
            Equal($"get_parts: {name} is convex", true, part.GetProperty("convex").GetBoolean());
            var source = RoverSpec.Find(name!).InstanceOf ?? name!;
            Equal($"get_parts: {name}'s collision points", world.Level(source, 0)!.LiveVertexCount, points);
        }
    }

    private static async Task CheckSilentAsync(ScenarioDriver driver, string? mesh)
    {
        var check = await CallJsonAsync(driver, "check", mesh is null ? new Dictionary<string, string>() : new Dictionary<string, string> { ["mesh"] = mesh });
        if (!check.GetProperty("ok").GetBoolean() || check.GetProperty("warnings").GetArrayLength() != 0 || check.GetProperty("problems").GetArrayLength() != 0)
            Note($"check {mesh ?? "(the model)"}: not silent: {check}");
    }

    // ---- judging ----------------------------------------------------------------------------------------------------

    private static void CheckCaption(ScenarioFrame frame, Placed placed, params string[] terms)
    {
        if (frame.Caption is null || !frame.Caption.StartsWith($"{frame.Width}x{frame.Height}, ") || terms.Any(t => !frame.Caption.Contains(t)))
            Note($"{frame.Name}: the caption '{frame.Caption}' should hold '{string.Join("', '", terms)}'");
        Console.Error.WriteLine($"lods: caption of {frame.Name}: {frame.Caption}");
        _ = placed;
    }

    /// <summary>A whole-rover frame: its caption, every sure grid pixel, the mirror and up checks and the luma spread.</summary>
    private static void CheckWhole(ScenarioFrame frame, Placed placed, Vector3 direction, int least, bool orthographic = false, Vector3? up = null, int left = 0, int size = Size, bool tells = true)
    {
        var camera = PartsJudge.CameraFor(placed, direction, size, orthographic, up);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        LodsJudge.AllRight(frame, placed, camera, frame.Name, least, size, left);
        var judged = clock.Elapsed.TotalSeconds;
        if (size == Size && tells) PartsJudge.TellsMirrorAndUp(frame, placed, camera, frame.Name, 500, size, left);
        var told = clock.Elapsed.TotalSeconds;
        Contrast(frame, placed, camera, size, left);
        Console.Error.WriteLine($"lods: time {frame.Name}: judge {judged:F1} s, mirror and up {told - judged:F1} s, contrast {clock.Elapsed.TotalSeconds - told:F1} s");
    }

    private static void Contrast(ScenarioFrame frame, Placed placed, Camera camera, int size, int left)
    {
        // Rows on their own threads (the ray test is read-only), kept in order.
        var rows = Enumerable.Range(0, (size - 4 - 32 + 3) / 4).Select(i => 32 + 4 * i).ToArray();
        var lumas = new List<double>[rows.Length];
        Parallel.For(0, rows.Length, r =>
        {
            lumas[r] = [];
            for (var x = 4; x < size - 4; x += 4)
            {
                if (placed.Solid.SeenNarrow(camera, size, x, rows[r]) < 0) continue;
                var p = frame.Pixel(left + x, rows[r]);
                lumas[r].Add(0.2126 * p.R + 0.7152 * p.G + 0.0722 * p.B);
            }
        });
        var luma = lumas.SelectMany(l => l).ToList();

        var spread = luma.Count == 0 ? 0 : luma.Max() - luma.Min();
        Console.Error.WriteLine($"lods: contrast {frame.Name}@{left}: {spread:F0} of {ContrastFloor} over {luma.Count} pixels");
        if (spread < ContrastFloor) Note($"{frame.Name}: contrast {spread:F0} on the luma, under {ContrastFloor}: the frame is too flat to show its point");
    }

    /// <summary>The sure pixels (every second one each way) in which the draw shows a face of <paramref name="part"/>.</summary>
    private static int SurePixels(Placed placed, Camera camera, int size, string part)
    {
        if (placed.Occurrences.All(o => o.Part != part)) return 0;
        var faces = placed.FacesOf(part);
        var n = 0;
        Parallel.For(0, (size - 8 + 1) / 2, i =>
        {
            var y = 4 + 2 * i;
            var row = 0;
            for (var x = 4; x < size - 4; x += 2)
                if (placed.Solid.Seen(camera, size, x, y) is var seen && seen >= faces.Start.Value && seen < faces.End.Value) row++;
            Interlocked.Add(ref n, row);
        });
        return n;
    }
}
