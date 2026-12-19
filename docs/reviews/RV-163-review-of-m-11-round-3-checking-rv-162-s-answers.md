---
description: >-
  Review of M-11, round 3: checking RV-162's answers
---
# RV-163 — Review of M-11, round 3: checking RV-162's answers

**Status:** Answered

**Reviews:** M-11

**Round:** 3

**Previous:** RV-162

**Diff:** 5f2c2930aa7359b31d15bc85f9d78d3211f48736 against origin/main

**Reviewer:** claude-opus-5-5

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings, saying
     what was found and where, with an **Outcome:** line left as —; the implementer fills each
     with `fixed`, `skipped: <reason>` or `no change needed: <reason>`, then sets
     **Status:** Answered. Several reviewers in one round write into this one file, each under
     its own `## Findings: <its part>` heading in place of ## Findings; every ### under any of
     them is a finding. See the cairn skill's references/artifacts.md and orchestration.md. -->

## Findings: round 3, RV-162's answers and the fix commit (claude-opus-5-5)

### clear_of keeps the unbounded closest-pair search for nested parts that are not "inside", 14 times over budget

**Severity:** Minor
**Where:** `src/Carve.Core/Measuring/Relations.cs:96`, `tests/Carve.Core.Tests/RelationsTests.cs:254`

The departure from ruling 3 bounds `Between` only when `AInsideB`/`BInsideA` is true. A part in the cavity of a closed hollow part is not inside it by parity, and against an open container inside is null, so `clear_of` still runs the unbounded search there: a 0.5 m 2,048-face sphere inside a hollow shell (2 m sphere joined with a 1.9 m one), `clear_of` min 0.01, holds at 1.397 m with a 1,399 ms median (Release). The bound also fades as `min` grows: the contained sphere (distance 1.5) takes 15–17 ms at min 0.5 and 1.0 but 494 ms at min 1.4. The `contained` timing case runs only at min 0 with a truly contained part. The planned budget (stone room, 3 ms) is not breached. Fix: bound at `min + tolerance` whenever the verdict needs no more, reporting a holding pair as "over min" or null; or keep the exact distance, add a shell or open-container nested case to `core-timing` and ask the person whether 1.4 s is acceptable. Record the departure for the person either way.

**Outcome:** skipped: filed as B-27, off the milestone, on the person's call (2026-12-19); the planned budget case (stone room, ~3 ms) is met

### `Reach` is measured across the whole plane, so crossed thin parts with a micro-tilt still cross

**Severity:** Minor
**Where:** `src/Carve.Core/Measuring/MeasureGap.cs:309`, `:341`

`Reach` measures how far each triangle reaches past the other's infinite plane, including parts far outside the other triangle. Two 2×0.02×0.02 m planks crossed at right angles (A along x on B along z), A turned θ about (1,0,1): θ = 0 no crossing; θ = 1.5e-6 `Crosses=true`, depth 1.04e-6, `clear_of` breaks, though the deepest pierce over the overlap is ~2e-8 m; θ = 1e-5 crosses at depth 7.1e-6 with a local pierce of 1.4e-7 m. Same class as RV-162's tilted cube. Fix: require segment depth × sine of the angle between the planes over `Contact` (sunk cube 0.01, rod ~0.05, tilted cube 2.5e-7: passes all four existing cases), or clip each triangle to the other's prism before `Reach`; add the crossed planks as a test.

**Outcome:** skipped: filed as B-26, off the milestone, on the person's call (2026-12-19)

RV-162's answers: crossing depth holds (the planks above are a remaining gap; the rod's `Reach` depth is 0.45); `rests_on` holds (beside and under break; a 45° ridge, a 0.3 rad slope, a cube turned 0.7 rad, a plank on two parts hold; a stepped top gives 0.5 m to the lower step; the rover's and the round's relationships unaffected); timing partly holds (`core-timing` is regression tier, Release, exclusive, inputs the Core test closure; contained medians 61.5, 77.2, 79.3 ms, worst single 96.1 ms; it times the contained path at min 0 only).

Covered: the whole fix diff outside `docs/`; a throwaway Release program (deleted) on the crossing cases, `rests_on` layouts and `clear_of` timings; `core-timing` three times and 42 Measuring/Relations Core tests. Not covered: Server tests, scenario-measure, the negatives script, a full verify under load, and whether the `core-release` and `solution` builds restoring into one `obj/` at once is safe.

## Summary

One reviewer (Opus 5.5) checked RV-162's three answers and read the fix commit (`91244baf..c43c3523`, outside
`docs/`). Two answers hold, the timing one partly. Two Minor findings remain, each the same class as a round-2
finding (crossing precision, the re-check cost of `clear_of`), so they go to the person rather than a fourth round.
