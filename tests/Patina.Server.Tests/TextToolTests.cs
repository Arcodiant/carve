using System.Text.Json;
using Xunit;

namespace Patina.Server.Tests;

/// <summary>
/// The <c>text</c> node through the tools (T-388): <c>export</c> and <c>swatch</c> with <c>parameters: {"label": "B"}</c>
/// on the legend sample equal the same value set in the graph (the tool test T-387 left to this task), and the notes
/// in get_graph, open, export, swatch's result and check's notes.
/// </summary>
[Trait("Tier", "unit")]
public class TextToolTests
{
    private static string Legend => Path.Combine(Paths.RepoRoot, "samples", "graphs", "legend.texgraph");

    private static async Task<(byte[] Png, string Caption)> SwatchAsync(PatinaHarness patina, string arguments)
    {
        var result = await patina.CallToolAsync("swatch", arguments);
        if (Results.IsError(result)) Assert.Fail(Results.TextOf(result));
        var content = result.GetProperty("content");
        return (Convert.FromBase64String(content[0].GetProperty("data").GetString()!), content[1].GetProperty("text").GetString()!);
    }

    [Fact]
    public async Task Export_and_swatch_with_label_B_equal_B_set_in_the_graph()
    {
        using var temp = new TempFolder();
        await using var patina = await PatinaHarness.StartAsync(temp.Path);
        await patina.Ok("open", JsonSerializer.Serialize(new { path = Legend }));
        var head = (await patina.Ok("export", """{"folder":"over","parameters":{"label":"B"}}""")).Split('\n')[0];
        Assert.EndsWith("at size 256, parameters label \"B\"", head);
        var swatched = await SwatchAsync(patina, """{"view":"flat","parameters":{"label":"B"}}""");
        var plain = await SwatchAsync(patina, """{"view":"flat"}""");
        await patina.Ok("export", """{"folder":"plain"}""");

        await patina.Ok("edit_graph", """{"operations":[{"op":"set_parameters","values":{"label":"B"}}]}""");
        await patina.Ok("export", """{"folder":"set"}""");
        var set = await SwatchAsync(patina, """{"view":"flat"}""");

        foreach (var file in new[] { "base_colour.png", "roughness.png" })
        {
            var over = File.ReadAllBytes(Path.Combine(temp.Path, "over", file));
            Assert.Equal(File.ReadAllBytes(Path.Combine(temp.Path, "set", file)), over);
            Assert.NotEqual(File.ReadAllBytes(Path.Combine(temp.Path, "plain", file)), over);
            Assert.Equal(File.ReadAllBytes(Path.Combine(Paths.RepoRoot, "samples", "graphs", "legend", file)), File.ReadAllBytes(Path.Combine(temp.Path, "plain", file)));
        }
        Assert.Equal(set.Png, swatched.Png);
        Assert.NotEqual(plain.Png, swatched.Png);
    }

    [Fact]
    public async Task The_notes_are_in_get_graph_open_export_swatch_and_check()
    {
        const string note = "nodes['t'].params['text']: IBMPlexSans-Bold.ttf has no glyph for U+4E2D (at codepoint 2 of the text); it is drawn as .notdef";
        using var temp = new TempFolder();
        File.Copy(Path.Combine(Paths.RepoRoot, "samples", "fonts", "IBMPlexSans-Bold.ttf"), Path.Combine(temp.Path, "IBMPlexSans-Bold.ttf"));
        await using var patina = await PatinaHarness.StartAsync(temp.Path);
        await patina.Ok("define_graph", """{"graph":{"version":2,"size":64,"seed":0,"nodes":{"t":{"type":"text","params":{"text":"A中","font":"IBMPlexSans-Bold.ttf"}},"o":{"type":"output","inputs":{"in":"t"},"params":{"name":"label"}}}}}""");

        Assert.Contains("\nnote: " + note + "\n", await patina.Ok("get_graph", "{}"));
        Assert.EndsWith("\nnote: " + note, await patina.Ok("export", """{"folder":"out"}"""));
        Assert.EndsWith("; note: " + note, (await SwatchAsync(patina, """{"view":"flat"}""")).Caption);
        var check = JsonDocument.Parse(await patina.Ok("check", "{}")).RootElement;
        Assert.True(check.GetProperty("ok").GetBoolean());
        Assert.Contains(note, check.GetProperty("notes").EnumerateArray().Select(n => n.GetString()));
        await patina.Ok("save", """{"path":"label.texgraph"}""");
        Assert.EndsWith("\nnote: " + note, await patina.Ok("open", """{"path":"label.texgraph"}"""));
    }

    [Fact]
    public async Task A_graph_without_notes_answers_as_before()
    {
        await using var patina = await PatinaHarness.StartAsync();
        await patina.Ok("open", JsonSerializer.Serialize(new { path = Legend }));
        Assert.DoesNotContain("note:", await patina.Ok("get_graph", "{}"));
    }
}
