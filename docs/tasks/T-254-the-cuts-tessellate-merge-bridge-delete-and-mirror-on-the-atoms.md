---
description: >-
  Plane cut, loop cut, knife, tessellate, merge, bridge, delete and mirror are sequences of atomic edits, every edit golden unchanged, and no edit builds a mesh any other way
---
# T-254 — The cuts, tessellate, merge, bridge, delete and mirror on the atoms

**Status:** Done

**Pri:** P1

**Milestone:** M-39

**Batch:** — (standalone)

**Depends on:** T-253

**Verify:** core-unit, server-unit, scenario-cuts, scenario-gatehouse, scenario-uvs, scenario-parts, scenario-replay, scenario-shapes

## Goal

Every remaining mesh edit is written on `MeshEditor`, so no edit in `Carve.Core` builds a mesh or a provenance any other way. Every edit golden and every existing frame and file stays byte for byte as it was.

## Scope

- **Core**: `FaceSplit` (and through it `PlaneCut`, `LoopCut` and `Knife`), `PlaneCut`'s caps, `Tessellation`, `FaceMerge`, `Bridge`, `MeshDelete` and `MeshMirror` (T-211) are each written as a sequence of `MeshEditor` atoms. Their refusals, warnings and error text are unchanged.
- **Close the old path**: `EditResult.From` and `EditResult.Made` are removed or made private to `MeshEditor`, and a test fails if any file in `src/Carve.Core` other than `MeshEditor.cs`, `PolygonMesh.cs` and the file reader calls `PolygonMesh.Edit` or constructs an `EditProvenance`. `define_mesh` and the generators build whole meshes and are not edits; name them in the test's allowed list. If keeping `PolygonMesh.Edit` public is needed by something outside the Core, say what.
- **Measure** each edit as T-253 does (lines that are atoms against geometric decision and refusal text, before and after) into a table in `### As built`, counted the same way.
- **Tests**: every edit golden passes, unchanged. The guard test above is shown failing with a planted call.

## Notes

- **Bound by:** as T-253's Notes. The goldens are not rewritten, float order is kept, and an atom that does not fit is a stop.
- Files owned: `FaceSplit.cs`, `PlaneCut.cs`, `LoopCut.cs`, `Knife.cs`, `Tessellation.cs`, `FaceMerge.cs`, `Bridge.cs`, `MeshDelete.cs`, `MeshMirror.cs`, `EditResult.cs`, and `MeshEditor.cs` to add what an atom lacks. T-255's bevel runs beside this one and owns `MeshBevel.cs`. If either widens `MeshEditor`, a conflict that only adds is settled by keeping both sides.
- Add `scenario-shapes` to **Verify:** at dispatch: it is M-10's T-213 suite and does not exist yet, so lint refuses it now. After the last rebase, re-run `verify` and cite that run.
- No README change: nothing an agent can reach changes.
- Run `finish` from inside the worktree.

### As built

Run on Sonnet 5.5 (`claude-sonnet-5-5`), one agent.

`FaceSplit.Split` (so `PlaneCut`, `LoopCut`, `Knife`), `PlaneCut`'s caps, `Tessellation`, `FaceMerge`, `Bridge`, `MeshDelete` and `MeshMirror` change meshes only through `MeshEditor`. So do two edits the spec did not name but the guard would have caught: `Decimation.Decimate` and `HeightFlips.Flip` (displace's flip step). `Align` and the other callers of `EditResult.Made` build no mesh. Refusals, warnings and error text are unchanged; every edit golden and the whole `core-unit` run pass untouched, and `cairn task T-254 verify` is `VERIFY PASS` with `scenario-shapes` added.

