---
description: >-
  RV-175: finished samples keep sharp edges soft, and a round's corner patch is outlined hard
---
# B-38 — RV-175: finished samples keep sharp edges soft, and a round's corner patch is outlined hard

**Status:** In Progress

**Severity:** Major

**Milestone:** M-14

**Verify:** core-unit, server-unit, finish-acceptance-unit, scenario-cuts, scenario-finish

## Symptom

Two findings of [RV-175](../reviews/RV-175-review-of-m-14.md), each approved by the person from side-by-side pictures
(2026-12-20, `G:\My Drive\artifacts\carve\M-14\RV-175\round-1\`):

1. `crate-bevelled.carve` and `rover-finished.carve` are smooth with only the bevelled edges hard, so flat faces shade as
   if bent. Ruled: every edge matching `angle > 60` is marked hard too (87 on the crate, 12 on `Cab`, 32 on `Wheel_FL`,
   12 on `Mudguard_FL`). The cab's windscreen recess then reads less clearly, which the person was told.
2. On edges marked hard, the lines between a round's strips and its corner patch come out hard and outline every corner.
   Ruled: at 2 or more segments those lines are soft. The rims still take the edge's mark, and segments 1 is unchanged.

It runs after B-35, B-36 and B-37, which edit the same files.

## Cause

1. `MeshBevel` made the edge between each strip and its corner face (quad patch, n-gon, rings) with `EdgeFrom` from the two faces' other sides, so the hard layer's create rule (`AgreeAcrossEdges`) marked it hard wherever those were hard: 96 hard edges on an all-hard cube at 3 segments, the 24 rims and 72 lines inside the round.
2. The samples' builders (`FinishSamplesTests`) marked only the bevelled edges hard and set smooth, so the unbevelled 90-degree edges shaded as bent.
3. Tool text written before B-35 and B-36 kept the old claims (equal wall everywhere, the patch on the corner's sphere, soft end edges).

(Written by Sonnet 5.5.)

## Fix

- Core: `EditProvenance.EdgeFrom(..., hard: false)` records a made edge as never hard (`SoftEdges`); the hard `EdgeLayer` skips those in its create rule; seams still take their create rule, so seams are as before (not changed, a separate question if a seam across a corner proves a problem). `MeshBevel` makes those strip-to-corner lines with `hard: false` at 2 or more segments; segments 1 is untouched. 4c017989.
- Samples: `HardenSharp` in `FinishSamplesTests` marks every `angle > 60` edge hard on each smooth mesh after the bevels and solidify; newly hard 87 (crate), Cab 12, Wheel_FL 32, Mudguard_FL 12, Chassis, Mast, Lamp 0, asserted; the counts equal those measured before the core change, so no round-internal line is over 60 degrees.
- Tool text, guide `cutting.md`, D-5 and the CLAUDE.md sample row updated.

## Verified by

### Hand-off

Waiting on B-37 (not on `origin/milestone/M-14` at this time). Done and committed on `bug/B-38`, nothing pushed: items 1 to 3. Core: `BevelTests` (new: all-hard cube at 3 segments has 24 hard edges, 96 on the old code; crate-corner rings at 2 and 3 segments have no hard line between two new faces, failing on the old code; the layer-rulings test now expects 4 hard edges, not 7). Full `Carve.Core.Tests`: only the two `RelationsTimingTests` dense-sphere timing facts failed, also on the old code, no edit golden moved. `FinishSamplesTests` and `BevelToolTests` pass. Left: item 4 (rebase on `origin/milestone/M-14` after "Merge bug/B-37", scenario expected hard-edge lists, predicted from the rule), item 5 (frames, hashes, review), `cairn bug B-38 verify` and `finish`, and this section's Verified by.

