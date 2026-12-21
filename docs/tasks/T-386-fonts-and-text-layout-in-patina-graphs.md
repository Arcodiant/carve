---
description: >-
  Patina.Graphs takes StbTrueTypeSharp: a .ttf or .otf read for its glyphs and metrics, GPOS pair kerning read in full, and a string laid out in a box as the engine's IFont breaks lines; IBM Plex Sans Bold committed with its licence
---
# T-386 — Fonts and text layout in Patina.Graphs

**Status:** Done

**Pri:** P1

**Milestone:** M-47

**Batch:** — (standalone)

**Depends on:** — (none)

**Verify:** patina-unit, graphs-unit

## Goal

`Patina.Graphs` can read a TrueType or OpenType font and lay a string out in a box, engine-free and deterministic:
the glyphs, their metrics, the font's full GPOS pair kerning and the line breaks, all independent of the output size.
T-388's `text` node rasterises what this lays out.

## Scope

- **The package.** Add `StbTrueTypeSharpVersion` 1.26.12 to `Directory.Build.props`, beside `StbImageSharpVersion`.
  It is the version the pinned engine (Empyrean.Graphics 0.129.0) depends on. Reference it from
  `src/Patina.Graphs/Patina.Graphs.csproj` by that property.
  - It is public domain (its README's "License" section), pure managed (netstandard2.0, no native assets) and has no
    dependencies.
  - Set `AllowUnsafeBlocks` in that project only if stb's API needs pointers. Keep the unsafe code in one file.
- **The guards, narrowed by name** (the person's ruling, M-47's file). `PatinaGraphsIsEngineFreeTests`:
  - `ReferencesNoPackageAssembly` allows exactly the assembly `StbTrueTypeSharp`, and nothing else;
  - `TheProjectFileDeclaresNoPackage` allows exactly a `PackageReference` to `StbTrueTypeSharp`, and nothing else.
  - Rename both tests to say what they now hold.
  - Show each guard failing on a second package name: test the predicate on a list that includes one.
  - Do not widen this task into T-196's gap (a lower-case or imported `PackageReference`).
- **`CLAUDE.md`'s rule.** Reword the `Patina.Graphs` architecture rule from "no package at all" to what stands:
  - no engine or `Arcodiant.*` package, no `System.Random`, no wall clock;
  - one package, StbTrueTypeSharp, allowed by name, for fonts (M-47);
  - determinism held by canaries: `PngWriterTests`, and T-388's text canary.
  - Add the `Fonts/` folder to `Patina.Graphs`' row of the Layout table.
- **`src/Patina.Graphs/Fonts/`**, engine-free:
  - **`FontFace`.** It is read from a file's bytes. A `.ttc` collection, a file stb cannot initialise, and a font with
    no `cmap` are each refused with an error that names the reason.
    - Units per em, ascent, descent and line gap: from `hhea`, as stb gives them; record which table under
      `### As built`.
    - The glyph index for a codepoint. Index 0 means missing, as the engine's `HasGlyph` does.
    - Advance and left side bearing.
    - A glyph's coverage bitmap at a scale and sub-pixel offset. T-388 calls this; it lives here so the unsafe code
      stays in one place.
    - `FontFace` is immutable after load and safe to share between threads: M-40 will evaluate tiles in parallel.
  - **`GposKerning`**, Patina's own reader. Do not use stb's `stbtt_GetCodepointKernAdvance`: it stops at the first
    lookup that covers the left glyph. That is engine need 13 in D-1, found at planning.
    - Take the lookups the `kern` feature lists under script `DFLT`, else `latn`, default language system.
    - Read lookup type 2 (pair adjustment), formats 1 and 2, and type 9 (extension) that wraps a type 2.
    - In each lookup, the first subtable whose coverage holds the left glyph decides that lookup's value. A format 1
      subtable that does not list the pair passes on to the next subtable, as the OpenType spec says.
    - Sum the values over the lookups.
    - Read `XAdvance` from Value1 whatever other value-format bits are set: size each value record by its format.
    - A font with no GPOS falls back to its legacy `kern` table, through stb.
  - **`TextLayout`.** `Lay(face, text, box, emSize, align, valign, spacing)` gives the lines and, for each glyph, its
    codepoint, glyph index and pen position.
    - Everything is in **UV units of the image**: `emSize` is the em height as a fraction of the image height, and
      `box` is `[x, y, w, h]` in 0..1. The layout is decided in font units scaled by `emSize`, never in pixels, so
      the same string breaks into the same lines at every output size (the person's ruling: UV units).
    - It reports each codepoint the font lacks, with its index in the string.
- **Layout rules, as the engine's `IFont`** (`docs/api/IFont.md` in the Empyrean.Graphics package):
  - break at ASCII spaces when a line would pass the box width;
  - hard-break a word wider than the box;
  - always break on `\n`;
  - kern between adjacent glyphs on a line;
  - `spacing` is added after every glyph but the last on a line, as a fraction of the em;
  - line height is ascent − descent + line gap;
  - `align` is left, centre or right, by the line's inked advance width; `valign` is top, middle or bottom, by the
    block's line count times the line height.
  - Read the engine's own docs for how it treats a space at a break and a run of spaces, and do the same. Write down
    what it does under `### As built`.
  - A missing glyph takes `.notdef`'s (glyph 0) advance, as the engine draws it.
- **The sample font.** Commit `samples/fonts/IBMPlexSans-Bold.ttf`, unmodified, with `samples/fonts/OFL.txt`:
  - both from IBM Plex Sans 1.3.6, the `ibm-plex-sans.zip` asset of GitHub release `@ibm/plex-sans@1.3.6` of
    `IBM/plex`, at `fonts/complete/ttf/`;
  - `IBMPlexSans-Bold.ttf`: 207,396 bytes, SHA-256 `22f59d358e8b9b9fb38ac6ee26a7ea7263ffa1c89a9056c101acff5add91f5d6`;
  - `license.txt`, committed as `OFL.txt`: SHA-256 `91c25c350d3cac39da2736d74f7ba37ef648f5237a4e330a240615bc8d8c4360`.
  - Add `samples/fonts/README.md` with the name, version, source, hashes and licence.
  - Add a test that holds the font's hash.
- **Tests**, `tests/Patina.Graphs.Tests/FontTests.cs` and `TextLayoutTests.cs`, `Tier` `unit`:
  - **Kerning**, Plex Sans Bold, in font units, against values read from its GPOS table by fontTools at planning:
    - `AV` −54, `AT` −65, `To` −65, `Ta` −70, `VA` −54, `TA` −65, `TI` −4;
    - a pair with no kerning, for example `HH`, is 0;
    - show stb's own answer differs on `To`, so the test proves the reader is needed.
  - **Glyphs**: `A`, `Ж` and `€` are present (glyph indices 33, 740 and 193 at planning); U+4E2D and U+1F600 are
    missing.
  - **Layout**, worked by hand from the metrics:
    - `SATURN` centred in a box;
    - `TITAN` with and without kerning;
    - a two-word string that breaks at the space;
    - a long word hard-broken;
    - `\n`;
    - each alignment and vertical alignment;
    - negative and positive `spacing`;
    - a string with a missing glyph (reported, with `.notdef`'s advance).
  - **Size-invariance**: the lines and every placement in UV units are bit-identical at `emSize` values that differ
    only by the output size they will be drawn at. Check this by laying out through the API T-388 will call, at
    sizes 64, 256 and 4096.
  - **Refusals**: an empty file, a PNG renamed `.ttf`, and a `.ttc`, each refused naming why.
  - **Breaks**: a table of broken copies, each of which must fail a test above:
    - kerning taken from stb;
    - kerning from lookup 1 only;
    - a break at a non-space;
    - centring by advance including the trailing spacing;
    - layout in pixels.
- **The engine cross-check.** In `tests/Patina.Server.Tests`, which reaches the engine through `Patina.Server`:
  - load Plex Sans Bold through the engine's `IFontLoader.LoadFace(byte[])` and `GetFont`;
  - hold `TextLayout`'s lines equal to `IFont.BreakLines` for a table of strings and widths, with widths chosen clear
    of the kerning difference;
  - hold `HasGlyph` equal to the layout's missing set.
  - If the loader needs a device, the class is `regression` (suite `patina-regression`); say so under `### As built`.
  - If the engine's line breaks differ in a rule (not in a kerning-driven width), stop and ask the person which to
    follow. Do not land a divergence.

## Notes

- **Ruled by the person at planning (2026-12-20):**
  - StbTrueTypeSharp is the package;
  - there is no default font: a graph names its font file;
  - weight is the font file, with no `weight` parameter;
  - layout follows the engine's `IFont`;
  - size and placement are in UV units;
  - kerning is Patina's own full GPOS reader. stb's kerning is not used, and the engine's gap is engine need 13 in
    D-1.
- **This task decides the API T-388 builds on**: `FontFace`, `GposKerning` and `TextLayout`. It is design-heavy:
  give it Opus. Expect a hand-off at the 60-call checkpoint.
- **Write under `### As built`, for T-388:**
  - the signatures;
  - how a glyph bitmap is asked for (scale, sub-pixel shift, the box it covers);
  - the space and run-of-spaces rules as the engine's docs give them;
  - the metrics tables read.
- **Files**: `Directory.Build.props`, `Patina.Graphs.csproj`, `src/Patina.Graphs/Fonts/*`,
  `PatinaGraphsIsEngineFreeTests.cs`, the new test files, `samples/fonts/*` and `CLAUDE.md`'s rule and Layout row.
  - T-387 runs beside this task and also edits `CLAUDE.md`'s `Patina.Graphs` Layout row. Keep both sides.
  - No other task in this wave touches the csproj or the guard.
- **"Plex" is a Reserved Font Name under the OFL.** The file is committed unmodified. Never subset or alter it under
  that name.
- **A later engine bump may raise StbTrueTypeSharp.** NuGet unifies upward, and that would change the rasteriser's
  bytes. T-388's canary catches it. Say so beside the version property.
- **User docs**: no tool changes here, so no `guide/` page changes. Write that under `### As built`.

### As built

Run on Claude Sonnet 5.5 (the task note asked for Opus; this ran on Sonnet).

**Signatures** (namespace `Patina.Graphs.Fonts`, engine-free):
- `FontFace.Load(byte[]) : FontFace`; throws `FontException` naming the reason: empty, a `.ttc` collection, not an sfnt, no `cmap`, no `head`/`hhea`, or stb cannot initialise it. Immutable, pinned bytes, shareable between threads (a test runs it in parallel).
- Properties in font units: `UnitsPerEm` (the `head` table), `Ascent`, `Descent`, `LineGap` (the `hhea` table, through stb's `stbtt_GetFontVMetrics`), `LineHeight = Ascent - Descent + LineGap`. Plex Sans Bold: 1000, 1025, -275, 0.
- `GlyphIndex(cp)`, `HasGlyph(cp)` (index 0 is missing), `Advance(glyph)`, `LeftSideBearing(glyph)` (stb's `hmtx` reads), `Kerning(leftGlyph, rightGlyph)` (GPOS sum, else legacy `kern` through stb), `StbKerning` (stb's own answer, for tests only), `ScaleForEm(emPixels)`.
- `GposKerning.Read(byte[])` (null when no GPOS), `.Kerning(l, r)`, `.LookupCount`.
- `TextLayout.Lay(face, text, ReadOnlySpan<double> box, emSize, HorizontalAlign align, VerticalAlign valign, spacing, aspect = 1) : TextLayoutResult(Lines, Glyphs, Missing)`. `LaidLine(Start, Length, Width)` is a UTF-16 range of the string and its inked width in U; `PlacedGlyph(Index, Codepoint, Glyph, Line, X, Y)` is the pen position on the baseline in UV; `MissingGlyph(Index, Codepoint)`.
- `aspect` (image width over height, default 1) is an addition to the spec's signature: an em is `emSize` tall in V and `emSize / aspect` wide in U, so a non-square image keeps square glyphs. T-388 passes the image's own.

**A glyph bitmap, for T-388:** `face.Rasterise(glyph, scale, shiftX, shiftY) : GlyphBitmap(Pixels, Width, Height, OffsetX, OffsetY)`. `scale` is pixels per font unit (`face.ScaleForEm(emPixels)`, with emPixels = emSize x image height). The shifts are the sub-pixel part of the pen's pixel position (0..1, y down). The bitmap is 8-bit coverage, top row first, covering only its own box; `OffsetX`/`OffsetY` give its top-left in whole pixels relative to the pen on the baseline (OffsetY is negative above it). A glyph with no outline (a space) gives a 0x0 bitmap. Pen pixel = floor of (UV x image size); the fraction is the shift.

**Layout, and what the engine does** (all held equal to `IFont.BreakLines` by `TextLayoutEngineCrossCheckTests`, 13 strings): breaks only at ASCII spaces; a space never makes a line overflow (it hangs); at a soft break the whole run of spaces is dropped, and a run inside a line keeps its advances; a line of leading spaces is not broken at those spaces; a word wider than the box hard-breaks before the glyph that passes it; `\n` always breaks and a text ending in `\n` ends with an empty line; an empty string has no lines; a line holds at least one glyph. No divergence found from the engine in any rule. The first baseline is the block top plus the ascent, then one line height per line. The line width for alignment is advances plus kerning plus spacing between glyphs (none after the last).
Missing codepoints take glyph 0 and its advance; an astral codepoint is one glyph indexed by its first UTF-16 char.

**Engine facts found:** the engine's pixel size is the ascent-descent height, not the em (stb's `ScaleForPixelHeight`): the cross-check loads at `Ascent - Descent` px so one pixel is one font unit. The engine's `FontLoader` runs in the headless graphics services with no frame drawn, so the cross-check is `unit` (suite `patina-unit`), not `regression`. Engine need 13 (D-1) already records stb's partial kerning; no new row.

**Metrics tables read:** `head` (units per em), `hhea` (ascent, descent, line gap), `hmtx` (advance, bearing), `cmap` (through stb), `GPOS` (ScriptList, FeatureList, LookupList; types 2 and 9; by Patina), `kern` only as the no-GPOS fallback.

**Guards:** renamed `ReferencesNoPackageAssemblyButStbTrueTypeSharp` and `TheProjectFileDeclaresNoPackageButStbTrueTypeSharp`; both share one predicate, and `TheGuardsRefuseASecondPackage` shows it failing on a second name and on near misses. T-196's gap is not widened.

**Broken copies:** `TextLayoutTests.EachBrokenCopyIsCaught` computes each of the five and shows it differs from what a test above holds (stb kerning, lookup 0 only through `GposKerning.KerningOfLookup`, a break at a non-space, centring with trailing spacing, layout in pixels). The first two are exercised against the real reader; the last three are hand-built copies, not mutated production code.

**Not checked:** a font with a GPOS format 1 pair that passes to a later subtable, and a type 9 extension, are read as the spec says but Plex Sans Bold exercises only what it has; stb's `InitFont` on a truncated or hostile font is only tried on one truncated file. Kerning `kern`-only fallback has no test font.

**User docs:** no tool changes here, so no `guide/` page changed.

**Landing:** continued by Sonnet 5.5. `finish` had not landed because the branch was not on T-387; the rebase onto `origin/milestone/M-47` conflicted only in `CLAUDE.md`'s `Patina.Graphs` row, resolved by keeping the milestone's row and inserting the T-386 fonts text after the validation clause. No code changed; verify passed after the rebase.
