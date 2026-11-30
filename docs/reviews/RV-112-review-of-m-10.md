---
description: >-
  Review of M-10
---
# RV-112 — Review of M-10

**Status:** Answered

**Reviews:** M-10

**Round:** 1

**Previous:** —

**Diff:** f41bfa580dbabe70cd8d2345ec7f87a89b37224d against origin/main

**Reviewer:** three reviewers, each claude-opus-5-5: Core and tools; scenario, samples and acceptance; the whole diff

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings, saying
     what was found and where, with an **Outcome:** line left as —; the implementer fills each
     with `fixed`, `skipped: <reason>` or `no change needed: <reason>`, then sets
     **Status:** Answered. Several reviewers in one round write into this one file, each under
     its own `## Findings: <its part>` heading in place of ## Findings; every ### under any of
     them is a finding. See the cairn skill's references/artifacts.md and orchestration.md. -->

## Findings: Core and tools (claude-opus-5-5)

### mirror's worked example gives the wrong new face ids
`src/Carve.Server/MirrorTool.cs:25`, rubric 1 (descriptions say true things). The example says the call gives `created:{...,faces:[5,6,7,8,9]}`. `delete` leaves face 4 as a tombstone, so the cube still has 6 face slots and the copies are numbered from 6. The test asserts `[6, 7, 8, 9, 10]` (`tests/Carve.Server.Tests/MirrorToolTests.cs:54`), and T-211's As built says the same. The description is wrong on the one point it exists to make clear, "so an agent can predict every new id". No test compares the description's numbers with the output.

**Outcome:** fixed

How: The example now says `faces:[6,7,8,9,10]`, and `MirrorToolTests` parses `created`/`welded` from the description and compares them with the real output (723efe3b).

### The − side morph-target delta mapping has no test
`src/Carve.Core/MeshEdits.cs:161-167`, rubric 2. A follower's deltas are turned or scaled as R·L·R (`Flip`, `delta`, `Flip`). This only runs when `symmetric` and `transform_targets` are both given, and no test in `SymmetryTests`, `SymmetricEditTests` or `RotateScaleTests` covers it (T-212 As built lines 67, 70). A sign error on the axis would pass every test. Failing case: a barrel with one target, ring 1 scaled `[1.5,1,1.5]` with `symmetric:"y"` and `transform_targets:true`; ring 3's deltas should equal ring 1's with y negated.

**Outcome:** fixed

How: `SymmetryTests` scales ring 1 by [1.5,1,1.5] with `symmetric:"y"` and `transform_targets`; ring 3's deltas equal ring 1's with y negated, and listing ring 3 gives the same (723efe3b).

### The mirror refusal on a mesh with morph targets has no test
`src/Carve.Core/MeshMirror.cs:36-37`, rubric 2. T-211's Scope lists this refusal under "every refusal". No Core or Server test reaches it. As built line 98 says it was left untested because it has the same shape as the weights check. That does not meet the rubric: deleting the check would leave every test passing.

**Outcome:** fixed

How: Tested in Core (`MirrorTests`) and Server (`MirrorToolTests`, the mesh unchanged) (723efe3b).

### `mirror {"faces":[]}` succeeds and pushes an undo step that changes nothing
`src/Carve.Core/MeshMirror.cs:32`, rubric 1. `Sources` gives an empty array for an explicit empty list. No refusal follows, so `mesh.Edit` runs with nothing added, `MeshToolSupport.Edit` reports success with `created` empty, and the call is journalled. The sibling edits refuse this case ("nothing to move", `MeshEdits.Reposition`), and the description promises a tool error for bad input.

**Outcome:** fixed

How: `MeshMirror.Mirror` refuses an explicit empty list ("nothing to mirror", element `faces`), tested in Core and Server, named in the description (723efe3b).

### primitive copies define_mesh's refusal instead of sharing it
`src/Carve.Server/PrimitiveTool.cs:112-116` against `src/Carve.Server/DefineMeshTool.cs:184-188`, rubric 1 (Scope). T-209's Scope says naming, parts and the morph-target refusal are define_mesh's "by construction". The instance and morph-target refusal lambda is a hand copy of define_mesh's, with only the tool name changed. A later change to define_mesh's rule will not reach `primitive`. One shared helper would make the Scope's claim true.

**Outcome:** fixed

How: One helper `MeshToolSupport.ReplaceRefusal` is used by define_mesh and primitive; refusal texts unchanged (723efe3b).

