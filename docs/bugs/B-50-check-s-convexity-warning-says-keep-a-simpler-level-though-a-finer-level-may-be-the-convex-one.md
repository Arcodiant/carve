---
description: >-
  check's hint for a collision part that is not convex reads 'split it into convex parts or keep a simpler level'; in the LODs acceptance round the convex level was the finer one, so the hint points the wrong way
---
# B-50 — check's convexity warning says keep a simpler level, though a finer level may be the convex one

**Status:** Open

**Severity:** Minor

**Milestone:** — (off-milestone)

## Symptom

`check`'s warning for a collision part that is not convex ends "split it into convex parts or keep a simpler level".
In M-12's LODs acceptance rounds (B-49, rounds 4 to 6) the level whose parts were all convex was level 1, finer than
the blockout, and every agent recovered by marking it; none followed "simpler".

## Cause

The hint assumes a coarser level is closer to convex. T-328's `LodReport` / `CheckTool` wording.

## Fix

Name the choice without a direction, for instance "mark a level whose parts are convex (`get_parts` shows `convex`
per part) or split it into convex parts". Hold the text in `LodToolTests`.

## Verified by
