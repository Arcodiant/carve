using Carve.Debug;
using Carve.Extensibility;
using Microsoft.Extensions.DependencyInjection;
using static Carve.Scenario.Shed.Checks;

namespace Carve.Scenario.Shapes;

/// <summary>Registers the scenario, as every scenario extension does.</summary>
public sealed class ShapesExtension : ICarveExtension
{
    public void ConfigureHost(CarveHostBuilderContext context) => context.Services.AddSingleton<IScenario, ShapesScenario>();

    public void OnStarted(IServiceProvider services)
    {
    }
}

/// <summary>
/// The shape tools, one stage after another in the order of <see cref="ShapesStages.All"/>. A failed check is noted and
/// the run goes on; the run fails at its end with every failure of every stage.
/// </summary>
public sealed class ShapesScenario : IScenario
{
    public async Task RunAsync(ScenarioDriver driver)
    {
        foreach (var stage in ShapesStages.All)
        {
            await stage.RunAsync(driver);
        }

        foreach (var (key, p) in ShapesChecks.Weakest.OrderBy(k => k.Key))
        {
            Console.Error.WriteLine($"PEAK {key}: weakest brightest pixel ({p.R}, {p.G}, {p.B})");
        }

        if (Failures.Count > 0)
        {
            driver.Fail($"{Failures.Count} check(s) failed:\n" + string.Join("\n", Failures.Select(f => "  " + f)));
        }
    }
}
