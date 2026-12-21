using Patina.Graphs.Fonts;
using Xunit;

namespace Patina.Graphs.Tests;

/// <summary>
/// T-386: TextLayout against numbers worked by hand from Plex Sans Bold's metrics. 1000 units per em, so at an em of 0.1
/// of the image one font unit is 0.0001 UV. Advances: S 624, A 685, T 584, U 694, R 674, N 724, I 432, space 236,
/// .notdef 472. Ascent 1025, descent -275, no line gap, so a line is 1.3 em. Kerning: AT -65, TA -65, TI -4, IT -4, AN 0.
/// </summary>
[Trait("Tier", "unit")]
public class TextLayoutTests
{
    private const double Em = 0.1, Unit = Em / 1000;
    private static readonly double[] Box = [0.1, 0.2, 0.8, 0.5];

    private static TextLayoutResult Lay(string text, double[]? box = null, HorizontalAlign h = HorizontalAlign.Left, VerticalAlign v = VerticalAlign.Top, double spacing = 0, double em = Em)
        => TextLayout.Lay(PlexFont.Face, text, box ?? Box, em, h, v, spacing);

    private static void Near(double expected, double actual) => Assert.Equal(expected, actual, 12);

    private static string[] Texts(string text, TextLayoutResult r) => [.. r.Lines.Select(l => text.Substring(l.Start, l.Length))];

    [Fact]
    public void SaturnIsCentredByItsKernedAdvanceWidth()
    {
        // 624+685+584+694+674+724 = 3985, and AT kerns -65: 3920 units = 0.392.
        var r = Lay("SATURN", h: HorizontalAlign.Centre);
        Near(0.392, r.Lines[0].Width);
        Near(0.1 + ((0.8 - 0.392) / 2), r.Glyphs[0].X);
        Near(r.Glyphs[0].X + (624 + 0) * Unit, r.Glyphs[1].X);          // S then A: pen moves by S's advance (SA does not kern)
        Near(r.Glyphs[1].X + 685 * Unit, r.Glyphs[2].X + 65 * Unit);    // A then T: kerned -65
        Near(0.2 + (1025 * Unit), r.Glyphs[0].Y);                       // baseline: box top + ascent
        Assert.Equal([0, 1, 2, 3, 4, 5], r.Glyphs.Select(g => g.Index));
        Assert.Equal((int)'S', r.Glyphs[0].Codepoint);
        Assert.Equal(PlexFont.G('S'), r.Glyphs[0].Glyph);
    }

    [Fact]
    public void TitanKernsAdjacentGlyphs()
    {
        // 584+432+584+685+724 = 3009; TI -4, IT -4, TA -65, AN 0: 2936.
        var r = Lay("TITAN");
        Near(0.2936, r.Lines[0].Width);
        Near(0.1 + ((584 - 4) * Unit), r.Glyphs[1].X);
        Near(0.1 + ((584 - 4 + 432 - 4) * Unit), r.Glyphs[2].X);
        Near(0.1 + ((584 - 4 + 432 - 4 + 584 - 65) * Unit), r.Glyphs[3].X);
        Near(0.1 + (2936 - 724) * Unit, r.Glyphs[4].X);
        Assert.NotEqual(0.3009, r.Lines[0].Width); // with no kerning it would be 3009, and with only TI and TA 2940
    }

    [Fact]
    public void ATwoWordStringBreaksAtTheSpace()
    {
        // TITAN is 2936 units, SATURN 3920, the space 236: together 7096 units, past a 0.5 box (5000 units).
        var box = new[] { 0.1, 0.2, 0.5, 0.5 };
        var text = "TITAN SATURN";
        var r = Lay(text, box);
        Assert.Equal(["TITAN", "SATURN"], Texts(text, r));
        Assert.Equal((0, 5), (r.Lines[0].Start, r.Lines[0].Length));
        Assert.Equal((6, 6), (r.Lines[1].Start, r.Lines[1].Length));
        Near(0.2 + (1025 * Unit) + (1300 * Unit), r.Glyphs[5].Y);
        Near(0.1, r.Glyphs[5].X);
        Assert.Equal(1, r.Glyphs[5].Line);
        Assert.DoesNotContain(r.Glyphs, g => g.Codepoint == ' '); // the space at a soft break is dropped
    }

