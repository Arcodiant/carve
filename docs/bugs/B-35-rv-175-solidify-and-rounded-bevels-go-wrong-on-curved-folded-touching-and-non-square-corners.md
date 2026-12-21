---
description: >-
  RV-175: solidify and rounded bevels go wrong on curved, folded, touching and non-square corners
---
# B-35 — RV-175: solidify and rounded bevels go wrong on curved, folded, touching and non-square corners

**Status:** In Progress

**Severity:** Major

**Milestone:** M-14

**Verify:** core-unit, server-unit, scenario-cuts, scenario-finish

## Symptom

The Core findings of [RV-175](../reviews/RV-175-review-of-m-14.md) but the last question. In its order:

1. Solidify refuses a vertex whose faces turn by about 0.08 to 0.81 degrees, so gently curved meshes fail.
2. Solidify can return a face turned over, with no refusal.
3. A round's patch on a 3-edge corner that is not square creases and stands outside the solid as segments rise. The fix keeps the ruled quad patch (blend its inner points from the three arcs, a sphere on a box corner still); using rings there would change a ruling and is not this bug's.
4. Solidify gives no wall where two closed parts touch at one vertex.
5. Bevel at 2 or more segments refuses a flat 3-edge vertex with an id the input does not have.
6. The concave fillet has no test.
7. Solidify's doc comment promises an exact wall at every corner.

Not here: whether the strip-to-patch edges of an all-hard box stay hard. That waits on the person.

## Cause

## Fix

## Verified by
