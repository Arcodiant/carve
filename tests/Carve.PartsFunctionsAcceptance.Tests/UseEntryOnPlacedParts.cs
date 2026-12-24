using System.Text.Json;
using Carve.Core;
using Carve.Server.Tests;
using Xunit;

namespace Carve.PartsFunctionsAcceptance.Tests;

/// <summary>
/// M-49, T-403: a part function placed three times, then <c>use_entry {part}</c> on each placement as a script statement; a rerun
/// (the script run again over its own result) puts the same entries back.
/// </summary>
[Trait("Tier", "unit")]
public sealed class UseEntryOnPlacedParts : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "carve-use-entry-placed-" + Guid.NewGuid().ToString("N")[..8]);

    public UseEntryOnPlacedParts() => Directory.CreateDirectory(_root);

    public void Dispose() => Directory.Delete(_root, true);

    private static string Samples()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "samples", "barrel.carve"))) return Path.Combine(d.FullName, "samples");
        throw new DirectoryNotFoundException("samples");
    }

    private const string Atlas = """
        {
          "version": 2, "size": 512, "seed": 0,
          "nodes": {
            "base_out": { "type": "output", "inputs": { "in": "keys.base_colour" }, "params": { "role": "base_colour" } },
            "keys": { "type": "atlas", "params": { "cell": 128, "entries": [
              { "name": "A", "parameters": { "label": "A" } }, { "name": "B", "parameters": { "label": "B" } }
            ], "graph": "keycap-legend.texgraph", "padding": 8, "size": 512 } }
          }
        }
        """;

    private const string Script = """
        part key() {
          primitive(kind: "box", name: "cap")
          project_uvs(method: "box", faces: [0, 1, 2, 3, 4, 5])
          set_material(material: "keys", faces: [3])
        }
        place(part: key(), name: "k1", keep: true)
        place(part: key(), name: "k2", translation: [2, 0, 0], keep: true)
        place(part: key(), name: "k3", translation: [4, 0, 0], keep: true)
        use_entry(part: "k1", entry: "A")
        use_entry(part: "k2", entry: "B")
        use_entry(part: "k3", entry: "A")
        """;

    private static async Task<string> Say(ToolHarness carve, string tool, string arguments)
    {
        var result = await carve.CallToolAsync(tool, arguments);
        var text = string.Concat(result.GetProperty("content").EnumerateArray().Select(c => c.GetProperty("text").GetString()));
        Assert.False(result.TryGetProperty("isError", out var e) && e.GetBoolean(), $"{tool} {arguments}: {text}");
        return text;
    }

    [Fact]
    public async Task Placed_three_times_each_instance_takes_its_entry_and_a_rerun_puts_them_back()
    {
        Directory.CreateDirectory(Path.Combine(_root, "graphs"));
        Directory.CreateDirectory(Path.Combine(_root, "fonts"));
        File.Copy(Path.Combine(Samples(), "graphs", "keycap-legend.texgraph"), Path.Combine(_root, "graphs", "keycap-legend.texgraph"));
        File.Copy(Path.Combine(Samples(), "fonts", "IBMPlexSans-Bold.ttf"), Path.Combine(_root, "fonts", "IBMPlexSans-Bold.ttf"));
        File.WriteAllText(Path.Combine(_root, "graphs", "two.texgraph"), Atlas);
        File.WriteAllText(Path.Combine(_root, "keys.carvescript"), Script);
        await using var carve = new ToolHarness(workingDirectory: _root);
        await carve.InitializeAsync();
        await Say(carve, "define_material", """{"name":"keys","base_colour_texture":{"graph":"graphs/two.texgraph","output":"base_colour","size":512}}""");

        async Task<(string, string?)[]> Run()
        {
            await Say(carve, "run_script", """{"path":"keys.carvescript"}""");
            var model = carve.Store.Current.Model;
            Assert.Equal(["k1", "k2", "k3"], model.Parts.Select(p => p.Name));
            Assert.Equal(["k1", "k1"], model.Parts.Where(p => p.InstanceOf is not null).Select(p => p.InstanceOf!)); // k1 owns the geometry
            return [.. model.Parts.Select(p => (p.Name, p.Entry))];
        }

        Assert.Equal([("k1", "A"), ("k2", "B"), ("k3", "A")], await Run());
        // Rerun over its own result: the placements are replaced, and the statements put the entries back.
        Assert.Equal([("k1", "A"), ("k2", "B"), ("k3", "A")], await Run());
        var parts = JsonDocument.Parse(await Say(carve, "get_parts", "{}")).RootElement.GetProperty("parts").EnumerateArray().Select(p => p.GetProperty("entry").GetString());
        Assert.Equal(["A", "B", "A"], parts);
    }
}
