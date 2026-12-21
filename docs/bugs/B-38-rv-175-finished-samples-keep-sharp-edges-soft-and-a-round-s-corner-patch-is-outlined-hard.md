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

- Viewer check: by the person's ruling (2026-12-21) the crate's `viewer-front` and `viewer-angle` frames need a luma spread of 12, not 25, in `Carve.FinishLoad.Tests`, because the faces are flat after the hard marks and the crate is uncoloured in the viewer's light (measured 23 and 15; the sides read 5 to 6 levels apart, the 3-level side check stays). Every render frame keeps 25.

## Verified by

### Hand-off

Third hand-off (stopped on a check that wants loosening; the person's word needed).

Done: the mudguard reading held (Mudguard_FL hard edges 72 before `HardenSharp`, 84 after; the 72 have none over 60 degrees, the 12 new are all 12 edges over 60 degrees). `NoHardEdgeInsideARound` narrowed (no hard edge between two strips of one bevelled edge or a strip and a corner face; a line between two different edges' strips hard only if over 60 degrees) and passes for the crate and rover; planting 6 strip-to-patch hard lines on the Chassis fails it. `CrateStage` and `RoverStage` now smooth then mark `angle > 60` hard through `FinishStages.SmoothAndHardenAsync` and assert 87 / 0 / 12 / 0 / 0 / 32 / 12 newly hard; scenario-finish's scenario (all its pixel, normal and edge checks, unchanged) passes with it. scenario-cuts stages do not use the samples; not touched.

Stopped: `Carve.FinishLoad.Tests` `The_crate_frames_are_a_crate_with_light_and_shade` fails: viewer-front luma spread (2nd to 98th percentile) 23, under 25; viewer-angle 15 (p2 212, p98 227), also under 25. The flat faces now give 218 / 213 (front: left +Z 218, right +X 213) and 218 / 212 (angle), where the bent shading gave a gradient. The side-frame check (+Z 3 or more lighter) holds, 5 and 6. The spread number is not derivable from the rule, and lowering it is loosening, so not changed. Also fails because of it: `A_flat_silhouette_or_a_mirrored_crate_fails_the_crate_check` (it needs the spread to pass first for the mirror part).

Left: the spread ruling; steps 4 to 7 (breaks, tolerance table, frame hashes and review, retrospective, verify, finish). Scenario frames are in `artifacts/scenarios/finish/1` (untracked, gone at finish).
