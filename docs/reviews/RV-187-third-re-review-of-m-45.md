---
description: >-
  Third re-review of M-45
---
# RV-187 — Third re-review of M-45

**Status:** Answered

**Reviews:** M-45

**Round:** 4

**Previous:** RV-186

**Diff:** ecdff9bce85eef079bb94afdf48621139c056d59 against origin/main

**Reviewer:** claude-opus-5-5

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings

No new or unresolved findings.

## Summary

Round 4 of M-45's review, reading commit 9af5272c only (at 42e257a1 against `origin/main`). Read: RV-186's two answers, the commit's diff, and `TestMeshes.Grid`. Run: the Core Bulge tests (55 pass, the new test among them). No scratch copy was needed. The test's mesh is simple enough to work by hand.

How RV-186's two answers held:
- **No test pins the size of the float-grid allowance (nit): holds.** `The_float_grid_allowance_is_2_s_over_the_shorter_edge` builds a 4 x 4 grid of 0.5 mm cells in z = 0 and moves it to (100, 0, 100). It pushes the bottom middle vertex (vertex 2) inward in y by `cell * tan(3 degrees)`, so the outline turns inward there by 6 degrees.
  - At 100 m, s is 7.63e-6, so the allowance there is 2 s / 0.5 mm = 0.0305 rad, about 1.75 degrees. 6 degrees is past it, so the corner is refused.
  - No other vertex can be refused. Each column's vertices share one x float, so the sides stay exactly straight. The bottom row's y is 0 and exact, and x noise runs along the bottom edges. The pushed vertex's two neighbours turn outward. So the refusal comes from the 6 degree corner alone.
  - With a spacing 1000 times too large, the allowance would be about 1750 degrees, and with a factor of 200 for 2 about 175 degrees. Either way the corner would be held and `Assert.False(result.Succeeded)` fails. A spacing 1000 times too large also fails the `InRange(allowance, 1.5, 3)` guard first.
  - The test catches any allowance more than about 3.4 times too large, so the upper side of the ruling is now pinned.
  - The lower side is held by the far disc staying held, plus a guard that its allowance is past 1.5 degrees. That is looser: a factor of 1 for 2 would probably still hold the disc, whose noise at 100 m was 1.62 degrees against about 3.96 degrees for 2 s on its 0.22 mm rim edges. Too small an allowance would only refuse more patches. It loosens nothing, and the finding asked about the large side, so this is not a finding.
- **Two comments describe the rule and the test wrongly (nit): holds.** `Reentrant`'s summary now gives the limit as the larger of `ReentrantTurn` (1 degree) and 2 s over the shorter of the vertex's two edges, with s from `GridSpacing` at the outline's largest coordinate. That is what the code does. The self-touching test's summary now says a 5 x 5 grid with cells (2,2) and (3,3) left out, which matches `GridWithout(5, ...)`.

Nothing new is wrong in the commit. The new test's summary says "(the disc below)" where the disc comes first in the test's body. That wording is too slight to file.