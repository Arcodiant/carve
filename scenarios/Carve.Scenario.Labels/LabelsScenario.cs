using Carve.Debug;
using Carve.Extensibility;
using Microsoft.Extensions.DependencyInjection;

namespace Carve.Scenario.Labels;

/// <summary>Registers the scenario, as every scenario extension does.</summary>
public sealed class LabelsExtension : ICarveExtension
{
    public void ConfigureHost(CarveHostBuilderContext context) => context.Services.AddSingleton<IScenario, LabelsScenario>();

    public void OnStarted(IServiceProvider services)
    {
    }
}

/// <summary>
/// M-47's content from a plain launch, through the tools only: a key labelled A and a screen reading SATURN, relabelled B and TITAN by
/// <c>define_material</c>, saved, reopened and exported. A failed check is noted and the run goes on; the run fails at its end with every failure.
/// <c>CARVE_LABELS_BREAK</c> makes it wrong on purpose (<see cref="LabelsRun.Break"/>), and it must then fail.
/// </summary>
public sealed class LabelsScenario : IScenario
{
    public async Task RunAsync(ScenarioDriver driver)
    {
        var run = new LabelsRun(driver);
        try
        {
            foreach (var stage in LabelsStages.All)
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

/// <summary>What the stages share: the driver, the numbers measured and the failures noted so far, the frames and the cameras they were drawn with.</summary>
internal sealed class LabelsRun(ScenarioDriver driver)
{
    /// <summary>
    /// The break table's switch: <c>old-label</c> (the A and SATURN texels expected after the relabel), <c>mirror</c> (the checks' camera mirrored left to right),
    /// <c>glow-dark</c> (the screen's glow expected to be as dark as the glass) or <c>parameters-dropped</c> (the reopened model expected to show A and SATURN)
    /// make the scenario wrong on purpose, and it must then fail.
    /// </summary>
    public static readonly string? Break = Environment.GetEnvironmentVariable("CARVE_LABELS_BREAK") is { Length: > 0 } b ? b : null;

    public ScenarioDriver Driver { get; } = driver;

    public List<string> Failures { get; } = [];

    public List<string> Log { get; } = [];

    /// <summary>The folder the scenario's own files were copied with it into: the graphs, their texels and the font.</summary>
    public string Here { get; } = Path.GetDirectoryName(typeof(LabelsRun).Assembly.Location) ?? AppContext.BaseDirectory;

    public string InRun(string file) => Path.Combine(Driver.RunFolder, file);

    /// <summary>The frames by name, in the order of <see cref="Cameras.All"/>, at A and SATURN, after the relabel and after save and open.</summary>
    public Dictionary<string, ScenarioFrame> Seen { get; } = [];

    public Dictionary<string, ScenarioFrame> Relabelled { get; } = [];

    public World? World { get; set; }

    public void Note(string failure) => Failures.Add(failure);
}
