namespace Carve.Scenario.Labels;

/// <summary>One stage of the labelled key and screen: a class in its own file.</summary>
internal interface ILabelsStage
{
    Task RunAsync(LabelsRun run);
}

/// <summary>The stages, in the order they run. A later stage adds its own file and one line here.</summary>
internal static class LabelsStages
{
    public static IReadOnlyList<ILabelsStage> All =>
    [
        new BuildStage(),
        new SeenStage(),
        new RelabelStage(),
        new SavedStage(),
    ];
}
