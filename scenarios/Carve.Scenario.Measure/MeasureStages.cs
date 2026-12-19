using Carve.Debug;

namespace Carve.Scenario.Measure;

/// <summary>One stage of the measure scenario: a class in its own file.</summary>
internal interface IMeasureStage
{
    Task RunAsync(ScenarioDriver driver);
}

/// <summary>The stages, in the order they run. A later stage adds its file and one line here.</summary>
internal static class MeasureStages
{
    public static readonly IReadOnlyList<IMeasureStage> All =
    [
        new DeclareStage(),
        new MeasureStage(),
        new BreakStage(),
        new ScriptStage(),
        new SavedStage(),
    ];
}
