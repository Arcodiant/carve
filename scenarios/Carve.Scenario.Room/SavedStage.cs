using Carve.Debug;
using static Carve.Scenario.Room.RoomWorld;
using static Carve.Scenario.Shed.Checks;

namespace Carve.Scenario.Room;

/// <summary>Saved as version 13, compared byte for byte with the committed sample, and reopened.</summary>
internal sealed class SavedStage : IRoomStage
{
    public async Task RunAsync(ScenarioDriver driver)
    {
        var before = await CallTextAsync(driver, "get_parts", new { });
        var path = Path.Combine(driver.RunFolder, "stone-room.carve");
        await CallTextAsync(driver, "save", new { path });
        var bytes = await File.ReadAllBytesAsync(path);
        Equal("the file's version", true, System.Text.Encoding.UTF8.GetString(bytes, 0, 40).Contains("\"carve\": 13", StringComparison.Ordinal));
        driver.AssertBytesEqual("stone-room.carve against samples/stone-room.carve", await File.ReadAllBytesAsync(Sample("stone-room.carve")), bytes);

        var opened = await CallJsonAsync(driver, "open", new { path });
        Equal("a reopened file with its script unchanged names nothing out of date", false, opened.TryGetProperty("out_of_date", out _));
        Equal("the reopened room's parts are the saved room's", before, await CallTextAsync(driver, "get_parts", new { }));
        await TreeIs(driver, "after the reopen", s => s);
    }
}
