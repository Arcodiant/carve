using System.Numerics;
using Carve.Debug;
using Carve.Scenario.Crate;
using Carve.Scenario.Cuts;
using Carve.Scenario.Shed;
using static Carve.Scenario.Pack.PackWorld;
using static Carve.Scenario.Shed.Checks;

namespace Carve.Scenario.Pack;

/// <summary>The terminal as one solid in the model's coordinates (door_b is door_a <see cref="Lift"/> higher), each face with its mesh and the UV of a point on it.</summary>
internal sealed class Terminal
{
    public const float Lift = 0.06f;

    private readonly Func<Vector3, Vector2>[] _uv;

    public Terminal(Dictionary<string, PackMesh> meshes)
    {
        var (vertices, faces, owners, uv) = (new List<Vector3>(), new List<(int[], int[][])>(), new List<string>(), new List<Func<Vector3, Vector2>>());
        foreach (var (part, source, lift) in new[] { ("housing", "housing", 0f), ("deck", "deck", 0f), ("door_a", "door_a", 0f), ("door_b", "door_a", Lift) })
        {
            var (mesh, first) = (meshes[source], vertices.Count);
            var v = mesh.V.Select(p => p + new Vector3(0, lift, 0)).ToArray();
            vertices.AddRange(v);
            for (var f = 0; f < mesh.F.Length; f++)
            {
                faces.Add(([.. mesh.F[f].Select(i => i + first)], []));
                owners.Add(part);
                // Every face is a rectangle in space and in UV, so one corner and the two edges from it place every point.
                var (loop, at) = (mesh.F[f], mesh.Uv[f]);
                var (o, a, b) = (v[loop[0]], v[loop[1]] - v[loop[0]], v[loop[3]] - v[loop[0]]);
                uv.Add(p => at[0] + Vector3.Dot(p - o, a) / a.LengthSquared() * (at[1] - at[0]) + Vector3.Dot(p - o, b) / b.LengthSquared() * (at[3] - at[0]));
            }
        }

        (Solid, Owners, _uv) = (new Solid([.. vertices], [.. faces]), [.. owners], [.. uv]);
    }

    public Solid Solid { get; }

    public string[] Owners { get; }

    public Vector2 Uv(int face, Vector3 at) => _uv[face](at);

    public int Face(string owner, Vector3 normal) => Enumerable.Range(0, Owners.Length).Single(f => Owners[f] == owner && Vector3.Dot(Solid.Normal(f), normal) > 0.99f);

    public Camera Camera(Vector3 direction, float zoom, Vector3? target) =>
        new(Solid.Vertices.Aggregate(Vector3.Min), Solid.Vertices.Aggregate(Vector3.Max), direction, PackLook.Pixels, false, Vector3.UnitY, zoom, target);

    /// <summary>The point of a face's plane a pixel's ray meets.</summary>
    public Vector3 At(Camera camera, int face, int x, int y)
    {
        var (o, d) = camera.Ray(x, y);
        var n = Solid.Normal(face);
        return o + d * (Vector3.Dot(Solid.Vertices[Solid.Faces[face].Loop[0]] - o, n) / Vector3.Dot(d, n));
    }
}

/// <summary>
/// The checks of the terminal's frames. Every check is a list of misses over probes worked from the geometry, so the same check can be run with a wrong
/// camera (or a wrong tile), which must miss: a frame that a mirrored or turned view also satisfies shows nothing.
/// </summary>
internal static class PackLook
{
    public const int Pixels = 512;
    public static readonly Vector3 Front = new(1.6f, 1.2f, 2.2f), BackLeft = new(-1.6f, 1.2f, -2.2f), Below = new(0.8f, -0.5f, -1.5f);

    /// <summary>The lattice's step in pixels.</summary>
    private const int Step = 6;

    /// <summary>Tolerance 3 until B-8: a dark checker cell under <see cref="ColourRule"/> is drawn up to 3 levels lighter than predicted (kept by the person, 2026-12-21, after Waystone's filter approved it, T-354). A light cell is held to <see cref="Exact"/>.</summary>
    private const int DarkCell = 3;

    /// <summary>What one probing saw: the probes on a face, those in a cell's middle, the pixel columns of each part, the probes in the white cell, and the misses.</summary>
    private sealed record Probed(int Faces, int Cells, List<string> Misses, Dictionary<string, List<int>> Columns, int White);

