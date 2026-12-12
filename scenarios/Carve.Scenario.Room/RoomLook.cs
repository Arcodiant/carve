using System.Numerics;
using Carve.Debug;
using Carve.Scenario.Cuts;
using Carve.Scenario.Shed;
using static Carve.Scenario.Cuts.CutsChecks;
using static Carve.Scenario.Shapes.ShapesChecks;
using static Carve.Scenario.Shed.Checks;

namespace Carve.Scenario.Room;

/// <summary>
/// The checks of the room's frames, over the ray test of a <see cref="RoomSolid"/> and the shed's <see cref="Camera"/> (zoom and target as render takes them):
/// a lattice of pixels, each named by the geometry as a face or the background, then held to the colour rule of the Crate scenario, to the checker's hue
/// or to the wireframe's presence rule. Under <c>CARVE_ROOM_BREAK=mirror</c> the camera is predicted from the far side.
/// </summary>
internal static class RoomLook
{
    public const int Pixels = 512;

    /// <summary>The lattice's step in pixels.</summary>
    private const int Step = 8;

    /// <summary>The darkest to the lightest sure face pixel of a shaded frame must differ by at least this on the luma of 0 to 255 (chosen from the room's measured frames; M-42's rule that a shaded frame show its point).</summary>
    public const int ContrastFloor = 25;

    public static Vector3 Expected(Vector3 direction) => RoomSpec.Is("mirror") ? new(-direction.X, direction.Y, -direction.Z) : direction;

    public static Camera CameraOf(RoomSolid room, Vector3 direction, float zoom = 1, Vector3? target = null)
    {
        var used = room.Solid.Faces.SelectMany(f => f.Loop).Distinct().Select(v => room.Solid.Vertices[v]).ToArray();
        var vertical = MathF.Abs(Vector3.Normalize(direction).Y) > MathF.Cos(MathF.PI / 180);
        // render's own front view is the corner (1.6, 1.2, 2.2) (RenderLights.FrontDirection), which its description gives as the +x +y +z corner.
        // The mirror break turns a vertical view's image half a turn, as it turns the others to the far side.
        var up = vertical ? (RoomSpec.Is("mirror") ? Vector3.UnitZ : -Vector3.UnitZ) : Vector3.UnitY;
        return new Camera(used.Aggregate(Vector3.Min), used.Aggregate(Vector3.Max), Expected(direction), Pixels, false, up, zoom, target);
    }

    /// <summary>The first face a ray meets and where: the pixel's own point on it, or none (face -1) with a point far down the ray.</summary>
    private static (int Face, Vector3 At) Hit(Solid solid, Camera camera, int x, int y)
    {
        var (o, d) = camera.Ray(x, y);
        var face = solid.FirstHit(o, d);
        if (face < 0) return (-1, o + d * 40);
        var n = solid.Normal(face);
        return (face, o + d * (Vector3.Dot(solid.Vertices[solid.Faces[face].Loop[0]] - o, n) / Vector3.Dot(d, n)));
    }

    /// <summary>One probe on every <see cref="Step"/> pixels, named by what the ray meets first.</summary>
    public static (string Name, Vector3 At)[] Lattice(Solid solid, Camera camera) =>
        [.. Enumerable.Range(1, Pixels / Step - 1).SelectMany(i => Enumerable.Range(1, Pixels / Step - 1).Select(j => Hit(solid, camera, i * Step, j * Step)))
            .Where(h => h.Face < 0 || !Overlapped(solid, h.Face, h.At)).Select(h => (h.Face < 0 ? "outside" : $"face {h.Face}", h.At))];

