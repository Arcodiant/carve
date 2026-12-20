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

## Verified by

- New tests: `LayerFlattenTests` (the size rule's cases: 1000, 32 and 3000 wide bases, all-256 graphs, a 2048 base with a
  512 graph; a 1000-wide base under a faces mask flattened at 1024), `LayeredBakesTests` (slots evicted together and the
  past-the-cap warning; `LayerImage` hit, null bake and the key shared with the 3D view, mask and not; the no-channel
  refusal), `RenderBakedFrameTests` (a uvs layer image twice through `SheetVersions.Uvs`, the second a hit with nothing baked).
- First `cairn bug B-31 verify` (uncommitted tree, job J-20261220-134444-fdc07a): every suite passed (graphs-unit,
  graphs-regression, server-unit, scenario-layered and the rest); only clean-tree failed, since fixed by the commit.

### Hand-off

By claude-opus-5-5 (Opus), at the checkpoint (code committed and tested, capture review still to come).

- Done: all four findings and the stale comment, in commit "B-31: RV-169 fixes ..."; Cause, Fix and Verified by filled.
- Left: (1) the scenario-layered frame comparison by hash. This run's 104 frames are in `cairn test artifacts
  J-20261220-134444-fdc07a`; the base (69dc3b1b, `origin/milestone/M-30`) passed as a carried job with no listed id, so its
  frames need a fresh run at that commit (e.g. a temporary worktree and `cairn test run scenario-layered --fresh`). No frame
  is expected to move: the crate has no base PNG and its graph sizes are powers of two, so its flatten size is unchanged, and
  the cache change alters no texel. (2) `cairn bug B-31 verify` on the commit, `cairn lint`, `cairn bug B-31 finish`.
- Not changed: `check`'s UV message at `CheckTool.cs:106`, since `SizeOf` now always gives a layout size, so a size can no
  longer reach it; `define_layer`'s own layout check still uses the layer's graph sizes (default 1024), which are always
  valid layout sizes.
