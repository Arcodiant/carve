---
description: >-
  RV-175: the edge-mark docs and the finishing round's checks miss what they claim
---
# B-36 — RV-175: the edge-mark docs and the finishing round's checks miss what they claim

**Status:** In Progress

**Severity:** Major

**Milestone:** M-14

**Verify:** server-unit, finish-acceptance-unit

## Symptom

The tools, docs and round findings of [RV-175](../reviews/RV-175-review-of-m-14.md), but the finished samples' edge marks:

1. `bevel`'s description, help and guide do not say that the round's end edges come out soft and that unlisted edges keep their mark.
2. The `angle > 30` recipe facets a round of 2 or 3 segments when run after a bevel. The person ruled the 30, so it stays for a mesh with no rounds and a note is added.
3. The round's checks pass a flat-shaded planter, a `.glb` exported before the bevel and a bent rim top.
4. `solidify`'s description says every edge round a rim is hard.
5. The help, the guide and D-5 say hard rims never crease.
6. `plant.txt` and T-319 record that the first solidify grew the outside. It did not.
7. No negative breaks the size, closed and `check` test.

Not here, waiting on the person: the marks in `crate-bevelled.carve` and `rover-finished.carve`, and whether the round requires 3 segments or at least 2.

## Cause

Run on Sonnet 5.5 (`claude-sonnet-5-5`). The text was written from the intent (a hard rim keeps its neighbours flat) and not from what `Shading.Corners` and the bevel leave behind, and the round's checks were set from the reference round only: none of them looked at the saved shading, the `.glb` against the saved mesh or the rim top, `met` was decided from the offset text, and no break kept the plant.

## Fix

- Items 1, 4, 5: the `bevel` description, `Reference`, the guide and D-5 now say the round's end edges come out soft (on the worked block with every edge hard, 2 over 60 degrees at 1 segment, 6 at 3), that an unlisted edge keeps its mark, and that a hard rim creases where it runs on into another hard edge. `solidify` says only the rims' two long edges are hard and the short edges where two rims meet stay soft. Tests (`BevelToolTests`, `SolidifyToolTests`) show each. Descriptions stay under 3,686 characters; Core untouched.
- Item 2: `angle > 30` stays for a mesh with no rounds; after 2 or more segments the threshold must be above 90 / segments, `angle > 60`, in the help, guide and D-5; `ReferenceRound` uses it after its bevel; a test runs it on a 3-segment round; `HelpTool`'s index line for `bevel` names the recipe.
- Item 3: the glb check now fails a carve file not shaded smooth, a `.glb` whose triangles or bounds differ from `planter.carve`, and a rim top that is not flat; negatives `flat` and `old-glb` fail exactly that check; `bent-rim` fails it and the rounds check (tilting the rim top bends the outer round's top segment, which the exactly-3 count notices), and `thin-walls` now fails the thickness and the rounds check (its inner rounds move).
- Item 6: `met` is decided from the bounds of the first solidify's result; T-319's As built corrected.
- Item 7: negative `unrecovered` (the inward start at the default offset, edge queries from the result's bounds). It fails the size check and, since the outside is 0.66 x 0.38 x 0.46, the rounds check as well; both are its expected failures.
- Added by the coordinator, as Waystone's filter's ruling of 2026-12-20 (not the person's; for the person to confirm): the rounds check wants exactly 3 segment faces on each of the 12 edges. Negative `two-segments`; `over-budget` (8 segments) now fails the rounds check as well as the budget, since 3 segments cannot reach 400 triangles cleanly. CLAUDE.md's row and T-318's As built updated.
- Not touched: `crate-bevelled.carve`, `rover-finished.carve`, `FinishSamplesTests`.

## Verified by

Sonnet 5.5 (`claude-sonnet-5-5`). `BevelToolTests`, `SolidifyToolTests`, `HelpToolTests` pass; the checks on a copy of T-319's round 1: 14 of 14 pass (12 rounds with 3 segment faces each, widths within 1 mm, 140 triangles in the glb and in the carve file, largest corner bend 34.6 degrees, plant `met` False); `scripts/run-finish-negatives.ps1`; `cairn bug B-36 verify` (below).
