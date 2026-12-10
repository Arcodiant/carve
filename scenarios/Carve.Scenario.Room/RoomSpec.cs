namespace Carve.Scenario.Room;

/// <summary>One part of the room as agreed (the person, 2026-12-02), worked apart from the product: its place, its parent, what it is an instance of, and its owner mesh's counts and local bounds.</summary>
internal sealed record SpecPart(string Name, string? Parent, double[] Translation, bool Turned, string? InstanceOf, bool Keep, double[] UvOffset,
    int Vertices, int Faces, double[]? Min, double[]? Max);

/// <summary>
/// The room's tree worked from the sketch, not from the product: metres, y up, interior x 0..6, z 0..4, 3.0 high, walls 0.4 thick outside it.
/// <c>CARVE_ROOM_BREAK</c> damages the prediction (never the product); six breaks in all. The tree's three are here: <c>beam-not-instanced</c>, <c>tile-offset-ignored</c>, <c>glass-misnamed</c>;
/// the frame's three (<c>mirror</c>, <c>uv-offset-ignored</c>, <c>niche-outward</c>) are in <c>FramesStage</c>.
/// A turned part is the script's rotation of -90 degrees about y: a local (x, y, z) stands at (-z, y, x).
/// </summary>
internal static class RoomSpec
{
    public static readonly string? Break = Environment.GetEnvironmentVariable("CARVE_ROOM_BREAK") is { Length: > 0 } b ? b : null;

    private static readonly double[] Zero = [0, 0, 0], NoUv = [0, 0];

    /// <summary>The part names of the beams, as the script names them.</summary>
    public static IEnumerable<string> Beams => Enumerable.Range(1, 5).Select(i => "beam_" + i);

    public static readonly IReadOnlyList<SpecPart> Parts = Build();

    private static List<SpecPart> Build()
    {
        var parts = new List<SpecPart>();
        void Empty(string name, string? parent) => parts.Add(new SpecPart(name, parent, Zero, false, null, false, NoUv, 0, 0, null, null));
        void Owner(string name, string parent, double[] at, bool turned, int v, int f, double[] min, double[] max, bool keep = false) =>
            parts.Add(new SpecPart(name, parent, at, turned, null, keep, NoUv, v, f, min, max));

        Empty("room", null);
        Empty("shell", "room");
        Empty("walls", "shell");
        // Walls: 6.8 long (the corners are in the north and south walls), 3.0 high, centred on their line (z -0.4..0 for north).
        // An opening is a hole through the front and back (8 more vertices, 4 more faces) or a notch for a door (4 more outline points, 3 more faces).
        Owner("wall_north", "walls", [-0.4, 0, -0.2], false, 16, 10, [0, 0, -0.2], [6.8, 3, 0.2]);
        Owner("wall_south", "walls", [-0.4, 0, 4.2], false, 8, 6, [0, 0, -0.2], [6.8, 3, 0.2]);
        Owner("wall_west", "walls", [-0.2, 0, 0], true, 16, 10, [0, 0, -0.2], [4, 3, 0.2]);
        Owner("wall_east", "walls", [6.2, 0, 0], true, 16, 10, [0, 0, -0.2], [4, 3, 0.2]);
        Empty("floor", "shell");
        // 12 x 8 tiles at 0.5 m pitch, each 0.48 square and 0.03 high; the UV offset is the position on x and z.
        for (var i = 0; i < 12; i++)
        {
            for (var j = 0; j < 8; j++)
            {
                var name = $"tile_{i}_{j}";
                var uv = Break == "tile-offset-ignored" ? NoUv : new[] { i * 0.5, j * 0.5 };
                parts.Add(i == 0 && j == 0
                    ? new SpecPart(name, "floor", Zero, false, null, false, NoUv, 8, 6, [0, 0, 0], [0.48, 0.03, 0.48])
                    : new SpecPart(name, "floor", [i * 0.5, 0, j * 0.5], false, "tile_0_0", false, uv, 8, 6, [0, 0, 0], [0.48, 0.03, 0.48]));
            }
        }

        // The window: a frame (4 sides x 4 outline points) and one mullion, 0.04 deep; the pane fills the 1.2 x 1.4 opening, centred in the frame's depth.
        Owner("window_north", "shell", [2.0, 1.7, -0.22], false, 24, 22, [-0.6, -0.7, 0], [0.6, 0.7, 0.04]);
        Owner(Break == "glass-misnamed" ? "window_north/pane" : "window_north/glass", "window_north", [0, 0, 0.015], false, 8, 6, [-0.6, -0.7, 0], [0.6, 0.7, 0.01]);
        // The door slab, 1.0 x 2.1 x 0.05, centred in the west wall; its handle: three path points, a square outline, two segments of four sides and two caps.
        Owner("door_west", "shell", [-0.175, 0, 2.8], true, 8, 6, [-0.5, 0, 0], [0.5, 2.1, 0.05], keep: true);
        Owner("door_west/handle", "door_west", [0.35, 1, 0], false, 12, 10, [-0.12, -0.015, -0.085], [0.015, 0.015, 0]);
        Owner("niche_east", "shell", [6.4, 1.0, 1.2], true, 8, 6, [-0.4, 0, 0], [0.4, 1, 0.4]);
        Empty("ceiling", "room");
        Owner("ceiling_boards", "ceiling", [-0.4, 3.0, -0.4], false, 8, 6, [0, 0, 0], [6.8, 0.1, 4.8]);
        // Five beams 0.20 x 0.25 at x = 1..5, y 2.75..3.0, running z 0..4: beam_1 owns the mesh and the rest are its instances.
        for (var i = 1; i <= 5; i++)
        {
            parts.Add(new SpecPart("beam_" + i, "ceiling", [i, 2.75, 0], false, i == 1 || Break == "beam-not-instanced" ? null : "beam_1", false, NoUv, 8, 6, [-0.1, 0, 0], [0.1, 0.25, 4]));
        }

        return parts;
    }

