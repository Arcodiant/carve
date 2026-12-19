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

## Fix

## Verified by

### Hand-off

By claude-opus-5-5 (Opus), at the 60-call checkpoint. Code and tests committed; `cairn bug B-29 verify` not yet run.

**Done (code + tests, each passing alone):**
- Graphs 1: `LayerFlatten.Decoded` names the slot and file on a `PngReadException` (now in `At`'s filter, so it is a
  `LayerFlattenException` and render/export get a `GraphSlotProblemException`); `LayerFlatten.PngProblems` and
  `CheckTool.LayerWarnings` warn of it; `GraphSlotProblem.Failed` hints at a readable PNG. Tests:
  `LayerFlattenTests.A_base_png_it_cannot_read_...`, `LayeredBakesTests.A_base_png_the_flatten_cannot_read_...`. Reader not extended.
- Graphs 2: the cache counts the PNG bytes it holds only (not decoded bytes it never holds); cap injectable for a test
  (`LayeredBakesTests.A_flattens_slots_do_not_evict_one_another_...`).
- Graphs 4: `GraphBakes.LayerImage` now caches under the keys `Viewed` uses, passes `read`, and keeps `layers['x'].<term>` in its error.
- Graphs 5: `LayerFlatten.SizeOf` takes each base PNG slot's width (test extended).
- Graphs 6: a selection (faces/group/material) mask reads 0 past the padding (`LayerMaskBake.Image`); T-266's
  neutral test now holds 0; two `LayerFlattenTests` (full mask, each mode) now expect the base past the padding.
- Core 1/Tools 5 + Core 2: `Model.WithFaceMasks` drops kept levels' masks; `WithMaterial` drops masks of layers the
  new material lacks or that lose their faces term. Tests in `MaterialLayerTests` (reviewer's scenario, in memory and through save/reopen; level-mask round trip).
- Tools 1: `GraphBakes.Resolve` and `LayerImage` refuse a view whose layer the model baked lacks (`LayerRefusal` moved
  from `RenderTool` into `GraphBakes`, since the test project links GraphBakes alone). Test in `LayeredBakesTests`.
- Whole 4: the `< 0.17` comment corrected. Whole 5: `PatternSamplesTests` skips only the u-wrap assert for crate-planks'
  normal (not yet run).

**Left:**
- Graphs 3: add a line to T-310's Notes naming RV-165's "mask neither cached nor shared" finding.
- Docs: `guide/materials.md` size-rule and gutter sentences, and any `Reference`/help text stating the size rule
  (grep "largest" / "else 1024"); re-measure any tool description touched against the 3,686 cut.
- Run Patina.Graphs PatternSamplesTests (v wrap) and the full `cairn bug B-29 verify`, including graphs-regression
  (T-270's thresholds: report, don't change) and scenario-layered (frames may move in the gutters: hash-compare, subagent review).
- Fill `## Cause`, `## Fix` (one line per finding; Whole 4 records that `LayerMaskBakeTests`' `< 0.15` follows T-270's
  ruling; Graphs 2 also answers part of T-222's "counts decoded bytes never held"), `## Verified by`; lint; finish.

**Surprising:** the selection mask's rule change moved two hand-worked `LayerFlattenTests` (their corner texels lie
past the padding). render's caption (`LayerCaption(current.Model, ...)`) still reads the call's snapshot; with the
refusal it cannot index a gone layer, but an edited (not deleted) layer can still caption the old stack.
