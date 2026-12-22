---
description: >-
  Review of M-12
---
# RV-189 — Review of M-12

**Status:** Answered

**Reviews:** M-12

**Round:** 1

**Previous:** —

**Diff:** 09147a97f67a81b17c8c71c2cb1a9f6ac6c6b7af against b49c78819a3f69268b7e242ba9d5d0d83d9b8294

**Criteria:** 14edfa89383225d3cf0b77bb1e3ee3889441bbc5 (with D-1, D-2, D-8)

**Reviewer:** four reviewers, each claude-opus-5-5: the Core and the file format; render and render_glb; the tools and export; the whole diff

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD` with
     the tracker's docs/ left out (reviews.diff_patch_id computes it). Criteria: filled at reserve,
     a fingerprint of the reviewed item's acceptance criteria and the design decisions they cite;
     leave it as it is. Reviewer: the model or agent that reviewed. The reviewer writes one ### per
     finding under ## Findings, saying what was found and where, with an **Outcome:** line left as
     —; the implementer fills each with `fixed`, `skipped: <reason>`, `no change needed: <reason>`
     or `deferred to <ID> (owner: <who>): <reason>`, then sets **Status:** Answered. Several
     reviewers in one round write into this one file, each under its own `## Findings: <its part>`
     heading in place of ## Findings; every ### under any of them is a finding. See the cairn
     skill's references/artifacts.md and orchestration.md. -->

## Findings: the Core and the file format, T-327 (claude-opus-5-5)

### Collision placement is tested only with translated parts
**Where:** tests/Carve.Core.Tests/LodTests.cs:225-245, with src/Carve.Core/Model.cs:1141. **Rubric:** 2. **Severity:** Minor.
In the test tree every part is only translated, and the test reads one vertex from each, so an implementation that ignored rotation and scale would pass. `RoverLodsGeometry`'s collision test checks counts only, and `LodExportTests` compares with `model.CollisionParts()` itself. The rover has turned parts, but no test holds a turned or scaled part's collision vertices to a value worked apart from the code. `CombinedAtLod_places_what_the_lod_draws` (line 109) has the same gap, which matters less since it shares `WorldTransform` and `Combine` with `Combined`.
**Outcome:** fixed

Fixed in B-52: LodTests `A_turned_and_scaled_part_s_collision_and_lod_vertices_are_placed_as_worked_by_hand`, shown failing on copies of `Part.LocalTransform` that ignored rotation and scale, and scale alone.

### Skinning.Morphed rebuilds a model without its LODs and collision level
**Where:** src/Carve.Core/Skinning.cs:174-178, src/Carve.Core/Model.cs:297 (`WithPartsFrom`); the claim at Model.cs:1024 and 1027. **Rubric:** 1. **Severity:** Nit.
`Morphed` starts from `Model.Empty.WithMaterials(...)` and `WithPartsFrom(model)` copies parts only, so the morphed copy has no LODs, collision level or relationships, though `Lods` and `CollisionLevel` say "Kept by every change". Harmless today (`render` refuses `lod` with `targets` or `pose`, and the copy is never stored); `RelationshipTests`' guard covers public instance methods only. Carry them in `WithPartsFrom`, or name the exception in the comment.
**Outcome:** fixed

Fixed in B-52: `WithPartsFrom` carries relationships, LODs and the collision level (its only caller is `Skinning.Morphed`). LodTests `A_morphed_model_keeps_its_lods_collision_level_and_relationships`, shown failing on the old code.

Checked and found sound: the drawing rule (part and depth coverage, coarsest wins in any order, instances, no level ≤ L, no cuts draws live); contiguity and highest-only removal; a missing part refused in `WithLod` and kept by `WithLods` and `WithoutMeshes`; every `new Model(...)` passes LODs and collision; undo, `open`, `clear`, `open mesh=`; the reader's refusals and unknown keys, version 16 dispatch, the version 15 keys, a version 15 file refusing both keys, sample byte identity. Ran LodTests, LodFileTests, RelationshipTests and CarveFileTests: 136 passed.

## Findings: render and render_glb, T-329 and T-392 (claude-opus-5-5)

### A test of the LOD target refusal also passes when nothing is refused
**Where:** tests/Carve.Server.Tests/LodRenderTests.cs:104. **Rubric:** 2. **Severity:** Minor.
`Assert.Contains("target", ...)` on `render {"lod":1,"target":[2,0,0]}` does not check `IsError`, and a successful render's caption also contains `target (2, 0, 0)` (`AddZoomAndTarget`, RenderTool.cs:1244; line 105 asserts it on a successful compare). If a single `lod` render stopped holding the target to the LOD's own bounds, the test would still pass, and no other test covers the refusal. Assert `IsError` and "is outside the mesh's bounds".
**Outcome:** fixed

