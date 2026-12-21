using Carve.Server.Tests;

namespace Patina.Server.Tests;

/// <summary>
/// T-388: the real patina exports text graphs under the 2 GB peak (<see cref="ExportBoundedMemoryTests.BoundBytes"/>):
/// the screen sample at 4096 and one glyph, <c>S</c>, at size 1 (the em the image's height) at 8192, about 8k texels
/// high, rasterised whole for each tile it touches. The spec named <c>SATURN</c> at size 1; laid out in a square it
/// breaks into six lines, five of which the box cannot hold, which the person's ruling of 2026-12-21 makes a fault, so
/// the largest glyph is timed alone. The time and the peak are written to <c>patina-t138-*.txt</c> in
/// the temp folder and to the test's output; as for the other bounded-memory exports the time is a figure, not a pass
/// mark (the deadline only gives up), and the peak is asserted.
/// </summary>
[Trait("Tier", "regression")]
public class TextBoundedMemoryTests
{
    private const string Font = "IBMPlexSans-Bold.ttf";

    /// <summary>S at size 1, centred in the whole image.</summary>
    public const string BigS = """{"version":2,"size":256,"seed":0,"nodes":{"t":{"type":"text","params":{"text":"S","font":"IBMPlexSans-Bold.ttf","size":1}},"out":{"type":"output","inputs":{"in":"t"},"params":{"role":"height"}}}}""";

    private static readonly TimeSpan Deadline = TimeSpan.FromMinutes(30);

    private static void CopyFont(string folder) => File.Copy(Path.Combine(Paths.RepoRoot, "samples", "fonts", Font), Path.Combine(folder, Font));

    /// <summary>The screen sample as committed, its font beside it rather than in <c>../fonts/</c>.</summary>
    private static string Screen() =>
        File.ReadAllText(Path.Combine(Paths.RepoRoot, "samples", "graphs", "screen.texgraph")).Replace("../fonts/" + Font, Font, StringComparison.Ordinal);

    [Fact]
    public Task The_screen_sample_at_4096_peaks_at_2_GB_or_less() =>
        TransformDistanceBoundedMemoryTests.ExportAsync("text-screen", Screen(), "glow", 4096, Deadline, CopyFont);

    [Fact]
    public Task One_glyph_at_size_1_at_8192_peaks_at_2_GB_or_less() =>
        TransformDistanceBoundedMemoryTests.ExportAsync("text-s", BigS, "height", 8192, Deadline, CopyFont);
}
