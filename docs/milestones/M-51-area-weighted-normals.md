---
description: >-
  An optional face-area weighting for smooth shading beside the corner-angle default, so a narrow bevel bends a broad panel's shading less
---
# M-51 — Area-weighted normals

**Status:** Planned

**Depends on:** M-18

**One-liner:** *An optional face-area weighting for smooth shading beside the corner-angle default, so a narrow bevel bends a broad panel's shading less*

## What this milestone delivers

A smooth mesh's corner normals today weight each face by its corner angle (`Shading`, the person's ruling,
2026-11-09). On hard-surface models a narrow soft bevel then tilts the shading of the broad panel beside it.

- An optional weighting by face area, or area times corner angle, chosen per mesh.
- Corner angle stays the default, so existing models render and export unchanged.
- Marked hard edges are respected in every mode, and `render` and export keep taking their normals from the one
  function, so they still cannot disagree.

Content: a broad panel beside a narrow soft bevel under grazing light, with each mode's deviation of the panel's
corner normals from its face normal measured.

## Why

From the VT-82 terminal build's revised requests (2026-12-20, draft 7). **This revisits a ruling**: the
2026-11-09 choice of corner-angle weighting is the person's, and the option needs their go before planning.

## Open at planning

- Whether the mode is a mesh property saved in the Carve file (a new file version) or an argument of `set_shading`.
- Which modes: area alone, area times angle, or both.

## Required tasks

Not planned yet.

## Retrospective
