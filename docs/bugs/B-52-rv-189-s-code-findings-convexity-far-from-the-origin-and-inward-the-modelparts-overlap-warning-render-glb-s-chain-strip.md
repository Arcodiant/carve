---
description: >-
  Fix RV-189's code findings on M-12: convexity measured far from the origin and on inward-wound parts, hull queries into Core, the overlap warning for every separately loaded part, export's partial-write message, render_glb's strip failing on files SharpGLTF cannot read, and the tests that would not fail
---
# B-52 — RV-189's code findings: convexity far from the origin and inward, the ModelParts overlap warning, render_glb's chain strip

**Status:** In Progress

**Severity:** Major

**Milestone:** M-12

**Verify:** core-unit, server-unit, lods-unit, server-regression, scenario-lods, scenario-replay

## Symptom

RV-189 (the review of M-12, round 1) found these in the milestone's code. Each finding's text, with file and line, is in
docs/reviews/RV-189-review-of-m-12.md.

- *The convexity test reports far-placed parts as not convex* (Major): Newell normals on absolute model-space positions.
- *An inward-wound convex part is called not convex, and the hint is false*.
- *The hull geometry tests sit in Server, not Core*.
- *A ModelParts load of a chained scene export overlaps every level, with no warning*.
- *A failed limits-file write does not say the collision file was written*.
- *LodChain.Strip lets a SharpGLTF parse or write failure escape render_glb as an unhandled exception*.
- *Skinning.Morphed rebuilds a model without its LODs and collision level*.
- *get_parts' description repeats the LOD sentence*.
- *The refactor's "one over_budget rule" still leaves a second copy of the comparison*.
- Tests that would not fail: *Collision placement is tested only with translated parts*; *A test of the LOD target
  refusal also passes when nothing is refused*.

## Cause

See each finding.

## Fix

- Move `Points`, the point limit, `Convex` and `Flat` from `LodReport` into Carve.Core, beside `MeshReport`'s
  checks, with core-unit tests; `LodReport` calls them. Face normals relative to each loop's first point. A part
  whose every face is wound inward is judged on its points as the engine's hull is (convex in either orientation), and
  `check` says it is wound inward rather than that it is not convex. Tests: a convex box placed 20 m out, and a 0.2 m
  box 5 m out, both convex; an inward-wound box convex with the inward note; a dented box and an L still not convex;
  the windmill's Hut at level 0 still warned (B-49's plant must hold: run lods-unit).
- The overlap warning (engine need 14) for every part a `ModelParts` load splits out with a chain: `moves`, `keep`, and
  every part in `scene` mode, worded as now. Test each.
- The limits-file error names the collision file when it was written, and the comment above it is made true.
- `LodChain.Strip`: a SharpGLTF parse or write failure is caught and `render_glb` refuses with a tool error naming the
  file and the reason, as `loader.Parse`'s failures are; never an internal error, never a silent overlapped draw. Test
  with a file SharpGLTF refuses that carries `_LOD` siblings.
- `Skinning.Morphed`: keep the source's LODs, collision level and relationships, unless `WithPartsFrom`'s other callers
  must not; then say the exception in the comments. Name which in `## Verified by`.
- `get_parts`' description: one copy of the LOD sentence (re-measured under 3,686); note on B-42 that this part is
  fixed.
- `LodReport.OverBudget` uses `Over`.
- `LodTests`: a turned and a scaled part's collision vertices, and `CombinedAtLod`'s, against values worked by hand.
- `LodRenderTests:104`: assert `IsError` and "is outside the mesh's bounds".
- No tolerance, golden, frame, sample or tool description other than `get_parts`' and the warnings' text changes.

## Verified by
