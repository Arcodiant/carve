---
description: >-
  Review of T-236 round 2, checking RV-108's answers
---
# RV-109 — Review of T-236 round 2, checking RV-108's answers

**Status:** Answered

**Reviews:** T-236

**Round:** 2

**Previous:** RV-108

**Diff:** 9d68a20a5b2452304942a40791fa81319610c6da against origin/main

**Reviewer:** one fresh reviewer, claude-opus-5-5 (Claude Opus 5.5), checking RV-108's answers

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings, saying
     what was found and where, with an **Outcome:** line left as —; the implementer fills each
     with `fixed`, `skipped: <reason>` or `no change needed: <reason>`, then sets
     **Status:** Answered. Several reviewers in one round write into this one file, each under
     its own `## Findings: <its part>` heading in place of ## Findings; every ### under any of
     them is a finding. See the cairn skill's references/artifacts.md and orchestration.md. -->

## Findings

### The dry run's stand-in moves every vertex, so it refuses edits the real displace makes

- **Where:** src/Carve.Server/DisplaceTool.cs:100, 215
- **Severity:** Major
- **Rubric:** correctness
- **What is wrong:** `Blank` is a field of 0.5 everywhere. The dry run passes the caller's `amount` and `midlevel` to it, so it moves every selected vertex by `amount x (0.5 - midlevel)` and runs `mesh.Edit`'s whole face check on that moved mesh. When `midlevel` is not 0.5, the dry run is a real uniform push along the normals. Where that push twists a face, the edit is refused as `faces[n]: face is self-intersecting`, and the graph is never baked. I probed this in `artifacts/rv109/sweep2.cs` by calling `Displacement.Displace` directly on an L-block (2 x 2 x 1, concave) subdivided 1, 2 and 3 levels and given UVs. With `midlevel` 0, the 0.5 stand-in was refused from amount -0.40, -0.34 and -0.30, and at 52, 69 and 102 of the amounts swept. A field equal to `midlevel` (nothing moves) succeeded at every one of those amounts. At level 3, amount -0.3 with midlevel 0 is exactly the worn-edges call (WornEdgesStage). It is refused with `faces[333]: face is self-intersecting ...`, a face that the real wear map, 0 on the flats, would not move. Before RV-108's fix, the real field was the only run and nothing like this happened, so the fix adds the regression. The agent is told its edit folds a face, which is false, and it cannot get past that by fixing anything. The stand-in's height should be `mid`, so that the dry run moves nothing: `new HeightField(1, 1, [mid])`, or `Blank` taking the midlevel. The dry run then checks only the arguments, the selection and the UVs, as its comment says it does. (The opposite case, where the dry run passes and the real run refuses a fold, is expected: only the real field can show a fold.)

**Outcome:** fixed

How: the stand-in's height is the call's midlevel, so the dry run moves no vertex. `The_checks_before_the_bake_refuse_nothing_the_displace_would_make` (the L-block subdivided 3 levels, a mesh-reading graph of 0, amount -0.3, midlevel 0) is made and moves nothing; with the stand-in at 0.5 it fails with faces[324] self-intersecting (checked by putting 0.5 back).

### The 'box' fixture is not a cube elsewhere: it shares the cube's top face

- **Where:** tests/Carve.Server.Tests/DisplaceToolTests.cs:257 (comment at 245)
- **Severity:** Minor
- **Rubric:** tests
- **What is wrong:** `.Replace("[0,0,0],[1,0,0]", "[3,0,0],[4,0,0]")` moves only vertices 0 and 1 of define_mesh's cube. Vertices 2 to 7 stay where they are. So 'box' is a skewed solid over x 0 to 4, and its face [3,7,6,2] is exactly the y = 1 square that 'cube''s top is tessellated from. Its face [4,5,6,7] is exactly the cube's z = 1 face, and its face [0,4,7,3], (3,0,0) (0,0,1) (0,1,1) (0,1,0), is not planar. The comment calls it "a cube with no group 'top'". The occlusion half then casts its rays from the cube's top, which lies in the same plane as another mesh's face, so `topRose` depends on how the ray offset meets a face lying in that plane, as well as on the plate. The test still tells "every mesh" from "target alone" apart, because box and plate are both left out when only the target is cast. But it no longer shows that the plate is what shades the top. Moving all eight vertices (or the box's x by +3) gives the fixture the comment describes.

**Outcome:** fixed

How: 'box' is now the cube moved whole 3 m along x (only the vertices' x is changed, the faces text left alone), clear of the cube and the plate.

The other RV-108 answers hold. The selection, pin_border, unknown-group and no-UV paths all fail the dry run, so none of them bakes. `report` is overwritten by the real call, and it is read only on success. OnMesh's re-check refuses a changed output in GraphSlotProblem's wording, and UnauthorizedAccessException is caught. The amount-0 test, the nested comparison and the overlap refusal each fail if the feature is removed. The occlusion margin is deterministic and wide (bottom above 0.09, top below bottom less 0.02). The schema hash pins the whole served schema. The tests pass (DisplaceToolTests and HelpToolTests, 20 of 20). The skipped (Core's API) and no-change (hashing) reasons hold.

## Summary

One Major (the dry run's 0.5 stand-in folds faces the real displace would not) and one Minor (the 'box' fixture shares the cube's top face); RV-108's other answers hold.
