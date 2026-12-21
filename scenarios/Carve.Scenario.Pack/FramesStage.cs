using System.Numerics;
using Carve.Debug;
using static Carve.Scenario.Pack.PackWorld;
using static Carve.Scenario.Shed.Checks;

namespace Carve.Scenario.Pack;

/// <summary>
/// The terminal seen before the pack (T-354's frames 1 and 2): each mesh at its own checker size, and one tile in which the three meshes' islands lie over each other.
/// </summary>
internal sealed class BeforeFramesStage : IPackStage
{
    public async Task RunAsync(ScenarioDriver driver)
    {
        var terminal = new Terminal(Before);
        BeforeChecker = await driver.CaptureAsync("before-checker", new { mode = "checker", view = "front" });
        PackLook.Model(BeforeChecker, terminal, PackLook.Front, false);
        BeforeCells = CellSizes.Front(BeforeChecker, terminal);
        var door = CellSizes.Door(BeforeChecker, terminal);
        Console.Error.WriteLine($"PACK before-checker: cells in pixels: housing {BeforeCells.Housing}, deck {BeforeCells.Deck}, door {door}");
        Equal("before-checker: the housing's and the deck's cells differ past the tolerance", true, Math.Abs(BeforeCells.Housing.Mean - BeforeCells.Deck.Mean) > CellSizes.Tolerance);
        Equal("before-checker: the door's cells are under a third of the deck's and the housing's", true, door.Mean * 3 < Math.Min(BeforeCells.Housing.Mean, BeforeCells.Deck.Mean));

        // The break's file without the packed UVs: the terminal exported before the pack.
        if (Break == "glb-uvs-dropped") await CallTextAsync(driver, "export", new { path = Path.Combine(driver.RunFolder, "before.glb") });

        var tile = await driver.CaptureAsync("before-uvs", new { mode = "uvs", meshes = Packed });
        if (PackLook.Tile(tile, Before, 512) < 100) Note("before-uvs: under 100 probes stood on the hatch, so the overlaps are not shown");
    }
}

/// <summary>The terminal after the pack (frames 3 to 6): one checker size on every part, and the shared tile with no overlap between meshes.</summary>
internal sealed class AfterFramesStage : IPackStage
{
    public async Task RunAsync(ScenarioDriver driver)
    {
        var terminal = new Terminal(After);
        AfterChecker = await driver.CaptureAsync("after-checker", new { mode = "checker", view = "front" });
        PackLook.Model(AfterChecker, terminal, PackLook.Front, false);
        CellSizes.Hold(AfterChecker, terminal, PackLook.Front, CellSizes.Front(AfterChecker, terminal));

        var back = await driver.CaptureAsync("after-checker-back-left", new { mode = "checker", direction = new[] { -1.6, 1.2, -2.2 } });
        PackLook.Model(back, terminal, PackLook.BackLeft, false);
        CellSizes.Hold(back, terminal, PackLook.BackLeft, CellSizes.Back(back, terminal));

        // The white cell (uv 0, 0) lies after the pack on the housing's underside at its back right corner, where it overhangs the deck: seen only from below.
        var below = await driver.CaptureAsync("after-checker-below", new { mode = "checker", direction = new[] { 0.8, -0.5, -1.5 } });
        PackLook.Model(below, terminal, PackLook.Below, false, white: 10);

        foreach (var size in new[] { 512, 256, 1024 })
        {
            var tile = await driver.CaptureAsync(size == 512 ? "after-uvs" : $"after-uvs-{size}", new { mode = "uvs", meshes = Packed, size });
            PackLook.Tile(tile, After, size);
            Equal($"{tile.Name}: hatched pixels", 0, PackLook.Oranges(tile));
        }

        var target = new Vector3(0.10f, 0.13f, 0.07f);
        var doors = await driver.CaptureAsync("doors-close", new { mode = "checker", view = "front", zoom = 3, target = new[] { 0.10, 0.13, 0.07 } });
        PackLook.Model(doors, terminal, PackLook.Front, false, 3, target);
    }
}

