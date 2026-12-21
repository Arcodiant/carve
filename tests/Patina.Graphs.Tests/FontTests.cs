using System.Security.Cryptography;
using Patina.Graphs.Fonts;
using Xunit;

namespace Patina.Graphs.Tests;

/// <summary>T-386: the font reader, GPOS pair kerning in full, glyphs, refusals, and the committed sample font.</summary>
[Trait("Tier", "unit")]
public class FontTests
{
    private static int Kern(string pair) => PlexFont.Face.Kerning(PlexFont.G(pair[0]), PlexFont.G(pair[1]));

    [Fact]
    public void TheSampleFontIsTheUnmodifiedRelease()
    {
        Assert.Equal("22f59d358e8b9b9fb38ac6ee26a7ea7263ffa1c89a9056c101acff5add91f5d6", Convert.ToHexStringLower(SHA256.HashData(PlexFont.Bytes)));
        Assert.Equal(207396, PlexFont.Bytes.Length);
        var licence = File.ReadAllBytes(Path.Combine(PlexFont.RepoRoot, "samples", "fonts", "OFL.txt"));
        Assert.Equal("91c25c350d3cac39da2736d74f7ba37ef648f5237a4e330a240615bc8d8c4360", Convert.ToHexStringLower(SHA256.HashData(licence)));
    }

    /// <summary>Values read from Plex Sans Bold's GPOS table by fontTools at planning, in font units.</summary>
    [Theory]
    [InlineData("AV", -54)]
    [InlineData("AT", -65)]
    [InlineData("To", -65)]
    [InlineData("Ta", -70)]
    [InlineData("VA", -54)]
    [InlineData("TA", -65)]
    [InlineData("TI", -4)]
    [InlineData("HH", 0)]
    public void KerningIsTheFullGposSum(string pair, int expected) => Assert.Equal(expected, Kern(pair));

    [Fact]
    public void StbsOwnKerningDiffersOnToSoTheReaderIsNeeded()
    {
        var face = PlexFont.Face;
        Assert.True(face.HasGpos);
        Assert.NotEqual(Kern("To"), face.StbKerning(PlexFont.G('T'), PlexFont.G('o')));
    }

    [Theory]
    [InlineData('A', 33)]
    [InlineData('Ж', 740)]
    [InlineData('€', 193)]
    public void GlyphsArePresent(char c, int glyph)
    {
        Assert.Equal(glyph, PlexFont.Face.GlyphIndex(c));
        Assert.True(PlexFont.Face.HasGlyph(c));
    }

    [Theory]
    [InlineData(0x4E2D)]
    [InlineData(0x1F600)]
    public void GlyphsAreMissing(int codepoint)
    {
        Assert.Equal(0, PlexFont.Face.GlyphIndex(codepoint));
        Assert.False(PlexFont.Face.HasGlyph(codepoint));
    }

    [Fact]
    public void MetricsComeFromTheTables()
    {
        var f = PlexFont.Face;
        Assert.Equal(1000, f.UnitsPerEm);
        Assert.True(f.Ascent > 0 && f.Descent < 0 && f.LineGap >= 0);
        Assert.Equal(f.Ascent - f.Descent + f.LineGap, f.LineHeight);
        Assert.True(f.Advance(f.GlyphIndex('A')) > 0);
        Assert.True(f.Advance(0) > 0); // .notdef has an advance
    }

    [Fact]
    public void AGlyphBitmapCoversItsOwnBox()
    {
        var f = PlexFont.Face;
        var bitmap = f.Rasterise(f.GlyphIndex('A'), f.ScaleForEm(64), 0, 0);
        Assert.True(bitmap.Width > 0 && bitmap.Height > 0);
        Assert.Equal(bitmap.Width * bitmap.Height, bitmap.Pixels.Length);
        Assert.Contains(bitmap.Pixels, b => b == 255);
        Assert.True(bitmap.OffsetY < 0); // above the baseline
        Assert.Empty(f.Rasterise(f.GlyphIndex(' '), f.ScaleForEm(64), 0, 0).Pixels);
        var shifted = f.Rasterise(f.GlyphIndex('A'), f.ScaleForEm(64), 0.5f, 0);
        Assert.NotEqual(bitmap.Pixels, shifted.Pixels);
    }

    [Fact]
    public void ALoadedFaceIsSafeToShareBetweenThreads()
    {
        var expected = Kern("To");
        var results = new int[8];
        Parallel.For(0, results.Length, i =>
        {
            var f = PlexFont.Face;
            for (var k = 0; k < 200; k++) results[i] += f.Rasterise(f.GlyphIndex('S'), f.ScaleForEm(48), 0.25f, 0).Pixels.Length + f.Kerning(f.GlyphIndex('T'), f.GlyphIndex('o')) - expected;
        });
        Assert.Single(results.Distinct());
    }

    [Fact]
    public void AnEmptyFileIsRefusedNamingWhy()
    {
        var e = Assert.Throws<FontException>(() => FontFace.Load([]));
        Assert.Contains("empty", e.Message);
    }

    [Fact]
    public void APngRenamedTtfIsRefusedNamingWhy()
    {
        var png = File.ReadAllBytes(Path.Combine(PlexFont.RepoRoot, "samples", "boulder.png"));
        var e = Assert.Throws<FontException>(() => FontFace.Load(png));
        Assert.Contains("not a TrueType or OpenType font", e.Message);
    }

    [Fact]
    public void ATtcCollectionIsRefusedNamingWhy()
    {
        var ttc = new byte[64];
        "ttcf"u8.CopyTo(ttc);
        var e = Assert.Throws<FontException>(() => FontFace.Load(ttc));
        Assert.Contains("collection", e.Message);
    }

    [Fact]
    public void AFontWithNoCmapIsRefusedNamingWhy()
    {
        // A valid sfnt header listing one table, "head": no cmap.
        var bytes = new byte[12 + 16 + 54];
        bytes[1] = 1; // version 0x00010000
        bytes[5] = 1; // numTables
        "head"u8.CopyTo(bytes.AsSpan(12));
        var e = Assert.Throws<FontException>(() => FontFace.Load(bytes));
        Assert.Contains("cmap", e.Message);
    }

    [Fact]
    public void TruncatedFontBytesAreRefusedNotCrashed()
    {
        var bytes = PlexFont.Bytes[..400];
        Assert.Throws<FontException>(() => FontFace.Load(bytes));
    }
}
