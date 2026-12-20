namespace Carve.Scenario.Layered;

/// <summary>One stage of the layered crate: a class in its own file.</summary>
internal interface ILayeredStage
{
    Task RunAsync(LayeredRun run);
}

/// <summary>The stages, in the order they run. A later stage adds its own file and one line here.</summary>
internal static class LayeredStages
{
    public const string SelectionKey = "Layered:Stages";

    public static IReadOnlyList<ILayeredStage> All =>
    [
        new BuildStage(),
        new SeenStage(),
        new SavedStage(),
        new EditStage(),
        new LayerViewsStage(),
    ];

    /// <summary>The stages of one suite: none or <c>all</c> everything; anything else is refused.</summary>
    public static IReadOnlyList<ILayeredStage> For(string? selection) => selection switch
    {
        null or "" or "all" => All,
        _ => throw new ArgumentException($"{SelectionKey} is '{selection}': all"),
    };
}
