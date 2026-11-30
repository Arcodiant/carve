using System.Numerics;
using Carve.Scenario.Cuts;
using Carve.Scenario.Shed;

namespace Carve.Scenario.Shapes;

/// <summary>
/// What the primitives stage expects, worked from the geometry and T-209's id order alone: the four kinds' arguments and
/// counts, vertices at known ids, the one face coloured, the cameras, and the probes a frame is checked at. It uses no
/// driver, so a Core test (<c>ShapesGeometry</c>) works every number before any frame is taken.
/// </summary>
internal sealed record ShapeKind(string Name, string Kind, Vector3 Centre, Vector3 Size, float Radius, float Height, int Segments, int Rings, string Hex)
{
    /// <summary>The <c>primitive</c> call: only the arguments the kind takes.</summary>
    public object Args => Kind switch
    {
        "box" => new { kind = Kind, name = Name, size = Arr(Size), centre = Arr(Centre) },
        "cylinder" or "cone" => new { kind = Kind, name = Name, radius = Radius, height = Height, segments = Segments, rings = Rings, centre = Arr(Centre) },
        _ => new { kind = Kind, name = Name, radius = Radius, segments = Segments, rings = Rings, centre = Arr(Centre) },
    };

    /// <summary>The segments the counts are predicted from: the CARVE_SHAPES_BREAK=segments break predicts the cone at 9.</summary>
    private int Predicted => Kind == "cone" && ShapesPlan.Is("segments") ? Segments - 1 : Segments;

    public int Vertices => Kind switch
    {
        "box" => 8,
        "cylinder" => Predicted * (Rings + 1),
        "cone" => Predicted * Rings + 1,
        _ => 2 + Predicted * (Rings - 1),
    };

    public int Faces => Kind switch
    {
        "box" => 6,
        "cylinder" => Predicted * Rings + 2,
        "cone" => Predicted * Rings + 1,
        _ => Predicted * Rings,
    };

    public int Islands => Kind switch { "box" => 6, "cylinder" => 3, "cone" => 2, _ => 1 };

    private static double[] Arr(Vector3 v) => [v.X, v.Y, v.Z];
}

internal static class ShapesPlan
{
    /// <summary>The scenario-side break named by CARVE_SHAPES_BREAK (mirror, segments, uv, colour, and T-215's edge, hub, asym and highlight); no product code reads it.</summary>
    public static bool Is(string what) => Environment.GetEnvironmentVariable("CARVE_SHAPES_BREAK") == what;

    /// <summary>The four kinds in a row along +X, 1.5 m apart; the colours are mid-tones (ColourRule reads dark albedo too dark, B-8).</summary>
    public static readonly ShapeKind[] Kinds =
    [
        new("Box", "box", new(0, 0, 0), new(1, 0.6f, 0.8f), 0, 0, 0, 0, "#C05050"),
        new("Cylinder", "cylinder", new(1.5f, 0, 0), default, 0.5f, 1, 12, 2, "#50A050"),
        new("Cone", "cone", new(3, 0, 0), default, 0.5f, 1, 10, 1, "#5070C0"),
        new("Sphere", "sphere", new(4.5f, 0, 0), default, 0.5f, 0, 16, 8, "#C0A040"),
    ];

    public static readonly Vector3 Front = new(0, 0.3f, 1), BackLeft = new(-1, 0.5f, -1), Top = new(0, 1, 0);

    /// <summary>The six tiles of the sheet, in the order given: front, back, +x, -x, top, bottom.</summary>
    public static readonly Vector3[] Sheet = [Front, new(0, 0.3f, -1), new(1, 0.3f, 0), new(-1, 0.3f, 0), Top, new(0, -1, 0)];

    /// <summary>The camera the frame is predicted from: the CARVE_SHAPES_BREAK=mirror break turns it to the far side.</summary>
    public static Vector3 Expected(Vector3 direction) => Is("mirror") ? new(-direction.X, direction.Y, -direction.Z) : direction;

    /// <summary>Render takes -Z as up for a view within 1 degree of vertical, where Y cannot be up.</summary>
    public static Camera CameraOf(Solid solid, Vector3 direction, int size)
    {
        var vertical = MathF.Abs(Vector3.Normalize(direction).Y) > MathF.Cos(MathF.PI / 180);
        // The mirror break turns a vertical view's image half a turn, as it turns the others to the far side (Expected leaves their direction alone).
        var up = vertical ? (Is("mirror") ? Vector3.UnitZ : -Vector3.UnitZ) : Vector3.UnitY;
        return new Camera(solid.Vertices.Aggregate(Vector3.Min), solid.Vertices.Aggregate(Vector3.Max), direction, size, false, up);
    }

    /// <summary>The ids at known places, by T-209's id order (radius, height and centre as given, angle 2 pi k / n at (r cos a, y, -r sin a)).</summary>
    public static (int Id, Vector3 At)[] Spots(ShapeKind k)
    {
        var (c, r, h) = (k.Centre, k.Radius, k.Height);
        var s = k.Size / 2;
        return k.Kind switch
        {
            "box" => [(0, c - s), (1, c + new Vector3(s.X, -s.Y, -s.Z)), (6, c + s)],
            "cylinder" => [(0, c + new Vector3(r, -h / 2, 0)), (k.Segments / 4, c + new Vector3(0, -h / 2, -r)), (k.Segments, c + new Vector3(r, 0, 0)), (k.Segments * k.Rings, c + new Vector3(r, h / 2, 0))],
            "cone" => [(0, c + new Vector3(r, -h / 2, 0)), (k.Segments * k.Rings, c + new Vector3(0, h / 2, 0))],
            _ => [(0, c - new Vector3(0, r, 0)), (1, c + new Vector3(r * MathF.Sin(MathF.PI / k.Rings), -r * MathF.Cos(MathF.PI / k.Rings), 0)), (1 + k.Segments * (k.Rings / 2 - 1), c + new Vector3(r, 0, 0)), (1 + k.Segments * (k.Rings - 1), c + new Vector3(0, r, 0))],
        };
    }

