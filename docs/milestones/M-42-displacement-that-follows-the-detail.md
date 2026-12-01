---
description: >-
  Displaced surfaces get vertices where the height field has detail, edges along its features, and few vertices where it is flat
---
# M-42 — Displacement that follows the detail

**Status:** Active

**One-liner:** *Displaced surfaces get vertices where the height field has detail, edges along its features, and few vertices where it is flat*

## What this milestone delivers

Today `tessellate` (T-237) places its new vertices on an equilateral lattice at `max_edge` spacing, refined by edge
length alone, and `displace` (T-223) then reads one height per vertex. The vertices know nothing of the height field:
detail between them is lost, a feature crossing the lattice at an angle comes out as a staircase, and flat areas get
as many vertices as busy ones. This milestone makes the mesh follow the field:

- **Error-driven refinement** (T-274): triangles are split where the field departs from the flat triangle by more
  than a tolerance in metres, between `min_edge` and `max_edge`. Busy areas get dense and flat areas stay coarse.
- **Height-fitting edge flips** (T-275): each pair of displaced triangles keeps the diagonal that fits the field
  better, so ridges and valleys run along edges.
- **Feature-line constraints** (T-276): for hard-edged fields (tiles, bricks, gaps), the contour at a height
  threshold is traced and inserted as constraint edges, so a step is crisp rather than a sawtooth slope.
- **Quadric decimation with a pinned border** (T-277): the other route. Displace densely, then collapse edges by
  quadric error down to a tolerance or face budget.

How these are reached (arguments on `displace`, on `tessellate`, or a tool of their own) is D-9's open question and
is settled with the person before T-274 starts.

## Done when

On a fixture built in Carve's own tests (a flat slab with its top in a group, and a height field that is flat over
half its area and holds a diagonal ridge and a square step in the other half):

- Refined and displaced at a tolerance, the surface is within that tolerance of the field at sample points across
  the group, except where `min_edge` stopped refinement (reported). The flat half holds no more vertices than a
  uniform `tessellate` at `max_edge` would put there, and the whole group fewer than a uniform `tessellate` at
  `min_edge`.
- After the flips, no edge crosses the ridge line where a flip could have put that edge along the line instead, judged
  for edges at least one texel of the field long, an edge crossing only where each of its ends is more than a quarter
  texel from the traced ridge: finer than that, the field cannot place the ridge (the person, 2026-12-01, T-279).
- With the feature level set at the step's height, the step's contour lies on mesh edges.
- Decimating a dense displaced copy to the same tolerance leaves its border vertices and every face outside the group
  unmoved and the mesh closed.
- In every case, faces outside the group are unmoved and unsplit (only given border points in their loops, as
  T-237 does), and the mesh is closed with no new `check` warnings.

## Open at planning

- D-9: where refinement lives, and the budget when the count cannot be predicted.
- Order: T-275 and T-276 depend on T-274 (they touch the same refinement and `displace` code). T-277 is independent
  of them in code but is measured against T-274's result.

## Required tasks

- [ ] [T-274](../tasks/T-274-error-driven-refinement-for-displacement.md) — Split triangles where the sampled height differs from the flat triangle by more than a tolerance, between min_edge and max_edge, the border still shared with neighbours
- [ ] [T-275](../tasks/T-275-height-fitting-edge-flips-after-displace.md) — Choose each triangle pair's diagonal by height error so ridges and valleys run along edges instead of a lattice staircase
- [ ] [T-276](../tasks/T-276-feature-line-constraints-from-a-height-threshold.md) — Contours of the height field at a threshold, traced in UV space, inserted as constraint edges before refinement so hard steps come out crisp
- [ ] [T-277](../tasks/T-277-quadric-decimation-with-a-pinned-border.md) — Collapse edges of a densely displaced region by quadric error down to a tolerance or face budget, keeping its border so neighbours stay closed
- [ ] [T-279](../tasks/T-279-flips-tested-against-the-field-s-ridge-crest-and-a-ridge-in-the-cuts-frames.md) — Test T-275's flips against the ridge crest traced from the field, and show a ridge in the Cuts frames instead of noise

## Retrospective
