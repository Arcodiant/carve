---
description: >-
  RV-169 fixes: flatten size rounding, cache eviction, LayerImage tests
---
# B-31 — RV-169 fixes: flatten size rounding, cache eviction, LayerImage tests

**Status:** In Progress

**Severity:** Major

**Milestone:** M-30

**Verify:** graphs-unit, graphs-regression, server-unit, scenario-layered

## Symptom

The four findings of [RV-169](../reviews/RV-169-re-review-of-m-30.md), the re-review of M-30.

The person's rule for the flatten size (2026-12-20), replacing the one of 2026-12-19: the largest of every graph
`size` in the stack and every base PNG slot's width, **rounded up to a power of two and capped at 4096**; when no graph
in the stack names a size, **never below 1024**. A stack whose graphs all name 256 still flattens at 256.

## Cause

- Major: B-29's `LayerFlatten.SizeOf` took the widest base PNG as it is, but every mesh-reading mask term and the gutter step
  ask for a bake layout at the flatten size, which must be a power of two from 64 to 4096; a 1000-wide PNG made every render
  and export refuse the material. With no graph, a 64- or 256-wide PNG also pulled the flatten below 1024.
- Minor (eviction): a flatten's slots were separate LRU entries, so a later mesh could evict part of an earlier one, which
  then flattened again whole; nothing said the call's flattens could not all fit.
- Minor (`LayerImage` tests): no unit test held the cache hit, the key shared with the 3D layer view, or the null bake.
- Minor (no channels): `LayerImage` took `slots[0]` of none, an `ArgumentOutOfRangeException` reported as a broken mask.

## Fix

By claude-opus-5-5 (Opus).

- Major (flatten size): fixed by the person's rule. `LayerFlatten.SizeOf` rounds the largest graph size or base PNG width up
  to a power of two, caps it at 4096, and floors it at 1024 when no graph names a size; so it is always a layout size and
  `check`'s UV message can no longer be reached by a size (left as is). Guide and README say the rule; no tool text states it.
- Minor (re-flatten after eviction): fixed. A flatten's slots are one cache entry (kept or evicted together, `LayerImage`
  too); when one call's flattened slots take more than the cap, the bake's warning says the next render flattens some again.
  No size cap, no refusal.
- Minor (`LayerImage` caching untested): fixed with unit tests (`LayeredBakesTests`, `RenderBakedFrameTests`).
- Minor (no channels): fixed by a refusal. `define_layer` keeps a mask-only layer as a legitimate stored layer, but alone it
  lays nothing, so `image {mask: false}` is refused naming the layer, saying it has no channels and pointing to `mask: true`,
  which draws its mask. Drawing the mask for `mask: false` was not chosen: the caption would name the wrong image.
- The stale gutter comment in `LayerFlattenTests` (`An_empty_mask_equals_the_base`) now says 0 past the padding.
- `define_layer`'s UV warning (found continuing, by claude-opus-5-5, Opus): it laid the mesh out at the layer's own graph
  sizes (default 1024), not the material's flatten size, and overlaps are judged at texel centres, which differ by size; so
  it could miss an overlap the render then refuses (a 64 layer in a stack flattening at 2048) or warn of one the render never
  meets. Fixed in `LayerTools.cs`: it lays out at `LayerFlatten.SizeOf` of the stored material.
- Left as is: `check`'s UV message at `CheckTool.cs:106`, which `SizeOf`, now always a layout size, can no longer reach by size.

## Verified by

- New tests: `LayerFlattenTests` (the size rule's cases: 1000, 32 and 3000 wide bases, all-256 graphs, a 2048 base with a
  512 graph; a 1000-wide base under a faces mask flattened at 1024), `LayeredBakesTests` (slots evicted together and the
  past-the-cap warning; `LayerImage` hit, null bake and the key shared with the 3D view, mask and not; the no-channel
  refusal), `RenderBakedFrameTests` (a uvs layer image twice through `SheetVersions.Uvs`, the second a hit with nothing baked).
- First `cairn bug B-31 verify` (uncommitted tree, job J-20261220-134444-fdc07a): every suite passed (graphs-unit,
  graphs-regression, server-unit, scenario-layered and the rest); only clean-tree failed, since fixed by the commit.
- `LayeredBakesTests.Define_layer_judges_the_uvs_at_the_materials_flatten_size_not_the_layers_own`: a UV sliver shared by two
  faces, holding a 2048 texel centre and no 64 one; a layer of size 64 in a stack flattening at 2048 warns of the overlap.
  It fails on the old line and passes on the fix.
- scenario-layered frames by hash, by claude-opus-5-5 (Opus): the fixed tree's 104 PNGs (job J-20261220-134444-fdc07a)
  against a fresh run of the base 69dc3b1b in a temporary worktree (removed): all 104 identical, so no frame to review.