/// <summary>The cells measured on the frames, in pixels (<see cref="PackLook.Cells"/>).</summary>
internal static class CellSizes
{
    internal sealed record Cells(double[] All)
    {
        public double Mean => All.Length == 0 ? 0 : All.Average();

        public override string ToString() => All.Length == 0 ? "none" : $"{Mean:F2} ({string.Join(", ", All.Select(c => c.ToString("F1")))})";
    }

    /// <summary>Two mean cell sizes are equal within this many pixels (a cell is about 81).</summary>
    public const double Tolerance = 2;

    /// <summary>The housing's and the deck's cells are one size, and it is the pack's: 128 texels of the 1024 tile at the reported density.</summary>
    public static void Hold(ScenarioFrame frame, Terminal terminal, Vector3 direction, (Cells Housing, Cells Deck) cells)
    {
        var packed = TileSize / 8 / Result.GetProperty("density").GetDouble() * PackLook.PerMetre(terminal, terminal.Camera(direction, 1, null));
        var (housing, deck) = Break == "cells-unequal" ? (BeforeCells.Housing.Mean, BeforeCells.Deck.Mean) : (packed, packed);
        Console.Error.WriteLine($"PACK {frame.Name}: cells in pixels: housing {cells.Housing}, deck {cells.Deck}, expected {housing:F2} and {deck:F2}");
        foreach (var (what, got, want) in new[] { ("the housing's cells", cells.Housing, housing), ("the deck's cells", cells.Deck, deck), ("the housing's cells against the deck's", cells.Housing, cells.Deck.Mean) })
        {
            if (got.All.Length < 3) Note($"{frame.Name}: {what}: only {got.All.Length} whole cells were measured");
            else if (Math.Abs(got.Mean - want) > Tolerance) Note($"{frame.Name}: {what} are {got.Mean:F1} px, expected {want:F1} within {Tolerance}");
        }
    }

    private static Cells Along(ScenarioFrame frame, Terminal terminal, Vector3 direction, string owner, Vector3 normal, IEnumerable<(Vector3 From, Vector3 To)> lines)
    {
        var (camera, face) = (terminal.Camera(direction, 1, null), terminal.Face(owner, normal));
        return new([.. lines.SelectMany(l => PackLook.Cells(frame, terminal, camera, face, l.From, l.To))]);
    }

    /// <summary>The housing's front and the deck's top in front of it, each on three lines along x.</summary>
    public static (Cells Housing, Cells Deck) Front(ScenarioFrame frame, Terminal terminal) =>
        (Along(frame, terminal, PackLook.Front, "housing", Vector3.UnitZ, new[] { 0.22f, 0.29f, 0.36f }.Select(y => (new Vector3(-0.19f, y, 0.05f), new Vector3(0.19f, y, 0.05f)))),
            Along(frame, terminal, PackLook.Front, "deck", Vector3.UnitY, new[] { 0.12f, 0.15f, 0.18f }.Select(z => (new Vector3(-0.24f, 0.05f, z), new Vector3(0.24f, 0.05f, z)))));

    /// <summary>Door_a's front, on three lines along x.</summary>
    public static Cells Door(ScenarioFrame frame, Terminal terminal) =>
        Along(frame, terminal, PackLook.Front, "door_a", Vector3.UnitZ, new[] { 0.09f, 0.10f, 0.11f }.Select(y => (new Vector3(0.03f, y, 0.07f), new Vector3(0.17f, y, 0.07f))));

    /// <summary>From the back left: the housing's left side and the deck's top beside it, along z.</summary>
    public static (Cells Housing, Cells Deck) Back(ScenarioFrame frame, Terminal terminal) =>
        (Along(frame, terminal, PackLook.BackLeft, "housing", -Vector3.UnitX, new[] { 0.15f, 0.25f, 0.35f }.Select(y => (new Vector3(-0.2f, y, -0.29f), new Vector3(-0.2f, y, 0.04f)))),
            Along(frame, terminal, PackLook.BackLeft, "deck", Vector3.UnitY, new[] { -0.232f, -0.225f, -0.218f }.Select(x => (new Vector3(x, 0.05f, -0.09f), new Vector3(x, 0.05f, 0.19f)))));
}