    /// <summary>
    /// A frame of the model: each lattice pixel the ray test is sure of is the background or the mesh, and in the middle half of a checker cell it is that cell:
    /// its hue by the checker rule (<see cref="CheckerColours"/>), or, with <paramref name="material"/>, its colour by <see cref="ColourRule"/>.
    /// The same probes under the mirrored and the turned camera must miss.
    /// </summary>
    public static void Model(ScenarioFrame frame, Terminal terminal, Vector3 direction, bool material, float zoom = 1, Vector3? target = null, int white = 0)
    {
        Size(frame, Pixels, Pixels);
        static Vector3 Mirrored(Vector3 v) => v with { X = -v.X };
        Camera At(Func<Vector3, Vector3> turn) => terminal.Camera(turn(direction), zoom, target is { } t ? turn(t) : null);
        var good = Probe(frame, terminal, At(Break == "frame-mirror" ? Mirrored : v => v), material);
        Report(frame, $"{good.Faces} face probes, {good.Cells} cells, {good.White} in the white cell; on " + string.Join(", ", good.Columns.Select(c => $"{c.Key} {c.Value.Count}")), good.Misses);
        if (good.White < white) Note($"{frame.Name}: only {good.White} probes in the white cell, expected {white}");
        if (good.Cells < 150) Note($"{frame.Name}: only {good.Cells} probes stood in a cell's middle");
        // The doors stand on the housing's right: from the front their middles are right of the frame's (their left ends cross it); from behind neither is in sight.
        foreach (var door in new[] { "door_a", "door_b" })
        {
            var columns = good.Columns.GetValueOrDefault(door, []);
            if (direction.Z < 0) Equal($"{frame.Name}: probes on {door}, which stands on the far side", 0, columns.Count);
            else if (columns.Count < 5) Note($"{frame.Name}: only {columns.Count} probes on {door}");
            else if (zoom == 1 && columns.Average() < Pixels / 2) Note($"{frame.Name}: {door}'s middle is at x {columns.Average():F0}, not in the right half");
            if (columns.Count > 0) Console.Error.WriteLine($"PACK {frame.Name}: {door} from x {columns.Min()} to {columns.Max()}");
        }

        foreach (var (name, turn) in new (string, Func<Vector3, Vector3>)[] { ("mirrored", Mirrored), ("turned", v => new(-v.X, v.Y, -v.Z)) })
        {
            var wrong = Probe(frame, terminal, At(turn), material);
            Console.Error.WriteLine($"PACK {frame.Name}: the {name} camera misses {wrong.Misses.Count} of {wrong.Faces}");
            if (wrong.Misses.Count * 10 < wrong.Faces) Note($"{frame.Name}: the {name} camera misses only {wrong.Misses.Count} of {wrong.Faces} probes, so the frame cannot tell it apart");
        }
    }

    private static Probed Probe(ScenarioFrame frame, Terminal terminal, Camera camera, bool material)
    {
        var (faces, cells, white, misses) = (0, 0, 0, new List<string>());
        var columns = new Dictionary<string, List<int>>();
        var worst = new int[2];
        for (var x = Step; x < Pixels; x += Step)
        {
            for (var y = Step; y < Pixels; y += Step)
            {
                var face = terminal.Solid.Seen(camera, Pixels, x, y);
                if (face == -2) continue;
                var p = frame.Pixel(x, y);
                if ((face == -1) != IsBackground(p)) misses.Add($"({x}, {y}) is {p}, expected {(face == -1 ? "the background" : terminal.Owners[face])}");
                if (face == -1) continue;
                faces++;
                if (!columns.TryGetValue(terminal.Owners[face], out var at)) columns[terminal.Owners[face]] = at = [];
                at.Add(x);
                var uv = terminal.Uv(face, terminal.At(camera, face, x, y));
                var cell = uv * 8;
                if (Math.Abs(cell.X - MathF.Floor(cell.X) - 0.5f) > 0.25f || Math.Abs(cell.Y - MathF.Floor(cell.Y) - 0.5f) > 0.25f) continue;
                cells++;
                var (column, row) = ((int)MathF.Floor(cell.X) & 7, (int)MathF.Floor(cell.Y) & 7);
                if ((column, row) == (0, 0)) white++;
                var where = $"({x}, {y}) on {terminal.Owners[face]} cell ({column}, {row})";
                if (material)
                {
                    var t = UvLayoutPixels.Texel(uv);
                    var lit = ColourRule.Lit(ColourRule.Linear(t.R), ColourRule.Linear(t.G), ColourRule.Linear(t.B), terminal.Solid.Normal(face), camera.Direction);
                    var want = (R: ColourRule.Encode(lit[0]), G: ColourRule.Encode(lit[1]), B: ColourRule.Encode(lit[2]));
                    var off = Math.Max(Math.Abs(p.R - want.R), Math.Max(Math.Abs(p.G - want.G), Math.Abs(p.B - want.B)));
                    var dark = (column + row) % 2;
                    worst[dark] = Math.Max(worst[dark], off);
                    if (off > (dark == 1 ? DarkCell : Exact)) misses.Add($"{where} is {p}, expected {want}");
                }
                else if (CheckerColours.Judge(p.R, p.G, p.B, true, column, row) is { Ok: false } judged)
                {
                    misses.Add($"{where} is {p}, expected {judged.Expected}");
                }
            }
        }

        if (material) Console.Error.WriteLine($"PACK {frame.Name}: off by at most {worst[0]} in a light cell, {worst[1]} in a dark one");
        return new(faces, cells, misses, columns, white);
    }

