using Carve.Debug;
using Carve.Extensibility;
using Microsoft.Extensions.DependencyInjection;
using static Carve.Scenario.Shed.Checks;

namespace Carve.Scenario.Pack;

/// <summary>Registers the scenario, as every scenario extension does.</summary>
public sealed class PackExtension : ICarveExtension
{
    public void ConfigureHost(CarveHostBuilderContext context) => context.Services.AddSingleton<IScenario, PackScenario>();

    public void OnStarted(IServiceProvider services)
    {
    }
}

/// <summary>One stage of the terminal.</summary>
internal interface IPackStage
{
    Task RunAsync(ScenarioDriver driver);
}

/// <summary>The stages, in the order they run. A failed check is noted and the run goes on; the run fails at its end with all of them.</summary>
public sealed class PackScenario : IScenario
{
    private static readonly IPackStage[] All = [new BuildStage(), new BeforeFramesStage(), new PackStage(), new AfterFramesStage(), new CheckStage(), new RefusedStage(), new SavedStage(), new ExportStage(), new GlbFramesStage()];

    public async Task RunAsync(ScenarioDriver driver)
    {
        foreach (var stage in All)
        {
            await stage.RunAsync(driver);
        }

        if (Failures.Count > 0)
        {
            driver.Fail($"{Failures.Count} check(s) failed:\n" + string.Join("\n", Failures.Select(f => "  " + f)));
        }
    }
}
