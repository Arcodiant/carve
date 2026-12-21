---
description: >-
  RV-179: records and checks of the finishing scenarios behind the rulings
---
# B-46 — RV-179: records and checks of the finishing scenarios behind the rulings

**Status:** In Progress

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

## Fix

## Verified by
