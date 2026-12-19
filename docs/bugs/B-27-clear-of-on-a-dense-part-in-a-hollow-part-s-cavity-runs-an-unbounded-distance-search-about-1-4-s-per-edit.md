---
description: >-
  clear_of on a dense part in a hollow part's cavity runs an unbounded distance search, about 1.4 s per edit
---
# B-27 — clear_of on a dense part in a hollow part's cavity runs an unbounded distance search, about 1.4 s per edit

**Status:** Open

**Severity:** Minor

**Milestone:** — (off-milestone)

## Symptom

Found by RV-163 (M-11's review, round 3). A 0.5 m 2,048-face sphere inside a hollow shell (a 2 m sphere joined with a 1.9 m one), `clear_of` min 0.01, holds at 1.397 m and takes a 1,399 ms median per re-check (Release), against the 100 ms re-check budget. A truly contained sphere at distance 1.5 takes 15–17 ms at min 0.5 and 1.0 but 494 ms at min 1.4. Real cases: a part in a housing, a clapper in a bell. The planned budget case (the stone room, 20 relationships) runs in about 3 ms.

## Cause

`Relations` (`src/Carve.Core/Measuring/Relations.cs` about :96) bounds the closest-pair search `Between` at `min + tolerance` only when `AInsideB`/`BInsideA` is true, to keep the exact distance `wheel-clear` reports (a departure from the filter's ruling to bound whenever crossing and inside are known false). A part in a closed cavity is not inside by parity, and against an open container inside is null, so the search runs unbounded; and nested boxes prune little as `min` nears the true distance. `core-timing`'s contained case runs only at min 0 with a truly contained part.

## Fix

Bound at `min + tolerance` whenever the verdict needs no more, reporting a holding pair's distance as "over min" or null (the person to rule on losing the exact distance in the message), or keep it and make the search itself cheaper; add a hollow-shell or open-container nested case to `core-timing`. Filed off M-11 by the person's call (2026-12-19).

## Verified by
