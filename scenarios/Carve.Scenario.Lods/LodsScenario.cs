using Carve.Debug;
using Carve.Extensibility;
using Microsoft.Extensions.DependencyInjection;
using static Carve.Scenario.Shed.Checks;

namespace Carve.Scenario.Lods;

/// <summary>Registers the scenario, as every scenario extension does.</summary>
public sealed class LodsExtension : ICarveExtension
{
    public void ConfigureHost(CarveHostBuilderContext context) => context.Services.AddSingleton<IScenario, LodsScenario>();

    public void OnStarted(IServiceProvider services)
    {
    }
}

/// <summary>
/// M-12 through the real tools: M-9's rover (<c>samples/rover.carve</c>, copied beside the scenario) refined to level 2 and given three
/// LODs and a collision level, then seen at every LOD and in the comparison render, each pixel judged against the geometry
/// <c>get_mesh</c> gives, placed by <c>RoverSpec</c>'s tree and cut by <c>RoverLodsSpec</c>'s LODs, apart from the product. Stages, in
/// order, each in <c>LodsStages.cs</c>: build, frames, compare, saved. The run folder holds <c>frames/</c>, <c>user-data/</c>,
/// <c>run.json</c> and <c>lods/rover-lods.carve</c>, the model as saved. <c>CARVE_LODS_BREAK</c> makes it wrong on purpose (<c>breaks.tsv</c>).
/// </summary>
public sealed class LodsScenario : IScenario
{
    public async Task RunAsync(ScenarioDriver driver)
    {
        var world = await LodsStages.BuildAsync(driver);
        var frames = await LodsStages.FramesAsync(driver, world);
        await LodsStages.CompareAsync(driver, world, frames);
        await LodsStages.SavedAsync(driver, frames);
        await LodsExport.RunAsync(driver);

        await File.WriteAllLinesAsync(Path.Combine(driver.RunFolder, "judge.txt"), LodsJudge.Report);

        if (Failures.Count > 0)
            driver.Fail($"{Failures.Count} check(s) failed:\n" + string.Join("\n", Failures.Select(f => "  " + f)));
    }
}
