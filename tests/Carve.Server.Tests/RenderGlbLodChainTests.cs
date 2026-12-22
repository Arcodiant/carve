using Carve.Core;
using Carve.Rover;
using Empyrean;
using Microsoft.Extensions.DependencyInjection;
using Model = Carve.Core.Model;

namespace Carve.Server.Tests;

/// <summary>T-392: <c>render_glb</c> draws LOD0 of a file's LOD groups, and a file with no group from its own bytes, as before. No GPU: <see cref="GlbScene.Prepare"/> on the engine's geometry loader.</summary>
public sealed class RenderGlbLodChainTests
{
    private static GlbScene Prepare(Model model, byte[] bytes)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddEmpyreanCore();
        services.AddEmpyreanGeometry();
        var errors = new List<string>();
        var scene = GlbScene.Prepare(services.BuildServiceProvider().GetRequiredService<IModelGeometryLoader>(), bytes, null, 0, errors);
        Assert.True(scene is not null, string.Join("; ", errors));
        return scene!;
    }

    private static byte[] Export(Model model)
    {
        var layout = GlbParts.Plan(model, "rover", out var refusal);
        Assert.True(layout is not null, refusal);
        return GlbParts.Write(model, layout!);
    }

    [Fact]
    public void A_chain_is_drawn_as_LOD0_and_a_file_with_no_group_from_its_own_bytes()
    {
        var chained = Prepare(GlbLodTests.Rover(), Export(GlbLodTests.Rover()));
        Assert.Equal(6, chained.Chains); // the root, the Mast and the four wheels
        Assert.Equal(576, chained.Triangles); // LOD0 only; every level drawn would be 576 + 184 + 24 + ...

        var plain = RoverSpec.Build();
        var bytes = Export(plain);
        var scene = Prepare(plain, bytes);
        Assert.Equal(0, scene.Chains);
        Assert.Same(bytes, scene.Bytes);
        Assert.Equal(576, scene.Triangles);
    }

    [Fact]
    public void A_chain_SharpGLTF_cannot_read_is_refused_naming_why()
    {
        // B-52: the rover's chain with an extension SharpGLTF does not know marked required; the engine's split parse finds the groups.
        var bytes = Export(GlbLodTests.Rover());
        var jsonLength = BitConverter.ToInt32(bytes, 12);
        var json = System.Text.Json.Nodes.JsonNode.Parse(bytes.AsSpan(20, jsonLength))!.AsObject();
        json["extensionsUsed"] = new System.Text.Json.Nodes.JsonArray("EXT_carve_unknown");
        json["extensionsRequired"] = new System.Text.Json.Nodes.JsonArray("EXT_carve_unknown");
        var text = System.Text.Encoding.UTF8.GetBytes(json.ToJsonString());
        var padded = text.Concat(Enumerable.Repeat((byte)' ', (4 - text.Length % 4) % 4)).ToArray();
        var rest = bytes.AsSpan(20 + jsonLength).ToArray();
        byte[] patched = [.. bytes.AsSpan(0, 8), .. BitConverter.GetBytes(20 + padded.Length + rest.Length), .. BitConverter.GetBytes(padded.Length), .. bytes.AsSpan(16, 4), .. padded, .. rest];

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddEmpyreanCore();
        services.AddEmpyreanGeometry();
        var errors = new List<string>();
        Assert.Null(GlbScene.Prepare(services.BuildServiceProvider().GetRequiredService<IModelGeometryLoader>(), patched, null, 0, errors));
        var error = Assert.Single(errors);
        Assert.StartsWith("path: the file has LOD groups, and SharpGLTF could not read or write it to draw LOD0 alone: ", error);
        Assert.Contains("EXT_carve_unknown", error);
    }
}
