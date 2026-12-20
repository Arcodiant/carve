using Carve.Debug;
using Carve.Extensibility;
using Microsoft.Extensions.DependencyInjection;
using static Carve.Scenario.Shed.Checks;

namespace Carve.Scenario.Finish;

/// <summary>Registers the scenario, as every scenario extension does.</summary>
public sealed class FinishExtension : ICarveExtension
{
    public void ConfigureHost(CarveHostBuilderContext context) => context.Services.AddSingleton<IScenario, FinishScenario>();

    public void OnStarted(IServiceProvider services)
    {
    }
}

/// <summary>
/// M-14 as a game would see it: the crate and the rover finished through the tools, before and after in frames worked from the geometry
/// (<see cref="FinishJudge"/>), exported, and drawn again through <c>render_glb</c> (the run folder's <c>game/Content/models</c> is what
/// the viewer and the load checks read). CARVE_FINISH_BREAK makes a stage wrong on purpose (<see cref="FinishBreak"/>).
/// </summary>
public sealed class FinishScenario : IScenario
{
    public async Task RunAsync(ScenarioDriver driver)
    {
        Directory.CreateDirectory(Path.Combine(driver.RunFolder, "work"));
        Directory.CreateDirectory(Path.Combine(driver.RunFolder, "game", "Content", "models"));
        await FinishStages.RunAsync(driver);
        if (Failures.Count > 0)
            driver.Fail($"{Failures.Count} check(s) failed:\n" + string.Join("\n", Failures.Select(f => "  " + f)));
    }
}
