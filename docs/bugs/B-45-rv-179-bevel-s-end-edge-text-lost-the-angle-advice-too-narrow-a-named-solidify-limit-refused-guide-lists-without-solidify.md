---
description: >-
  RV-179: bevel's end-edge text lost, the angle advice too narrow, a named solidify limit refused, guide lists without solidify
---
# B-45 — RV-179: bevel's end-edge text lost, the angle advice too narrow, a named solidify limit refused, guide lists without solidify

**Status:** In Progress

**Severity:** Major

**Milestone:** M-14

**Verify:** core-unit, server-unit

## Symptom

The first section of [RV-179](../reviews/RV-179-review-of-m-14-round-2-the-fixes-for-rv-175.md):

1. **Major.** B-38 removed B-36's text that a round's end edges come out soft, from `bevel`'s description, help and `guide/cutting.md`. The help now says the opposite for a lone edge at 1 segment. On an all-hard cube 2, 4 and 6 end edges at 90 degrees stay soft at 1, 2 and 3 segments.
2. `solidify` can name a largest thickness that fits and then refuse it, blaming a face the input does not have: on an M-shaped prism it names 0.6334, and the real limit is 0.472.
3. The `angle > 60` advice after a bevel holds only for edges that turn 90 degrees or less: a 45-degree edge at 2 segments leaves 67.5 degrees between segments.
4. `guide/dense-meshes.md` and `guide/README.md` leave `solidify` out of their tool lists.

The finding's two other items, a wall 0 thick where faces look opposite ways and faces folded flat back, were there before M-14 and are [B-47](B-47-solidify-gives-no-wall-where-faces-at-a-corner-face-opposite-ways-or-fold-flat-onto-each-other.md).

## Cause

## Fix

## Verified by