### Doc comments in MeshToolSupport are attached to the wrong members
`src/Carve.Server/MeshToolSupport.cs:17-24` and `:525-529`, rubric 3 (Nit). New members were inserted between existing comments and their members:
- `ExampleMarker`'s summary now sits above `SymmetricText`, which has two `<summary>` blocks, and `ExampleMarker` has none.
- `Pivot`'s summary sits above `Symmetric`, which also has two summaries, and `Pivot` (line 545) has none.

**Outcome:** fixed

How: The `ExampleMarker` and `Pivot` summaries are back on their own members (723efe3b).

Checked and found correct:
- weld and id order, and loop and hole reversal;
- edge copies;
- the + side leading, the mirrored pivot, and a listed − side vertex;
- quarter turns exact, and the float comparison of "unchanged" (B-1);
- argument naming in the refusals;
- T-216's text changes to extrude, get_mesh and check.

Not run: tests. The replay stage calls the new tools without `symmetric`, `pivot`, a vector axis or `transform_targets`.

## Findings: scenario, samples and acceptance (claude-opus-5-5)

### The presence rule cannot tell an orange (highlighted) edge from a plain one
`scenarios/Carve.Scenario.Shapes/ShapesChecks.cs:155`, `SamplesStage.cs:255`, `SamplesStage.cs:267-284`. Rubric point: a check that would not fail on its fault. `Present` passes a stretch when its brightest pixel is nearer the expected colour than Fill. The colours are Fill (85, 87, 89), Edge (237, 237, 237) and Orange (255, 196, 89).
- A plain Edge pixel's squared gap to Orange is 23,909 and to Fill is 67,508, so a stretch with no highlight passes the "highlighted" check.
- The other way round, an orange pixel passes the Edge check (23,909 against 40,781).
- In `wheel-wireframe` and `barrel-wireframe`, every "highlighted edge" check, the ring 1/3 orange guards and `litFifths == 0` would pass with the `highlight` dropped or on the wrong ring.
- There is no `NotLine(…, Orange)` on plain edges, which Cuts' `KnifeStage.cs:125` and `LoopCutStage.cs:92` have.

The person's rule is about presence, not colour. A hue check (Shed's `NotLine`, or `Line` with Orange, as `TurnMirrorChecks.Stars` already does) would be a new rule, so it goes to the person.

**Outcome:** fixed

How: `ShapesChecks.Holds` passes a stretch only if some pixel in its window is nearest its own colour among Fill, Edge and Orange (Waystone's filter's answer, for the person to confirm). A `highlight` break fails 192 checks (wheel 152, barrel 40); the 12 plain stretches beside orange pass on a true Edge pixel; the star arms use the same rule. The two-colour midpoint was tried first and failed because Fill is nearer Orange than Edge; history in T-215's As built (68fb48a2, f1df2aa8, af10eb35, 7600e40f).

### The fold refusal's text is not checked; a pivot that is ignored would pass it
`scenarios/Carve.Scenario.Shapes/TurnStage.cs:75` calls `ExpectToolErrorAsync` with no expected text. `tests/Carve.Core.Tests/TurnMirrorGeometry.cs:63` only asserts `!Succeeded`. T-214's Scope line 33 asks for the text to be checked.
- Failing case: if `rotate` dropped `pivot`, the one vertex's default pivot is itself. The call would be refused with "the turn moves no vertex …" (`MeshEdits.cs:52`), and both checks would still pass.
- Fix: require the fold's own wording in both places.

**Outcome:** fixed

How: `TurnStage` and `TurnMirrorGeometry` require "is self-intersecting"; a dropped pivot gives a different refusal and fails (68fb48a2).

### The turned wireframe still skips every edge the rotate moved
`scenarios/Carve.Scenario.Shapes/TurnMirrorChecks.cs:190` skips any edge with an end in `skip`. `TurnStage.cs:49` passes the four `moved` vertices, with labels off.
- That leaves out 8 of the block's 20 edges: the arm's 4 end edges and 4 sloped wall edges, exactly those `rotate` changed.
- The notes of 2026-11-29 (T-214 line 78) say the skips are gone under the presence rule, and no decision records this exclusion.
- The stretches from 0.1 to 0.9 are clear of the stars, whose arms are 2% of the radius.
- Failing case: an arm end drawn at its unturned place passes the line check.

In `mirror-wireframe` the same skip is mostly redundant, since `Clear` drops labelled stretches.

**Outcome:** fixed