    private static void Report(ScenarioFrame frame, string what, List<string> misses)
    {
        Console.Error.WriteLine($"PACK {frame.Name}: {what}, {misses.Count} misses");
        if (misses.Count > 0) Note($"{frame.Name}: {misses.Count} misses ({what}), the first: {string.Join("; ", misses.Take(4))}");
    }

    /// <summary>The pixels a metre across the view takes at the model's centre.</summary>
    public static double PerMetre(Terminal terminal, Camera camera)
    {
        var right = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, camera.Direction));
        var centre = (terminal.Solid.Vertices.Aggregate(Vector3.Min) + terminal.Solid.Vertices.Aggregate(Vector3.Max)) / 2;
        return Vector2.Distance(camera.Project(centre), camera.Project(centre + right * 0.1f)) * 10;
    }

    /// <summary>
    /// The checker cells along a line of a face, read from the frame alone: the colour steps along the line, and between two neighbouring steps the cell's length,
    /// in pixels as the cell would show seen straight on at the model's centre (the pixels on the frame, with the camera's foreshortening there taken out).
    /// </summary>
    public static double[] Cells(ScenarioFrame frame, Terminal terminal, Camera camera, int face, Vector3 from, Vector3 to)
    {
        var perMetre = PerMetre(terminal, camera);
        var count = (int)(Vector2.Distance(camera.Project(from), camera.Project(to)) * 2);
        Vector3 On(double s) => Vector3.Lerp(from, to, (float)(s / count));
        var colours = Enumerable.Range(0, count + 1).Select(i =>
        {
            var (x, y) = camera.Pixel(On(i));
            if (terminal.Solid.SeenNarrow(camera, Pixels, x, y) != face) Note($"{frame.Name}: the line {from} to {to} leaves its face at {On(i)}");
            return Bilinear(frame, camera.Project(On(i)));
        }).ToArray();

        // A step is a run of samples whose neighbours two pixels either side differ; it stands at the run's middle, weighted by the difference.
        var steps = new List<double>();
        double sum = 0, weighted = 0;
        for (var i = 4; i <= count - 4; i++)
        {
            var d = Vector3.Abs(colours[i + 4] - colours[i - 4]);
            var off = Math.Max(d.X, Math.Max(d.Y, d.Z));
            if (off > 12)
            {
                (sum, weighted) = (sum + off, weighted + off * i);
            }
            else if (sum > 0)
            {
                steps.Add(weighted / sum);
                (sum, weighted) = (0, 0);
            }
        }

        return [.. steps.Zip(steps.Skip(1), (a, b) => Vector3.Distance(On(a), On(b)) * perMetre)];
    }

    private static Vector3 Bilinear(ScenarioFrame frame, Vector2 at)
    {
        var (x, y) = (at.X - 0.5f, at.Y - 0.5f);
        var (i, j) = ((int)MathF.Floor(x), (int)MathF.Floor(y));
        Vector3 P(int a, int b)
        {
            var p = frame.Pixel(a, b);
            return new(p.R, p.G, p.B);
        }

        return Vector3.Lerp(Vector3.Lerp(P(i, j), P(i + 1, j), x - i), Vector3.Lerp(P(i, j + 1), P(i + 1, j + 1), x - i), y - j);
    }

    /// <summary>The tints of the uvs look's meshes in the order listed (T-351), and the hatch's orange as shown.</summary>
    private static readonly (int R, int G, int B)[] Tints = [(0x2E, 0x70, 0xE0), (0xC2, 0x35, 0x2A), (0x2E, 0x9E, 0x4F)];

    private static readonly (int R, int G, int B) Hatch = (255, 196, 89);

    /// <summary>
    /// The shared tile (T-351's rules, worked here from the UVs): away from every island's edge a pixel is the dimmed checker, the topmost mesh's tint or, where
    /// faces of two meshes lie, the hatch; the legend's swatches are the tints. Returns how many probes stood on the hatch's orange.
    /// </summary>
    public static int Tile(ScenarioFrame frame, Dictionary<string, PackMesh> meshes, int size)
    {
        Size(frame, size, size);
        var hatched = 0;
        var good = ProbeTile(frame, meshes, size, Break == "frame-mirror" ? uv => uv with { X = 1 - uv.X } : uv => uv, ref hatched);
        Report(frame, $"{good.Faces} island probes, {hatched} hatched", good.Misses);
        if (good.Faces < 400) Note($"{frame.Name}: only {good.Faces} probes stood on an island");
        foreach (var (name, turn) in new (string, Func<Vector2, Vector2>)[] { ("mirrored", uv => uv with { X = 1 - uv.X }), ("turned", uv => Vector2.One - uv) })
        {
            var none = 0;
            var wrong = ProbeTile(frame, meshes, size, turn, ref none);
            Console.Error.WriteLine($"PACK {frame.Name}: the {name} tile misses {wrong.Misses.Count} of {wrong.Faces}");
            if (wrong.Misses.Count * 10 < wrong.Faces) Note($"{frame.Name}: the {name} tile misses only {wrong.Misses.Count} of {wrong.Faces} probes, so the frame cannot tell it apart");
        }

        // The legend: one row, a 12 px swatch then the name, 8 px a character, 12 px between entries, the first at x = 4.
        var left = 4;
        foreach (var (name, tint) in Packed.Zip(Tints))
        {
            Colour(frame, (left + 6, size - 26 + 7 + 6), tint, UvLayoutPixels.Tolerance, $"the legend's swatch of {name}");
            left += 16 + 8 * name.Length + 12;
        }

        return hatched;
    }

    private static Probed ProbeTile(ScenarioFrame frame, Dictionary<string, PackMesh> meshes, int size, Func<Vector2, Vector2> turn, ref int hatched)
    {
        var height = size - 26;
        var loops = Packed.Select(n => meshes[n].Uv.Values.Select(l => l.Select(turn).ToArray()).ToArray()).ToArray();
        var window = UvLayoutPixels.Of(loops.SelectMany(l => l), height);
        var shift = new Vector2((size - height) / 2f, 0);
        var edges = loops.SelectMany(m => m).SelectMany(l => l.Select((p, i) => (window.PixelOf(p) + shift, window.PixelOf(l[(i + 1) % l.Length]) + shift))).ToArray();
        var (faces, misses) = (0, new List<string>());
        for (var x = 1; x < size; x += 3)
        {
            for (var y = 1; y < height - 2; y += 3)
            {
                var centre = new Vector2(x + 0.5f, y + 0.5f);
                if (edges.Any(e => DistanceToSegment(centre, e.Item1, e.Item2) < 3)) continue;
                var uv = window.UvAt(x, y) - shift / (float)window.Scale;
                var over = Enumerable.Range(0, loops.Length).Where(m => loops[m].Any(l => UvLayoutPixels.Inside(l, uv))).ToArray();
                var orange = over.Length > 1 && (x + y) % 8 < 3;
                if (over.Length == 0)
                {
                    // Round each corner of the unit square, outside it, stands that corner's label. The ground's cells are held in their middle, clear of the steps between them.
                    var fromCorner = Vector2.Abs(centre - shift - window.PixelOf(new(MathF.Round(Math.Clamp(uv.X, 0, 1)), MathF.Round(Math.Clamp(uv.Y, 0, 1)))));
                    if ((uv.X is < 0 or > 1 || uv.Y is < 0 or > 1) && fromCorner.X < 48 && fromCorner.Y < 28) continue;
                    var cell = uv * 8;
                    if (Math.Abs(cell.X - MathF.Floor(cell.X) - 0.5f) > 0.4f || Math.Abs(cell.Y - MathF.Floor(cell.Y) - 0.5f) > 0.4f) continue;
                }
                else faces++;

                if (orange) hatched++;
                var want = over.Length == 0 ? UvLayoutPixels.Dimmed(UvLayoutPixels.Texel(uv)) : orange ? Hatch : Tints[over[^1]];
                var p = frame.Pixel(x, y);
                if (!UvLayoutPixels.Near((p.R, p.G, p.B), want)) misses.Add($"({x}, {y}) is {p}, expected {want} for {(over.Length == 0 ? "the ground" : string.Join(" and ", over.Select(m => Packed[m])))}");
            }
        }

        return new(faces, 0, misses, [], 0);
    }

    /// <summary>Pixels of the tile, off the legend, in the hatch's orange, wherever they stand.</summary>
    public static int Oranges(ScenarioFrame frame) =>
        Enumerable.Range(0, frame.Height - 26).Sum(y => Enumerable.Range(0, frame.Width).Count(x => UvLayoutPixels.Near((frame.Pixel(x, y).R, frame.Pixel(x, y).G, frame.Pixel(x, y).B), Hatch)));
}
