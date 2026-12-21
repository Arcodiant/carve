---
description: >-
  A Patina node that draws a string in a chosen font as an antialiased greyscale mask, for printed ink, roughness or a glowing label with no extra triangles
---
# M-47 — Text as a mask

**Status:** Planned

**Depends on:** M-28

**One-liner:** *A Patina node that draws a string in a chosen font as an antialiased greyscale mask, for printed ink, roughness or a glowing label with no extra triangles*

## What this milestone delivers

A text node in [M-28](M-28-a-node-library.md)'s library: a string, font, size, weight, alignment and letter spacing
in, an antialiased greyscale mask out. It feeds the existing nodes, so one string can drive printed ink, roughness or
an emissive display on any UV-mapped surface, and later supply artwork to
[M-31](M-31-strokes-volumes-and-decals.md)'s projected decals.

- A reproducible default font, shipped with its licence and notices, its version recorded. Explicit font selection
  besides. No silent substitution from system fonts.
- A missing font or glyph is reported in the node's diagnostics.
- The mask is deterministic, as every graph is ([D-7](../design/D-7-texture-graphs-and-layered-surfaces.md)): the
  same pixels in patina and in Carve, pinned by a canary over a fixed string's mask.

Content: a key labelled `A` and a screen reading `SATURN`, changed through MCP to `B` and `TITAN`, saved, reopened and
exported. Both changes show in the preview and the `.glb`, with no external PNG and no triangles beyond the unlabelled
surfaces'.

## Why

From the VT-82 terminal build's revised requests (2026-12-20, draft 1). With no text in a graph, its lettering was
modelled: one box per run of pixels in a 5x7 font, 3,318 boxes, **39,816 of the export's 111,460 triangles (35.7%)**,
17,340 of them in the 98 key legends. The count was reproduced from `VT82.carve` and `VT82.glb` by a read-only script
in the requests.

**Decided by the person (2026-12-20): `Patina.Graphs` may take a font package.** The "no package at all" rule in
`CLAUDE.md` dates from [M-33](M-33-fast-png-encoding.md), where `StbImageWriteSharp` was replaced for speed and the
rule written down from the state left behind; no ruling ever argued against packages. What stands is D-7's: no
engine (so graphs are tested with no GPU), no `System.Random`, no wall clock, and determinism held by a canary. This
milestone rewords the `CLAUDE.md` rule to say so and narrows the guard tests (`ReferencesNoPackageAssembly`,
`TheProjectFileDeclaresNoPackage`) to allow the font package by name.

## Open at planning

- Which package. StbTrueTypeSharp is the engine's own (Empyrean.Graphics 0.139.3 loads TTF/OTF with it), pure C#;
  others may antialias better. Its licence, platforms and any native runtime needs go in the task.
- The default font: the engine's built-in 8x16 bitmap font (Arcodiant's own, and the one a game's HUD text uses, if
  its glyph data can be had outside the engine), or a redistributable TTF.
- Layout rules: follow the engine's `IFont` (line breaking, kerning, `HasGlyph`, a substitute glyph's drawing), so a
  string wraps and reports missing glyphs as it would in a game.
- Size: in pixels of the output, or in UV units so the layout holds at every output size.

**Decided at planning (2026-12-20).** Every ruling below is the person's, each on the option recommended to them,
except where it says otherwise.

- **Package: StbTrueTypeSharp 1.26.12**, the engine's own (Empyrean.Graphics 0.129.0, the pinned version, depends on
  it). It is public domain (its README), pure managed (netstandard2.0, no native assets) and has no dependencies.
  `Patina.Graphs` takes it by name; the guards allow it and nothing else (T-386).
- **No default font** (the person's ruling, against the recommendation and against this file's first line under *What
  this milestone delivers*). A `text` node names a `.ttf` or `.otf` file beside the graph, as `image` names a PNG.
  - A missing or unreadable file is a fault. There is no system-font fallback.
  - The samples and scenarios use **IBM Plex Sans Bold 1.3.6**, committed unmodified with its OFL licence in
    `samples/fonts/`.
