using Carve.Debug;
using Carve.Extensibility;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Carve.Scenario.Layered;

/// <summary>Registers the scenario, as every scenario extension does.</summary>
public sealed class LayeredExtension : ICarveExtension
{
    public void ConfigureHost(CarveHostBuilderContext context) => context.Services.AddSingleton<IScenario, LayeredScenario>();

    public void OnStarted(IServiceProvider services)
    {
    }
}

/// <summary>
/// M-30's layered crate through the real tools, one stage after another in the order of <see cref="LayeredStages.All"/>. A failed check is
/// noted and the run goes on; the run fails at its end with every failure. <c>CARVE_LAYERED_BREAK</c> makes it wrong on purpose
/// (<see cref="LayeredRun.Break"/>), and it must then fail.
/// </summary>
public sealed class LayeredScenario(IConfiguration configuration) : IScenario
{
    public async Task RunAsync(ScenarioDriver driver)
    {
        var run = new LayeredRun(driver);
        try
        {
            foreach (var stage in LayeredStages.For(configuration[LayeredStages.SelectionKey]))
            {
                await stage.RunAsync(run);
            }
        }
        finally
        {
            File.WriteAllLines(Path.Combine(driver.RunFolder, "measured.txt"), run.Log);
            File.WriteAllLines(Path.Combine(driver.RunFolder, "failures.txt"), [$"{run.Failures.Count} check(s) failed", .. run.Failures]);
        }

        if (run.Failures.Count > 0)
        {
            driver.Fail($"{run.Failures.Count} check(s) failed:\n" + string.Join("\n", run.Failures.Select(f => "  " + f)));
        }
    }
}

/// <summary>What the stages share: the driver, the scenario's own files, the numbers measured and the failures noted so far.</summary>
internal sealed class LayeredRun(ScenarioDriver driver)
{
    /// <summary>
    /// The break table's switch: <c>mask-swap</c> (the two layers' mask texels exchanged in the checks), <c>mirror</c> (the checks' camera mirrored
    /// top to bottom) or <c>layer-off-by-one</c> (each frame is asked for the next layer, the checks still expecting this one) make the scenario
    /// wrong on purpose, and it must then fail.
    /// </summary>
    public static readonly string? Break = Environment.GetEnvironmentVariable("CARVE_LAYERED_BREAK") is { Length: > 0 } b ? b : null;

    public ScenarioDriver Driver { get; } = driver;

    public List<string> Failures { get; } = [];

    public List<string> Log { get; } = [];

    /// <summary>The folder the scenario's own files were copied with it into: the crate and its graphs.</summary>
    public string Here { get; } = Path.GetDirectoryName(typeof(LayeredRun).Assembly.Location) ?? AppContext.BaseDirectory;

    /// <summary>The crate's faces the build chose: the 16 planks (the middle row but for the posts) and the 8 painted.</summary>
    public int[] Planks { get; set; } = [];

    public int[] Paint { get; set; } = [];

    public string InRun(string file) => Path.Combine(Driver.RunFolder, file);

    /// <summary>The frames of the seen stage by name, and the arguments each was drawn with, for the later stages to compare with and draw again.</summary>
    public Dictionary<string, ScenarioFrame> Frames { get; } = [];

    public Dictionary<string, object> Shots { get; } = [];

    public void Note(string failure) => Failures.Add(failure);

    public void AtLeast(string what, double a, double b, double margin)
    {
        Log.Add($"{what}: {a:F3} - {b:F3} = {a - b:F3} (at least {margin})");
        if (!(a - b >= margin)) Note($"{what}: {a:F3} - {b:F3} = {a - b:F3}, under {margin}");
    }

    public void AtMost(string what, double a, double b, double margin)
    {
        Log.Add($"{what}: {a:F3} - {b:F3} = {a - b:F3} (at most {margin})");
        if (!(a - b <= margin)) Note($"{what}: {a:F3} - {b:F3} = {a - b:F3}, over {margin}");
    }
}