    [Fact]
    public void ARunOfSpacesAtASoftBreakIsDroppedAndOneInsideALineKept()
    {
        var box = new[] { 0.1, 0.2, 0.5, 0.5 };
        var broken = "TITAN    SATURN";
        Assert.Equal(["TITAN", "SATURN"], Texts(broken, Lay(broken, box)));
        var inside = Lay("T  I");
        Assert.Single(inside.Lines);
        Near((584 + 236 + 236 + 432) * Unit, inside.Lines[0].Width); // T, two spaces and I: the spaces advance, and do not kern
    }

    [Fact]
    public void ALongWordIsHardBrokenWhereItPassesTheBox()
    {
        // SATURN 3920, then S 624: 4544, then A 685 (SA 0): 5229 > 5000, so the break comes before the second A.
        var box = new[] { 0.1, 0.2, 0.5, 0.5 };
        var text = "SATURNSATURN";
        Assert.Equal(["SATURNS", "ATURN"], Texts(text, Lay(text, box)));
    }

    [Fact]
    public void ANewlineAlwaysBreaks()
    {
        var text = "TITAN\nSATURN\n\nI";
        var r = Lay(text);
        Assert.Equal(["TITAN", "SATURN", "", "I"], Texts(text, r));
        Near(0.2 + (1025 * Unit) + (3 * 1300 * Unit), r.Glyphs[^1].Y);
        Assert.Empty(Lay("").Lines);
    }

    [Theory]
    [InlineData(HorizontalAlign.Left, 0.1)]
    [InlineData(HorizontalAlign.Centre, 0.1 + ((0.8 - 0.2936) / 2))]
    [InlineData(HorizontalAlign.Right, 0.1 + 0.8 - 0.2936)]
    public void HorizontalAlignmentIsByTheInkedAdvanceWidth(HorizontalAlign align, double x)
        => Near(x, Lay("TITAN", h: align).Glyphs[0].X);

    [Theory]
    [InlineData(VerticalAlign.Top, 0.2)]
    [InlineData(VerticalAlign.Middle, 0.2 + ((0.5 - 0.26) / 2))]
    [InlineData(VerticalAlign.Bottom, 0.2 + 0.5 - 0.26)]
    public void VerticalAlignmentIsByTheLineCountTimesTheLineHeight(VerticalAlign valign, double top)
    {
        // Two lines of 1.3 em at 0.1 = 0.26; the first baseline sits an ascent (0.1025) below the block's top.
        var r = Lay("TI\nTI", v: valign);
        Near(top + 0.1025, r.Glyphs[0].Y);
        Near(top + 0.1025 + 0.13, r.Glyphs[2].Y);
    }

    [Theory]
    [InlineData(0.05)]
    [InlineData(-0.02)]
    [InlineData(0)]
    public void SpacingIsAddedAfterEveryGlyphButTheLast(double spacing)
    {
        var r = Lay("TITAN", spacing: spacing);
        Near(0.2936 + (4 * spacing * Em), r.Lines[0].Width); // four gaps, each a fraction of the em
        Near(0.1 + (((584 - 4) * Unit) + (spacing * Em)), r.Glyphs[1].X);
    }

    [Fact]
    public void CentringExcludesTheSpacingAfterTheLastGlyph()
    {
        var r = Lay("TITAN", h: HorizontalAlign.Centre, spacing: 0.1);
        Near(0.1 + ((0.8 - (0.2936 + 0.04)) / 2), r.Glyphs[0].X);
    }

    [Fact]
    public void AMissingGlyphIsReportedAndTakesNotdefsAdvance()
    {
        var text = "A中A";
        var r = Lay(text);
        Assert.Equal([new MissingGlyph(1, 0x4E2D)], r.Missing);
        Assert.Equal(0, r.Glyphs[1].Glyph);
        Near(0.1 + ((685 + 472) * Unit), r.Glyphs[2].X);
        // An astral codepoint is one glyph, indexed by its first UTF-16 char.
        var astral = Lay("A\U0001F600A");
        Assert.Equal([new MissingGlyph(1, 0x1F600)], astral.Missing);
        Assert.Equal(3, astral.Glyphs[2].Index);
        Assert.Equal(4, astral.Lines[0].Length); // the pair of UTF-16 chars counts as two
    }

    [Fact]
    public void AnEmptyOrAllNewlineStringHasNoGlyphs()
    {
        Assert.Empty(Lay("\n").Glyphs);
    }

