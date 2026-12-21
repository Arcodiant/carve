---
description: >-
  RV-175: finished samples keep sharp edges soft, and a round's corner patch is outlined hard
---
# B-38 — RV-175: finished samples keep sharp edges soft, and a round's corner patch is outlined hard

**Status:** In Progress

**Severity:** Major

**Milestone:** M-14

**Verify:** core-unit, server-unit, finish-acceptance-unit, scenario-cuts, scenario-finish

## Symptom

Two findings of [RV-175](../reviews/RV-175-review-of-m-14.md), each approved by the person from side-by-side pictures
(2026-12-20, `G:\My Drive\artifacts\carve\M-14\RV-175\round-1\`):

1. `crate-bevelled.carve` and `rover-finished.carve` are smooth with only the bevelled edges hard, so flat faces shade as
   if bent. Ruled: every edge matching `angle > 60` is marked hard too (87 on the crate, 12 on `Cab`, 32 on `Wheel_FL`,
   12 on `Mudguard_FL`). The cab's windscreen recess then reads less clearly, which the person was told.
2. On edges marked hard, the lines between a round's strips and its corner patch come out hard and outline every corner.
   Ruled: at 2 or more segments those lines are soft. The rims still take the edge's mark, and segments 1 is unchanged.

It runs after B-35, B-36 and B-37, which edit the same files.

## Cause

## Fix

## Verified by
