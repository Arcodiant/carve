using Patina.Graphs.Fonts;

namespace Patina.Graphs.Tests;

/// <summary>The committed sample font, IBM Plex Sans Bold, loaded once and shared (a FontFace is safe to share).</summary>
internal static class PlexFont
{
    public static string RepoRoot
    {
        get
        {
            for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
                if (File.Exists(Path.Combine(dir.FullName, "Carve.slnx"))) return dir.FullName;
            throw new DirectoryNotFoundException("Carve.slnx not found above the test folder");
        }
    }

    public static string Path_ => Path.Combine(RepoRoot, "samples", "fonts", "IBMPlexSans-Bold.ttf");

    public static byte[] Bytes => File.ReadAllBytes(Path_);

    public static FontFace Face { get; } = FontFace.Load(File.ReadAllBytes(Path_));

    /// <summary>The glyph index of a codepoint, and the advance of a string's glyphs with no kerning, in font units.</summary>
    public static int G(char c) => Face.GlyphIndex(c);

    public static int A(char c) => Face.Advance(G(c));
}
