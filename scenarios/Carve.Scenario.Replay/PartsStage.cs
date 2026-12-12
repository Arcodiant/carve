using Carve.Debug;
using static Carve.Scenario.Replay.Replay;

namespace Carve.Scenario.Replay;

/// <summary>
/// Stage 6 (T-290): a session that ran a part script (beams placed as instances, a window with a glass child, a repeat window),
/// exported by save_script, then cleared and replayed, saves the same file byte for byte: parts, instances and the run's placements.
/// </summary>
internal sealed class PartsStage : IReplayStage
{
    private const string Parts =
        "part beam(length) {\n"
        + "  primitive(kind: \"box\", name: \"beam\", size: [0.2, 0.25, length])\n"
        + "}\n"
        + "part pane(w, h) {\n"
        + "  primitive(kind: \"box\", name: \"pane\", size: [w, h, 0.01])\n"
        + "}\n"
        + "part window(w, h) {\n"
        + "  primitive(kind: \"box\", name: \"sill\", size: [w + 0.2, 0.05, 0.2], centre: [0, -h / 2, 0])\n"
        + "  place(part: pane(w, h), name: \"glass\")\n"
        + "}\n"
        + "for i in 1..4 {\n"
        + "  place(part: beam(4), name: \"beam_\" + str(i), translation: [i, 2.875, 2], uv_offset: [i, 0])\n"
        + "}\n"
        + "place(part: window(1.2, 1.4), name: \"window_north\", translation: [2, 1.7, 0])\n"
        + "place(part: window(1.2, 1.4), name: \"window_south\", translation: [2, 1.7, 4], rotation: [0, 1, 0, 0], keep: true)\n";

    public async Task RunAsync(ScenarioDriver d)
    {
        var work = Dir(d, "work");
        var scripts = Dir(d, "scripts");
        var parts = System.IO.Path.Combine(scripts, "parts.carvescript");
        await File.WriteAllTextAsync(parts, Parts);

        await Ok(d, "clear", new { });
        var answer = await Ok(d, "run_script", new { path = parts });
        if (!answer.Contains("\"parts\":{\"built\":3,\"owners\":3,\"instances\":4,\"empties\":0}", StringComparison.Ordinal))
            Note("parts: run_script's parts are not 3 built, 3 owners, 4 instances: " + answer);
        var a = await Save(d, System.IO.Path.Combine(work, "parts-a.carve"));
        var session = System.IO.Path.Combine(scripts, "parts-session.carvescript");
        await Script(d, session);
        await Ok(d, "clear", new { });
        await Ok(d, "run_script", new { path = session });
        var b = await Save(d, System.IO.Path.Combine(work, "parts-b.carve"));
        if (!Same(a, b)) Note($"parts: the replayed file differs from the built one (first at byte {a.AsSpan().CommonPrefixLength(b)})");
        if (!System.Text.RegularExpressions.Regex.IsMatch(System.Text.Encoding.UTF8.GetString(b), "\"instance_of\":\\s*\"window_north/glass\""))
            Note("parts: the replayed file records no window_south/glass instance of window_north/glass");
    }
}
