using Carve.Debug;

namespace Carve.Scenario.Cuts;

/// <summary>One stage of the cuts: a class in its own file, starting from its own <c>define_mesh</c>.</summary>
internal interface ICutsStage
{
    Task RunAsync(ScenarioDriver driver);
}

/// <summary>The stages, in the order they run. A later cut adds its own file and one line here.</summary>
internal static class CutsStages
{
    public static readonly IReadOnlyList<ICutsStage> All =
    [
        new HolesStage(),
        new DeleteStage(),
        new MergeBridgeStage(),
        new PlaneCutStage(),
        new LoopCutStage(),
        new KnifeStage(),
        new DisplaceStage(),
        new TessellateStage(),
        new BevelStage(),
        new RoundsStage(),
        new AnyVertexStage(),
        new SolidifyStage(),
        new BulgeStage(),
        new DishStage(),
        new DecimateStage(),
        new RefineStage(),
        new FlipStage(),
        new FeatureStage(),
        new WornEdgesStage(),
    ];

    /// <summary>The key of the configuration (<c>--Cuts:Stages=</c> on the command line) that picks a suite's share of the run (T-395); unset runs everything.</summary>
    public const string SelectionKey = "Cuts:Stages";

    /// <summary>The stages of one suite: <c>base</c> every stage but the bulge and the dish, <c>bulge</c> and <c>dish</c> those two alone; none or <c>all</c> every stage; anything else is refused.</summary>
    public static IReadOnlyList<ICutsStage> For(string? selection) => selection switch
    {
        "base" => [.. All.Where(s => s is not (BulgeStage or DishStage))],
        "bulge" => [.. All.Where(s => s is BulgeStage)],
        "dish" => [.. All.Where(s => s is DishStage)],
        null or "" or "all" => All,
        _ => throw new ArgumentException($"{SelectionKey} is '{selection}': one of base, bulge, dish, all"),
    };
}
