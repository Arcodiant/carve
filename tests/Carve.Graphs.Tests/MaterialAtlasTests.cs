using Carve.Core;
using Xunit;

namespace Carve.Graphs.Tests;

/// <summary>
/// M-49, T-402: the atlas a material's slots are fed by, from samples/graphs/keycaps.texgraph (2048, cells of 128 with
/// padding 8, a stride of 144, 14 across): the layout scaled to the slot's size, the same UVs at 2048 and 512, a size
/// that makes it fractional refused, two slots of one atlas agreeing, and a slot with no atlas giving none.
/// </summary>
[Trait("Tier", "unit")]
public sealed class MaterialAtlasTests
{
    private static string Keycaps => Path.Combine(MeshNodesTests.Root(), "samples", "graphs", "keycaps.texgraph");

    private static Material Keys(int size, string? roughnessGraph = null) => new("keys")
    {
        BaseColourTexture = new MaterialGraph(Keycaps, "base_colour", size),
        MetallicRoughnessTexture = roughnessGraph is null ? null : new MaterialGraph(roughnessGraph, "roughness", size),
    };

    [Theory]
    [InlineData(2048, 128, 8)]
    [InlineData(512, 32, 2)]
    public void The_keycaps_slot_gives_its_layout_at_the_slots_size(int size, int cell, int padding)
    {
        var (atlas, fault) = MaterialAtlas.Of(Keys(size, Keycaps));
        Assert.Null(fault);
        Assert.Equal("base_colour", atlas!.Output);
        Assert.Equal("keys", atlas.Node);
        Assert.Equal(size, atlas.Layout.Size);
        Assert.Equal(cell, atlas.Layout.Cell);
        Assert.Equal(padding, atlas.Layout.Padding);
        // ESC is entry 0, at (8, 8) of 2048; PGU is entry 30, column 2 and row 2, at (296, 296): the same UVs at either size.
        Assert.Equal([8.0 / 2048, 8.0 / 2048, 136.0 / 2048, 136.0 / 2048], atlas.Layout.Find("ESC")!.Uv);
        Assert.Equal([296.0 / 2048, 296.0 / 2048, 424.0 / 2048, 424.0 / 2048], atlas.Layout.Find("PGU")!.Uv);
        Assert.Equal(296 * size / 2048, atlas.Layout.Find("PGU")!.Cell.X);
        Assert.Null(atlas.Layout.Find("NOPE"));
    }

    [Fact]
    public void A_size_that_makes_the_layout_fractional_is_a_fault_naming_the_material()
    {
        var (atlas, fault) = MaterialAtlas.Of(Keys(128));
        Assert.Null(atlas);
        Assert.Contains("material 'keys'", fault);
        Assert.Contains("smallest output size allowed is 256", fault);
    }

    [Fact]
    public void A_material_with_no_atlas_slot_has_no_atlas_and_no_fault()
    {
        var legend = Path.Combine(MeshNodesTests.Root(), "samples", "graphs", "keycap-legend.texgraph");
        var (atlas, fault) = MaterialAtlas.Of(new Material("plain") { BaseColourTexture = new MaterialGraph(legend, "base_colour", 256) });
        Assert.Null(atlas);
        Assert.Null(fault);
    }
}
