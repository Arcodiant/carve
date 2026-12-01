using System.Text.RegularExpressions;

namespace Patina.Server.Tests;

/// <summary>T-278: <c>guide/tools.md</c>'s patina table names every tool patina serves and no other.</summary>
[Trait("Tier", "unit")]
public partial class QuickReferenceTests
{
    [GeneratedRegex(@"^\| `([a-z_]+)` \|")]
    private static partial Regex RowName();

    [Fact]
    public async Task The_patina_table_names_every_served_tool_once_and_no_other()
    {
        await using var patina = await PatinaHarness.StartAsync();
        var served = (await patina.ListToolsAsync()).EnumerateArray().Select(t => t.GetProperty("name").GetString()!).Order().ToList();
        var rows = File.ReadAllLines(Path.Combine(Paths.RepoRoot, "guide", "tools.md")).SkipWhile(l => l != "## patina").Skip(1)
            .TakeWhile(l => !l.StartsWith("## ", StringComparison.Ordinal))
            .Select(l => RowName().Match(l)).Where(m => m.Success).Select(m => m.Groups[1].Value).ToList();

        Assert.Equal(rows.Count, rows.Distinct().Count());
        Assert.Equal(served, rows.Order().ToList());
    }
}
