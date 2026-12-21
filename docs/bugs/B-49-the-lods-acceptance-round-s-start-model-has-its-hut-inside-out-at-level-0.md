---
description: >-
  The windmill's Hut blockout (level 0) in the LODs acceptance start model is wound inward, so agents saw it and never met the convexity plant; turn it outward and run the acceptance rounds again
---
# B-49 — The LODs acceptance round's start model has its Hut inside out at level 0

**Status:** In Progress

**Severity:** Major

**Milestone:** M-12

**Depends on:** T-334

**Verify:** server-unit, lods-unit

## Symptom

In T-334's three rounds no agent met the convexity plant: each saw in a render that the Hut's level 0 was inside out
and chose collision level 1 straight away, so how an agent recovers from `check`'s convexity warning was never seen.

## Cause

`scripts/lods-round/start.carve`, made by `ReferenceRound.Make_the_start_file` (T-333): the Hut's level 0 has a
signed volume of -4.5 (every other mesh and level is positive, the Hut's level 1 6.0), so its faces are wound inward.
Nothing checks a kept level's winding (B-43). An inward mesh may also read as not convex to T-328's test whatever its
shape, so the plant may have been met for the wrong reason in T-333's reference round.

## Fix

The person's ruling (2026-12-21): fix the Hut and run the rounds again.

- Wind the Hut's level 0 outward in `ReferenceRound.Make_the_start_file`, its L-shape unchanged, and remake
  `start.carve`. Nothing else in the start model, the brief or the budgets changes.
- Show the plant still holds on the fixed model: `check` after `set_collision 0` warns of the Hut as not convex, and
  of nothing else; level 1 gives no warning. Hold every mesh and level of the start model outward (signed volume > 0)
  in a test, so it cannot recur. Re-run T-333's negatives.
- Run three new rounds as T-334 did (T-334's `### As built` has the commands), change nothing between them, run
  T-333's checks, have the frames reviewed, and ask the person whether they count, as T-334 did. T-334's rounds are
  kept, not replaced.
- File what misled the agents off-milestone, unless B-40 to B-44 already cover it.

## Verified by