How: The `skip` parameter is removed from `TurnMirrorChecks.Wireframe`; the turned wireframe checks the moved edges, and `mirror-wireframe` relies on `Clear` (68fb48a2).

### barrel-top and the barrel sheet's top and bottom tiles cannot fail on a mirrored camera
`scenarios/Carve.Scenario.Shapes/SamplesStage.cs:123` and `:131`, with `ShapesPlan.cs:66`, where `Expected` leaves a vertical direction unchanged, so the `mirror` break never tests these frames.
- The coloured face is the band-0 quad nearest +X+Z. Its normal tilts down about 5°, so it is unseen from above; from below its cosine is about 0.09, under `Coloured`'s 0.5.
- Everything else in view is symmetric. A flipped top view passes every check.
- This breaks the milestone's "every subject is asymmetric or has one face coloured, so a mirrored camera fails".
- No Core test works the samples' probes, as `ShapesGeometry` does for the primitives.

**Outcome:** no change needed: the person decided (2026-11-29) to accept and record it. From straight above or below the turned barrel shows only its symmetric cap, so no colouring can make those views fail on a mirrored camera without changing the sample; the stage's front and three-quarter barrel frames do fail on it. The `mirror` break now applies to vertical views (`ShapesPlan.CameraOf`), and a new Core test works the samples' probes and pins which frames can catch it (68fb48a2).

### The recovery check does not tie the refusal or the repair to the planted vertex
`tests/Carve.ShapesAcceptance.Tests/ShapesAcceptanceTests.cs:49` and `:52`.
- The refusal is matched by text alone ("no mirror partner"). Neither `c.Error` nor `vertices[53]` is required, though T-216's Scope asks for the refusal to name the unpaired vertex.
- The repair is any successful `move` or `primitive` after the refusal; it need not touch vertex 53.

A transcript where the refusal named another vertex, or where the barrel was retyped by `define_mesh` and an unrelated `move` followed, passes all five checks. Low severity: both rounds were checked by hand in `### As built`.

**Outcome:** fixed

How: The refusal must be an error naming `vertices[53]`, and the repair a `move` listing 53, or a `primitive`/`define_mesh`; both rounds still pass 5/5 (68fb48a2).

### The CLAUDE.md row for the acceptance tests gives the wheel's count before the person's decision
`CLAUDE.md:127` says "`wheel.carve` and `barrel.carve` each 80 vertices and 66 faces". The test (`ShapesAcceptanceTests.cs:33`) also accepts 112 / 98 for the wheel, by the person's decision of 2026-11-29, which the row does not mention.

**Outcome:** fixed

How: The row gives 80/66 or 112/98, citing the person's decision of 2026-11-29 (68fb48a2).

Checked and found correct:
- the sample equality on both sides;
- the right-hand sign and the mirror's weld and id order in `WheelAt`;
- the breaks;
- `tests.json` inputs and tiers, and `Carve.slnx`;
- the stdout rule.

Not read or run: the samples and fixture line by line, the `Solid` ray-test internals, the full README, and any test.

## Findings: the whole diff (claude-opus-5-5)

### `transform_targets` with `symmetric` moves an on-plane vertex's delta off the plane
`src/Carve.Core/MeshEdits.cs:143` and `:164`. Rubric 1, from the seam between T-210 and T-212.
- For a leading vertex on the plane, line 143 keeps the axis coordinate. That is the rule that a vertex on the plane stays on it.
- The delta map at line 164 (`if (!minus) return delta(d)`) applies the full linear part to that vertex's morph delta, and nothing clamps the axis component.
- Failing case: `rotate` with `symmetric:"x"`, axis `z`, angle 90 and `transform_targets:true`, on a vertex at (0, 1, 0) with delta (0, 0.1, 0). The position stays at x = 0, but the delta becomes (−0.1, 0, 0). The morphed vertex leaves the plane, and a symmetric target no longer is.
- No test pins either behaviour.

**Outcome:** fixed

How: An on-plane leading vertex's delta keeps its axis component, and the rest is transformed; tested on a barrel with `symmetric:"x"` and a 30° turn about z (723efe3b).

