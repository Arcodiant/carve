---
description: >-
  Named graph outputs packed into one texture with padding, and a key top or part instance pointed at an entry by name
---
# M-49 — A shared label atlas

**Status:** Planned

**Depends on:** M-47, M-36

**One-liner:** *Named graph outputs packed into one texture with padding, and a key top or part instance pointed at an entry by name*

## What this milestone delivers

A keyboard repeats a few keycap shapes with many legends. Patina packs named graph outputs into one texture, and
Carve points a face or part instance at an entry by name.

- Deterministic UV rectangles for a requested texture size and pixel padding; entries that do not fit are named.
- An entry applied to a key top or part instance without shifting the surrounding plastic texture. Repeated legends
  share one entry.

Content: a 99-key keyboard with 98 printed legends from [M-47](M-47-text-as-a-mask.md)'s text masks and one blank
key, rendered and exported, checked close up and from a distance for bleed between cells.

## Why

From the VT-82 terminal build's revised requests (2026-12-20, draft 3). It complements
[M-36](M-36-parts-written-once.md)'s `uv_offset`, which shifts a whole part's UVs, and `project_uvs` `into` a known
rectangle. [M-44](M-44-uv-islands-packed-across-meshes.md) is the different operation of packing meshes' existing UV
islands.

## Open at planning

- How a face addresses an entry: by a second UV set, by remapping the label faces' UVs into the entry, or by a
  material per entry.
- Whether the atlas is a graph output of its own or a new file Carve reads.
- Mip bleed: padding alone, or edge dilation too.

## Required tasks

Not planned yet.

## Retrospective
