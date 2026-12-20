using Xunit;
using static Carve.Graphs.Tests.LayerMaskBakeTests;

namespace Carve.Graphs.Tests;

/// <summary>T-266: the crate's two masks (paint: faces times speckle; dirt: inverted occlusion times grime) at 256 and 1024, equal at every tile size of the breakup's evaluation.</summary>
[Trait("Tier", "regression")]
public class LayerMaskBakeRegressionTests
{
    public static TheoryData<int, string> Cases => new() { { 256, "paint" }, { 256, "dirt" }, { 1024, "paint" }, { 1024, "dirt" } };

    [Theory]
    [MemberData(nameof(Cases))]
    public void The_mask_is_equal_at_every_tile_size(int size, string layer)
    {
        var model = Crate();
        var expected = LayerMaskBake.Image(model, "crate", Wood, Layer(model, layer), size, cancel: TestContext.Current.CancellationToken).Values.ToArray();
        Assert.Contains(expected, v => v is > 0f and < 1f);
        foreach (var tile in new[] { 16, 64, 256 })
        {
            var made = LayerMaskBake.Image(model, "crate", Wood, Layer(model, layer), size, tile, TestContext.Current.CancellationToken).Values.ToArray();
            Assert.True(expected.AsSpan().SequenceEqual(made), $"{layer} at {size}, tile {tile}, differs from the default tiling");
        }
    }
}
