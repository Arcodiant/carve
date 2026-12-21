using Empyrean;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Patina.Graphs.Fonts;
using PatinaFace = Patina.Graphs.Fonts.FontFace;

namespace Patina.Server.Tests;

/// <summary>
/// T-386: Patina.Graphs' own <see cref="TextLayout"/> breaks lines as the engine's <c>IFont.BreakLines</c> does, and its missing
/// set is the engine's <c>HasGlyph</c>. The engine's font loader comes from the headless graphics services; it needs the
/// engine's resource manager but no frame is drawn. Widths are chosen clear of the kerning difference (engine need 13).
/// </summary>
[Trait("Tier", "unit")]
public class TextLayoutEngineCrossCheckTests
{
    private static readonly string FontPath = Path.Combine(Root(), "samples", "fonts", "IBMPlexSans-Bold.ttf");

    private static string Root()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "Carve.slnx"))) return dir.FullName;
        throw new DirectoryNotFoundException("Carve.slnx not found above the test folder");
    }

    private static (IFont Engine, PatinaFace Mine) Fonts()
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.Logging.SetMinimumLevel(LogLevel.Warning);
        builder.Services.AddEmpyreanCore();
        builder.Services.AddEmpyreanGraphicsHeadlessCore();
        builder.Services.AddEmpyreanConfiguration(builder.Configuration);
        var host = builder.Build();
        var loader = host.Services.GetRequiredService<IFontLoader>();
        var bytes = File.ReadAllBytes(FontPath);
        // The engine's pixel size is the ascent-descent height (stb's ScaleForPixelHeight), not the em: at 1300 px for this font
        // (ascent 1025, descent -275) one pixel is one font unit, so widths below are in font units.
        var mine = PatinaFace.Load(bytes);
        return (loader.GetFont(loader.LoadFace(bytes), mine.Ascent - mine.Descent), mine);
    }

    public static TheoryData<string, int> Cases => new()
    {
        { "TITAN SATURN", 5000 },
        { "TITAN SATURN", 9000 },
        { "TITAN    SATURN", 5000 },
        { "SATURNSATURNSATURN", 5000 },
        { "TITAN SATURNSATURN TITAN", 5000 },
        { "TITAN\nSATURN\n\nI", 3600 },
        { "  TITAN SATURN", 4000 },
        { "TITAN  ", 2500 },
        { "I I I I I I I I I I", 1850 },
        { "SATURN SATURN SATURN", 3990 },
        { "A", 100 },
        { "TITAN\n", 5000 },
        { "SATURN ", 3500 },
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public void LinesAreTheEnginesBreakLines(string text, int widthUnits)
    {
        var (engine, mine) = Fonts();
        var expected = engine.BreakLines(text, widthUnits, 1f);
        var box = new[] { 0.0, 0.0, widthUnits * 1e-4, 1.0 };
        var laid = TextLayout.Lay(mine, text, box, 0.1);
        Assert.Equal(expected, laid.Lines.Select(l => text.Substring(l.Start, l.Length)).ToArray());
    }

    [Fact]
    public void TheMissingSetIsTheEnginesHasGlyph()
    {
        var (engine, mine) = Fonts();
        const string text = "AЖ€中\U0001F600 x";
        var laid = TextLayout.Lay(mine, text, [0, 0, 1, 1], 0.1);
        var expected = new List<int>();
        for (var i = 0; i < text.Length; i += char.IsSurrogatePair(text, i) ? 2 : 1)
            if (!engine.HasGlyph(char.ConvertToUtf32(text, i))) expected.Add(char.ConvertToUtf32(text, i));
        Assert.Equal(expected, laid.Missing.Select(m => m.Codepoint));
        Assert.Equal([0x4E2D, 0x1F600], expected);
    }
}