**How.** The planning code (positions, tolerances, which pieces) is as it was, and its predicted ids are kept. Only the final commit changed. FaceSplit and tessellate: `Split(lo, hi, chain)` per edge in the old chain order (the chain goes into every face on the edge), `Blend` per interior point, `Rewrite` of the kept piece, `AddFace` per other piece, `Commit(split:)`. Merge: `Rewrite` (origin `Agree`, `Joined`), `RemoveFace`, `RemoveVertex`. Delete: `RemoveFace`, `RemoveVertex`. Bridge: `AddFace` per quad. Mirror: `Blend` per reflected vertex, `AddFace` per copy, and `EdgeFrom(map[a], map[b], [(a, b)])` for each copied edge: T-255's atom serves mirror's edge copy (a single source's `AgreeAcrossEdges` value is that source's, as `CopyEdge` gave), so no new atom was needed. `EditProvenance.CopyEdge` was then unused; the refactor pass (`6cf41c86`) removed it and `EdgeCopies`. One change in behaviour: `CopyEdge` gave a copied edge a value on every edge layer, `EdgeFrom` only on a layer with a `create:` rule. Hard and Seams, the only edge layers, both have one, so the goldens hold; a new edge layer needs one for mirror to copy it.

**Widenings of `MeshEditor`**: `AddFace(Face)` and `Rewrite(int, Face)`, with no origin said (a plane cut's caps start at the defaults; decimate's collapsed triangles keep what the layers keep for an id that is no one's copy). Nothing else was missing.

**Old path closed.** `EditResult.From` is removed. `EditResult.Made` stays `internal`: it only wraps a finished result (a no-op returning the same mesh, or an edit re-wrapped with its targets mapped or its split list), builds no mesh and no provenance. `PolygonMesh.Edit` stayed public: tests (`AttributeLayerTests`) call it; nothing outside Core's tests does. The refactor pass (`f0a4c8ca`) then made it `internal`. `AtomsOnlyGuardTests` fails on any file in `src/Carve.Core` other than `MeshEditor.cs`, `PolygonMesh.cs` and `EditProvenance.cs` that calls `.Edit(`, constructs an `EditProvenance` or calls `EditResult.From(`, and on `PolygonMesh.Create(` outside `CarveFile.cs` (the file reader and `define_mesh`'s geometry) and the generators `Primitives.cs`, `Prism.cs`, `Sweep.cs`, `Wall.cs` (named in the test). Its theory plants each of the four calls into `Bridge.cs`'s text and expects the guard to name `Bridge.cs`.

**Line counts** (non-blank, non-comment lines of the method; "atom" lines are those that built provenance, called `Edit`/`From` (before) or call `MeshEditor`/an atom/`Commit` (after); counted by a throwaway script over `git show HEAD~2` (before T-254) against the tree, token match per line):

| edit | lines before | lines after | atom lines before | atom lines after |
|---|---|---|---|---|
| `FaceSplit.Split` (plane cut, loop cut, knife through it) | 129 | 131 | 8 | 6 |
| `PlaneCut.Cut` (with caps) | 68 | 71 | 2 | 5 |
| `Tessellation.Tessellate` (the pass body) | 137 | 134 | 8 | 6 |
| `FaceMerge.Merge` | 124 | 126 | 3 | 5 |
| `Bridge.Join` | 42 | 43 | 4 | 3 |
| `MeshDelete.Delete` | 14 | 16 | 2 | 4 |
| `MeshMirror.Mirror` | 63 | 56 | 7 | 5 |
| `Decimation.Decimate` | 209 | 210 | 2 | 5 |
| `HeightFlips.Flip` | 79 | 77 | 4 | 3 |

Atoms are 3 to 6 lines of 16 to 210: size is flat; the rest is geometric decision (planning, tolerance, triangulation) and refusal text. The one cost is that FaceSplit and tessellate predict their vertex ids in planning and then replay them through `Split`/`Blend` (they need the new vertices' positions before the faces exist, to decide the pieces). No atom refusal fired while moving them. No engine need arose.

**Not checked:** no capture review (no frames change: the byte-comparing suites pass); speed of tessellate/plane cut against today's (not measured); `RefineTimingTests` (B-23) failed once at 71 s in a full parallel run and passed alone at 52 s. `EditResult.Made` still has seven callers in five files: `Align`, `Displace`'s split step, `HeightFlips`, `MeshEdits` (twice) and `PlaneCut` (twice) (see above).