    /// <summary>
    /// Another face lies in the same plane under the point (the window pane's edge on the frame's outer side): the renderer's pick between the two is its own, so no probe stands there.
    /// </summary>
    private static bool Overlapped(Solid solid, int face, Vector3 at)
    {
        var n = solid.Normal(face);
        for (var g = 0; g < solid.Faces.Length; g++)
        {
            var loop = solid.Faces[g].Loop;
            if (g == face || loop.Length == 0 || Vector3.Dot(solid.Normal(g), n) < 0.9999f || MathF.Abs(Vector3.Dot(n, solid.Vertices[loop[0]] - at)) > 1e-4f) continue;
            var (ax, ay, az) = (MathF.Abs(n.X), MathF.Abs(n.Y), MathF.Abs(n.Z));
            Vector2 Flat(Vector3 v) => az >= ax && az >= ay ? new(v.X, v.Y) : ay >= ax ? new(v.Z, v.X) : new(v.Y, v.Z);
            // The point and four 4 mm round it (about two pixels in the closest frame): a pixel on the boundary shows both faces.
            foreach (var (dx, dy) in new[] { (0f, 0f), (0.004f, 0f), (-0.004f, 0f), (0f, 0.004f), (0f, -0.004f) })
            {
                var q = Flat(at) + new Vector2(dx, dy);
                var inside = false;
                foreach (var l in new[] { loop }.Concat(solid.Faces[g].Holes))
                {
                    for (var k = 0; k < l.Length; k++)
                    {
                        var (a, b) = (Flat(solid.Vertices[l[k]]), Flat(solid.Vertices[l[(k + 1) % l.Length]]));
                        if ((a.Y > q.Y) != (b.Y > q.Y) && q.X < a.X + (q.Y - a.Y) / (b.Y - a.Y) * (b.X - a.X)) inside = !inside;
                    }
                }

                if (inside) return true;
            }
        }

        return false;
    }

    /// <summary>A shaded frame: every sure lattice pixel is the background or its face's colour from <see cref="ColourRule"/>, and the frame has contrast.</summary>
    public static void Shaded(ScenarioFrame frame, RoomSolid room, Camera camera, bool corners, string what)
    {
        var probes = Lattice(room.Solid, camera);
        var before = Failures.Count;
        if (corners) Look(frame, camera, room.Solid, probes, f => room.Colours.TryGetValue(f, out var hex) ? Lit(hex, room.Solid.Normal(f), camera.Direction) : null, [], what);
        else LookInside(frame, camera, room, probes, what);
        Contrast(frame, camera, room.Solid, probes);
        Console.Error.WriteLine($"ROOM {frame.Name}: {probes.Count(p => p.Name != "outside")} face probes, {Failures.Count - before} failures");
    }

    /// <summary><see cref="Look"/> for a frame cropped by zoom, whose corners may show the room.</summary>
    private static void LookInside(ScenarioFrame frame, Camera camera, RoomSolid room, (string Name, Vector3 At)[] probes, string what)
    {
        Size(frame, Pixels, Pixels);
        var tested = 0;
        foreach (var (name, at) in probes)
        {
            var (x, y) = camera.Pixel(at);
            var seen = room.Solid.Seen(camera, Pixels, x, y);
            if (seen == -2) continue;
            tested++;
            if (seen == -1) Background(frame, (x, y), $"{what}: {name} {at}, which a ray meets nowhere");
            else
            {
                NotBackground(frame, (x, y), $"{what}: {name} {at}, face {seen} of {room.Owners[seen]}");
                Colour(frame, (x, y), Lit(room.Colours[seen], room.Solid.Normal(seen), camera.Direction), Exact, $"{what}: {name} {at}, face {seen} of {room.Owners[seen]}");
            }
        }

        if (tested < 40) Note($"{frame.Name}: only {tested} probes were surely a face or the background");
    }

    /// <summary>The luma of the lightest sure face pixel less the darkest is at least <see cref="ContrastFloor"/>.</summary>
    private static void Contrast(ScenarioFrame frame, Camera camera, Solid solid, (string Name, Vector3 At)[] probes)
    {
        var luma = new List<double>();
        // Every fourth pixel, a face counted where its eight neighbours agree (a handle, a beam's side are narrow).
        for (var x = 4; x < Pixels - 4; x += 4)
        {
            for (var y = 32; y < Pixels - 4; y += 4)
            {
                if (solid.SeenNarrow(camera, Pixels, x, y) >= 0)
                {
                    var p = frame.Pixel(x, y);
                    luma.Add(0.2126 * p.R + 0.7152 * p.G + 0.0722 * p.B);
                }
            }
        }

        var spread = luma.Count == 0 ? 0 : luma.Max() - luma.Min();
        Console.Error.WriteLine($"CONTRAST {frame.Name}: {spread:F0} of {ContrastFloor} over {luma.Count} pixels");
        if (spread < ContrastFloor) Note($"{frame.Name}: contrast {spread:F0} on the luma, under {ContrastFloor}: the frame is too flat to show its point");
    }

