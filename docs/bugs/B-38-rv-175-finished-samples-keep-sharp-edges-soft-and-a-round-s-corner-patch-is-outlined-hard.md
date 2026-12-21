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

Second hand-off (the first agent's text is replaced). Rebased on `origin/milestone/M-14` (after "Merge bug/B-37") without conflicts. Item 2 (direct check) is added and FAILS, which is the finding:

- `FinishSamplesTests` now has `MadeFaces` and `NoHardEdgeInsideARound`: the bevel's strips and corner faces (from `bevel ... verbosity full`) are named by sorted corner positions; on the finished smooth mesh no hard edge may have two faces of one round. Crate round 1 (box, 2 segments): clean. Crate round 2 (the 24 panel-mouth edges, 1 segment): 15 hard lines between two chamfers (mitres and ends), by the ruling "segments 1 unchanged"; the check is not applied to it (comment in the test), which needs the person's word that this is meant.
- Rover `Mudguard_FL` (2 segments, 36 lip edges): 8 hard lines between two strips at the four corner mitres (e.g. 72-109), plus the 4 remnants of the third edge at each corner (72-73 ...) hard too: 84 hard edges where the Core alone gives 72 (the 36 lips x 2 rims). So `The_finished_rover_is_the_sample` fails now. They are already hard right after the bevel, before `HardenSharp`. Chassis, Cab and Wheel_FL are clean.
- Not explained: the same sequence alone (define_mesh strip, solidify, set_colour, mark the 36 lips, bevel k=2 0.008), also inside the opened rover and after the Chassis, Cab and Wheel rounds, passes the same check (a scratch test, removed); and a Core test of a solidified strip (`A_solidified_strips_rounded_lips_have_no_hard_line_inside_the_round`, new, passes) gives 72. So something later in `The_finished_rover_is_the_sample` (define_part with instance_of, the Mast and Lamp marks, the get_mesh comparison) or an interaction I did not find makes the third-edge remnants and the mitre lines hard. Next step: bisect there (check after each step), then fix in the Core if it is the bevel, else in what the later step does.
- New Core tests (pass): `A_mitre_of_two_hard_strips_is_not_outlined_hard`, `A_mitre_at_a_3_face_corner_is_not_outlined_hard_either`, `A_solidified_strips_rounded_lips_have_no_hard_line_inside_the_round`.

Left: the above; items 3 to 7 not started (scenario-cuts and scenario-finish expected hard-edge lists and `CrateStage`/`RoverStage` must also make the `angle > 60` marks, as `FinishSamplesTests` does, or the saved-equals-sample check fails; `FinishLoad`; breaks; tolerance table; frame hashes and review; verify; finish). The earlier hand-off's checks stand: `BevelToolTests`, `Carve.Core.Tests` except the two `RelationsTimingTests`.

