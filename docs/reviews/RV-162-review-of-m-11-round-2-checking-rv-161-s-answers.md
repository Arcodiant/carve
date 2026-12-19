---
description: >-
  Review of M-11, round 2: checking RV-161's answers
---
# RV-162 — Review of M-11, round 2: checking RV-161's answers

**Status:** Open

**Reviews:** M-11

**Round:** 2

**Previous:** RV-161

**Diff:** —

**Reviewer:** claude-opus-5-5

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings, saying
     what was found and where, with an **Outcome:** line left as —; the implementer fills each
     with `fixed`, `skipped: <reason>` or `no change needed: <reason>`, then sets
     **Status:** Answered. Several reviewers in one round write into this one file, each under
     its own `## Findings: <its part>` heading in place of ## Findings; every ### under any of
     them is a finding. See the cairn skill's references/artifacts.md and orchestration.md. -->

## Findings: round 2, RV-161's answers and the fix commits (claude-opus-5-5)

### The new crossing depth is not a piercing depth, so a sub-micrometre tilt counts as crossing

**Severity:** Minor
**Where:** `src/Carve.Core/Measuring/MeasureGap.cs:300` (`Cross`), `:303`

`Cross` now takes depth only from the intersection segment (how far inside both triangles it lies, within each face's plane) and no longer from how far one face pierces the other's plane, so planning's "surfaces cross only where one pierces the other by more than 1e-6 m" is no longer enforced. Reproduced on old and new Core: a unit cube on a 2×1×2 slab turned 1.2e-6 rad about z (corners dip 6e-7 m, under `Contact`) was `Crosses=false` before the fix and is `Crosses=true`, `Deepest.Depth=0.207` after; `clear_of` breaks and `Gap` takes the back-off path. Depths are also inflated (a 0.1 m cube sunk 0.5 m reports 0.025; a rod through a cube 0.033), against `MeasureResults.cs:36`'s "how far each pierces the other's plane". Fix: require both the segment depth and the old `Reach` minimum over `Contact`, report `Reach` as the depth, and add the tilted cube as a test.

**Outcome:** —

### Ruling 2 makes `rests_on` hold for any touch, beside or below

**Severity:** Minor
**Where:** `src/Carve.Core/Measuring/MeasureGap.cs:60`, `src/Carve.Core/Measuring/Relations.cs:63`

`RestsOn` is `Gap` along the axis within tolerance, and `Gap` is now 0 whenever the parts touch, so `rests_on` reduces to "touches". A unit Cab at (1.5, 0.25, 0) against the +x side of a 2×1×2 Chassis holds `rests_on Cab on Chassis -y` ("Cab is 0 m above Chassis along -y"); a Cab hanging under the Chassis also gives 0. Partly older (the hanging and half-height-beside cases were 0 before), but the guide now states it as the rule. Fix, for the person to rule: `rests_on` skips the touching-now fallback and requires the touch to come from the sweep, on a face of `on` facing against the axis; or record in `guide/parts.md` that `rests_on` holds for any contact.

**Outcome:** —

### The dense timing test sits at 60–85 ms in Debug against 100 ms, and does not reach the costly configurations

**Severity:** Minor
**Where:** `tests/Carve.Core.Tests/RelationsTests.cs:236`, `tests.json:56`

Alone and idle, in Debug: 60.5, 67.4, 69.7, 70.4, 85.4 ms (median 69.7); `core-regression` runs it in Debug under full-verify load, so it will flake. It is also an easy case: spheres touching pole to pole, so nearly every sample is outside the other's box. A 0.5 m 2,048-face sphere inside a 2 m one costs about 330 ms for `rests_on` plus `clear_of`, mostly the unbounded `Between` in `ClearOf` (`Relations.cs:92`, ~430 ms alone, unchanged by the fixes); `Overlap` alone 45–80 ms. Fix: run the timing test in Release or serially, add a contained or deep-overlap case, and bound `ClearOf`'s distance by `min + tolerance` once crossing and inside are known false.

**Outcome:** —

RV-161's answers: edge contact holds (with the regression above); inside-test pruning holds for the measured case (budget concerns above), parity correct for closed non-convex containers; sliding gap holds as ruled (its effect on `rests_on` above); far-from-origin skip holds; `WithRelationships` holds; measure-unit inputs hold; "do not weaken" holds (negatives script not run); `new`/`fixed` holds; full stop holds.

Covered: the whole fix diff outside `docs/`, old and new Core measured in a throwaway program on tilt, beside, under, rod, nested, far-from-origin and timing cases; `RelationsTimingTests` and `MeasuringGapOverlapTests` run. Not covered: the server tests, the negatives script, a full verify under load, a parity case grazing an edge with two rays.

## Summary

One reviewer (Opus 5.5) checked RV-161's nine answers and read the fix commits (`0a85601c..eb09a6b7`, outside
`docs/`). Every answer holds; three Minor findings are new: two from the fixes (the crossing depth, `rests_on` under
the sliding-gap ruling) and one on the timing test and a contained dense case still over budget.