Fixed in B-52: the test asserts `IsError` and "is outside the mesh's bounds". GPU job J-20261222-015904-5b65ad showed the new assertion failing with both refusals disabled; the old one failed there too (it threw looking up text), so the premise was stronger than the facts, but the new assertion names what it checks.

### LodChain.Strip lets a SharpGLTF parse or write failure escape render_glb as an unhandled exception
**Where:** src/Carve.Server/GlbScene.cs:202-206 (from `GlbScene.Prepare`, unguarded at RenderGlbTool.cs:119). **Rubric:** 1. **Severity:** Minor.
Only the engine's split parse is in a try. Once `FindLodGroups` finds a group, `ModelRoot.ParseGLB` and `WriteGLB` run unguarded, and SharpGLTF's strict read throws on files the engine's loader may accept (an unsupported `extensionsRequired`, a tolerated validation issue). Before T-392 such a file reached `loader.Parse`, whose failures become a tool error; now a third-party file with `_LOD0`/`_LOD1` siblings can fail with an internal error. Carve's own exports are not affected.
**Outcome:** fixed

Fixed in B-52: refused in `GlbScene.Prepare` with the path and reason. RenderGlbLodChainTests `A_chain_SharpGLTF_cannot_read_is_refused_naming_why`, shown failing on the old code.

Checked and found sound: RenderPump's reorder (ordering against the queue and the store snapshot, the checks after a reshow, a failed reshow, no loop, the deleted-LOD test); the mask look (no sky, edges, highlight, labels or bones; the 96 threshold for 4x MSAA); the share's arithmetic and the caption when LOD 0 covers nothing; compare's frames from one model version and LOD 0 framing in tool and pump; refusals and caption counts; T-392's groups by the engine's rule, skinned and morphed files, unchanged bytes with no group, instances and materials.

## Findings: the tools and export, T-328 and T-330 (claude-opus-5-5)

