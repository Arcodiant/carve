extern alias carve;
using System.Text.RegularExpressions;

namespace Carve.Server.Tests;

/// <summary>
/// T-278: <c>guide/tools.md</c>, the tool quick reference, names every tool carve serves and no other, and points to
/// each <c>help</c> entry; every relative link in the README and the guide reaches a file.
/// </summary>
[Trait("Tier", "unit")]
public partial class QuickReferenceTests
{
    private static string Guide(string page) => Path.Combine(Paths.RepoRoot, "guide", page);

    /// <summary>The tools a section's tables name: the first cell of each row, <c>| `name` |</c>.</summary>
    public static IReadOnlyList<string> Rows(string page, string section)
    {
        var lines = File.ReadAllLines(Guide(page)).SkipWhile(l => l != "## " + section).Skip(1).TakeWhile(l => !l.StartsWith("## ", StringComparison.Ordinal));
        return [.. lines.Select(l => RowName().Match(l)).Where(m => m.Success).Select(m => m.Groups[1].Value)];
    }

    [GeneratedRegex(@"^\| `([a-z_]+)` \|")]
    private static partial Regex RowName();

    [Fact]
    public async Task The_carve_tables_name_every_served_tool_once_and_no_other()
    {
        using var carve = new ToolHarness();
        await carve.InitializeAsync();
        var served = (await carve.ListToolsAsync()).EnumerateArray().Select(t => t.GetProperty("name").GetString()!).Order().ToList();
        var rows = Rows("tools.md", "carve");

        Assert.Equal(rows.Count, rows.Distinct().Count());
        Assert.Equal(served, rows.Order().ToList());
    }

    [Fact]
    public void Each_help_entry_and_topic_is_named_in_the_quick_reference()
    {
        var text = File.ReadAllText(Guide("tools.md"));
        foreach (var tool in carve::Carve.Server.HelpTool.Tools)
            Assert.Contains($"`help {{\"tool\":\"{tool}\"}}`", text);
        foreach (var topic in carve::Carve.Server.HelpTool.TopicNames)
            Assert.Contains($"`help {{\"topic\":\"{topic}\"}}`", text);
    }

    [Fact]
    public void Every_relative_link_in_the_readme_and_the_guide_reaches_a_file()
    {
        var pages = Directory.GetFiles(Path.Combine(Paths.RepoRoot, "guide"), "*.md", SearchOption.AllDirectories).Append(Path.Combine(Paths.RepoRoot, "README.md"));
        var broken = new List<string>();
        foreach (var page in pages)
            foreach (Match link in Link().Matches(File.ReadAllText(page)))
            {
                var target = link.Groups[1].Value.Split('#')[0];
                if (target.Length == 0 || target.Contains("://", StringComparison.Ordinal)) continue;
                if (!File.Exists(Path.Combine(Path.GetDirectoryName(page)!, target))) broken.Add($"{Path.GetRelativePath(Paths.RepoRoot, page)}: {target}");
            }
        Assert.True(broken.Count == 0, "broken links: " + string.Join(", ", broken));
    }

    [GeneratedRegex(@"\]\(([^)\s]+)\)")]
    private static partial Regex Link();
}
