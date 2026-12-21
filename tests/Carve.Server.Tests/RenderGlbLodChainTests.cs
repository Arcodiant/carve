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
}
