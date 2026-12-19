---
description: >-
  Every mesh edit's output on a corpus of fixtures is pinned as Carve file bytes and its EditResult, a unit-tier guard that the move onto the atoms keeps byte for byte
---
# T-252 — Edit goldens: today's output of every edit pinned

**Status:** In Progress

**Pri:** P1

**Milestone:** M-39

**Batch:** — (standalone)

**Depends on:** T-210, T-211

**Verify:** core-unit

## Goal

A guard, committed before any edit moves, that fails if any mesh edit's output changes by one bit. It covers the mesh with every layer, and the ids and errors the edit reports.

## Scope

- **Corpus, `tests/Carve.Core.Tests/EditGoldens/`**: an `EditGoldenCases.cs` table of cases. A case is a fixture mesh, one edit call in `Carve.Core` with its arguments, and a name. The edits: move (vertices, edges, faces), rotate, scale, extrude (straight, inset, holed), displace, subdivide (1 to 3 levels), plane cut (with and without caps), loop cut, knife, tessellate, merge faces, bridge, delete and mirror. Each succeeds on at least two fixtures, and each refusal path that `EditResult.Refused` reports is pinned once.
- **Fixtures**, built in code or read from `samples/`: a quad and a box; a concave L face; a holed plate; a mesh with tombstones (after a delete); one carrying every layer (colours, materials, groups, weights, hard edges, seams, UVs including a `-0` UV at an edge midpoint as RV-62's, and morph targets); and the same mesh turned 37 degrees about a tilted axis. Add `samples/gatehouse.carve` and `samples/arm.carve` for scale.
- **What is pinned**, per case: the edited mesh written by `CarveFile.Write` in a one-mesh model, and the `EditResult` (moved, new vertices, new faces, deleted, extruded, split, errors) as canonical text. Both go in `EditGoldens/<case>.carve` and `<case>.result.txt`, committed. They are written by a test run with `CARVE_WRITE_EDIT_GOLDENS=1` from today's code. Otherwise the test compares byte for byte and names the first differing byte or line.
- **Shown failing**: apply a mutation, run the test, revert, and put the results in a table in `### As built`. Mutations: a float sum reordered in extrude's ring, the `-0` midpoint summed from 0, a wall's corner order rotated, the lerp rule's divisor dropped, and a refusal's text changed.
- **Search for every byte-comparing check** that draws through the edits (sample pins, `get_mesh` digests, tools/list, `.glb` pins, scenario byte compares). List them by suite in `### As built`, because T-253 and T-254 must keep all of them, not only this one.

## Notes

- **Bound by:** the byte guard is Core goldens plus every scenario suite in T-253's and T-254's verify, with no separate hand hash run of every scenario (decided by the person at planning, 2026-11-28).
- The goldens are written from `main` as it stands, **before** T-253 lands. If T-253 or T-254 has landed when this one starts, stop and ask.
- Rewriting a golden is loosening a check: it is never done by T-253 or T-254. A golden that must change goes back to the person.
- Keep it `unit`: the whole corpus in about a second per test, at most. If `arm.carve` subdivided at 3 levels is slower than that, drop the level and say so.
- Not design-heavy: a careful table. No README change, because nothing an agent can reach changes.
- Run `finish` from inside the worktree.

### As built

Run on Sonnet 5.5.

- `tests/Carve.Core.Tests/EditGoldens/`: `EditGoldenCases.cs` (the corpus: fixtures x operations, 180 cases by name `operation__fixture`), `EditGoldenTests.cs` (one theory over every case, plus a check that each edit succeeds on two or more fixtures and that no golden file is stray), and 334 committed goldens (`<case>.carve` = the edited mesh by `CarveFile.Write` in a one-mesh model with the fixture's skeleton and materials, `<case>.result.txt` = the `EditResult` as text: moved, new vertices and faces, deleted, extruded, split, errors, plus an edit's own extras: plane-cut warnings and cut edges, loop-cut ring, knife edges, merge warnings). Written with `CARVE_WRITE_EDIT_GOLDENS=1` from the Core as it stood on `milestone/M-39` at `f10a6820` (no T-253, T-254 or T-251 landed). Otherwise compared byte for byte; a miss names the first differing byte and line. `.gitattributes` marks the folder `-text` so a checkout never changes a golden's line endings. The whole theory runs in about a second.
- Fixtures: quad, box, concave L face, holed plate, tombstoned box (a vertex deleted), `full` (box with colours, material, groups, weights, smooth shading with hard edges, seams, UVs with `-0` on two joined corners so the edge midpoint is the RV-62 case, and a morph target), `turned` (the same turned 37 degrees about (1,2,3)), `styled` (full without weights and targets, for mirror), grids 3x2 and 2x2, two bridge plate pairs (4 and 6 sided), `Dais()` (holed faces), `samples/gatehouse.carve` and `samples/arm.carve` (mesh 0 of each, with the model's skeleton and materials). Arm subdivided to 2 levels is within the second; level 3 is only on quad, box and full.
- Operations: move (vertices, edges, faces, symmetric), rotate, scale (with and without target transform), extrude (straight, inset, recess two faces, holed), displace (noise on all, pinned face region, a face with an axis), subdivide 1 to 3, plane cut (both sides with caps, one side open), loop cut (one and two cuts), knife, tessellate (all, one face), merge faces, bridge, delete (vertex, face), mirror (all, one face). Each succeeds on two or more fixtures.
- Refusals pinned once each (`refuse_*`): move zero, move unknown vertex, rotate zero axis, scale zero, scale that breaks a hole, extrude none, extrude a tombstone, extrude inset on a holed face, displace unknown vertex, subdivide 0 levels, subdivide a holed face, plane cut zero normal, plane cut that misses, loop cut on a non-edge, loop cut `at` out of range, knife with one point, tessellate max_edge 0, merge one face, merge faces apart, bridge a loop with itself, delete nothing, delete every face, mirror bad axis, mirror a mesh with weights and targets.
- Findings while writing the corpus (today's behaviour, pinned, not changed): a holed face refuses subdivide and an inset extrude; `displace` with faces and `pin_border` treats the selection's own border as the border; mirror refuses a face lying in the plane and a mesh with weights or targets.

**Shown failing** (mutation, `EditGoldenTests` run, then reverted with `git checkout`; no mutation left in `src/`):

| Mutation | Failed | First golden missed |
|---|---|---|
| Extrude's ring corner `o + (offset + normal*distance)` summed as `(o + offset) + normal*distance` in float | yes | `extrude_recess_two__turned.carve`, byte 530 (also `extrude_inset__turned`, `extrude_straight__turned`) |
| The same reorder summed in double and rounded once | no: passes on every fixture (the double sum rounds to the same float), so it is not a mutation this guard sees | |
| The `-0` midpoint summed from 0 (`SumsFromFirst` off in `LayerRules.Lerp`) | 5 cases | `subdivide_2__turned.carve`, byte 16827 (and `subdivide_2__full`) |
| A wall's corner order rotated in extrude | 20 cases | `extrude_recess_two__turned.carve`, byte 1044 |
| The lerp rule's divisor dropped (`d = 1`) | 5 cases | `subdivide_2__turned.carve`, byte 16831 |
| A refusal's text changed (`the move is zero: nothing would change`) | 1 case | `refuse_move_zero__box.result.txt`, line 7 |

The float reorder shows only on the turned fixtures: on axis-aligned ones the sums are exact. A reorder that the double rounding hides is by construction not a bit change of the output.

**Byte-comparing checks that draw through the edits** (T-253 and T-254 must keep all of them; listed by grep and by reading each file's header, not each run for this task):

- `Carve.Core.Tests`: `CombinedIdentityGuardTests` (digests of each model's combined mesh); `GeneratedFileTests` (sample files regenerated and their `MeshHash` compared; samples in `samples/` read back); `SampleMeshTests`, `WrenchSampleTests`, `WrenchBevelSeamTests`, `BakeLayoutTests`, `BevelNormalTests`, `OcclusionTests` (sample meshes read from `samples/`); `Scripts/ScriptInterpreterTests`, `ScriptLanguageTests`, `ScriptPartTests` (M-34's scripts by digest, `MeshHash`); `GraphSlotFileTests`, `MaterialFileTests`, `PartsKeepUvOffsetTests` (file bytes).
- `Carve.Server.Tests`: `ExportHashTests` (SHA-256 of the gardener and gatehouse exports); `MorphExportTests` (a model without targets exports the bytes it did, by SHA-256); `GetMeshPartsTests` (`get_mesh` digests); `GlbPartsTests`, `UvExportTests`, `PbrEqualityTests`, `GraphExportTests`, `ClipsExportTests`, `CheckerTextureTests` (`.glb` and texture bytes); `RerunToolTests`, `RunScriptRerunPartTests`, `RunScriptLanguageTests`, `NamedMeshDefinitionTests` (script run `MeshHash` and run-file SHA-256); `DisplaceToolTests` (tool schema hash, and `tools/list` through `CarveProcess`); `DebugExtensionTests`, `PartToolsListTests`, `QuickReferenceTests`, `VerbosityToolTests` (tool lists and text); `JournalToolTests`.
- Scenario suites with pinned `.glb` or file hashes: `Carve.CharacterLoad.Tests` (gardener `.glb` and clips SHA-256), `Carve.ExportViewer.Tests`, `Carve.MaterialsLoad.Tests`, `Carve.PlanksLoad.Tests`, `Carve.WeatheredLoad.Tests`, `Carve.ModelScriptAcceptance.Tests` and `Carve.PartsFunctionsAcceptance.Tests` (`MeshHash` of scene meshes), `Carve.Graphs.Tests` (`GraphSlotBakeTests`, `MeshNodesTests`: sample meshes).
