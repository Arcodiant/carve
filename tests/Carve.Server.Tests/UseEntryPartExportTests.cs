using System.Numerics;
using Carve.Core;
using Empyrean;
using Model = Carve.Core.Model;

namespace Carve.Server.Tests;

/// <summary>
/// M-49, T-403: three kept instances of one keycap at A, B and A, exported and read back through the engine's split loader: each
/// instance's node keeps its own UVs, the top face in its entry's cell, and the sides the stored UVs.
/// </summary>
[Trait("Tier", "regression")]
public class UseEntryPartExportTests : FileToolTests
{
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

    public UseEntryPartExportTests() : base("useentryexport")
    {
        Directory.CreateDirectory(Path.Combine(Root, "graphs"));
        Directory.CreateDirectory(Path.Combine(Root, "fonts"));
        var samples = Path.Combine(Paths.RepoRoot, "samples");
        File.Copy(Path.Combine(samples, "graphs", "keycap-legend.texgraph"), Path.Combine(Root, "graphs", "keycap-legend.texgraph"));
        File.Copy(Path.Combine(samples, "fonts", "IBMPlexSans-Bold.ttf"), Path.Combine(Root, "fonts", "IBMPlexSans-Bold.ttf"));
        File.WriteAllText(Path.Combine(Root, "graphs", "two.texgraph"), Atlas);
    }

    [Fact]
    public async Task Each_instances_node_keeps_its_own_uvs_through_the_engines_loader()
    {
        var (carve, _) = await StartAsync();
        await using var _carve = carve;
        Ok(await carve.CallToolAsync("project_uvs", """{"method":"box","faces":[0,1,2,3,4,5]}"""));
        Ok(await carve.CallToolAsync("define_material", """{"name":"keys","base_colour_texture":{"graph":"graphs/two.texgraph","output":"base_colour","size":512}}"""));
        Ok(await carve.CallToolAsync("set_material", """{"material":"keys","faces":[3]}"""));
        foreach (var (part, entry, x) in new[] { ("k1", "A", 2), ("k2", "B", 4), ("k3", "A", 6) })
        {
            Ok(await carve.CallToolAsync("define_part", $$"""{"part":"{{part}}","instance_of":"mesh","keep":true,"translation":[{{x}},0,0]}"""));
            Ok(await carve.CallToolAsync("use_entry", $$"""{"part":"{{part}}","entry":"{{entry}}"}"""));
        }
        Ok(await carve.CallToolAsync("export", """{"path":"keys.glb"}"""));
        var parsed = GlbExportTests.Parser.Parse(File.ReadAllBytes(Path.Combine(Root, "keys.glb")), ModelFormat.Gltf, new ModelParseOptions(SplitParts: true));

        var stored = carve.Store.Current.Model.Meshes[0].Mesh.Uvs!.Of(3)!;
        float u0 = stored.Min(p => p.X), v0 = stored.Min(p => p.Y), u1 = stored.Max(p => p.X), v1 = stored.Max(p => p.Y);
        // Cell A is (8, 8)..(136, 136) and B (152, 8)..(280, 136) of 512; the top face's corners fill their cell.
        HashSet<(float, float)> Corners(float c0) => [.. stored.Select(p => ((float)(c0 + (p.X - u0) * (128f / 512) / (u1 - u0)), (float)(8f / 512 + (p.Y - v0) * (128f / 512) / (v1 - v0))))];
        var cellA = Corners(8f / 512);
        var cellB = Corners(152f / 512);
        var side = carve.Store.Current.Model.Meshes[0].Mesh.Uvs!.Of(0)!.Select(p => (p.X, p.Y)).ToHashSet();

        foreach (var (name, cell, other) in new[] { ("k1", cellA, cellB), ("k2", cellB, cellA), ("k3", cellA, cellB) })
        {
            var uvs = parsed.Parts!.Meshes[parsed.Parts.Parts.Single(p => p.Name == name).MeshIndex].MeshData.Vertices.Select(v => (v.TexCoord.X, v.TexCoord.Y)).ToHashSet();
            foreach (var corner in cell) Assert.Contains(corner, uvs);
            foreach (var corner in other.Except(cell)) Assert.DoesNotContain(corner, uvs);
            foreach (var corner in side) Assert.Contains(corner, uvs);
        }
    }
}
