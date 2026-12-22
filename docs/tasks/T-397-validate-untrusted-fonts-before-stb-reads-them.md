---
description: >-
  A font beside a graph can still crash carve or patina inside stb: CFF outlines are read through an unbounded buffer, composite glyphs recurse without a limit, and glyph outlines are not checked. Validate them before stb runs.
---
# T-397 — Validate untrusted fonts before stb reads them

**Status:** Open

**Pri:** P2

**Milestone:** — (off-milestone)

**Batch:** — (standalone)

**Depends on:** — (none)

## Goal

A `text` node names a font file beside its graph, so a shared graph can carry a hostile font. M-47 bounds-checks the
TrueType tables before StbTrueTypeSharp reads them (RV-194). It left these cases open, where a few changed bytes still
crash the process with an exception .NET cannot catch. Close them, refusing each bad font with a `FontException` that
names why, so that it surfaces as a fault on `font`.

## Scope

- **CFF outlines** (`.otf` with a `CFF ` table and no `glyf`). stb opens the CFF table as a 512 MiB buffer
  (`stbtt__new_buf(data+cff, 512*1024*1024)`), not the table's length. `FontTables.cs:79` skips every check for such a
  font, and its comment wrongly says stb bounds-checks them. Bounds-check, against the `CFF ` table's length, the
  structures stb walks: the header, the Name, Top DICT, String and Global Subr INDEXes, CharStrings, the Private DICT
  and Subrs, FDArray and FDSelect. Or refuse CFF fonts; that is the person's call, since T-386 promised `.ttf` or
  `.otf`. RV-198's case: set the Name INDEX count of a CFF `.otf` to 0xFFFF and its offSize to 4, and `FontFace.Load`
  dies with an AccessViolation.
- **Composite glyphs.** stb recurses through components with no cycle or depth check. Walk each composite's component
  indices, and refuse a cycle, an index out of range, or depth past a small limit. RV-198's case: in Plex Sans Bold,
  glyph 111 (`"`) names glyph 110; change it to 111, and rasterising `"` ends in a stack overflow.
- **Glyph outlines.** Check each simple glyph's contour end points, flags and coordinates against its own span in
  `glyf` (the person excluded this from M-47).
- **Tests.** Patched font bytes for each case, refused naming why. The 315 Windows fonts that load today must still
  load, as must Plex.

## Notes

- **Filed 2026-12-22** from M-47's review rounds RV-194 and RV-198. The person accepted the CFF risk for M-47 and asked
  for font validation to be recorded as its own work rather than widen the milestone.
- **What M-47 already checks** is `src/Patina.Graphs/Fonts/FontTables.cs`: the table directory, `head`/`hhea`/`maxp`,
  `loca` against `glyf`, `hmtx`, `cmap` subtables (formats 0, 4, 6, 12, 13, 14), the `kern` length, the GPOS work cap,
  and the out-of-range glyph clamp.
