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

Both agents on this bug ran on Claude Opus 5.5 (claude-opus-5-5): the first to its 60-call checkpoint, the second from
its hand-off to `finish`. `cairn bug B-52 verify`: VERIFY PASS (14 suites run, none carried), lods-unit among them:
the windmill plant holds (the Hut at level 0 is the one part not convex and check names it; level 1 is silent).
No golden, digest, frame, sample or tolerance was re-taken.

Per RV-189 finding (each "shown failing" means run against the old code or a copy of it, then restored):
- *Collision placement is tested only with translated parts*: LodTests
  `A_turned_and_scaled_part_s_collision_and_lod_vertices_are_placed_as_worked_by_hand`. Shown failing on a copy of
  `Part.LocalTransform` that ignored rotation and scale (`<1, 3, -2> against <1, 3, 1>`) and on one that ignored the
  scale alone (`against <1, 3, -1>`).
- *Skinning.Morphed rebuilds a model without its LODs and collision level*: `WithPartsFrom` carries the source's
  relationships, LODs and collision level. Its only caller is `Skinning.Morphed`, so there is no exception to note.
  LodTests `A_morphed_model_keeps_its_lods_collision_level_and_relationships`, shown failing on the old `WithPartsFrom`.
- *A test of the LOD target refusal also passes when nothing is refused*: LodRenderTests asserts `IsError` and "is
  outside the mesh's bounds". GPU job J-20261222-015904-5b65ad ran a snapshot with both target refusals disabled: the
  new test fails there. The old assertion failed too (it did not pass): a render that is not refused puts the image in
  content block 0, so the old `TextOf` threw KeyNotFoundException. The finding's premise was stronger than the facts,
  but the new assertion names what it checks.
- *LodChain.Strip lets a SharpGLTF failure escape render_glb*: refused in `GlbScene.Prepare` with the path and reason.
  RenderGlbLodChainTests `A_chain_SharpGLTF_cannot_read_is_refused_naming_why`, shown failing on the old code
  (an unhandled `SharpGLTF.Validation.LinkException`).
- *The convexity test reports far-placed parts as not convex*: `Hull.Convex`'s face normals use `NewellVector`,
  relative to the loop's first point. HullTests `A_convex_box_far_from_the_origin_is_convex` (1 m box 20 m out on every
  axis, 0.2 m box at (5, 1.5, -3.5)), shown failing on the old rule.
- *An inward-wound convex part is called not convex*: convex in either orientation, and check names it as wound inward.
  HullTests `A_box_wound_inward_is_convex_and_said_to_be_inward`, and LodToolTests
  `An_inward_wound_box_is_convex_and_named_as_wound_inward` (check's line and get_parts' `convex: true`). Both shown
  failing on the outward-only rule. `A_dented_box_and_an_L_are_not_convex_either_way` holds the other side.
  get_parts has no `inward` field (the orchestrator's ruling).
- *get_parts' description repeats the LOD sentence*: one copy, under the description budget (server-unit's description
  tests). No test was written for the repeat itself.
- *A ModelParts load of a chained scene export overlaps every level, with no warning*: ExportLodToolTests
  `A_kept_part_or_any_part_in_scene_mode_is_warned_of_overlapping_levels`, plus the existing theory's scene row. 3 cases
  shown failing on the old code.
- *The hull geometry tests sit in Server, not Core*: `Hull` is in Carve.Core, and HullTests is in Carve.Core.Tests (core-unit).
- *A failed limits-file write does not say the collision file was written*: ExportLodToolTests
  `A_failed_limits_write_names_the_collision_file_that_was_written`. A real condition, not a fault injection: a
  read-only limits file that write_limits must fill. Shown failing on the old error text.
- *The refactor's "one over_budget rule" leaves a second copy*: `LodReport.OverBudget` uses `Over`. This is a
  refactor, so no test was shown failing; lods-unit and server-unit hold the behaviour.

Not checked: guide/ pages (B-53's) are not updated for check's new inward line. No capture review, since no frame changed.
