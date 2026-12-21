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

## Fix

## Verified by
