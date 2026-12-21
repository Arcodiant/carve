using System.Text.Json;
using System.Text.RegularExpressions;
using Carve.Server.Tests;
using Xunit;

namespace Carve.LodsAcceptance.Tests;

/// <summary>
/// M-35's lesson: no description or help text names a part of the start model (the windmill's tower, cap, lantern, rotor, blade, hut, fence, post, and the windmill itself),
/// as a whole word, any case; cap and post, ordinary words of geometry and of the tools, count only with a suffix (Cap_x, Post_3). A part name such as Blade_A or Post_3 counts: an underscore joins a name to its suffix. RV-136's lesson: the pattern is itself tested against
/// texts that name one, and the texts are counted, so the fact cannot pass by finding nothing to read.
/// </summary>
[Trait("Tier", "unit")]
public sealed class GuardTests
{
    internal static readonly Regex Names = new(@"\b((towers?|lanterns?|rotors?|blades?|huts?|fences?|windmills?)(_[A-Za-z0-9]+)?|(cap|post)_[A-Za-z0-9]+)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    [Theory]
    [InlineData("the Tower rests on", true)]
    [InlineData("a ROTOR turns", true)]
    [InlineData("every post of the fence", true)]
    [InlineData("Blade_A is a part", true)]
    [InlineData("see Post_3 and Hut", true)]
    [InlineData("a windmill", true)]
    [InlineData("the Lantern", true)]
    [InlineData("a chassis, a wheel and a mast", false)]
    [InlineData("a capacity of 8 levels", false)]
    [InlineData("postfix and towering", false)]
    public void The_pattern_finds_a_text_that_names_one_and_only_a_whole_word(string text, bool names)
    {
        Assert.Equal(names, Names.IsMatch(text));
    }

    [Fact]
    public async Task No_description_or_help_text_names_a_part_of_the_start_model()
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

        Assert.True(tools.Count >= 60, $"only {tools.Count} tools listed");
        Assert.True(topics.Count > 0, "the help index lists no topic: the topic pattern found nothing");
        Assert.All(texts, t => Assert.False(string.IsNullOrWhiteSpace(t.Item2), $"{t.Item1} is empty"));
        Assert.Equal(tools.Count * 2 + 1 + topics.Count, texts.Count);

        var hits = texts.SelectMany(t => Names.Matches(t.Item2).Select(m => $"{t.Item1}: {m.Value}")).ToList();
        Assert.True(hits.Count == 0, string.Join("; ", hits));
    }
}
