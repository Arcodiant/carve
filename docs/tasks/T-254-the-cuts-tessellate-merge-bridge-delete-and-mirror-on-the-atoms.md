---
description: >-
  Plane cut, loop cut, knife, tessellate, merge, bridge, delete and mirror are sequences of atomic edits, every edit golden unchanged, and no edit builds a mesh any other way
---
# T-254 — The cuts, tessellate, merge, bridge, delete and mirror on the atoms

**Status:** In Progress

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
