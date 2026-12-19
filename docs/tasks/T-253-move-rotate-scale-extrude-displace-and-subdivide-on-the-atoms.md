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

### As built

Run on Sonnet 5.5 (`claude-sonnet-5-5`), over two sessions.

`MeshEdits.Move`, `Rotate`, `Scale` (through `Reposition`: `Place` per vertex, `Commit`), `Extrude` (`Offset` per ring vertex, `AddFace` per wall, `Rewrite` for the cap, `Commit(extruded, remap: ToSourceFace)`), `Displacement.Displace` (`Place`, `Commit`) and `Subdivide` (with `Subdivision.Once`) change meshes only through `MeshEditor`. No direct `PolygonMesh.Edit`, `Create` or `new EditProvenance` is left in them. Refusals and their text are unchanged. Every edit golden and the whole `core-unit` run pass unchanged; no golden was touched. Verify gained `scenario-shapes` and the byte-comparing suites T-252 lists that were missing.

**Subdivide.** Per level: `Place(v, vertex point, remade: its stencil)` for each live vertex, `Blend` per face point, `SplitVertices(lo, hi, [edge point])` per edge in the edge table's order, then `Rewrite` child 0 and `AddFace` children 1..n-1 per face; one `Commit` per level. The face points of deleted faces go in a last `RemoveVertex` commit.

**Widenings of `MeshEditor`** (for T-254 and T-255):
- `Split` finds a split edge's faces through an edge-to-live-faces index (a dictionary built at the first `Split` and kept up to date by `AddFace`, `Rewrite`, `RemoveFace`); without it a scan of every face per split made subdivide about 12x slower.
- `internal SplitVertices(a, b, chain)`: the chain's vertices and the split's provenance without putting the chain into any face, for an edit that rewrites every face on the edge itself.
- `internal Commit(..., validate: false)`: joins the mesh with `PolygonMesh.Assemble`, unchecked, with the layers carried; used only for subdivide's levels before the last, as the old code validated only the final level (and removals are not taken on that path).

**The person's ruling (2026-12-18, via review, not the filter).** Subdivide on the atoms first measured about 1.75x today's time, past the spec's 1.5x line. The person chose one optimisation pass, then to accept what it reaches. The pass removed the per-level validation (`validate: false` on all but the last level) and the split-then-rewrite of the same faces (`SplitVertices`). No second pass was spent.

**Subdivide timing** (`samples/arms-cage.carve`, 2 levels, Release, median of 21 calls in one process, three processes each, today's code and the atoms built and run in turn on the same machine):

| | median ms (3 processes) | ratio |
|---|---|---|
| today's `Subdivide` (`ccee913b`) | 192, 163, 172 | 1 |
| on the atoms, first version | 272, 283, 288 | about 1.75 |
| on the atoms, after the one pass | 220, 253, 226 | about 1.3 (median of medians 226 against 172) |

It is under the 1.5x line on this measure; the run-to-run spread is about 15 percent, so read it as 1.3 to 1.5. The layer carry (about 75 ms of it) is shared with today's code and is the largest part of both.

**Line counts** (non-blank, non-comment lines of each method's text; "atom" lines are those that call an atom or `Commit` (before the move: the lines that called `PolygonMesh.Edit`/`Create`, built `EditProvenance` or recorded in it); the rest are geometric decision and refusal text. Counted by a throwaway script over `git show 92cc880b` against the tree, not kept):

| edit | lines before | lines after | atom lines before | atom lines after |
|---|---|---|---|---|
| `Move` / `Rotate` / `Scale` (the three wrappers) | 6 / 19 / 22 | 6 / 19 / 22 | 0 | 0 |
| `Reposition` (what they share) | 69 | 71 | 1 | 2 |
| `Extrude` | 79 | 66 | 5 | 4 |
| `Displace` | 74 | 75 | 1 | 2 |
| `Subdivide` + `Subdivision.Once` | 24 + 125 = 149 | 32 + 105 = 137 | 4 | 8 |

So in these edits atoms are a small share of the lines (2 to 8 of 66 to 137): the rest is the geometric decision, the refusal text and, for subdivide, the stencils. Extrude and subdivide got shorter because the provenance and the id arithmetic moved into the atoms; the others are unchanged in size. No atom was missing beyond the three widenings above. No engine need arose.

**Not checked:** timing under Debug or on another machine; no capture review (no frame changes, by the byte-comparing suites).
