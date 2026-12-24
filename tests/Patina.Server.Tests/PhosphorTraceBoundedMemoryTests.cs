using Carve.Server.Tests;

namespace Patina.Server.Tests;

/// <summary>
/// T-376: the real patina exports the phosphor-trace sample (two path nodes drawn, the trace blurred and added back) at
/// 8192 in a process whose peak working set stays at 2 GB or less, under
/// <see cref="TransformDistanceBoundedMemoryTests"/>'s rule: the peak asserted, the time a figure (Release in As built).
/// </summary>
[Trait("Tier", "regression")]
public class PhosphorTraceBoundedMemoryTests
{
    [Fact]
    public Task The_phosphor_trace_at_8192_peaks_at_2_GB_or_less() =>
        TransformDistanceBoundedMemoryTests.ExportAsync("phosphor-trace",
            File.ReadAllText(Path.Combine(Paths.RepoRoot, "samples", "graphs", "phosphor-trace.texgraph")), "base_colour", 8192, TimeSpan.FromMinutes(10));
}
