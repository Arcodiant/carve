---
description: >-
  RV-179: records and checks of the finishing scenarios behind the rulings
---
# B-46 — RV-179: records and checks of the finishing scenarios behind the rulings

**Status:** Fixed

**Severity:** Major

**Milestone:** M-14

**Verify:** scenario-cuts, scenario-finish

## Symptom

The second section of [RV-179](../reviews/RV-179-review-of-m-14-round-2-the-fixes-for-rv-175.md):

1. The unruled 3 levels for `#5E8A3A` on `solidify-smooth` were given as 4 of 15594 pixels; they are 4 of the 1096 of that colour. The person approved the 3 on 2026-12-21 from the wrong figure. The records must give the right one, and the retrospective and RV-175 must name this third tolerance.
2. `CLAUDE.md` still says the smooth frames are held to 5, 4 and 3, and B-37's and B-38's files say they stay. The code holds 4, 4 for `#4B5320`, and 2.
3. The crate's viewer check passes a crate whose top is its darkest face, and its silhouette break, at spread 0, tests no floor above 0.
4. "Every render frame keeps the floor of 25" is untrue of the 12 `render-*` and `glb-*` comparison frames, which have no contrast check. `glb-crate-control` reads 16.
5. `RoundsStage` passes when the 9 lines between a round's strips and its corner patch are drawn hard, the fault B-38 fixed.

## Cause

(Written by Sonnet 5.5, `claude-sonnet-5-5`.)

The rulings of 2026-12-21 reached the code (`FinishJudge.Allowed`) but not the records: `CLAUDE.md`, B-37's Fix and B-38's Verified by kept 5, 4 and 3, and the unruled 3 for `#5E8A3A` was put to the person as "4 of 15594 pixels", the count of every grid pixel the ray test is sure of, where B-37's table counts pixels of one colour (4 of 1096). The viewer check ordered only +Z over +X and never the top, and its flat break (spread 0) fails any floor above 0. "Every render frame keeps 25" was written of frames `ExportStage` never judges. `RoundsStage` checked only rims and edges between segments, not the strip-to-patch lines.

## Fix

(Sonnet 5.5, `claude-sonnet-5-5`.) Rulings, as given: colour levels 4 for `#3C3C3C` and 2 for the rest (T-94); 4 for `#4B5320` on scenario-finish's smooth frames (2026-12-21, 22 pixels); 3 for `#5E8A3A` on `solidify-smooth` (2026-12-21), approved from "4 of 15594 pixels" where the true figure is 4 of the 1096 pixels of that colour (the person was told the wrong denominator); a spread of 12 for the crate's two viewer frames (2026-12-21); 25 for every shaded frame with a contrast check.

*Ruling 2026-12-21 (B-48): asked again with the true figure, 4 of the 1,096 pixels of `#5E8A3A` on `solidify-smooth` (worst 3), the person ruled that the 3 levels stand.*

1. `FinishJudge.Allowed`'s comment, `CLAUDE.md`'s scenario-finish row, the M-14 retrospective (the third tolerance and the denominator) and RV-175's outcome say what the code holds and who ruled it.
2. B-37 and B-38 carry dated correction lines (5, 4 and 3 did not stay).
3. `CrateHasLightAndShade` finds the top face (crate pixels above both lateral top corners) and orders top, +Z, +X by normal . `toSun` from the run's `view.json` (the viewer's own sun and each view's direction, all three faces in sight), each commonest luma 3 or more over the next. New breaks: a darkened top (-40) and an evenly lit crate (deviation divided by 4, a spread between 1 and 11) that fails the floor of 12.
4. The sentence is corrected, not the frames: the 12 `render-*` and `glb-*` comparison frames have no contrast check (`glb-crate-control` reads 16 on its crate's pixels, so it would need a floor under 25); the floor of 25 is of every shaded frame with a contrast check. No floor lowered.
5. `RoundsStage` finds the 9 strip-to-patch lines, expects 9, holds none hard; break `CARVE_CUTS_BREAK=rounds-patch-hard` marks them hard before the smooth shading.

## Verified by

(Sonnet 5.5, `claude-sonnet-5-5`.)

- `CARVE_CUTS_ONLY=RoundsStage`: passes; with `CARVE_CUTS_BREAK=rounds-patch-hard` fails: "no strip-to-patch line is hard: expected 0, got 9".
- `scripts/run-finish-scenario.ps1`: 11 passed, 0 skipped (the 10 and the new even-lighting test); `A_flat_silhouette_or_a_mirrored_crate_fails_the_crate_check` now also shows the darkened top failing the order, and the even test matches "luma spread N is under 12" for N from 1 to 11, on both viewer frames.
- No frame-producing code changed, so no frame changed; no hash comparison or frame review was needed.
- Not checked: the break of the order on the rover (not asked); the comparison frames' contrast was not measured again.