- **Weight is the font file.** There is no `weight` parameter; a bold label names a bold file. (stb reads no
  variable-font axes.)
- **Layout follows the engine's `IFont`**: break at ASCII spaces, hard-break an over-wide word, always break on `\n`,
  pair kerning, and line height from the font. It is held against the engine's `BreakLines` by a cross-check test.
- **Kerning is Patina's own full GPOS reader.** The planning probe found stb_truetype's GPOS kerning stops at the
  first lookup that covers the left glyph. On Plex Sans Bold it gives 0 for `To`, `Ta`, `VA`, `TA` and `TI`, where
  the font gives −65, −70, −54, −65 and −4 (read with fontTools). It still uses stb for outlines, metrics and
  rasterising. The person asked whether to switch libraries; the answer was no, since only kerning is wrong. The
  engine's same gap is **engine need 13** in D-1.
- **Size and placement in UV units**: the em height as a fraction of the image height, and a box `[x, y, w, h]` in
  0..1. The layout is decided in font units, so it is the same at every output size.
- **A missing glyph is drawn as `.notdef` and named in a note.** Validation gains a non-refusing `notes` list,
  shown by patina's tools and as warnings in carve (T-388, T-390).
- **Text is changed through MCP by graph slot parameters in carve**: `{graph, output, size, parameters:
  {"label": "B"}}`.
  - Graphs gain string parameters an exposed parameter can drive (T-387).
  - Carve stores the slot parameters in **Carve file version 16**, the free one on `main` at planning. It is
    re-read before T-390 starts.
  - One graph serves many surfaces, which M-49 builds on.
- **The canary is two-sided.** A pinned hash of `SATURN`'s mask (T-388) holds the rasteriser's bytes. Carve's bake
  of the sample graphs equals patina's committed PNGs (T-390).
