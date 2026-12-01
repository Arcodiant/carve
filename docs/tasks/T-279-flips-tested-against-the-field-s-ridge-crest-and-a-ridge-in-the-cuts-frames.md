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
