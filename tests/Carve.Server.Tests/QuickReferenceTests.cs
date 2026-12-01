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

    /// <summary>A section's table rows, each the tool its first cell names (<c>| `name` |</c>) and the whole line.</summary>
    public static IReadOnlyList<(string Tool, string Line)> Rows(string page, string section)
    {
        var lines = File.ReadAllLines(Guide(page)).SkipWhile(l => l != "## " + section).Skip(1).TakeWhile(l => !l.StartsWith("## ", StringComparison.Ordinal));
        return [.. lines.Select(l => (Match: RowName().Match(l), Line: l)).Where(r => r.Match.Success).Select(r => (r.Match.Groups[1].Value, r.Line))];
    }

    /// <summary>The <c>help {"tool":...}</c> and <c>help {"topic":...}</c> pointers a text names, each once, sorted.</summary>
    private static List<string> Pointers(string text) => [.. HelpPointer().Matches(text).Select(m => m.Value).Distinct().Order()];

    [GeneratedRegex(@"help \{""(?:tool|topic)"":""[a-z_]+""\}")]
    private static partial Regex HelpPointer();

    [GeneratedRegex(@"^\| `([a-z_]+)` \|")]
    private static partial Regex RowName();

    [Fact]
    public async Task The_carve_tables_name_every_served_tool_once_and_no_other()
    {
        using var carve = new ToolHarness();
        await carve.InitializeAsync();
        var served = (await carve.ListToolsAsync()).EnumerateArray().Select(t => t.GetProperty("name").GetString()!).Order().ToList();
        var rows = Rows("tools.md", "carve").Select(r => r.Tool).ToList();

        Assert.Equal(rows.Count, rows.Distinct().Count());
        Assert.Equal(served, rows.Order().ToList());
    }

    [Fact]
    public async Task Each_row_points_to_the_help_its_tools_description_points_to()
    {
        using var carve = new ToolHarness();
        await carve.InitializeAsync();
        var descriptions = (await carve.ListToolsAsync()).EnumerateArray()
            .ToDictionary(t => t.GetProperty("name").GetString()!, t => t.GetProperty("description").GetString()!);
        var wrong = Rows("tools.md", "carve")
            .Where(r => !Pointers(r.Line).SequenceEqual(Pointers(descriptions[r.Tool])))
            .Select(r => $"{r.Tool}: row [{string.Join(", ", Pointers(r.Line))}], description [{string.Join(", ", Pointers(descriptions[r.Tool]))}]").ToList();
        Assert.True(wrong.Count == 0, string.Join("; ", wrong));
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
                var parts = link.Groups[1].Value.Split('#');
                if (parts[0].Contains("://", StringComparison.Ordinal)) continue;
                var file = parts[0].Length == 0 ? page : Path.Combine(Path.GetDirectoryName(page)!, parts[0]);
                if (!File.Exists(file)) broken.Add($"{Path.GetRelativePath(Paths.RepoRoot, page)}: {parts[0]}");
                else if (parts.Length > 1 && !Anchors(file).Contains(parts[1])) broken.Add($"{Path.GetRelativePath(Paths.RepoRoot, page)}: {link.Groups[1].Value}");
            }
        Assert.True(broken.Count == 0, "broken links: " + string.Join(", ", broken));
    }

    [GeneratedRegex(@"\]\(([^)\s]+)\)")]
    private static partial Regex Link();

    /// <summary>A markdown file's heading anchors as GitHub makes them: lower case, punctuation dropped, spaces as hyphens.</summary>
    private static HashSet<string> Anchors(string file) =>
        [.. File.ReadAllLines(file).Where(l => l.StartsWith('#')).Select(l => AnchorDrop().Replace(l.TrimStart('#').Trim().ToLowerInvariant(), "").Replace(' ', '-'))];

    [GeneratedRegex(@"[^a-z0-9 _-]")]
    private static partial Regex AnchorDrop();
}
