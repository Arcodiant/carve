using System.Text.Json;
using System.Text.RegularExpressions;
using Carve.Server.Tests;
using Xunit;

namespace Carve.MeasureAcceptance.Tests;

/// <summary>
/// M-35 and M-43's lesson: no description or help text names the round's pieces (the brief's words table, tabletop, leg). Always runs. RV-136's lesson:
/// the pattern is itself tested against texts that name one, and the texts are counted, so the fact cannot pass by finding nothing to read.
/// </summary>
[Trait("Tier", "unit")]
public sealed class GuardTests
{
    internal static readonly Regex Names = new(@"\b(tables?|tabletops?|legs?)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    [Theory]
    [InlineData("a table of values", true)]
    [InlineData("the TableTop rests on", true)]
    [InlineData("Tabletop", true)]
    [InlineData("each leg rests on the ground", true)]
    [InlineData("Leg_FL is a part", false)] // an underscore is a word character, so a part name is not the word
    [InlineData("a wheel, an axle and a chassis", false)]
    [InlineData("tablet", false)]
    public void The_pattern_finds_a_text_that_names_one_and_only_a_whole_word(string text, bool names)
    {
        Assert.Equal(names, Names.IsMatch(text));
    }

    [Fact]
    public async Task No_description_or_help_text_names_a_table_a_tabletop_or_a_leg()
    {
        await using var carve = new ToolHarness(workingDirectory: Path.GetTempPath());
        await carve.InitializeAsync();
        string Text(JsonElement r) => string.Concat(r.GetProperty("content").EnumerateArray().Select(c => c.GetProperty("text").GetString()));
        var tools = (await carve.ListToolsAsync()).EnumerateArray().ToList();
        var texts = tools.Select(t => (t.GetProperty("name").GetString()!, t.GetProperty("description").GetString()!)).ToList();
        var index = Text(await carve.CallToolAsync("help", "{}"));
        texts.Add(("help", index));
        foreach (var t in tools.Select(t => t.GetProperty("name").GetString()!))
            texts.Add(($"help tool {t}", Text(await carve.CallToolAsync("help", JsonSerializer.Serialize(new { tool = t })))));
        var topics = Regex.Matches(index, @"(?m)^topic (\S+?):").Select(m => m.Groups[1].Value).ToList();
        foreach (var topic in topics)
            texts.Add(($"help topic {topic}", Text(await carve.CallToolAsync("help", JsonSerializer.Serialize(new { topic })))));

        // It read what it should: every tool's description and help entry, and at least one topic, none empty.
        Assert.True(tools.Count >= 60, $"only {tools.Count} tools listed");
        Assert.True(topics.Count > 0, "the help index lists no topic: the topic pattern found nothing");
        Assert.All(texts, t => Assert.False(string.IsNullOrWhiteSpace(t.Item2), $"{t.Item1} is empty"));
        Assert.Equal(tools.Count * 2 + 1 + topics.Count, texts.Count);

        var hits = texts.SelectMany(t => Names.Matches(t.Item2).Select(m => $"{t.Item1}: {m.Value}")).ToList();
        Assert.True(hits.Count == 0, string.Join("; ", hits));
    }
}
