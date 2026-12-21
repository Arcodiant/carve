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

## Required tasks

Not planned yet.

## Retrospective