### The convexity test reports far-placed parts as not convex
**Where:** src/Carve.Server/LodTools.cs:46. **Rubric:** 1. **Severity:** Major.
`Convex` builds each face normal as a Newell sum of `Cross(v[i], v[i+1])` on absolute model-space positions, and `CollisionParts` places every part in model space at rest. Far from the origin the cross products are about |v|² and cancellation swamps the area, while the tolerance (1e-4 × the part's own diagonal) does not grow with distance. On a turned box split 5×5 (the formula copied to a script): a 0.2 m box 5 m out gives 2.2e-4 against 4.7e-5, a 1 m box 20 m out 5.9e-4 against 2.4e-4; both convex, both reported not convex. Taking the normal relative to `loop[0]` avoids it. No test places a collision part away from the origin.
**Outcome:** fixed

Fixed in B-52: `Hull.Convex` uses Newell normals relative to each loop's first point. HullTests `A_convex_box_far_from_the_origin_is_convex`, shown failing on the old rule.

### An inward-wound convex part is called not convex, and the hint is false
**Where:** src/Carve.Server/LodTools.cs:50 and :106. **Rubric:** 1. **Severity:** Minor.
With every face wound inward the rest of the shape lies in front of each plane, so a plain box wound inward is `convex:false` and `check` warns "not convex, so its hull is bigger than the part". Empyrean's hull uses the points alone, so the hull is exactly the box. This is B-49's Hut. The inside-out problem `check` reports covers the live mesh only, not a kept collision level. Test winding apart from convexity, or name inside-out in the warning.
**Outcome:** fixed

Fixed in B-52: convex in either winding; check warns `collision['<part>']: every face is wound inward (inside out); ...`. HullTests `A_box_wound_inward_is_convex_and_said_to_be_inward` and LodToolTests `An_inward_wound_box_is_convex_and_named_as_wound_inward`, both shown failing on the old rule. get_parts gets no `inward` field (orchestrator's ruling).

### get_parts' description repeats the LOD sentence
**Where:** src/Carve.Server/PartTools.cs:313-314. **Rubric:** 7. **Severity:** Nit.
"A model with LODs (define_lod) also gets lods:[…] … check warns of the same." appears twice in a row in the served description: still under 3,686, but about 390 characters spent.
**Outcome:** fixed

Fixed in B-52: one copy of the sentence, under the description budget. No test aimed at the repeat itself.

### A ModelParts load of a chained scene export overlaps every level, with no warning
**Where:** src/Carve.Server/ExportTool.cs, `LodWarnings` (`model.Parts.Where(p => p.Moves)`). **Rubric:** 1. **Severity:** Minor.
The engine docs (textures-and-models.md:125) say that under a split ModelParts load `<stem>_LODn` nodes are parts, not levels, so every level draws at once whether or not the part moves. A `scene` export with LODs and nothing marked `moves` gets no warning, nor does a `keep` part. As built lists it as not checked; nothing is filed.
**Outcome:** fixed

Fixed in B-52: the overlap warning covers moves, keep and scene mode. ExportLodToolTests `A_kept_part_or_any_part_in_scene_mode_is_warned_of_overlapping_levels`, 3 cases shown failing on the old code.

### The hull geometry tests sit in Server, not Core
**Where:** src/Carve.Server/LodTools.cs:26-67 (`Points`, `Limit`, `Convex`, `Flat`). **Rubric:** 5 (CLAUDE.md Architecture). **Severity:** Minor.
Convexity, flatness and the distinct-point count are engine-free queries on a `PolygonMesh`, of the kind `MeshReport` holds in Core, and both `check` and `export` decide on them. In Server they are tested only through `ToolHarness`, where the precision fault above went unseen.
**Outcome:** fixed

Fixed in B-52: `Hull` moved to Carve.Core and HullTests to Carve.Core.Tests (core-unit).

### A failed limits-file write does not say the collision file was written
**Where:** src/Carve.Server/ExportTool.cs:213-224. **Rubric:** 1. **Severity:** Nit.
`_collision.glb` is written before the limits file. If the limits write fails, the error says only "The .glb was written: …", and the comment "so a refused export writes neither" is no longer true.
**Outcome:** fixed

Fixed in B-52: the error names the collision file. ExportLodToolTests `A_failed_limits_write_names_the_collision_file_that_was_written` (a real read-only limits file), shown failing on the old text.

Checked and found sound: the level nodes' layout, identity, order, truncation, over-8 warning and level-name refusal; one mesh per level shared by instances; no-LOD byte identity; the collision file in model space at rest, `overwrite` for both files, the `<file>_collision` refusal; refusals leave the model unchanged; undo and script round trips. Ran LodToolTests, HelpToolTests, GlbLodTests, ExportLodToolTests and LodExportTests, 79 of 79 passed. Not checked: the flatness plane through three chosen points on a slab just thinner than the tolerance; a collision file through Physics' `HullSource`.

## Findings: the whole diff (claude-opus-5-5)

### The milestone file has no refactor-pass record
**Where:** docs/milestones/M-12-lods-and-collision.md:139-253. **Rubric:** 7. **Severity:** Major.
The refactor pass made two commits, 68c330e0 and 7442725d. The milestone file does not record them: no `### Refactor pass`, and no *After the go* block like M-11's. The record should name both commits, who made them, and the claim "no output changes" with what was run to back it; the retrospective's verify run is from before them.
**Outcome:** fixed

Fixed: the milestone file's `### Refactor pass` record was written after the review was reserved.

### The refactor's "one over_budget rule" still leaves a second copy of the comparison
**Where:** src/Carve.Server/LodTools.cs:78-83. **Rubric:** 7 / 3. **Severity:** Nit.
7442725d adds `LodReport.Over(lod, triangles)` for `define_lod` and `get_parts`, but `LodReport.OverBudget`, which `check` and `export` use, still does its own `lod.Budget is { } budget && ... tris > budget`. `OverBudget` could call `Over`.
**Outcome:** fixed

Fixed in B-52: `LodReport.OverBudget` uses `Over`. A refactor; lods-unit and server-unit hold the behaviour.

### guide/parts.md says two different things about export's LOD chain; one of them is out of date
**Where:** guide/parts.md:12 against guide/parts.md:55. **Rubric:** 1 / 7. **Severity:** Major.
T-330 wrote the export-chain bullet at line 12; the *LODs and collision* section repeats it at line 55, and T-392 updated only that copy. Line 12 still says "A default load, and so `render_glb`, draws every level at once, overlapped", contradicting T-392, line 55 and `render_glb`'s description, and leaves out the over-8-levels warning. T-392's Scope was to fix T-330's sentences in the guide; this copy was missed.
**Outcome:** fixed

Fixed in B-53: guide/parts.md:12 is one sentence pointing to `#lods-and-collision`. Prose.

### guide/scripts.md does not list the new tools a part-function body refuses
**Where:** guide/scripts.md:69. **Rubric:** 7. **Severity:** Minor.
T-328 added `define_lod`, `delete_lod` and `set_collision` to the tools refused inside a part-function body (ScriptPlacements.cs, ScriptsTopic.cs:93). The guide's **Refused** list stops at `keep_level` (it also lacks `relate` and `unrelate`, missing before M-12), so the guide and `help {"topic":"scripts"}` disagree.
**Outcome:** fixed

Fixed in B-53: guide/scripts.md's Refused list names `define_lod`, `delete_lod`, `set_collision`, `relate`, `unrelate`. Prose.

### T-332's Verify misses the suites that run the viewer it changed
**Where:** docs/tasks/T-332-the-rover-s-lod-chain-in-the-viewer-and-the-game.md:17; spikes/Carve.ModelViewer/ViewerSystem.cs:139-205. **Rubric:** 4. **Severity:** Minor.
T-332 rewrote the viewer's default path as well as adding `--lod` (`AddInstance`, morph weights on `_instance`). scenario-export, scenario-materials, scenario-parts and scenario-lods take the viewer's closure; T-332's Verify names only viewer-cube, server-unit and scenario-lods. The milestone's verify ran all 46 suites, so the change was caught in practice.
**Outcome:** fixed

Fixed in B-53: T-332's Verify adds scenario-export, scenario-materials and scenario-parts, with a dated note.

### T-333's Verify does not name the suite that runs its tests
**Where:** docs/tasks/T-333-lods-acceptance-round-and-its-checks.md:33; tests.json:211-224. **Rubric:** 4 / 6. **Severity:** Minor.
T-333 created `tests/Carve.LodsAcceptance.Tests` and `lods-unit`, but its Verify is `server-unit` only, which only compiles that project. `GuardTests` and the start-file and reference facts were not part of T-333's verify (B-49's names `lods-unit`).
**Outcome:** fixed

Fixed in B-53: T-333's Verify adds lods-unit, with a dated note.

### The acceptance checks do not check brief item 3
**Where:** scripts/lods-round/prompt.txt:7; tests/Carve.LodsAcceptance.Tests/LodsAcceptanceTests.cs:75-84. **Rubric:** 2. **Severity:** Minor.
Item 3 asks that `check` have no other warning left from the agent's work. The only check reading `check`'s warnings keeps those starting `collision` and drops the rest; the budget check reads `get_parts`, not `check`. A round that leaves an envelope, relationship or missing-part warning passes. "Do not decimate" is neither checked nor recorded.
**Outcome:** fixed

Fixed in B-53: new fact `Check_has_no_warning_beyond_the_collision_and_budget_ones` and a recorded `Decimating_is_recorded`; the new `other-warning` negative is caught by that check alone, and the seven earlier breaks are unchanged. Kept rounds still pass (T-334 round 2 only fails the path check on a copy, since its calls use its original folder).

### CLAUDE.md's Layout does not cover the acceptance scenario's new LODs frame step
**Where:** CLAUDE.md:91; scenarios/Carve.Scenario.Acceptance/LodsStep.cs; AcceptanceScenario.cs:48-52. **Rubric:** 7. **Severity:** Minor.
T-334 added `LodsStep.cs` (`CARVE_LODS_FRAMES`); the Acceptance row lists `FenceStep.cs` only. The `tests/Carve.LodsAcceptance.Tests` row names neither its suite `lods-unit` nor its `server-unit` closure, nor B-49's winding test.
**Outcome:** fixed

Fixed in B-53: the Acceptance and LodsAcceptance rows name `LodsStep.cs`, `CARVE_LODS_FRAMES`, the new check and the eight breaks.

### guide/tools.md's `render_glb` and `export` rows do not point to the LODs section
**Where:** guide/tools.md:71 and guide/tools.md:136. **Rubric:** 7. **Severity:** Nit.
`render_glb`'s *More* is only [Characters], which says nothing of chains; `export`'s row names the `<node>_LODn` nodes and `<file>_collision.glb` but does not link `parts.md#lods-and-collision`.
**Outcome:** fixed

Fixed in B-53: the `render_glb` and `export` rows link `parts.md#lods-and-collision`.

Checked and found sound: every triangle count goes through `Model.LodTriangles`; export, `render_glb` and the viewer find groups by the engine's rule; `cairn lint` clean; the `post_3` to `bolt_3` rename is needed by T-333's guard; scenario-lods' breaks and the negatives fail as claimed. Not run: tests; the refactor's no-output claim.

## Summary

M-12 after the go: rebased onto `main` (merge-base b49c7881), refactor pass 68c330e0 and 7442725d, reviewed at 7442725d.
102 files, about 1,200 lines of product code. Split by area, because members overlapped in shared files: the Core and
file format (T-327), render and render_glb (T-329, T-392), the tools and export (T-328, T-330), and one reviewer over the
whole diff for the interfaces between members, the docs, the scenarios, the acceptance round and the tracker. Every
reviewer at least as strong as the members it read (Opus 5.5 against Opus and Sonnet implementers).

19 findings: 3 Major (wrong convexity far from the origin; a guide paragraph contradicting T-392; no refactor-pass
record), 12 Minor, 4 Nit. No Blocker. The reviewers ran 215 targeted tests, all passing.
