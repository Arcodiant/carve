---
description: >-
  Test T-275's flips against the ridge crest traced from the fixture's field, so no edge crosses it where a flip could lie along it, and show a ridge .texgraph in the Cuts frames instead of noise
---
# T-279 — Flips tested against the field's ridge crest, and a ridge in the Cuts frames

**Status:** In Progress

**Pri:** P2

**Milestone:** M-42

**Batch:** — (standalone)

**Depends on:** T-275, T-276

**Verify:** core-unit, server-unit, scenario-cuts

## Goal

M-42's *Done when* for flips is held as written: after the flips, no edge crosses the ridge where a flip could have put
that edge along it, and the Cuts frames show a ridge being followed rather than noise.

## Scope

- Replace T-275's proxy test in `HeightFlipTests` (misfit diagonals drop under a quarter) with the Done-when test,
  measured against the ridge crest traced from the fixture's own field (`TestMeshes.DetailField()`), not the ideal
  line u + v = 1.25: the 64 x 64 texture puts the crest up to a texel off that line. For each edge crossing the crest,
  fail if its quad is flippable (T-275's rules) and the other diagonal lies along the crest. Keep T-275's other tests.
- `FlipStage.cs` (Cuts): displace by a diagonal-ridge `.texgraph` written into the run folder (as T-276's
  `FeatureStage.cs` writes its step graph, and `WornEdgesStage.cs` its wear graph) instead of noise, before and after
  flips in the wireframe; a check that the ridge's edges after flips lie along it, worked from the geometry.
- No change to the flip rule itself unless the exact test shows a real miss; then fix it in `HeightFlips.cs`.

## Notes

Raised by the person on 2026-12-01, after T-275 landed with a proxy test and noise frames (T-275's `### As built`).
A minimum-angle guard against slivers is T-280, off-milestone.

### As built

- **Test** (`HeightFlipTests.cs`, `After_the_flips_no_edge_crosses_the_ridge_crest...`): the crest is traced from the fixture field; the miss count is asserted zero. Two rulings, both the person's, 2026-12-01: (1) judged at texel scale, only edges at least one texel of the field long (4 m / 64 = 0.0625 m) count; (2) an edge counts only where each end is more than a quarter texel (0.016 m) from the traced crest, which clears edge 1019-1148 (one corner 1/24 texel across a crest traced only to a texel). Sub-texel and near-crest cases are still counted and printed: 152 crossing edges, 0 misses, 28 ignored (unflipped: 0 and 37).
- **Not done, on purpose.** `HeightFlips.cs` is unchanged: the person did not choose a ridge-aware flip rule; an earlier Waystone answer of "B" was not acted on. A tie-break that Waystone's filter suggested (the filter's answer, not the person's) was tried and reverted because it did not help.
- **Limit.** The texel-scale test cannot tell flipped from unflipped on the fixture (0 misses either way at that scale), so there is no "before must show a miss" guard.
- **FlipStage.cs** now displaces by a diagonal ridge (`ridge.texgraph`, a triangle gradient turned 45 degrees, written into the run folder as `FeatureStage` does `step.texgraph`), planar UVs from above. A check worked from the geometry: edges whose ends lie more than 0.016 m on opposite sides of the crest line (through the highest vertices) are fewer after the flips than before. Frames `flip-before-wireframe` and `flip-after-wireframe` are not committed goldens; a reviewing subagent found the ridge visible, edges along the crest after. It noted irregular flipping across the flat areas, which is T-275's tie-break behaviour and is not changed here.
- `CLAUDE.md`'s Cuts row updated. `README.md` needed no change (no tool behaviour changed).
- Every agent on this member ran on Sonnet 5.5.