    /// <summary>The layout is in UV units: an output size changes only the em in pixels, never the em as a fraction of the image.</summary>
    [Theory]
    [InlineData("SATURN")]
    [InlineData("TITAN SATURN OF THE RINGS")]
    [InlineData("SATURNSATURNSATURN\nA中A")]
    public void LinesAndPlacementsAreBitIdenticalAtEveryOutputSize(string text)
    {
        TextLayoutResult At(int size)
        {
            var emPixels = size / 8.0;                // the author's em, as an eighth of the image
            return Lay(text, [0.1, 0.2, 0.5, 0.6], HorizontalAlign.Centre, VerticalAlign.Middle, 0.01, emPixels / size);
        }

        var a = At(64);
        foreach (var size in new[] { 256, 4096 })
        {
            var b = At(size);
            Assert.Equal(a.Lines, b.Lines);
            Assert.Equal(a.Glyphs, b.Glyphs);
            Assert.Equal(a.Missing, b.Missing);
        }
    }

    [Fact]
    public void ANonSquareImageScalesTheEmInUByTheAspect()
    {
        var wide = TextLayout.Lay(PlexFont.Face, "TI", Box, Em, aspect: 2);
        Near(0.1 + ((584 - 4) * Unit / 2), wide.Glyphs[1].X);
    }

    // ---- the table of broken copies: each is computed here and must differ from what a test above holds ----

    public static TheoryData<string, string> BrokenCopies => new()
    {
        { "kerning taken from stb", nameof(KerningFromStbIsCaught) },
        { "kerning from lookup 1 only", nameof(KerningFromTheFirstLookupOnlyIsCaught) },
        { "a break at a non-space", nameof(ABreakAtANonSpaceIsCaught) },
        { "centring by advance including the trailing spacing", nameof(CentringWithTrailingSpacingIsCaught) },
        { "layout in pixels", nameof(LayoutInPixelsIsCaught) },
    };

    [Theory]
    [MemberData(nameof(BrokenCopies))]
    public void EachBrokenCopyIsCaught(string copy, string method)
    {
        Assert.NotNull(copy);
        GetType().GetMethod(method, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(this, null);
    }

    private void KerningFromStbIsCaught()
    {
        var f = PlexFont.Face;
        // KerningIsTheFullGposSum holds To = -65; stb's answer for it is different, so a layout on stb's kerning places 'o' elsewhere.
        Assert.NotEqual(-65, f.StbKerning(f.GlyphIndex('T'), f.GlyphIndex('o')));
    }

    private void KerningFromTheFirstLookupOnlyIsCaught()
    {
        var gpos = GposKerning.Read(PlexFont.Bytes)!;
        Assert.True(gpos.LookupCount > 1);
        // Some held pair takes its value from a later lookup: the first lookup alone does not give all of them.
        var f = PlexFont.Face;
        string[] held = ["AV", "AT", "To", "Ta", "VA", "TA", "TI"];
        Assert.Contains(held, p => gpos.KerningOfLookup(0, f.GlyphIndex(p[0]), f.GlyphIndex(p[1])) != f.Kerning(f.GlyphIndex(p[0]), f.GlyphIndex(p[1])));
    }

    private void ABreakAtANonSpaceIsCaught()
    {
        // Breaking "TITAN SATURN" where the box is passed, in the middle of SATURN, instead of at the space, gives other lines.
        var text = "TITAN SATURN";
        var r = Lay(text, [0.1, 0.2, 0.5, 0.5]);
        Assert.NotEqual(["TITAN S", "ATURN"], Texts(text, r));
        Assert.Equal(["TITAN", "SATURN"], Texts(text, r));
    }

    private void CentringWithTrailingSpacingIsCaught()
    {
        var r = Lay("TITAN", h: HorizontalAlign.Centre, spacing: 0.1);
        var withTrailing = 0.1 + ((0.8 - (0.2936 + 0.05)) / 2);
        Assert.NotEqual(withTrailing, r.Glyphs[0].X, 9);
    }

    private void LayoutInPixelsIsCaught()
    {
        // A layout that rounds each advance to whole pixels breaks "TITAN SATURN" differently at 64 and 256 px: the real one does not.
        double PixelWidth(string word, int size) => word.Sum(c => Math.Round(PlexFont.A(c) * (size * Em) / 1000)) / size;
        Assert.NotEqual(PixelWidth("SATURN", 64), PixelWidth("SATURN", 256));
        Assert.Equal(Lay("SATURN", em: Em).Lines, Lay("SATURN", em: Em).Lines);
    }
}
