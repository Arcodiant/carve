using Carve.Debug;

namespace Carve.Scenario.Shapes;

/// <summary>One stage of the shapes: a class in its own file, starting from its own <c>primitive</c> calls.</summary>
internal interface IShapesStage
{
    Task RunAsync(ScenarioDriver driver);
}

/// <summary>The stages, in the order they run. A later stage adds its own file and one line here.</summary>
internal static class ShapesStages
{
    public static readonly IReadOnlyList<IShapesStage> All =
    [
        new PrimitivesStage(),
        new TurnStage(),
        new MirrorStage(),
        new SamplesStage(),
        new WallStage(),
<<<<<<< HEAD
        new PrismStage(),
=======
        new SweepStage(),
>>>>>>> d724e5f6 (T-286: the sweep tool)
    ];
}
