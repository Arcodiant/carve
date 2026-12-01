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

### As built

Built by one agent on Claude Sonnet 5.5.

- **Where it lives.** `refine.feature_level` (0 to 1) on `displace`, a field source only; a noise source is refused
  (`refine.feature_level: needs a graph source`), as is a level outside 0 to 1. Core: `FeatureLines.cs` traces the contour
  (marching squares over the field's texel lattice across the face's UV box, wrapping as `HeightField.Sample` does), maps it
  into the face through the face's own triangles (clipping each UV segment to each triangle, affine per triangle), simplifies
  it (Douglas-Peucker within `tolerance`, then no segment shorter than `min_edge`). `Tessellation` hooks it in with the
  `Refining.Feature` field: a pre-pass adds each line's ends on the face's edges to those edges' cuts, so the neighbour takes
  the point in its loop as T-237's do (nothing outside the selection moves); `Triangulate` adds the line's points (an end
  snaps to a loop point within `min_edge`/2), cuts a segment over `max_edge` into equal pieces (refinement never splits a
  constrained edge), and constrains the segments after `Classify`, since a constraint added before it reads as a boundary and
  turns the inside out. Splits of a feature edge are not mesh-edge splits (told apart by lying on none of the face's loops).
  Runs lying along a face edge (the field's wrap at the border) are dropped. The flip pass is untouched.
- **Tests.** `FeatureLineTests`: on M-42's fixture at level 0.625 the step's contour (found by bisection on the four sides) lies
  within 0.005 of a mesh edge with the level and well off without it; refused for noise and out-of-range; neighbours' corners
  and planes kept and the mesh closed. A server test for the refusal; the schema pin updated for the new field.
- **Content.** `FeatureStage.cs` in the Cuts scenario (one line in `CutsStages.cs`): the slab with planar UVs displaced by a
  `step.texgraph` (a `shape` square) written into the run folder, with and without `feature_level` 0.5, wireframe and shaded,
  and a height check 0.05 either side of the outline. Frames reviewed by a subagent: with is crisper than without, no defects;
  the step is low against the slab at that angle (a note, not a choice). No frame carried a choice for the person.
- **Docs.** `displace`'s description gains one clause (under 3,686); the `help` reference one sentence; README's `displace`
  bullet one clause. T-275 edits the same three places: whoever lands second makes both fit.
- **Known limit.** A contour that runs within 1e-5 m of a loop edge without lying along all of it is not special-cased.
