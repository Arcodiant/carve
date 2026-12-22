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
  must not; then say the exception in the comments. Name which in `## Verified by

### Hand-off

Written by claude-opus-5-5 at the 60-call checkpoint. Code is committed, not yet verified (`cairn bug B-52 verify` not run).

Done, each shown failing on the old code first:
- `Hull` (src/Carve.Core/Hull.cs): `Points`, `MaxPoints`, the tolerance, `Convex(mesh, out inward)` and `Flat` moved from
  `LodReport`; face normals by `PolygonMesh.NewellVector` (relative to the loop's first point); convex in either
  orientation, `inward` when only the inward one holds. tests/Carve.Core.Tests/HullTests.cs: on the old rule the 1 m box
  at (20, 20, 20), the 0.2 m box at (5, 1.5, -3.5) and the inward box failed; all 5 pass now. (A 1 m box at (20, 6, -14)
  passed the old rule, so the test places it 20 m out on every axis.) `check` gives a new line for an inward part
  ("every face is wound inward (inside out); ...") in place of "not convex" (LodTools.cs `Warnings`).
- `LodReport.OverBudget` uses `Over`; get_parts' repeated sentence removed; B-42's Fix notes that part is fixed.
- `LodChain.Strip`'s failures refused in `GlbScene.Prepare` as "path: the file has LOD groups, and SharpGLTF could not read
  or write it to draw LOD0 alone: <reason>"; RenderGlbLodChainTests `A_chain_SharpGLTF_cannot_read_is_refused_naming_why`
  (rover chain with `extensionsRequired: EXT_carve_unknown`) threw `SharpGLTF.Validation.LinkException` on the old code.
- Overlap warning (ExportTool `LodWarnings(model, scene)`): moves, keep, every part in scene mode, word "moving"/"kept"
  as `GlbParts.Plan`. ExportLodToolTests: the scene row of the existing theory now names every part; new theory
  `A_kept_part_or_any_part_in_scene_mode_is_warned_of_overlapping_levels`; 3 failed on the old code, 18/18 pass.
- Limits-file error appends the collision text; comment rewritten. No test (none existed for a failed limits write).
- `WithPartsFrom` (only caller `Skinning.Morphed`) carries relationships, LODs and collision level. No test yet.
- LodTests `A_turned_and_scaled_part_s_collision_and_lod_vertices_are_placed_as_worked_by_hand`: passes (not shown failing).
- LodRenderTests:104 asserts `IsError` and "is outside the mesh's bounds". Demo job J-20261222-015904-5b65ad (queued,
  gpu) runs, on a snapshot with both target refusals disabled (RenderTool.cs:613, RenderPump.cs:130), a probe with the old
  assertion (should pass) and the new test (should fail). Read it with `cairn test artifacts` / its log.

Left:
- Read the demo job's result.
- A Morphed test (a morphed model keeps `Lods`, `CollisionLevel`, `Relationships`).
- Server test of check's inward line (LodToolTests beside `A_box_is_convex_and_a_dented_one_is_caught`), and get_parts
  `convex: true` for it.
- Run lods-unit (B-49's windmill plant: Hut level 0 warned "not convex", level 1 silent) and the full verify; write
  `## Verified by` per RV-189 finding; `cairn lint`; finish.

Unsettled, for the orchestrator: guide/ (B-53's) may quote check's "not convex" line; the new inward line is not in the
guide. get_parts gives no `inward` field (not asked; would change its description).
`.
- `get_parts`' description: one copy of the LOD sentence (re-measured under 3,686); note on B-42 that this part is
  fixed.
- `LodReport.OverBudget` uses `Over`.
- `LodTests`: a turned and a scaled part's collision vertices, and `CombinedAtLod`'s, against values worked by hand.
- `LodRenderTests:104`: assert `IsError` and "is outside the mesh's bounds".
- No tolerance, golden, frame, sample or tool description other than `get_parts`' and the warnings' text changes.

## Verified by