### Primitive argument rules live in the Server; Core's generators accept anything
`src/Carve.Core/Primitives.cs:22-80` and `src/Carve.Server/PrimitiveTool.cs:83-95`. Layer point.
- Every check is in `PrimitiveTool.Run`: extents, radius and height above 0, segments 3 to 256, rings in range.
- Core's public `Primitives.Box`, `Cylinder`, `Cone` and `Sphere` check nothing, though the limits are Core constants. By contrast, `MeshEdits.Scale` and `MeshMirror.Mirror` refuse their own bad arguments.
- Failing case: `Primitives.Box(new Vector3(-1,1,1), Vector3.Zero)` reaches `PolygonMesh.Create` with no refusal. `Primitives.Sphere(0.5f, 16, 1, ...)` gives a negative `last` and face loops indexing below 0.

**Outcome:** fixed

How: `Primitives.Box`, `Cylinder`, `Cone` and `Sphere` refuse bad sizes, radii, heights, segments and rings themselves (Core's `ExtentProblem`, `PositiveProblem`, `CountProblem`); the Server prefixes its argument names and its answers are unchanged; Core test added (723efe3b).

### Doc comments shuffled where T-212 inserted into T-210's helpers
`src/Carve.Server/MeshToolSupport.cs:17-24` and `:524-529`, a leftover from commit 53759330. This is the same as the Core and tools reviewer's last finding.
- `SymmetricText` and `Symmetric()` each carry two summaries.
- `ExampleMarker` and `Pivot()` have none.

**Outcome:** fixed

How: The same as the Core and tools reviewer's last finding, fixed once (723efe3b).

### T-210's As built names `PivotSchema`, which the refactor removed
`docs/tasks/T-210-rotate-and-scale-about-a-pivot.md:87`. Rubric 7. The As built says "schema `MeshToolSupport.PivotSchema(description)`". Commit 38fac94e renamed it to `Vec3Schema`, which also serves `size` and `centre`. As built calls the pivot form a public API for later tools, so the name matters.

**Outcome:** fixed

How: T-210's As built now names `Vec3Schema` (723efe3b).

### `get_mesh`'s help pointers no longer say what its Reference holds
`src/Carve.Server/HelpTool.cs:30` and `src/Carve.Server/GetMeshTool.cs:29`.
- T-216 moved the uvs-axes sentence and the no-mesh error sentence into `GetMeshTool.Reference`.
- The `Covers` text in `HelpTool.Entries` and the description's `More: help …` line were not updated.
- So an agent reading `uvs` is never told the axis convention is behind `help`.

**Outcome:** fixed

How: `HelpTool.Entries`' Covers and the description's `More:` line name the uvs axes and the no-mesh error; get_mesh is at the 3,686 cap and the length tests pass (723efe3b).

### "The one line rule in scenario-shapes" is overstated: star arms still use Shed's within-10 `Line`
`scenarios/Carve.Scenario.Shapes/TurnMirrorChecks.cs:98` (and `NotLine` at `:102`). Rubric 7.
- The retrospective and T-215's As built (line 78) call `ShapesChecks.Present` the one line rule.
- `Stars` still checks the orange star arm with Shed's `Line`, on a 2.6-px arm. That is the rule measured failing on anti-aliased lines.
- Either narrow the claim to edges, or move `Stars` to `Present` and the hue rule.

**Outcome:** fixed

How: The star arms moved to the same rule (`Holds`), so one rule covers every edge stretch and the star arms, as the retrospective and T-215's As built say (7600e40f).

Checked and found to hold:
- the tool-count pin of 52;
- the `EveryToolStage`, `VerbosityToolTests` and `PartToolsListTests` rows;
- the README lists and the CLAUDE.md rows;
- no stale Hand-off sections;
- B-17, B-18, T-259 and T-260 well formed;
- filter-versus-person attribution;
- a merge-base of current `origin/main` (688ee256).

Not read: the scenario pixel logic, test bodies or acceptance harness in depth. Not run: tests.

## Summary

Round 1 of the review of M-10, after the rebase onto `origin/main` (688ee256) and the refactor pass (38fac94e). The diff (73 files, about 5,600 lines) spans the Core edits, four new Server tools, a new scenario with samples, and an acceptance harness. It was split by area between two reviewers, the Core and tools (T-209 to T-212, and T-216's description edits) and the scenario, samples and acceptance (T-213 to T-216), with a third pass over the whole diff for what falls between members. Each reviewer ran on claude-opus-5-5, as strong as the strongest implementer (Opus on T-210 and T-216; Sonnet on the rest). The highlight-colour finding was put to the person; Waystone's filter answered it (add a hue check by the midpoint between Orange and Edge, with a `highlight` break). The doc-comment finding is reported by two reviewers and answered once in each place.
