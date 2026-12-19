---
description: >-
  Move, rotate, scale, extrude, displace and subdivide are sequences of atomic edits, every edit golden unchanged
---
# T-253 — Move, rotate, scale, extrude, displace and subdivide on the atoms

**Status:** In Progress

**Pri:** P1

**Milestone:** M-39

**Batch:** — (standalone)

**Depends on:** T-251, T-252

**Verify:** core-unit, graphs-unit, model-script-unit, parts-functions-unit, server-unit, scenario-crate, scenario-shed, scenario-soft, scenario-morph, scenario-parts, scenario-cuts, scenario-uvs, scenario-weathered, scenario-replay, scenario-shapes, scenario-character, scenario-export, scenario-materials, scenario-planks

## Goal

The edits in `MeshEdits.cs`, `Subdivision.cs` and `Displace.cs` make their changes only through `MeshEditor` (T-251), and every edit golden (T-252) and every existing frame and file stays byte for byte as it was.

## Scope

- **Core**: `MeshEdits.Move`, `Rotate`, `Scale` (M-10's T-210), `Extrude`, `Subdivide` (with `Subdivision`'s levels) and `Displacement` (`Displace.cs`) are each written as a sequence of `MeshEditor` atoms, with no direct `PolygonMesh.Edit`, `PolygonMesh.Create` or `new EditProvenance` left in these files. Their refusals and error text are unchanged.
- **Measure** each edit before and after for `D-8`'s answer (T-258): lines in total, and lines that are atoms against lines that are geometric decision or refusal text. Record how you counted. Also measure the time of `Subdivide` on `samples/arms-cage.carve` at 2 levels, before and after (Release, median of 5). Put both in a table in `### As built`.
- **Tests**: every edit golden passes, unchanged. No new test is needed unless a case the goldens miss turns up; if one does, add a golden **on the old code first**, in its own commit before the move.

## Notes

- **Bound by:** the goldens are not rewritten (T-252's Notes). Float evaluation order is kept: an edit that must sum in a different order to fit the atoms changes bits (M-17's `Math.Pow`), and that goes back to the person.
- Files owned: `MeshEdits.cs`, `Subdivision.cs`, `Displace.cs`, and `MeshEditor.cs` only to add what an atom lacks. Do not touch the cut, merge, bridge, delete, tessellate or mirror files: T-254 moves those after this one.
- If an atom from T-251 does not fit (an id order or a loop start it cannot give), stop and ask before widening the atom. Any widening goes in `### As built` for T-254 and T-255.
- If subdivide on the atoms is more than 1.5 times slower than today on the cage, say so with the numbers and stop. D-8 sends a whole-array tier to a measurement, and the person decides.
- Add `scenario-shapes` to **Verify:** at dispatch: it is M-10's T-213 suite and does not exist yet, so lint refuses it now. After the last rebase, re-run `verify` and cite that run (M-21: a pass from before a rebase is not evidence).
- No README change: nothing an agent can reach changes.
- Run `finish` from inside the worktree.