    /// <summary>
    /// The one face coloured: of the faces whose normal is nearest +X+Z (the first of those within 0.001 of the best), so a
    /// mirrored or upside-down camera puts it in the wrong place. The CARVE_SHAPES_BREAK=colour break predicts the next one.
    /// </summary>
    public static int ColouredFace(Vector3[] vertices, int[][] faces)
    {
        var want = Vector3.Normalize(new Vector3(1, 0, 1));
        var solid = new Solid(vertices, [.. faces.Select(f => (f, Array.Empty<int[]>()))]);
        var scores = Enumerable.Range(0, faces.Length).Select(f => Vector3.Dot(solid.Normal(f), want)).ToArray();
        return Array.FindIndex(scores, s => s >= scores.Max() - 1e-3f);
    }

    public static int Predicted(int face) => Is("colour") ? face + 1 : face;

    /// <summary>Every mesh in one solid, vertex and face ids offset by what comes before; the face offsets are returned with it.</summary>
    public static (Solid Solid, int[] FaceOffsets) Union(IReadOnlyList<(Vector3[] Vertices, int[][] Faces)> meshes)
    {
        var (vertices, faces, offsets) = (new List<Vector3>(), new List<(int[], int[][])>(), new List<int>());
        foreach (var (v, f) in meshes)
        {
            offsets.Add(faces.Count);
            var by = vertices.Count;
            vertices.AddRange(v);
            faces.AddRange(f.Select(l => (l.Select(i => i + by).ToArray(), Array.Empty<int[]>())));
        }

        return (new Solid([.. vertices], [.. faces]), [.. offsets]);
    }

    /// <summary>The faces joined across every edge that is not a seam, counted.</summary>
    public static int Islands(int[][] faces, IEnumerable<(int A, int B)> seams)
    {
        var parent = Enumerable.Range(0, faces.Length).ToArray();
        int Find(int x) => parent[x] == x ? x : parent[x] = Find(parent[x]);
        var seam = seams.Select(p => (Math.Min(p.A, p.B), Math.Max(p.A, p.B))).ToHashSet();
        var owner = new Dictionary<(int, int), int>();
        for (var f = 0; f < faces.Length; f++)
        {
            var loop = faces[f];
            for (var i = 0; i < loop.Length; i++)
            {
                var (a, b) = (loop[i], loop[(i + 1) % loop.Length]);
                var e = (Math.Min(a, b), Math.Max(a, b));
                if (seam.Contains(e)) continue;
                if (owner.TryGetValue(e, out var g)) parent[Find(f)] = Find(g); else owner[e] = f;
            }
        }

        return Enumerable.Range(0, faces.Length).Select(Find).Distinct().Count();
    }

    /// <summary>The mean of a face's outer-loop corners.</summary>
    public static Vector3 Centre(Solid solid, int face) =>
        solid.Faces[face].Loop.Aggregate(Vector3.Zero, (sum, v) => sum + solid.Vertices[v]) / solid.Faces[face].Loop.Length;

    /// <summary>Two points on each face (its centre, and 40% of the way from its first corner to the centre), then the guards where a ray should meet nothing.</summary>
    public static (string Name, Vector3 At)[] Probes(Solid solid)
    {
        var probes = new List<(string, Vector3)>();
        for (var f = 0; f < solid.Faces.Length; f++)
        {
            var loop = solid.Faces[f].Loop;
            var centre = Centre(solid, f);
            probes.Add(($"face {f}", centre));
            probes.Add(($"face {f}", Vector3.Lerp(solid.Vertices[loop[0]], centre, 0.6f)));
        }

        foreach (var k in Kinds)
        {
            var c = k.Centre;
            probes.Add(("outside", c + new Vector3(0, 0.75f, 0)));
            probes.Add(("outside", c + new Vector3(0, -0.75f, 0)));
            probes.Add(("outside", c + new Vector3(0.75f, 0, 0)));
            for (var a = 0; a < 8; a++)
            {
                probes.Add(("outside", c + new Vector3(0.9f * MathF.Cos(a * MathF.PI / 4), 0.1f, 0.9f * MathF.Sin(a * MathF.PI / 4))));
            }
        }

        probes.Add(("outside", new Vector3(-0.75f, 0, 0)));
        return [.. probes];
    }

    /// <summary>The live face whose normal is nearest +X+Z (the first within 0.001 of the best), so a mirrored or upside-down camera puts it in the wrong place.</summary>
    public static int SampleFace(Solid solid, Func<int, bool>? among = null)
    {
        var want = Vector3.Normalize(new Vector3(1, 0, 1));
        var live = Enumerable.Range(0, solid.Faces.Length).Where(f => !solid.IsDeleted(f) && (among?.Invoke(f) ?? true)).ToArray();
        var best = live.Max(f => Vector3.Dot(Vector3.Normalize(solid.Normal(f)), want));
        return live.First(f => Vector3.Dot(Vector3.Normalize(solid.Normal(f)), want) >= best - 1e-3f);
    }

    public static (string Name, Vector3 At)[] SampleProbes(Solid solid)
    {
        var probes = new List<(string, Vector3)>();
        for (var f = 0; f < solid.Faces.Length; f++)
        {
            if (solid.IsDeleted(f)) continue;
            var loop = solid.Faces[f].Loop;
            var centre = Centre(solid, f);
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
}