    /// <summary>The meshes that have a mesh of their own (each owner), in the order the script makes them.</summary>
    public static IEnumerable<SpecPart> Owners => Parts.Where(p => p.InstanceOf is null && p.Vertices > 0);

    /// <summary>A part's world bounds: its local box's corners turned and moved by each part above it.</summary>
    public static (double[] Min, double[] Max) World(SpecPart part)
    {
        var corners = new List<double[]>();
        foreach (var x in new[] { part.Min![0], part.Max![0] })
        {
            foreach (var y in new[] { part.Min[1], part.Max[1] })
            {
                foreach (var z in new[] { part.Min[2], part.Max[2] })
                {
                    corners.Add([x, y, z]);
                }
            }
        }

        for (var at = part; at is not null; at = ParentOf(at))
        {
            corners = [.. corners.Select(c => at.Turned ? new[] { -c[2], c[1], c[0] } : c).Select(c => new[] { c[0] + at.Translation[0], c[1] + at.Translation[1], c[2] + at.Translation[2] })];
        }

        return ([.. Enumerable.Range(0, 3).Select(k => corners.Min(c => c[k]))], [.. Enumerable.Range(0, 3).Select(k => corners.Max(c => c[k]))]);
    }

    private static SpecPart? ParentOf(SpecPart part) => part.Parent is { } p ? Parts.Single(s => s.Name == p) : null;

    /// <summary>True when <c>CARVE_ROOM_BREAK</c> names <paramref name="name"/>.</summary>
    public static bool Is(string name) => Break == name;

    /// <summary>The parts of <paramref name="root"/> and under it that have geometry (an owner or an instance), in the tree's order.</summary>
    public static IEnumerable<SpecPart> Drawn(string root) => Parts.Where(p => p.Vertices > 0 && Under(p, root));

    private static bool Under(SpecPart part, string root)
    {
        for (var at = part; at is not null; at = ParentOf(at))
        {
            if (at.Name == root) return true;
        }

        return false;
    }

    /// <summary>A point of <paramref name="part"/>'s mesh in the room: turned and moved by each part from it up.</summary>
    public static System.Numerics.Vector3 ToWorld(SpecPart part, System.Numerics.Vector3 p)
    {
        for (var at = part; at is not null; at = ParentOf(at))
        {
            if (at.Turned) p = new(-p.Z, p.Y, p.X);
            p += new System.Numerics.Vector3((float)at.Translation[0], (float)at.Translation[1], (float)at.Translation[2]);
        }

        return p;
    }
}
