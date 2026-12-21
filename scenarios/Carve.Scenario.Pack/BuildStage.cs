using System.Numerics;
using Carve.Debug;
using static Carve.Scenario.Pack.PackWorld;
using static Carve.Scenario.Shed.Checks;

namespace Carve.Scenario.Pack;

/// <summary>
/// The terminal as agreed (M-44's sketch, metres): a deck, a housing and a door that a second door instances 0.06 higher, one checker material on
/// all three; each mesh seamed on every edge and unwrapped alone into [0, 1], then the deck's two end faces laid into one rectangle, each from its own side.
/// </summary>
internal sealed class BuildStage : IPackStage
{
    public async Task RunAsync(ScenarioDriver driver)
    {
        var here = Path.GetDirectoryName(typeof(BuildStage).Assembly.Location) ?? AppContext.BaseDirectory;
        var textures = Directory.CreateDirectory(Path.Combine(driver.RunFolder, "textures")).FullName;
        File.Copy(Path.Combine(here, "textures", "checker.png"), Path.Combine(textures, "checker.png"), true);

        // x -0.25..0.25, y 0..0.05, z -0.10..0.20; x -0.20..0.20, y 0.05..0.40, z -0.30..0.05; x 0.02..0.18, y 0.08..0.12, z 0.05..0.07.
        await CallJsonAsync(driver, "primitive", new { kind = "box", name = "deck", size = new[] { 0.5, 0.05, 0.3 }, centre = new[] { 0.0, 0.025, 0.05 } });
        await CallJsonAsync(driver, "primitive", new { kind = "box", name = "housing", size = new[] { 0.4, 0.35, 0.35 }, centre = new[] { 0.0, 0.225, -0.125 } });
        await CallJsonAsync(driver, "primitive", new { kind = "box", name = "door_a", size = new[] { 0.16, 0.04, 0.02 }, centre = new[] { 0.10, 0.10, 0.06 } });
        await CallJsonAsync(driver, "define_part", new { part = "door_a", keep = true });
        await CallJsonAsync(driver, "define_part", new { part = "door_b", instance_of = "door_a", translation = new[] { 0.0, 0.06, 0.0 }, keep = true });
        await CallJsonAsync(driver, "define_material", new { name = "checker", base_colour_texture = Path.Combine(textures, "checker.png") });

        foreach (var name in Packed)
        {
            var mesh = await ReadAsync(driver, name);
            Equal($"{name}: the box's vertices and faces", (8, 6), (mesh.V.Length, mesh.F.Length));
            await CallJsonAsync(driver, "set_material", new { material = "checker", mesh = name, faces = Enumerable.Range(0, 6).ToArray() });
            var edges = mesh.F.SelectMany(l => l.Select((v, i) => new[] { Math.Min(v, l[(i + 1) % l.Length]), Math.Max(v, l[(i + 1) % l.Length]) })).DistinctBy(e => (e[0], e[1])).ToArray();
            Equal($"{name}: the box's edges", 12, edges.Length);
            await CallJsonAsync(driver, "mark_edges", new { mesh = name, edges, seam = true });
            var unwrapped = await CallJsonAsync(driver, "unwrap", new { mesh = name });
            Equal($"{name}: unwrap's islands", 6, unwrapped.GetProperty("islands").GetInt32());
        }

        // The deck's end faces, each projected into the same rectangle from its own outward side, so the two stand stacked and neither is mirrored.
        var deck = await ReadAsync(driver, "deck");
        var (negative, positive) = DeckEnds(deck);
        foreach (var (face, view) in new[] { (negative, "-x"), (positive, "+x") })
        {
            await CallJsonAsync(driver, "project_uvs", new { mesh = "deck", method = "planar", view, faces = new[] { face }, into = new[] { 0.0, 0.0, 0.3, 0.05 } });
        }

        Before = await ReadAllAsync(driver);
        Equal("the deck's end faces are two of six", true, negative != positive && Before["deck"].Uv.Count == 6);
        Console.Error.WriteLine($"pack: deck end faces {negative} (x -0.25) and {positive} (x +0.25)");
    }
}
