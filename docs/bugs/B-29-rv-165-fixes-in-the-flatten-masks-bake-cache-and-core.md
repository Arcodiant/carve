---
description: >-
  RV-165 fixes in the flatten, masks, bake cache and Core
---
# B-29 — RV-165 fixes in the flatten, masks, bake cache and Core

**Status:** In Progress

**Severity:** Major

**Milestone:** M-30

**Verify:** graphs-unit, graphs-regression, core-unit, server-unit, scenario-layered

## Symptom

The findings of [RV-165](../reviews/RV-165-review-of-m-30.md) in the flatten, the masks, the bake cache, the
render layer view's snapshot and the Core's kept-level face masks: every finding under *the Graphs and the bake
cache* and *the Core and the Carve file*, the first (render's layer look on one model, bake of another) and the fifth
(kept levels keep their face masks) under *the MCP tools*, and the fourth and fifth (the narrowed mid-plank sets, the
crate-planks normal's wrap exemption) under *the whole diff*.

Two rules changed by the person (2026-12-19):
- The flatten size is the largest of every graph `size` in the stack **and every base PNG slot's width**, else 1024.
- Past its padding a faces, group or material mask term reads **0**, not 1; a breakup-only mask still tiles as
  evaluated.

## Cause

RV-165's findings in these areas, each its own small gap: the flatten threw a bare `PngReadException` on an unreadable
base PNG; the bake cache counted decoded bytes it never held, so a layered flatten's slots evicted one another;
`GraphBakes.LayerImage` cached nothing and lost the term in its error; the flatten size ignored base PNG widths; a
selection mask term read 1 in the gutters; `Model` kept face masks for kept levels and for layers a new material lacks;
render's layer view was checked only on its snapshot, not on the model baked; two comments and an exemption were wider
than their facts.

## Fix

By claude-opus-5-5 (Opus).

- Graphs 1 (unreadable base PNG): fixed. `LayerFlatten.Decoded` names slot and file as a `LayerFlattenException`;
  `LayerFlatten.PngProblems` and `check` warn of it; `GraphSlotProblem.Failed` hints at a readable PNG.
- Graphs 2 (cache thrash): fixed. The cache counts the PNG bytes it holds only; cap injectable for a test. Also answers
  part of T-222's "counts decoded bytes never held".
- Graphs 3 (mask neither cached nor shared): handed to T-310, a line in its Notes naming the finding.
- Graphs 4 (`LayerImage` not cached): fixed. It caches under `Viewed`'s keys, passes `read` and keeps
  `layers['x'].<term>` in its error; `SheetVersions.Uvs` no longer adds a null `Baked` on a cache hit (the first
  verify's scenario-layered caught it).
- Graphs 5 (size rule): fixed by the person's rule. `LayerFlatten.SizeOf` takes every base PNG slot's width; the guide
  and README say so.
- Graphs 6 (gutter rule): fixed by the person's rule. A faces, group or material term reads 0 past the padding
  (`LayerMaskBake.Image`); a breakup-only mask still tiles. T-266's neutral test and two `LayerFlattenTests` updated; the
  guide says so.
- Core 1 / Tools 5 (kept levels keep face masks): fixed. `Model.WithFaceMasks` drops kept levels' masks.
- Core 2 (masks of layers a new material lacks): fixed. `WithMaterial` drops them, and those that lose their faces term.
- Tools 1 (render's layer look on one model, bake of another): fixed. `GraphBakes.Resolve` and `LayerImage` refuse a
  view whose layer the baked model lacks (`LayerRefusal` moved into `GraphBakes`).
- Whole 4 (narrowed mid-plank sets): the `< 0.17` comment corrected; `LayerMaskBakeTests`' `< 0.15` follows T-270's
  ruling and is unchanged.
- Whole 5 (crate-planks normal's wrap exemption): narrowed to the u wrap only; the v-wrap check passes.
- Left: render's caption (`LayerCaption(current.Model, ...)`) still reads the call's snapshot, so a layer edited (not
  deleted) between snapshot and bake is captioned with the old stack. The fix needs `SheetVersions.Render` to hand back
  the model it resolved, outside `RenderTool.cs`/`GraphBakes.cs`; not done here.

## Verified by

- New tests: `LayerFlattenTests.A_base_png_it_cannot_read_...`, `LayeredBakesTests` (unreadable base PNG, slots not
  evicting one another, refused gone layer), `MaterialLayerTests` (kept levels and material change, in memory and
  through save/reopen), size-rule and gutter assertions in `LayerFlattenTests` and `LayerMaskBakeTests`.
- `PatternSamplesTests` 70/70, with crate-planks' v wrap checked.
- `cairn bug B-29 verify`: VERIFY PASS (graphs-unit, graphs-regression with T-270's thresholds unchanged, core-unit,
  server-unit, scenario-layered and the rest).
- scenario-layered frames, hash-compared against `origin/milestone/M-30`: 20 of 104 changed. `layered-uvs-paint-mask`
  goes black in the gutters (20.4% of pixels); the paint-mask and lit 3D frames move only at UV-seam texels (19-111 px,
  max 2-77 of 255). A subagent review found each change gutter-only with no defect and no choice in it, so approved on
  that review.
