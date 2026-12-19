---
description: >-
  The glTF loader reads a material's alphaMode and alphaCutoff, so blended and cut-out materials load as they were written.
---
# gltf-alpha-mode — alphaMode and alphaCutoff from a .glb

**Status:** pre-draft

**Type:** feature

**First hit:** 2026-11-14, M-7 (D-1's engine need 7); raised again 2026-12-18, M-38 planning

**Blocks:** M-38 (T-372): a game sees a model file's glass as see-through and its cut-outs as cut

**Issue:** —

## What it blocks

A model tool exports glass with `alphaMode: BLEND` and a grille with `alphaMode: MASK` and an `alphaCutoff`. The
engine loads both as opaque, so a game draws the glass as a solid pane and the grille without its holes.

## Checked

- `ParsedMaterial` (Geometry 0.119.0, 0.129.0 and 0.140.0, `docs/api/ParsedMaterial.md`) has no alpha mode and no
  cutoff. `Material.AlphaCutoff` and `MaterialFlags.Blended` (Graphics 0.129.0, `api/Material.md`,
  `api/MaterialFlags.md`) show the renderer can draw both; only the loader is missing.
- Probe, 2026-12-18 (`artifacts/probes/m38/`, Geometry 0.129.0): a `.glb` with a `BLEND` material of base colour
  alpha 0.4 and a `MASK` material with `alphaCutoff` 0.5 loads with no warning; `BaseColor` keeps the 0.4
  (`<0.2, 0.5, 1, 0.4>`), but the mode and the cutoff are lost. Not probed: what `IModelLoader.LoadModel` (needs a
  device) makes of the 0.4.

## Missing

The loader reads `alphaMode` and `alphaCutoff` and makes the material blended (`MaterialFlags.Blended`) or cut out
(`AlphaCutoff`) as the file says.

## Interim

M-7: materials were opaque and Carve wrote no alpha. M-38 (T-372): Carve writes the fields for any consumer, and its
own `render_glb` reads them from the `.glb`'s JSON chunk, marked `// Interim until engine need gltf-alpha-mode, not filed`.
