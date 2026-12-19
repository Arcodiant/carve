using Carve.Debug;
using Carve.Extensibility;
using Microsoft.Extensions.DependencyInjection;

namespace Carve.Scenario.Measure;

/// <summary>Registers the scenario, as every scenario extension does.</summary>
public sealed class MeasureExtension : ICarveExtension
{
    public void ConfigureHost(CarveHostBuilderContext context) => context.Services.AddSingleton<IScenario, MeasureScenario>();

    public void OnStarted(IServiceProvider services)
    {
    }
}

/// <summary>M-11 end to end on the rover: the stages of <see cref="MeasureStages.All"/> in order; a failed check is noted and the run fails at its end with all of them.</summary>
public sealed class MeasureScenario : IScenario
{
    public async Task RunAsync(ScenarioDriver driver)
    {
        foreach (var stage in MeasureStages.All) await stage.RunAsync(driver);

        if (Run.Failures.Count > 0)
            driver.Fail($"{Run.Failures.Count} check(s) failed:\n" + string.Join("\n", Run.Failures.Select(f => "  " + f)));
    }
}
