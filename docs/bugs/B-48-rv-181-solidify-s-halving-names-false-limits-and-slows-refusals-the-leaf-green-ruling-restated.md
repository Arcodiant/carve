---
description: >-
  RV-181: solidify's halving names false limits and slows refusals; the leaf-green ruling restated
---
# B-48 — RV-181: solidify's halving names false limits and slows refusals; the leaf-green ruling restated

**Status:** In Progress

**Severity:** Minor

**Milestone:** M-14

**Verify:** core-unit, server-unit, scenario-cuts

## Symptom

The three findings of [RV-181](../reviews/RV-181-review-of-m-14-round-3-the-fixes-for-rv-179.md):

1. B-45's halving assumes a thinner wall always builds, and it does not. On steep sheets solidify names a different "largest thickness that fits" depending on the thickness asked: 0.2034, 1.136E-07 or 0, the last never built. The last `fits * 0.999` loop has no bound.
2. A refused solidify on a 40,000-quad sheet takes 2.2 s against 0.73 s before, and 13.2 s against 0.36 s where the halving runs.
3. The 3 levels for `#5E8A3A` on `solidify-smooth` rested on a ruling made from the wrong figure. On 2026-12-21 the person was asked again with the true figure, 4 of the 1,096 pixels of that colour, and the 3 stands. This only needs recording.

Approach agreed by the coordinator: build the solved value once. If it builds, name it. If it does not, name none and say that a thinner wall may fit. No halving, and at most one extra build per refusal.

## Cause

Written by Opus 5.5 (`claude-opus-5-5`).

1. B-45's `Largest` bisected from 0 on "the build succeeds", which holds only if success is monotone in the thickness. On
   skew quads it is not: a rim `[a, a', b', b]` or a second-shell copy can cross itself at small thicknesses and not at larger
   ones. So the search could settle on a tiny value, or on 0 when nothing below the cap built (`fits > 0 &&` let the
   unbuilt 0 through), and its last `fits * 0.999` loop had no bound.
2. Every refusal built the result at least once more, and up to 40 more times plus that loop where the solve overshot.
3. RV-179's fix corrected the records' figure but did not record a new ruling on it.

## Fix

By Opus 5.5 (`claude-opus-5-5`).

1. and 2. `MeshSolidify`: no halving. The solved value (the far-side fold solve, B-45's, unchanged) is built once, lazily,
   on the first refusal that needs it, and named only if it builds ("the largest thickness that fits is {x}"). Otherwise the
   refusal names no thickness and says "no thickness that fits was found, but a thinner wall may fit". A solved value not
   under the thickness asked is not built: that is the case where the build of the thickness asked already failed (a fold the
   solve missed), so it costs no build at all. A refusal costs at most one extra build. The refusal still names an input face,
   and the M-shaped prism still names 0.4721 and 0.1297. `solidify`'s help gives the second form and drops "found by halving,
   so it surely fits"; the description, which names no thickness, is unchanged and within 3,686 characters.
   - The check build was not skipped where the solve is exact. On these sheets the skip would never apply: their inner corners
     are on four planes and their quads are not flat. It would also not obviously be correct. A boundary rim `[a, a', b', b]`
     is a skew quad even where every corner is on three planes or fewer, and the solve does not cover the build's
     self-intersection check of rims (RV-181 saw a rim refused this way). Left as it is.
3. The person ruled again on 2026-12-21 with the true figure (4 of the 1,096 pixels of `#5E8A3A` on `solidify-smooth`,
   worst 3), and the 3 levels stand. This is recorded in `FinishJudge.Allowed`'s comment, the M-14 retrospective,
   `CLAUDE.md`'s scenario-finish row and B-46's Fix, as a dated line. The tolerance is unchanged.

## Verified by

Opus 5.5 (`claude-opus-5-5`).

- `SolidifyTests.A_steep_sheet_never_names_a_thickness_that_does_not_build`: RV-181's 4 x 4 sheet at offset 0, asked 5,
  0.2, 0.19, 0.1, 0.05, 0.01 and 0.001. Every thickness named is above 0 and builds, and every other refusal says a thinner
  wall may fit. It fails on the code before this fix at 0.001: "faces[7]: ... (its copy, faces[39]: face is
  self-intersecting ...): the largest thickness that fits is 0". `SolidifyTests` (45, with `MudguardSampleTests`),
  `SolidifyToolTests` and `HelpToolTests` (26) pass.
- Timings: a throwaway Release harness under `$TEMP`, not kept. A 200 x 200 quad sheet at 0.25 spacing, heights
  0.05 sin 4x cos 4y, and the same sheet with its 40 x 40 corner at random heights to +-0.25 (seed 7). Solidify at 5,
  offset 0, refused. Timed after a warm-up call, two runs each:

  | Refused at 5 | `a93e7410^` (before B-45) | B-45 (halving) | B-48 |
  |---|---|---|---|
  | smooth sheet | 0.36 s, 0.43 s | 1.54 s, 1.49 s | 1.42 s, 1.49 s |
  | steep patch | 0.31 s, 0.24 s | 14.40 s, 14.13 s | 0.83 s, 0.82 s |

  An accepted build of the same sheet (at 0.001) takes 1.1 to 1.4 s (2.3 s once). That one build is what a refusal now adds. The steep
  sheet no longer names a value: the solved 0.06275 did not build. Before B-45 it named 0.06359, which was never built. A
  refusal is still about 3.5 times as slow as before B-45 on the smooth sheet and about 3 times on the steep one. Only a
  cheaper check than a full build would close that gap; the exact-solve skip does not apply here (see Fix).
- `cairn bug B-48 verify`: below.
