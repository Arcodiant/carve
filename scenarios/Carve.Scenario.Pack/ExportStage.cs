using System.Globalization;
using System.Text;
using Carve.Debug;
using static Carve.Scenario.Pack.PackWorld;
using static Carve.Scenario.Shed.Checks;

namespace Carve.Scenario.Pack;

/// <summary>
/// The terminal exported into <c>game/Content/models/terminal.glb</c>, and <c>packed-corners.tsv</c> beside the run's files: every live face corner's world position and UV
/// (door_b is door_a 0.06 m higher), which the load checks of <c>tests/Carve.PackLoad.Tests</c> hold the loader's <c>TEXCOORD_0</c> equal to.
/// </summary>
internal sealed class ExportStage : IPackStage
{
    public async Task RunAsync(ScenarioDriver driver)
    {
        var models = Directory.CreateDirectory(Path.Combine(driver.RunFolder, "game", "Content", "models")).FullName;
        var result = await CallTextAsync(driver, "export", new { path = Path.Combine(models, "terminal.glb") });
        await File.WriteAllTextAsync(Path.Combine(driver.RunFolder, "export-result.txt"), result);
        if (result.Contains("warning", StringComparison.OrdinalIgnoreCase) || !result.Contains("terminal.glb")) driver.Fail($"export: expected a clean report of terminal.glb, got: {result}");

        var tsv = new StringBuilder();
        string N(float x) => x.ToString("R", CultureInfo.InvariantCulture);
        foreach (var (name, lift) in new[] { ("housing", 0f), ("deck", 0f), ("door_a", 0f), ("door_a", 0.06f) })
        {
            var mesh = After[name];
            for (var f = 0; f < mesh.F.Length; f++)
            {
                for (var i = 0; i < mesh.F[f].Length; i++)
                {
                    var (p, uv) = (mesh.V[mesh.F[f][i]], mesh.Uv[f][i]);
                    tsv.AppendJoin('\t', N(p.X), N(p.Y + lift), N(p.Z), N(uv.X), N(uv.Y)).Append('\n');
                }
            }
        }

        await File.WriteAllTextAsync(Path.Combine(driver.RunFolder, "packed-corners.tsv"), tsv.ToString());
    }
}
