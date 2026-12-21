using Carve.Debug;
using static Carve.Scenario.Pack.PackWorld;
using static Carve.Scenario.Shed.Checks;

namespace Carve.Scenario.Pack;

/// <summary>Saved, compared byte for byte with <c>samples/terminal-parts.carve</c>, and reopened with its UVs and parts as they were.</summary>
internal sealed class SavedStage : IPackStage
{
    public async Task RunAsync(ScenarioDriver driver)
    {
        var path = Path.Combine(driver.RunFolder, "terminal-parts.carve");
        await CallTextAsync(driver, "save", new { path });
        // Noted, not thrown, so a break's table still lists every check it fails.
        byte[] sample = await File.ReadAllBytesAsync(Sample("terminal-parts.carve")), saved = await File.ReadAllBytesAsync(path);
        Equal($"terminal-parts.carve ({saved.Length} bytes) equal byte for byte to samples/terminal-parts.carve ({sample.Length} bytes)", true, sample.SequenceEqual(saved));

        var parts = await CallTextAsync(driver, "get_parts", new { });
        await CallJsonAsync(driver, "open", new { path });
        Equal("the reopened terminal's parts are the saved terminal's", parts, await CallTextAsync(driver, "get_parts", new { }));
        await SameUvs(driver, "after the reopen", After);
    }
}
