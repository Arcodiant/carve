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

Written by Opus 5.5 (`claude-opus-5-5`).

1. B-38 replaced B-36's end-edge sentence with its own on strip-to-corner lines instead of adding it beside it, in the
   description, help and guide, and widened the 1-segment clause from a corner polygon's sides to "the strip's two ends".
   The only test was of the behaviour, so nothing failed when the text went.
2. `MeshSolidify.Folds` solved for an edge turning back and the area reaching 0, but not for a corner reaching a side not
   next to it (the M-shaped cap's notch meets its far side first). Where the solve missed, the build's own refusal named the
   wall's copy, a face the input does not have.
3. The advice was worked out on square edges only: the segment edges sit at the edge's turn / segments, not 90 / segments.
4. T-375 rewrote both lists on `main`, and the rebase did not add M-14's `solidify` (which takes `verbosity` and is on the
   Cutting page).

## Fix

By Opus 5.5 (`claude-opus-5-5`).

1. `bevel`'s description, help and `guide/cutting.md` say the new edges where a strip ends on an unbevelled face or meets
   another strip in a mitre come out soft at every segment count, beside B-38's rule for the strip-to-corner lines at 2 or
   more; the help gives the counts (2, 4, 6 at 1, 2, 3 segments) and limits the 1-segment clause to a corner polygon's sides.
   Description 3,686 characters or fewer (its test passes).
2. `Folds` also solves, for each corner and each side not its own, the quadratic for the corner reaching the side's line,
   kept where the corner is between the side's ends. The thickness named is built before it is named; where the solve
   overshoots (a face that does not move in its own plane), it is halved down to one that builds. A refusal from the build
   itself is renamed to the input face whose copy folded, with the thickness that fits. `solidify`'s description and help
   say so (the named value is one solidify has built; exact to 4 figures where faces move in their planes).
3. Help, `guide/meshes-colours-and-surfaces.md` and D-5: the threshold sits above the edge's turn / segments and below the
   sharpest unbevelled edge; `angle > 60` holds after 3 or more segments on any edge (a turn is under 180), after 2 only
   where each rounded edge is more than 60 degrees between its faces; the 45-degree example (67.5 at 2). `ReferenceRound`
   follows it (12 square edges at 3 segments: 30 degrees; floor rim 90); its comment now says so.
4. `solidify` added to `guide/dense-meshes.md`'s `verbosity` list and `guide/README.md`'s Cutting line.

## Verified by

Opus 5.5 (`claude-opus-5-5`).

- `SolidifyTests.The_named_largest_thickness_fits_where_a_corner_would_cross_a_far_side` (notch at 1: names 0.4721, exact
  0.47214; notch at 0.3: 0.1297, exact 0.12973): accepts the named value, refuses 1.001 times it on faces 0 to 6. Fails on
  the old code (it named 0.6334 as the face turning over).
- A throwaway probe (not kept): 900 random 5 x 5 quad sheets, heights to 0.02, offsets -1, 0, 1: 310 named thicknesses,
  every one accepted, 1.0012 times each refused, no refusal naming a face past the input's. Before the build check 11 of
  the 310 were refused (non-flat quads).
- `BevelToolTests.The_text_on_a_rounds_end_edges_holds_on_a_block_with_every_edge_hard`: the sentences in all three texts,
  and on the all-hard block: a lone edge 13 hard and 2 / 4 / 6 soft over 60 at 1 / 2 / 3 segments; a mitre 14 hard (the
  mitre line never hard); a box corner 18 hard at 1 (the triangle's sides), 15 at 2 and 3; all 12 edges 48 at 1, 24 at 3.
- `SolidifyTests`, `BevelTests`, `BevelToolTests`, `SolidifyToolTests`, `HelpToolTests` pass; `cairn bug B-45 verify` below.
