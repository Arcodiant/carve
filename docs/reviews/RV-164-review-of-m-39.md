---
description: >-
  Review of M-39
---
# RV-164 — Review of M-39

**Status:** Answered

**Reviews:** M-39

**Round:** 1

**Previous:** —

**Diff:** 8ccc6dd44093f5b89fb049354b1d181147a8debb against b467a839

**Reviewer:** three reviewers, each claude-opus-5-5: the atom kernel and moved edits; the bevel; the whole diff

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings, saying
     what was found and where, with an **Outcome:** line left as —; the implementer fills each
     with `fixed`, `skipped: <reason>` or `no change needed: <reason>`, then sets
     **Status:** Answered. Several reviewers in one round write into this one file, each under
     its own `## Findings: <its part>` heading in place of ## Findings; every ### under any of
     them is a finding. See the cairn skill's references/artifacts.md and orchestration.md. -->

## Findings: the atom kernel and the moved edits, T-251 to T-254 (claude-opus-5-5)

### A stencil naming a new vertex silently loses its weights and morph deltas
`src/Carve.Core/MeshEditor.cs:49` (`Blend`), `:56` (`Offset`) and `:71` (`Place`'s `remade`). Rubric 1, correctness: an atom that carries a layer wrongly.

The source checks call `LiveVertex`, which accepts any id below `VertexCount`, so it also accepts a vertex this editor made. T-251's `### As built` says this is allowed on purpose: "A stencil may name a new vertex (a corner layer follows it through its origin)". Corner layers do follow it. The vertex layers do not. `VertexLayer.Carried` hands the create rule `before`, which holds only source vertices (`AttributeLayer.cs`, about line 74 on). So `LayerRules.BlendWeights` skips the new vertex's term and normalises over whatever is left, and `BlendDeltas` takes a zero delta for it.

I confirmed this on a scratch copy of HEAD's Core, outside the repo. The cube had weights and a morph target. `a = Blend(Lerp(0,4,0.5))` got weights `0:0.5,1:0.5` and delta `(0,0.5,0)`. `Blend(Stencil.Of(a))` and `Offset(a)` both committed with no weights and no delta. `Commit` raised no error.

No moved edit does this today: bevel and subdivide blend from source ids only. But the API invites it, and the result is a skinned vertex with no weights. Fix: check sources with `SourceVertex` in all three atoms (bevel already blends before it removes). Or, if new-vertex sources are wanted, expand each new vertex's term through its recorded origin before the provenance is stored. In either case, add a `MeshEditorTests` case on a weighted mesh with a morph target.

**Outcome:** fixed

Fix: `d4343ec4`. The layers are carried, as T-251's As built allows a stencil to name a new vertex: `VertexLayer.Carried` makes new vertices first, in ascending id, and the create and move rules read them; `MeshEditorTests.A_stencil_naming_a_new_vertex_carries_its_weights_and_deltas` fails without it.

### The guard does not see `PolygonMesh.Assemble` + `EditResult.Made`, the path subdivide used before T-253
`tests/Carve.Core.Tests/AtomsOnlyGuardTests.cs:28-32` and `src/Carve.Core/EditResult.cs:87`. Rubric 2 and the brief's question on the guard's exceptions list.

The guard only matches the text `.Edit(`, `new EditProvenance`, `EditResult.From(` and `PolygonMesh.Create(`. A Core file can still build an edited mesh with the internal `PolygonMesh.Assemble(...)`, or with `mesh.WithVertices(...)` (public and unchecked), then return it through `EditResult.Made(...)`. That is exactly how `Subdivision`/`MeshEdits.Subdivide` built their mesh on `main`, and the guard passes it.

`Made` staying `internal` (the departure from T-254's spec) is what keeps that door open. Today it has seven callers outside `MeshEditor`: `Align.cs:47`, `Displace.cs:224`, `HeightFlips.cs:109`, `MeshEdits.cs:182` and `:532`, and `PlaneCut.cs:105` and `:154`. The guard does not list or limit them.

Today only `Model.cs:854` (the combined mesh) and `Skinning.cs:167` (the posed copy) use `Assemble` or `WithVertices`, so nothing breaks the rule yet. Fix:
- add `PolygonMesh.Assemble(` and `.WithVertices(` to the patterns, allowing `Model.cs` and `Skinning.cs` by name;
- and either limit `EditResult.Made(` to a named list of re-wrapping callers, or make `Made` private as the spec said, giving the re-wrapping cases a narrow `With...` on `EditResult`.

**Outcome:** fixed

Fix: `61f91018`. The guard refuses `PolygonMesh.Assemble(` and `.WithVertices(` outside the atoms, `Model.cs` and `Skinning.cs`, and `EditResult.Made(` outside the atoms and five named re-wrapping files; three planted calls are caught.

### Decimate and the height flips were moved onto the atoms with no edit golden, and `Rewrite(int, Face)` has no test of its own
`tests/Carve.Core.Tests/EditGoldens/EditGoldenCases.cs:104-170` (`Ops()` has no decimate case and no displace-with-`refine` case). The moves are at `src/Carve.Core/Decimation.cs:252-256` and `src/Carve.Core/HeightFlips.cs:111-113`. Rubric 2 and 4.

T-254 moved `Decimation.Decimate` and `HeightFlips.Flip`, which its spec did not name, and says the move is byte-identical. But T-252's byte guard does not run either edit. The no-origin overload `MeshEditor.Rewrite(int face, Face loop)` (`MeshEditor.cs:108`) was added for decimate, and has no `MeshEditorTests` case. The same goes for `AddFace(Face)`, `SplitVertices`, the edge index, and `Commit(validate: false)`. `MeshEditorTests.cs` is unchanged since T-251's commit. So only `DecimationTests`/`HeightFlipTests` (asserts, not bytes) would see a change in what decimate's reshaped triangles carry.

On a scratch build of `origin/main` against HEAD, I checked these and the outputs are identical: decimate by tolerance and by `max_faces` on the tessellated `full` and `turned` cubes, and displace with `refine` on `full` (model bytes, weights, targets, ids). So there is no regression now, only no guard. Fix: add decimate and displace-`refine` cases to the corpus as new goldens. They are new cases, not rewrites of existing goldens. Also add a T-251-style health/equivalence/refusal case for each no-origin overload.

**Outcome:** fixed

Fix: `7b96d432`. Six goldens (decimate by tolerance and by max_faces, displace with refine, each on full and turned; the flips change triangles in them), no existing golden changed; `Rewrite(int, Face)` and `AddFace(Face)` are `MeshEditorTests` scenarios with their refusal tests.

### FaceSplit and tessellate throw away `Split`'s ids and rely on `Dictionary` enumeration order for their planned ids
`src/Carve.Core/FaceSplit.cs:247-249` and `src/Carve.Core/Tessellation.cs:235-237`. Rubric 1.

Both plan their vertex ids first: the chains in `chains` (a `Dictionary`, `FaceSplit.cs:147`, `Tessellation.cs:166`), then the interior points. They build every piece face from those planned ids, and only then replay the chains through `editor.Split` and the interior points through `editor.Blend`. The ids `Split` returns are discarded. Tessellate also assumes the interior points start at `chains.Values.Sum(c => c.Count)`.

So the faces are correct only if (a) a `Dictionary`'s enumeration order equals its insertion order, which holds with adds only but is not part of the `Dictionary` contract, and (b) every chain id comes before every interior id. If either breaks, the pieces point at the wrong positions, and `Commit` may not refuse it: a wrong but valid quad still passes validation. The goldens hold this today. Fix: compare the returned ids with `chain`, and each `Blend`'s id with the planned id, and throw `InvalidOperationException` when they differ. Each is one line, and it turns a silent misplacement into a bug report.

**Outcome:** fixed

Fix: `ad0e3b8e` (and `c6327187`). Both throw `InvalidOperationException` when `Split`'s or `Blend`'s ids differ from the plan; no output changes.

### `Commit(validate: false)` reports removals it does not make
`src/Carve.Core/MeshEditor.cs:211-230`. Rubric 1, minor (internal; only subdivide's inner levels call it, and they remove nothing).

The unchecked path builds the mesh from `_placed`, `_reshaped` and the added elements, and ignores `_removedVertices` and `_removedFaces`, as its summary says. But the result's `Deleted` is still built from those sets at line 230. A later internal caller would get a result naming tombstones that are live in its mesh. Fix: throw if either set is non-empty when `validate` is false, or apply the removals on that path too.

**Outcome:** fixed

Fix: `0f5f1e27`. It throws when a removal is asked, with a test.

### The `Rewrite` summary sits on `AddFace(Face)`, and the public `Rewrite(int, Face, FaceOrigin)` has none
`src/Carve.Core/MeshEditor.cs:89-101`. Rubric 1 (Nit). When T-254 inserted the `AddFace(Face)` overload, it went between the `Rewrite` summary and the method it documents. `AddFace(Face)` now carries two `<summary>` blocks, the first describing `Rewrite`, and the public `Rewrite(int, Face, FaceOrigin)` has no doc. Fix: move line 89 down to sit directly above line 101.

**Outcome:** fixed

Fix: `bed759ed`.

## Findings: the bevel, T-255 to T-257 (claude-opus-5-5)

### No test pins the width at a corner that is not a right angle
`src/Carve.Core/MeshBevel.cs:101` (`var t = w / sin;`), against `tests/Carve.Core.Tests/BevelTests.cs:84-175, 365-371`. Rubric 2 (tests cover the Scope). The Scope's first geometry bullet is "width ... in each adjacent face's plane, at right angles to the edge". Every position the tests check is on the box or the turned box, where every face angle is 90 degrees and `w / sin a == w`. So measuring along the edge and measuring at right angles give the same points. The only non-right corners are in the mitre tests. `skewed` only expects a refusal, and with `t = w * sin` (or any other wrong factor) its two distances still differ, so it is still refused. The right-triangle prism, with 45-degree corners at vertices 4 and 5, only asserts `Succeeded`. A mutation of line 101 to `w * sin` therefore passes every bevel test, and the T-255 mutation table has no such row. Fix: on the right-triangle prism (`BevelTests.cs:370`), assert the split point on edge [4, 5] at `0.05 / sin 45°` from vertex 4. That gives the rim a distance of 0.05 from edge [3, 4]. Also assert one inner point on a non-right face.

**Outcome:** fixed

Fix: `fd8cf6cc`. The right-triangle prism test asserts the hypotenuse's split points; `w * sin` at `MeshBevel.cs` fails it (shown, reverted).

### Filter ruling (2) is narrower in code than in the record, and the gap is untested
`src/Carve.Core/MeshBevel.cs:86-100`; the record is at `docs/tasks/T-255-*.md:104` and `docs/milestones/M-39-atomic-edits.md:156`. Rubric 1 and rubric 7. The ruling as recorded says "a face whose angle at a bevelled vertex is 180 degrees or more is refused". The code checks `sin` only for a corner with a bevelled side. When neither side of a corner is bevelled (lines 88-92: the third face at a 1-edge end), the corner is never measured. Here is a case: bevel the concave vertical edge at the inner corner of the L prism (`BevelTests.cs:376`, edge [3, 9]). The top face's corner at vertex 9 is 270 degrees, the bevel is accepted, and the top face is re-filled across the chord. The result may be geometrically right, but it is an outcome the person did not rule on: a chamfer on a concave edge (T-255 Notes: such outcomes "go back to the person"). No test covers it. Fix: either reword the ruling and the help text to "a corner with a bevelled side", or refuse it as recorded. In both cases add a test for the concave edge.

**Outcome:** fixed

Fix: `161fee0a`. The check runs for every face corner at a bevelled vertex, as the recorded ruling says; `A_reflex_third_face_on_a_concave_edge_is_refused`.

### The "no rim creases" check can pass without measuring a rim
`scenarios/Carve.Scenario.Cuts/BevelStage.cs:288-300`. Rubric 1. For each rim, a sample is skipped (`continue`) whenever `SeenNarrow` is not sure of the chamfer on one side and the neighbour on the other. Nothing counts the samples that were measured. If no sample on the top-front chamfer's two hard rims is sure (after a camera, frame-size or ray-test change), the person-approved check (limit 0.1) passes having asserted nothing about them, and the run log shows nothing, because `Equal` records only failures. `AcrossEdge` in the same file guards this with `sure > 0` (line 260). Fix: count the measured samples per rim and fail when either hard rim of chamfer 7 has none.

**Outcome:** fixed

Fix: `ec12ab7f`. It counts samples per rim and fails on a rim with none; the approved 0.1 limit is unchanged.

### The `CreaseStep` comment says the opposite of what the check asserts
`scenarios/Carve.Scenario.Cuts/BevelStage.cs:44-48`. Rubric 1 and rubric 7. The comment says the threshold is "the luma (8-bit sRGB, Rec. 709 weights) step between the pixels 5 either side of a rim ... soft rims step less than `CreaseStep`, hard rims more". The approved check (lines 263-300, T-257 As built) does something else: it measures a green-over-albedo light ratio 3 pixels from the rim and asserts that every rim, hard ones included, is under 0.1. A reader of the constant would believe the hard rims are asserted to crease. Fix: rewrite the comment to state the approved rule ("no rim creases", ratio off 1 by less than 0.1, measured 0.059 at most).

**Outcome:** fixed

Fix: `ea034fc7`.

### The description's refusal list omits two refusals that change a call
`src/Carve.Server/BevelTool.cs:22, 28`. Rubric 1 (CLAUDE.md: a description gives "the rules that change a call"). The "Rules that change a call" sentence and the "Bad input (...)" list read as complete, but neither names the two refusals ruled by the filter: a corner of 180 degrees or more, and a mitre whose chamfers reach the unlisted edge at different distances. These two decide whether bevelling two edges of any non-box solid works at all (a slanted prism is refused). An agent learns them only from `help`. Fix: add both to the list, then re-measure against 3,686 characters.

**Outcome:** fixed

Fix: `8dfb449f`. Both refusals named; the description is still under 3,686 (`BevelToolTests` holds it).

### Not every refusal is tested through the tool
`tests/Carve.Server.Tests/BevelToolTests.cs:108-140`. Rubric 2. T-256's Scope asks for "each refusal through the tool". The tests cover not-an-edge, listed twice, bad widths, too large, a 4-edge vertex and an edge on one face. They do not cover an edge on three faces, a hole's loop, a reflex corner, or a mitre at two points. All four pass through the same `Edit` path, so the risk is small, but the Scope bullet is not met as written. Fix: add the four cases (the Core tests' meshes can be passed to `define_mesh`), or record the narrower coverage in T-256's As built.

**Outcome:** fixed

Fix: `08f20748`. A theory in `BevelToolTests` covers an edge on three faces, a hole's loop, a reflex corner, the concave edge and an unequal mitre, each with the mesh unchanged.

### README's bevel line misdescribes the call and the sample
`README.md:15-17`. Rubric 1. The line says "the top and one vertical edge of a block". The call bevels three of the four top edges and one vertical edge. It also says the call alone gives `samples/bevelled-block.carve`, but the sample also has six face colours, a hard top-front edge and smooth shading (`BevelSampleTests.cs:36-37`); the bare call on the bare block does not give it. Separately, CLAUDE.md's working rule keeps `README.md` "only for install, build or what the servers are". The T-256 spec asked for this paragraph, so that is a conflict between the spec and the rule, for the person. Fix: "three top edges and the front-right vertical edge of the block", and "on the coloured block with its top-front edge hard, gives ...". Or move the paragraph to `guide/cutting.md`, which already has it.

**Outcome:** fixed

Fix: `667c7350`, the line now describes the call and the sample. The paragraph stays in `README.md`: every tool since M-42 has one there and `BevelToolTests` pins it, against `CLAUDE.md`'s rule for what README covers. Which should change is put to the person at M-39's finish.

### The records say `CopyEdge` is still there; the diff removed it
`docs/milestones/M-39-atomic-edits.md:160, 174`, `docs/tasks/T-255-*.md:90` (and T-254's "left in place"), against `src/Carve.Core/EditProvenance.cs:126-137`. Rubric 7. The diff replaces `EditProvenance.CopyEdge` and `EdgeCopies` with `EdgeFrom` and `EdgeOrigins`, and no `CopyEdge` is left in `src/`. The Retrospective lists it under "Departures" and "Known and left" as a refactor-pass item, and T-255's As built says mirror's `CopyEdge` is "untouched". There is a related behaviour change that the records do not mention either. A copied edge used to take its value on every edge layer (`EdgeCopies`, unconditionally). Now it takes a value only on a layer that has a `create:` rule (`AttributeLayer.cs:153-156`). Today that is Hard and Seams, the only two, so the goldens hold, but a future edge layer without `create:` would lose mirror's copy. Fix: drop the two Retrospective lines, correct the As built lines, and note the `create:` requirement on `EdgeLayer`.

**Outcome:** fixed

Fix: `60d00412` (the `create:` rule noted on `EdgeLayer.Create`) and `92d98478` (the retrospective, T-254's and T-255's As built).

## Findings: the whole diff (claude-opus-5-5)

### D-8's new Invariant claims more than the code does or the guard enforces
`docs/design/D-8-scripts-the-call-journal-and-atomic-edits.md:235-237` and `:288`. Rubric 5 (design decisions; design-firmness.md, Invariant). T-258 raised *Every edit is a sequence of atomic operations* to **Invariant**. Its text says each atom "keeps the mesh valid and carries every attribute layer". An Invariant allows no exception, and the diff has these departures:
- **Layers are changed after `Commit`, outside the carry.** `Decimation.cs:261` (`WithUvs`), `HeightFlips.cs:117` (`WithUvs`), `PlaneCut.cs:150` (`WithShade`, the cap marks), `MeshEdits.cs:182` and `:529` (`WithTargets`). T-254's `### As built` (line 48) says these "build no mesh", which is true, but they do set layers that the atoms did not carry.
- **Validation happens at `Commit`, not per atom.** `MeshEditor.cs:12-16` says so, and the internal `Commit(..., validate: false)` at `MeshEditor.cs:210-222` joins subdivide's inner levels without checking them.
- **The guard does not see this.** `AtomsOnlyGuardTests.cs:28-32` checks only `.Edit(`, `new EditProvenance`, `EditResult.From(` and `PolygonMesh.Create(`, so none of the `With*` patches above is caught. `EditResult.From` no longer exists.

As written, a reader takes this as a promise the code does not keep. Fix, either way:
- narrow the decision to what is enforced: a mesh is built only through `MeshEditor.Commit`, and validated at an edit's last `Commit`;
- or make it a Rule, and list these five sites under `Exceptions:`.

**Outcome:** fixed

Fix: `366c22b3`. The claim is narrowed to what the guard and goldens enforce, with what it does not cover named; Leaning and Invariant kept, as design-firmness.md needs no change for a claim with no exception.

### CLAUDE.md's Cuts scenario row not updated for the bevel stage
`CLAUDE.md:95`. Rubric 7 (tracker hygiene; the layout table). The row names every stage file of `scenarios/Carve.Scenario.Cuts` ("a later cut adds its file and one line there"). It does not name:
- `BevelStage.cs` (T-257);
- the linked `samples/bevelled-block.carve` (`Carve.Scenario.Cuts.csproj:26-29`);
- the new `CARVE_CUTS_BREAK` switch (`CutsChecks.cs:18-19`).

The `samples/` row (`CLAUDE.md:162`) has related gaps:
- it says the bevelled block is kept equal by `BevelToolTests` and `BevelSampleTests`, but not that `BevelStage` compares the block it saves with the sample;
- it does not name `CARVE_WRITE_BEVEL=1` (`BevelSampleTests.cs:42`), the rewrite switch, which the row does name for its siblings (`CARVE_WRITE_SHAPE_SAMPLES=1`).

Fix: add these to the two rows.

**Outcome:** fixed

Fix: `fa515059`.

### "180 edit cases" is 179
`docs/tasks/T-252-edit-goldens-today-s-output-of-every-edit-pinned.md:44`, `docs/design/D-8-scripts-the-call-journal-and-atomic-edits.md:288`, `docs/milestones/M-39-atomic-edits.md:127`. Rubric 7 (As built matches the diff). `EditGoldens/` holds 179 `*.result.txt` and 155 `*.carve` files. 24 of the cases are `refuse_*`, which write no `.carve`.
- `EditGoldenTests` writes exactly one `.result.txt` per case, so there are 179 cases.
- T-252's own total of 334 goldens is 179 + 155. 180 cases would give 336.

The number is copied into D-8's *Enforced by*. Fix: 179 in all three places.

**Outcome:** fixed

Fix: `88ef0415`. T-252 says 179; D-8 and the retrospective say 185 (179 plus the 6 from `7b96d432`).

### Retrospective and T-254's As built describe code the refactor pass changed
`docs/milestones/M-39-atomic-edits.md:159-161` and `:174`, and `docs/tasks/T-254-the-cuts-tessellate-merge-bridge-delete-and-mirror-on-the-atoms.md:48`. Rubric 7. These lines no longer match the code:
- **`EditProvenance.CopyEdge`**: the retrospective says it "is still there", and lists it under *Known and left*. Commit `6cf41c86` removed it.
- **`PolygonMesh.Edit`**: the retrospective and T-254 both say it stays public. Commit `f0a4c8ca` made it `internal` (`PolygonMesh.cs:388`).
- **`EditResult.Made`'s callers**: line 159 says "Three edits still use it". It is called from five files besides `MeshEditor`:
  - `Align.cs:47`;
  - `Displace.cs:224`;
  - `HeightFlips.cs:109`;
  - `MeshEdits.cs:182` and `:532`;
  - `PlaneCut.cs:105` and `:154`.

  T-254's own *Not checked* (line 66) also leaves out `HeightFlips` and `PlaneCut`.

Fix: a dated line in the retrospective for what the refactor pass did, and the corrected count of callers.

**Outcome:** fixed

Fix: `16489c8d`.

### StandardLayers' doc comments still describe the rules from before T-255
`src/Carve.Core/LayerRegistry.cs:251`, `:257`, `:263` and `:277`. Rubric 1 (an interface widened by one member, its contract text left behind). T-255 changed the rules for every edit:
- Colour and Material now use `AgreeAcrossFaces`;
- Groups now uses `SharedGroups`;
- Hard and Seams gained `create: AgreeAcrossEdges`.

The comments still say "a new face copies its source face's" and "a new face joins its source face's". For Hard they say "a new edge is soft", which is now wrong for an edge recorded with `EdgeFrom`. Fix: name `FaceOrigin.ValuesFrom` and the create rule in each comment.

**Outcome:** fixed

Fix: `028f4cd3`.

## Summary

The diff was split three ways, by area: the atom kernel with the edits moved onto it (T-251 to T-254), the bevel from Core to frames (T-255 to T-257), and one pass over the whole diff for what falls between them, the tracker and T-258's design docs. All three ran on Opus 5.5, at least as strong as the strongest implementer. 19 findings: 6 on the kernel, 8 on the bevel, 5 on the whole diff.
