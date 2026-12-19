---
description: >-
  One unwrap-style pack of several meshes' islands into a shared UV tile, keeping seams, parts and deliberate sharing
---
# M-44 — UV islands packed across meshes

**Status:** Planned

**Depends on:** M-6, M-9

**One-liner:** *One unwrap-style pack of several meshes' islands into a shared UV tile, keeping seams, parts and deliberate sharing*

## What this milestone delivers

[M-6](M-6-uvs.md)'s `unwrap` packs one mesh's islands. Parts that share one baked texture (a monitor housing, a
keyboard deck and a cassette door) need their islands packed together, while each stays its own mesh and can still be
edited on its own.

- Pack the existing islands of the selected meshes into one UV tile, at a chosen resolution and pixel gutter, with
  consistent texel density.
- Seams are kept as marked. A caller can name islands or instances that are meant to share UVs, and they stay
  shared.
- The result reports occupancy, accidental overlaps and any islands that do not fit. On a failure the previous UVs
  are left as they were.

Content: three parts packed into one tile, which keep their own meshes and show the same checker scale in `render`
and in the exported `.glb`.

## Why

From the VT-82 terminal build's feature request, filed as
[carve#2](https://github.com/Arcodiant/carve/issues/2) (2026-12-18). Without this, parts that share a texture are
packed by hand with `project_uvs` `into` rectangles.

## Open at planning

- How a caller names islands or instances that share UVs on purpose.
- Whether the pack keeps each mesh's existing island scale or evens out texel density across meshes, and which is
  the default.
- How this interacts with part instances (M-9) and `uv_offset` (M-36).

## Required tasks

Not planned yet.

## Retrospective
