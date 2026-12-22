---
description: >-
  RV-175: finished samples keep sharp edges soft, and a round's corner patch is outlined hard
---
# B-38 — RV-175: finished samples keep sharp edges soft, and a round's corner patch is outlined hard

**Status:** Fixed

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

- Viewer check: by the person's ruling (2026-12-21) the crate's `viewer-front` and `viewer-angle` frames need a luma spread of 12, not 25, in `Carve.FinishLoad.Tests`, because the faces are flat after the hard marks and the crate is uncoloured in the viewer's light (measured 23 and 15; the sides read 5 to 6 levels apart, the 3-level side check stays). Every render frame keeps 25. *Correction (B-46): every shaded frame with a contrast check; the 12 `render-*` and `glb-*` comparison frames have none.*

## Verified by

Models: Sonnet 5.5 throughout (the three agents, and the frame reviewer).

- The mudguard reading held: `Mudguard_FL` has 72 hard edges directly before `HardenSharp`, none over 60 degrees, and 84 after; the 12 new ones are the 12 edges over 60 degrees (8 mitre lines between two bevelled edges' strips, 4 short-edge remnants). `NoHardEdgeInsideARound` is narrowed to what the approval means (no hard edge between two strips of one edge or a strip and a corner face; a line between two different edges' strips hard only over 60 degrees); planting 6 strip-to-corner hard lines on the Chassis makes it fail.
- `CrateStage` and `RoverStage` mark `angle > 60` hard and assert 87 / 0 / 12 / 0 / 0 / 32 / 12 newly hard; every check of scenario-finish and scenario-cuts is as tight as B-37 left it and passes.
- Breaks still fail for their reasons: `rounds-hard-frame` (soft rims no crease 0.131, step 0.105), `rounds-soft` (rims hard: expected 0, got 2), `solidify-soft-frame` (704 of 15594 pixels), `solidify-soft-lip` (36 hard edges expected, 0 got), `solidify-swapped` (15 checks), finish `soft-rims` (8 checks, crate and rover smooth frames), `levels` (13), `one-miss` (12).
- Smooth frames, worst level off (pixels over the ruled 4 for `#3C3C3C`, 2 otherwise): crate-after-front-right, back-left, corner: uncoloured 2, 2, 1 (0 over). rover-after-front-right: `#3C3C3C` 3 (0), `#4B5320` 4 (13), `#6B7B3A` 2 (0), the rest 1. rover-after-back-left: `#3C3C3C` 3, `#4B5320` 3 (8), `#6B7B3A` 2, the rest 1. rover-after-corner: `#3C3C3C` 1, `#4B5320` 3 (1), the rest 1. Only `#4B5320` is over, so 4 and 2 is not met: tolerances stay 5 / 4 / 3, for the person's ruling (the same counts as B-37's table, 13, 8, 1). *Correction 2026-12-21 (B-46): ruled 4 and 2, with 4 for `#4B5320` on smooth frames; they did not stay.*
- Frames compared by hash with the last scenario-finish run of B-37 (and a copy of `f4aa382a` for scenario-cuts' bevel, rounds and solidify frames): scenario-cuts none changed (19 compared); scenario-finish 18 of 32 changed, all of the two samples (crate-after and rover-after: back-left, corner, front-right, normals; the glb-, render- crate and rover back-left and front-right, and render- controls); the before frames are unchanged. Copied to `G:\My Drive\artifacts\carve\M-14\B-38\frames\`. One Sonnet reviewer opened each once: flat faces flat, rounds one smooth surface, the crate's two sides tell apart (open frame against inset panel). Minor: a faint hairline on the crate's top and right faces in the close-up and in the glb and render crate frames; a pale diagonal line on the cab face in rover-after-corner. The windscreen recess is barely readable in the shaded renders (the person was told it would read less clearly) and shows in rover-after-normals. Picks: crate-after-front-right, crate-after-back-left, rover-after-front-right, rover-after-back-left, crate-after-normals, rover-after-normals.
- Not checked: the reviewer judged duplicate-looking frames by eye, not by pixel.
