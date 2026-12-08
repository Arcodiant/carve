using System.Numerics;
using Carve.Debug;
using static Carve.Scenario.Shapes.ShapesChecks;
using static Carve.Scenario.Shed.Checks;

namespace Carve.Scenario.Room;

/// <summary>
/// The stone room seen the way a game shows it, from inside (T-294): <c>render part</c> cutaways of <c>shell</c> from a high front and a high back-left direction, the
/// ceiling from below and at a low slant, the window with its glass (zoomed, from +z and at a slant), the door with its handle (from +x and from the front view), the niche
/// from inside, the checker look on the floor (the cells running on across the tile gaps through <c>uv_offset</c>) and on the north wall, and the wireframe of the north wall.
/// Every pixel of a lattice is worked by the ray test over the room's own geometry (<see cref="RoomSolid"/>) and held by <see cref="RoomLook"/>. Breaks of <c>CARVE_ROOM_BREAK</c>:
/// <c>mirror</c> predicts every camera from the far side, <c>uv-offset-ignored</c> predicts the tiles' cells without their offset, <c>niche-outward</c> predicts the niche wound outward.
/// </summary>
internal sealed class FramesStage : IRoomStage
{
    private static readonly Vector3 Window = new(2.2f, 1.5f, -0.2f);

    public async Task RunAsync(ScenarioDriver driver)
    {
        foreach (var (name, part, direction, view) in new (string, string, Vector3, string?)[]
        {
            ("cutaway-front", "shell", new(0.5f, 2.2f, 0.9f), null),
            ("cutaway-back-left", "shell", new(-0.5f, 2.2f, -0.9f), null),
            ("ceiling-below", "ceiling", new(0, -1, 0), "-y"),
            ("ceiling-slant", "ceiling", new(0.6f, -0.5f, 1), null),
            ("door-plus-x", "door_west", new(1, 0, 0), null),
            ("door-front", "door_west", new(1.6f, 1.2f, 2.2f), "front"),
            ("niche", "niche_east", new(-1, 0.4f, -0.5f), null),
        })
        {
            var room = await RoomSolid.OfAsync(driver, part);
            var frame = await ShotAsync(driver, room, $"room-{name}", part, direction, view, 1, null, null);
            RoomLook.Shaded(frame, room, RoomLook.CameraOf(room, direction), part == "shell" || part == "ceiling", name);
        }

        var glass = await RoomSolid.OfAsync(driver, "window_north");
        foreach (var (name, direction) in new[] { ("from-inside", new Vector3(0, 0, 1)), ("slant", new Vector3(0.7f, 0.3f, 1)) })
        {
            var frame = await ShotAsync(driver, glass, $"room-window-{name}", "window_north", direction, null, 2, Window, null);
            RoomLook.Shaded(frame, glass, RoomLook.CameraOf(glass, direction, 2, Window), false, "window " + name);
        }

        await FloorCheckerAsync(driver);
        await WallAsync(driver);
    }

    private static async Task<ScenarioFrame> ShotAsync(ScenarioDriver driver, RoomSolid room, string name, string part, Vector3 direction, string? view, float zoom, Vector3? target, string? mode)
    {
        var args = new Dictionary<string, object> { ["part"] = part };
        if (view is null) args["direction"] = Arr(direction); else args["view"] = view;
        if (zoom != 1) args["zoom"] = zoom;
        if (target is { } t) args["target"] = Arr(t);
        if (mode is not null) args["mode"] = mode;
        var frame = await driver.CaptureAsync(name, args);
        CaptionHas(frame, $"part {part}");
        CaptionHas(frame, $"{room.VertexCount} vertices, {room.Solid.Faces.Length} faces");
        if (zoom != 1) CaptionHas(frame, $"zoom {zoom}");
        if (mode is not null) CaptionHas(frame, mode);
        return frame;
    }

    /// <summary>The floor from above: every tile's top reads the hue of the cell its UV names, the offset of its position added, so the cells run on across the gaps.</summary>
    private static async Task FloorCheckerAsync(ScenarioDriver driver)
    {
        var floor = await RoomSolid.OfAsync(driver, "floor");
        var direction = new Vector3(0.15f, 1, 0.25f);
        var frame = await ShotAsync(driver, floor, "room-floor-checker", "floor", direction, null, 1, null, "checker");
        var camera = RoomLook.CameraOf(floor, direction);
        RoomLook.Checker(frame, floor, camera, f =>
        {
            if (!floor.Owners[f].StartsWith("tile_") || floor.Solid.Normal(f).Y < 0.99f) return null;
            var at = floor.Owners[f].Split('_');
            var (i, j) = (float.Parse(at[1]), float.Parse(at[2]));
            var offset = RoomSpec.Is("uv-offset-ignored") ? Vector2.Zero : new Vector2(i * 0.5f, j * 0.5f);
            // The tile is a prism of outline (0,0) (0.48,0) (0.48,0.03) (0,0.03) and depth 0.48: its top is the third side, u = 0.48 + 0.03 + (0.48 - x), v = -z, in the tile's own metres.
            return p => new Vector2(0.99f - (p.X - i * 0.5f), -(p.Z - j * 0.5f)) + offset;
        }, 150, "the floor's tiles");
    }

    /// <summary>The north wall from inside: checker (its front face, u = x, v = -y in the wall's metres) and wireframe (the opening's reveals).</summary>
    private static async Task WallAsync(ScenarioDriver driver)
    {
        var wall = await RoomSolid.OfAsync(driver, "wall_north");
        var direction = new Vector3(0.35f, 0.25f, 1);
        var frame = await ShotAsync(driver, wall, "room-wall-checker", "wall_north", direction, null, 1, null, "checker");
        var camera = RoomLook.CameraOf(wall, direction);
        var inner = Enumerable.Range(0, wall.Solid.Faces.Length).Single(f => Vector3.Dot(wall.Solid.Normal(f), Vector3.UnitZ) > 0.99f && MathF.Abs(wall.Solid.Vertices[wall.Solid.Faces[f].Loop[0]].Z) < 1e-4f);
        RoomLook.Checker(frame, wall, camera, f => f == inner ? p => new Vector2(p.X + 0.4f, -p.Y) : null, 100, "the north wall's inner face");

        var wire = await ShotAsync(driver, wall, "room-wall-wireframe", "wall_north", direction, null, 1, null, "wireframe");
        RoomLook.Wire(wire, wall, RoomLook.CameraOf(wall, direction), "the north wall's wireframe");
    }
}
