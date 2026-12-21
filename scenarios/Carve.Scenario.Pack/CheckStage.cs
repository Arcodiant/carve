using Carve.Debug;
using static Carve.Scenario.Pack.PackWorld;
using static Carve.Scenario.Shed.Checks;

namespace Carve.Scenario.Pack;

/// <summary><c>check</c> after the pack: silent on the housing and the door, one UV-overlap warning on the deck naming its two end faces (the share is intended, and still warned of).</summary>
internal sealed class CheckStage : IPackStage
{
    public async Task RunAsync(ScenarioDriver driver)
    {
        foreach (var name in new[] { "housing", "door_a" })
        {
            var check = await CallJsonAsync(driver, "check", new { mesh = name });
            Equal($"check on {name}: warnings {check.GetProperty("warnings")}", 0, check.GetProperty("warnings").GetArrayLength());
            Equal($"check on {name}: problems", 0, check.GetProperty("problems").GetArrayLength());
        }

        var deck = await CallJsonAsync(driver, "check", new { mesh = "deck" });
        var (a, b) = DeckEnds(After["deck"]);
        var warnings = deck.GetProperty("warnings").EnumerateArray().Select(w => w.GetString() ?? "").ToArray();
        Equal($"check on deck: exactly one warning, got [{string.Join(" | ", warnings)}]", 1, warnings.Length);
        var text = warnings.FirstOrDefault() ?? "";
        var (lo, hi) = (Math.Min(a, b), Math.Max(a, b));
        Equal($"check on deck: the warning names faces[{lo}] and faces[{hi}] as overlapping UVs: {text}", true, text.Contains($"faces[{lo}]") && text.Contains($"faces[{hi}]") && text.Contains("UVs overlap"));
        Equal("check on deck: problems", 0, deck.GetProperty("problems").GetArrayLength());
    }
}
