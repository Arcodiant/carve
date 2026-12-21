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

## Fix

## Verified by
