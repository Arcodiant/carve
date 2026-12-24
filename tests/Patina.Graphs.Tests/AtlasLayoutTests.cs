using Patina.Graphs.Imaging;
using Xunit;

namespace Patina.Graphs.Tests;

/// <summary>T-399: the atlas grid, its worked numbers, appending, every fault, scaling, and padded blocks never overlapping.</summary>
[Trait("Tier", "unit")]
public class AtlasLayoutTests
{
    private static string[] Names(int n) => Enumerable.Range(0, n).Select(i => "F" + i).ToArray();

    private static AtlasLayout Ok(int size, int cell, int pad, int n)
    {
        var r = AtlasLayout.Create(size, cell, pad, Names(n));
        Assert.Empty(r.Faults);
        return r.Layout!;
    }

    [Fact]
    public void WorkedNumbersForTheContent()
    {
        var l = Ok(2048, 128, 8, 82);
        Assert.Equal(14, l.Across);
        Assert.Equal(6, (82 + l.Across - 1) / l.Across);
        Assert.Equal(12, 82 - 5 * l.Across);
        Assert.Equal(new TexelRect(8, 8, 128, 128), l.Entries[0].Cell);
        Assert.Equal(new TexelRect(0, 0, 144, 144), l.Entries[0].Block);
        Assert.Equal(new TexelRect(8, 152, 128, 128), l.Entries[14].Cell);
        Assert.Equal(new double[] { 8.0 / 2048, 8.0 / 2048, 136.0 / 2048, 136.0 / 2048 }, l.Find("F0")!.Uv);
        Assert.Null(l.Find("nope"));
    }

    [Fact]
    public void Capacity196AndThe197thIsNamed()
    {
        Assert.Equal(196, Ok(2048, 128, 8, 196).Capacity);
        var r = AtlasLayout.Create(2048, 128, 8, Names(197));
        var f = Assert.Single(r.Faults);
        Assert.Contains("'F196' do not fit: 2048 holds 196 cells of 128 + 2×8; 4096 holds all", f.Message);
        Assert.Equal("atlas", f.Node);
    }

    [Fact]
    public void AppendingKeepsEarlierRectangles()
    {
        var a = Ok(2048, 128, 8, 30); var b = Ok(2048, 128, 8, 31);
        for (var i = 0; i < 30; i++) { Assert.Equal(a.Entries[i].Cell, b.Entries[i].Cell); Assert.Equal(a.Entries[i].Uv, b.Entries[i].Uv); }
    }

    [Fact]
    public void Faults()
    {
        string[] One = ["a"];
        Assert.Contains(AtlasLayout.Create(2048, 128, 8, ["a", "b", "a", "b"]).Faults, f => f.Message.Contains("'a'")) ;
        Assert.Equal(2, AtlasLayout.Create(2048, 128, 8, ["a", "b", "a", "b"]).Faults.Count);
        Assert.Single(AtlasLayout.Create(2048, 128, 8, ["a", ""]).Faults);
        Assert.Single(AtlasLayout.Create(2048, 128, 8, [new string('x', 33)]).Faults);
        Assert.Equal("cell", Assert.Single(AtlasLayout.Create(2048, 100, 8, One).Faults).Parameter);
        Assert.Equal("cell", Assert.Single(AtlasLayout.Create(2048, 4, 8, One).Faults).Parameter);
        Assert.Equal("cell", Assert.Single(AtlasLayout.Create(8192, 4096, 0, One).Faults).Parameter);
        Assert.Equal("padding", Assert.Single(AtlasLayout.Create(2048, 128, 65, One).Faults).Parameter);
        Assert.Equal("padding", Assert.Single(AtlasLayout.Create(2048, 128, -1, One).Faults).Parameter);
        Assert.Equal("size", Assert.Single(AtlasLayout.Create(2000, 128, 8, One).Faults).Parameter);
        Assert.Equal("size", Assert.Single(AtlasLayout.Create(32, 128, 8, One).Faults).Parameter);
        Assert.Equal("size", Assert.Single(AtlasLayout.Create(16384, 128, 8, One).Faults).Parameter);
        Assert.Single(AtlasLayout.Create(2048, 128, 8, []).Faults);
        Assert.Contains(AtlasLayout.Create(2048, 8, 0, Enumerable.Range(0, 1025).Select(i => "n" + i).ToArray()).Faults, f => f.Message.Contains("1024"));
        Assert.Single(AtlasLayout.Create(64, 64, 8, One).Faults); // wider than the image
    }

    [Fact]
    public void ScalingKeepsUvAndFaultsOnFractions()
    {
        var l = Ok(2048, 128, 8, 82);
        var s = l.ScaledTo(256).Layout!;
        Assert.Equal(new TexelRect(1, 1, 16, 16), s.Entries[0].Cell);
        Assert.Equal(l.Entries[40].Uv, s.Entries[40].Uv);
        Assert.Equal(l.Entries[40].Uv, l.ScaledTo(512).Layout!.Entries[40].Uv);
        Assert.Equal(l.Entries[40].Uv, l.ScaledTo(4096).Layout!.Entries[40].Uv);
        var bad = l.ScaledTo(128);
        Assert.Null(bad.Layout);
        Assert.Contains("smallest output size allowed is 256", Assert.Single(bad.Faults).Message);
    }

    [Fact]
    public void PaddedBlocksNeverOverlapAndStayInside()
    {
        foreach (var size in new[] { 64, 128, 256, 512, 1024, 2048 })
        foreach (var cell in new[] { 8, 16, 32, 64, 128 })
        foreach (var pad in new[] { 0, 1, 3, 8, 16, 64 })
        {
            var stride = cell + 2 * pad;
            if (stride > size) continue;
            var l = Ok(size, cell, pad, Math.Min(AtlasLayout.MaxEntries, (size / stride) * (size / stride)));
            var e = l.Entries;
            Assert.All(e, x => Assert.True(x.Block.X >= 0 && x.Block.Y >= 0 && x.Block.Right <= size && x.Block.Bottom <= size));
            for (var i = 0; i < e.Count; i++)
                for (var j = i + 1; j < e.Count; j++)
                    Assert.False(e[i].Block.X < e[j].Block.Right && e[j].Block.X < e[i].Block.Right && e[i].Block.Y < e[j].Block.Bottom && e[j].Block.Y < e[i].Block.Bottom);
        }
    }
}