- **Checked at planning, not left to a task:**
  - stb loads Plex Sans Bold and gives antialiased coverage (`SATURN` at 64 px: 1,034 partial texels);
  - glyph lookup reports U+4E2D and U+1F600 missing;
  - the kerning fault above;
  - the description budgets against the 3,686 cut: `define_graph` 3,675, `edit_graph` 3,651, `export` 3,679,
    `check` 3,679 and `swatch` 3,666 in patina; `define_material` 3,678, `get_mesh` 3,684 and `render` 3,637 in
    carve. No task adds a sentence without moving text into `nodes` or `help`.
  - `.glb` export embeds textures (`GlbExport`'s `MemoryImage`), so "no external PNG" holds by construction and is
    tested.
  - The engine's built-in 8x16 font is Spleen (BSD-2), ASCII only, a PNG in the package. It was not taken, since
    there is no default.
  - No sound or motion is added, so there is no listening or real-time pass. The look of the ink and the glow is the
    person's, ruled on the PNGs in T-388 and on carve's frames in T-391.

**The agreed sketch.**

```
NODE  text   (no inputs; one grey output `out`, 0 outside glyphs and outside its box)
  text     string, 1..512 chars, '\n' breaks a line           (exposable as a graph parameter)
  font     path to a .ttf/.otf beside the graph (required; read at validation, like image's PNG)
  size     em height as a fraction of the image height, 0.005..1     default 0.1
  box      [x, y, w, h] in 0..1, the text laid out and CLIPPED inside it (no wrap across the image edge)
                                                                 default [0, 0, 1, 1]
  align    left | centre | right                                 default centre
  valign   top | middle | bottom                                 default middle
  spacing  letter spacing, a fraction of the em, -0.5..1         default 0
  Layout as IFont: break at ASCII spaces past box width, hard-break an over-wide word,
  always break on '\n', pair kerning (kern + GPOS), line height from the font's metrics.

   0,0 +------------------------------------+         box [0.1, 0.3, 0.8, 0.4]
       |                                    |         align centre, valign middle
       |    +--------------------------+    |
       |    |          SATURN          |    |  <- glyphs antialiased, 0..1 coverage
       |    +--------------------------+    |
       |                                    |
       +------------------------------------+ 1,1

CONTENT  (carve scenario `labels`, from a plain launch, through the tools)

   key: 18 x 18 x 8 mm box              screen: 160 x 90 x 10 mm box, front face UV 0..1
   top face UV 0..1
        +---------+                     +--------------------------------+
       /    A    /|                     |                                |
      +---------+ |                     |            SATURN              |  green glow (emissive)
      |         | +                     |                                |  on dark glass (base colour)
      |         |/                      |                                |
      +---------+                       +--------------------------------+
   ink: dark, rough 0.3 on
   light plastic, rough 0.6

   samples/graphs/legend.texgraph  text -> blend(plastic, ink) -> base_colour; -> roughness
                                   parameter `label` drives text.text (default "A")
   samples/graphs/screen.texgraph  text -> base_colour (dark glass), named output `glow` -> emissive
                                   parameter `label` (default "SATURN")
   samples/fonts/<font>.ttf + its licence, committed

   steps: build -> render front, three-quarter, close on the key top, grazing on the screen
          -> define_material with parameters {label:"B"} / {label:"TITAN"} -> same four frames
          -> save, open (frames byte-identical) -> export -> render_glb vs render (D-6 rule)
          -> .glb read back: two materials' textures equal carve's bakes, no PNG beside the
             model, triangle count = the same two boxes with plain colours (24)
```

**Order.**

| Wave | Tasks | Why |
|---|---|---|
| 1 | T-386, T-387 | fonts and layout; string parameters. There are no shared files except `CLAUDE.md`'s `Patina.Graphs` row (keep both sides). |
| 2 | T-388 | the node, the notes and the samples need both. A stop for the person's look ruling. |
| 3 | T-389, T-390 | patina's scenario; carve's slot parameters. These are separate files except `CLAUDE.md` (different rows). |
| 4 | T-391 | the carve content needs the samples' variants (T-389) and slot parameters (T-390). A stop for the person's look ruling. |

## Required tasks

- [ ] [T-386](../tasks/T-386-fonts-and-text-layout-in-patina-graphs.md) — Patina.Graphs takes StbTrueTypeSharp: a .ttf or .otf read for its glyphs and metrics, GPOS pair kerning read in full, and a string laid out in a box as the engine's IFont breaks lines; IBM Plex Sans Bold committed with its licence
- [ ] [T-387](../tasks/T-387-graph-parameters-drive-text.md) — A graph's exposed parameter may drive a text parameter, so swatch, export and check set a label's string through parameters as they set a number
- [ ] [T-388](../tasks/T-388-the-text-node.md) — text draws a string in a named font into an antialiased greyscale mask, laid out and clipped in a UV box; a missing glyph is drawn as .notdef and named in validation's new notes; the legend and screen samples
- [ ] [T-389](../tasks/T-389-labels-in-patina-s-scenario.md) — scenario-patina opens the legend and screen samples, relabels them through edit_graph and parameters, shows a missing glyph's note, and compares exports byte for byte with the samples
- [ ] [T-390](../tasks/T-390-graph-slot-parameters-in-carve.md) — A material's graph slot takes parameters, {graph, output, size, parameters}, set on the graph for its bake, kept in Carve file version 16, shown by get_mesh and check with the graph's notes
- [ ] [T-391](../tasks/T-391-the-labelled-key-and-screen-in-carve.md) — scenario-labels builds a key labelled A and a screen reading SATURN through the tools, relabels them B and TITAN, saves, reopens and exports; the .glb has no PNG beside it and no extra triangle

## Retrospective
