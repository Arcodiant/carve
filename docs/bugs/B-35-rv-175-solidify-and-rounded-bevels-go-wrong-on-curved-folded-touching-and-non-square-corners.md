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

1. `Mitre` returned the weakest eigenvalue of the planes' normal matrix, and `Solidify` refused a vertex under 1e-4. That
   value is small for two faces that barely turn as well as for two folded back on each other, and only the second runs off.
2. `Turns` looked only at edges reversing. A corner can cross its face's far side with every edge turning under 90 degrees.
3. The patch put its inner points on one sphere at the mean of the three arcs' centres and radii. Off a square corner the
   arcs are on no common sphere, so the rings did not meet them.
4. `Mitre` took every face at the vertex, whichever fan it was in, and solidify checked edges only.
5. `Solve` wrote a patch point over the vertex and its three neighbours, dividing by their determinant: 0 when they are
   coplanar. The arcs' centre is infinite there too.
6. Never written.
7. The comment promised an exact wall before saying that more than three planes are met by least squares.

## Fix

By claude-opus-5-5 (Opus), in `MeshSolidify.cs` and `MeshBevel.cs`.

1. A corner is refused when it moves more than 141.4 times its share, which for two faces is the old limit on the blade side
   (0.81 degrees apart). The refusal's text is unchanged.
2. Each face's first fold is solved for, not bisected: an edge's run is linear in the thickness and the area along the old
   normal is quadratic. Any thickness at or past the first fold is refused, and the smallest is the one named. A face that
   turns over before an edge does says "(the face would turn over)".
3. A patch point is now an affine blend of the three arcs and the corner's points (`Patch`): a quarter-ellipse octant, plus
   each arc's difference from its side, plus a bulge that makes the patch leave tangent to the strips. On a box corner that is
   the sphere to rounding, and there the old formula is kept so the bytes are the same. The ruled quads are unchanged.
4. Refused, naming `vertices[n]`: "its {k} faces form more than one fan round it: solidify walls a vertex only where its
   faces join edge to edge". One copy per fan was not taken: at an offset above -1 the shared vertex itself must move two ways.
5. Works at every segment count. The blend divides by no determinant. Under a rise of a thousandth of the width the patch is
   laid flat between its corners. The spokes' far ends needed one more change: where the one bevelled edge at a corner of 4 or
   more points is flat, its rings have no area (refused as self-intersecting at 4 or more segments), so one polygon closes it.
6. A test only; no fault was found.
7. The comment says exact where at most three distinct planes meet, approximate elsewhere.

**Known and left.** A needle-like corner still has large angles in its patch (up to about 150 degrees at 8 segments in the
prototype's random corners), though no point stands outside. One such corner in 150 steep ones is refused at 8 segments as
self-intersecting; the old code refused two. No tool text was edited (B-36 has those files).

## Verified by

By claude-opus-5-5 (Opus). On the old code 19 of the new cases failed; the fillet's, the blade's, the
off-square corner's and the 0.01 and 2 degree rows passed there too:

- `SolidifyTests`: `Two_faces_that_turn_a_little_get_an_even_wall`, `Gently_curved_meshes_get_an_even_wall` (the three domes
  and the 64 x 64 sphere), `A_blade_whose_corner_runs_far_off_is_refused_at_its_shared_vertices` (replaces the 0.5 degree
  refusal, as approved), `A_face_that_would_turn_over_is_refused`,
  `The_largest_thickness_is_right_where_the_area_is_not_linear`, `Two_parts_that_touch_at_one_vertex_are_refused_there`.
- `BevelTests`: `A_corner_that_is_not_square_rounds_smoothly_inside_the_solid` (5, 6 and 8 sides at 2, 3, 4 and 8 segments:
  nothing outside, the largest angle falling and within 5% of 90 / segments),
  `A_corner_just_off_square_stands_by_the_square_ones_sphere` (passed before too: it guards the change of formula),
  `A_flat_3_edge_vertex_rounds_flat` (raised 0 to 1e-2), `A_hollow_cubes_inner_edges_fill_with_the_same_arc`.

The old and new Core run side by side: 768 bevels of boxes (4 sizes, 2 places, 4 turns, segments 1 to 8, 3 widths) and the
solidify of those boxes, a cylinder, a cone and a sphere give equal bytes and equal refusals. Over 900 random 3-edge corners
at 2, 3, 4 and 8 segments the old code put
points outside the solid on 82 to 145 of each 150 raised ones at 8 segments, and the new one on none.
