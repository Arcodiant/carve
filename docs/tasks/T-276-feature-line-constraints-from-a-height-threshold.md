---
description: >-
  Contours of the height field at a threshold, traced in UV space, inserted as constraint edges before refinement so hard steps come out crisp
---
# T-276 — Feature-line constraints from a height threshold

**Status:** In Progress

**Pri:** P3

**Milestone:** M-42

**Batch:** — (standalone)

**Depends on:** T-274

**Verify:** core-unit, server-unit, scenario-cuts

## Goal

A height field with hard steps (tiles, bricks, mortar gaps) displaces into crisp steps: the step's outline lies on
mesh edges instead of a sawtooth slope across triangles.

## Scope

- An optional `feature_level` (0 to 1) next to T-274's refinement arguments. For a field source, trace the field's
  contour at that level with marching squares in UV space over each selected face's UV area, map each contour
  segment into the face's plane through the face's own triangles (UV to position, affine per triangle), simplify it
  to segments no shorter than `min_edge`, and insert the segments as constraint edges in the `ConstrainedDelaunay`
  triangulation before refinement.
- Field sources only; with a noise source, `feature_level` is refused with a message saying so.
- Contour points on a border edge go into the neighbour's loop as T-237's do; nothing outside the selection moves
  or splits.
- Content: the Cuts stage gains the square step with and without `feature_level`, in the wireframe and shaded.
  Tool description, `help` reference and `README.md` updated.
- Core tests on M-42's fixture: the step's contour lies on mesh edges (within a small distance in UV);
  refused for noise; closed mesh, neighbours unchanged.

## Notes

Raised in a discussion with the person on 2026-12-01: useful for hard-edged fields, less so for smooth noise, so it
is an option rather than a default.