    /// <summary>A wireframe: faces near black and no probe within 4 px of an edge; each stretch of a facing edge with a visible face beside it is drawn in the edge colour.</summary>
    public static void Wire(ScenarioFrame frame, RoomSolid room, Camera camera, string what)
    {
        var solid = room.Solid;
        var lines = solid.Edges().Select(e => (camera.Project(solid.Vertices[e.Lo]), camera.Project(solid.Vertices[e.Hi]))).ToArray();
        Look(frame, camera, solid, Lattice(solid, camera), _ => Fill, lines, what);
        var stretches = 0;
        foreach (var (lo, hi) in solid.Edges())
        {
            var (a, b) = (solid.Vertices[lo], solid.Vertices[hi]);
            if (Vector2.Distance(camera.Project(a), camera.Project(b)) < 24) continue;
            foreach (var (from, to) in new[] { (0.1f, 0.3f), (0.3f, 0.5f), (0.5f, 0.7f), (0.7f, 0.9f) })
            {
                var (p, q) = (Vector3.Lerp(a, b, from), Vector3.Lerp(a, b, to));
                if (!InSight(solid, camera, lo, hi, p) || !InSight(solid, camera, lo, hi, q)) continue;
                stretches++;
                var (start, end) = (camera.Project(p), camera.Project(q));
                Present(frame, start, end, Edge, $"{what}: edge {lo}-{hi}, {from:0.0} to {to:0.0} along it");
                Holds(frame, start, end, false, $"{what}: edge {lo}-{hi}, {from:0.0} to {to:0.0} along it");
            }
        }

        Console.Error.WriteLine($"ROOM {frame.Name}: {stretches} edge stretches");
        if (stretches < 12) Note($"{frame.Name}: only {stretches} edge stretches were surely in sight");
    }

    /// <summary>A point of an edge is in sight when a point 1 cm into a face that holds the edge is the first thing the eye meets there.</summary>
    private static bool InSight(Solid solid, Camera camera, int lo, int hi, Vector3 on)
    {
        for (var f = 0; f < solid.Faces.Length; f++)
        {
            var (loop, holes) = solid.Faces[f];
            var held = new[] { loop }.Concat(holes).Any(l => l.Contains(lo) && l.Contains(hi));
            if (!held) continue;
            var along = Vector3.Normalize(solid.Vertices[hi] - solid.Vertices[lo]);
            foreach (var sign in new[] { 1f, -1f })
            {
                var inside = on + Vector3.Cross(solid.Normal(f), along) * 0.01f * sign;
                if (solid.FirstHit(camera.Eye, inside - camera.Eye) == f && Vector3.Dot(solid.Normal(f), Vector3.Normalize(camera.Eye - on)) > 0.2f) return true;
            }
        }

        return false;
    }

    /// <summary>
    /// A checker frame: where the ray surely meets a face <paramref name="uvOf"/> gives a UV for, and the point is in the middle half of its cell,
    /// the pixel is the hue of the column that UV names (white at cell (0, 0)).
    /// </summary>
    public static void Checker(ScenarioFrame frame, RoomSolid room, Camera camera, Func<int, Func<Vector3, Vector2>?> uvOf, int least, string what)
    {
        var samples = 0;
        foreach (var (name, at) in Lattice(room.Solid, camera).Where(p => p.Name != "outside"))
        {
            var face = int.Parse(name[5..]);
            if (uvOf(face) is not { } uv) continue;
            var cell = uv(at) * 8;
            if (Math.Abs(cell.X - MathF.Floor(cell.X) - 0.5f) > 0.25f || Math.Abs(cell.Y - MathF.Floor(cell.Y) - 0.5f) > 0.25f) continue;
            if (CheckerSample(frame, camera, room.Solid, face, at, uv)) samples++;
        }

        Console.Error.WriteLine($"ROOM {frame.Name}: {samples} checker samples");
        if (samples < least) Note($"{frame.Name}: {what}: only {samples} checker samples");
    }
}
