---
description: >-
  A rerun rebuilds only the parts whose function or arguments changed, and keeps the rest as they were
---
# T-291 — Rerun by part

**Status:** Done

**Pri:** P1

**Milestone:** M-36

**Batch:** — (standalone)

**Depends on:** T-290

**Verify:** server-unit

## Goal

Rerunning a script after one function changes rebuilds only the placements whose call key changed. The rest keep
their meshes, unbuilt, with the same bytes as a full rebuild would give.

## Scope

- **On a rerun** of a path the record holds, each placement's call key is compared with the record's placement of the
  same name (T-289):
  - **Equal**, and the owner mesh's content hash still the record's: the body is not run, and the existing mesh and
    part are kept. The placement's transform, `uv_offset`, `keep` and parent are still applied as written.
  - **Equal, but the owner mesh was edited by hand**: rebuilt, with M-35's warning naming the mesh whose edits were
    lost (D-8, *A hand edit to a generated part*).
  - **Changed or new**: built as T-290 builds.
  - **Gone**: removed by M-35's rerun rules, including the refusal when another part is an instance or child of it.
- **The answer.** `run_script`'s result adds `rebuilt` and `kept` (placement names, folded past a few).
- **Tests** (`server-unit`):
  - a 20-placement script rerun unchanged rebuilds nothing;
  - with one `fn` that one part reaches edited, it rebuilds exactly that part's placements;
  - with one argument changed, that placement alone (no longer an instance; a new owner if it was the owner);
  - a hand-edited owner is rebuilt and warned;
  - a rerun after `save` and `open` keeps as before;
  - every case's model is byte-equal to a run from `clear`.
- **Texts.** The `help scripts` topic and [guide/scripts.md](../../guide/scripts.md) get the rerun rule.

## Notes

- Ruled by the person (2026-12-02): the key is kept in the file's record, so a rerun after reopening still skips.
- **The invariant**: a rerun's model is byte-equal to the same script run from `clear`, and skipping is only speed.
  Any case where they would differ goes back to the person, not landed.
- When an owner's key changes but its instances' keys do not, ownership moves to the first remaining placement of the
  old key. Make sure the result is still byte-equal to a run from `clear`.
- Measure the 20-placement rerun with one part changed against a full run, and record both times in `### As built`.

### As built

Model: Claude Opus 5.5 (claude-opus-5-5), one agent.

- **Keeping a key** (`src/Carve.Server/ScriptPlacements.cs`). When a script's run begins, `Remember` reads its record before
  anything changes: each top-level placement's call key by name, and for each owner placement whose mesh still has the
  record's hash (or an empty with no mesh) its key's geometry. A top-level `place` whose key equals the record's placement
  of the same name, and is held there, takes that geometry as built and its body does not run; a body's child takes any
  key held. Everything then goes through T-290's `Commit` unchanged, so the placement's transform, `uv_offset`, `keep`
  and parent are written fresh, and ownership moves by itself: an owner whose key changed leaves the old key to the next
  placement of it, which owns a mesh of its own name with the old geometry. A hand-edited owner is not held, so it is
  rebuilt and T-247's lost-edits warning names it. Gone placements are removed by M-35's and T-290's rules as before.
- **Byte-equal to a run from clear.** T-290's commit removes and re-adds a same-named part, so the order could differ.
  The run now notes the order in which names would enter a model from clear (each statement's new or changed meshes and
  parts, each placement as committed), and `Finish` applies `Model.Reordered` (new, `src/Carve.Core/Model.cs`): those
  names are put in that order among the slots they hold; anything else stays where it was.
- **Nested parts: Waystone's filter's answer (2026-12-07), not yet the person's.** Asked: a body's children are placed by
  calls in the body, so skipping it would rebuild them from the model's parts, and a hand edit to a child part (its
  transform, levels, keep) could not be seen and would survive, unlike a run from clear (the byte-equal rule, Notes).
  Options: (A) run again the body of a key whose body placed children, its unchanged child keys still kept; (B) take
  the children from the model; (C) hash parts in the record, a file-format change. The filter chose A. So the Scope's
  "the body is not run" holds only for keys whose body placed no children. The parent placements are listed under
  `rebuilt`, the children under `kept`. If nested bodies' cost comes to matter, C is its own off-milestone task.
- **The answer.** `rebuilt` and `kept` on every rerun (a script whose record held placements), each placement name
  once; past three, `"N placements, e.g. 'a', 'b', 'c'"` unless at `full` (as the lost-edits warning folds).
  `parts` is given whenever the run placed any, and `parts.built` counts only keys built (kept keys excluded).
  `replaced` still lists a kept owner's mesh, as the earlier mesh the rerun has again.
- **Timing** (unit harness, warm): the 20-placement fence (posts subdivided 3 times) plus the two nested windows, a full
  run from clear 39 to 43 ms, a rerun with the rail function changed (12 placements rebuilt: 10 rails, 2 windows) 32 to
  39 ms. At this size a run is mostly per-statement overhead, not bodies, so keeping saves little here.
- **Tests.** `tests/Carve.Server.Tests/RunScriptRerunPartTests.cs` (8): unchanged rerun builds nothing (and the folded
  form); an edited `fn` rebuilds exactly its part's placements; a changed argument rebuilds that placement alone, for an
  owner (ownership moves) and for an instance (it owns a mesh); a hand-edited owner is rebuilt and warned; rerun after
  `save`, `clear`, `open` keeps all; a nested window reruns its body, keeps its glass, and undoes a hand edit to the
  glass part; a placement before a plain mesh keeps the from-clear order; the timing. Each compares the saved bytes
  with the same script run from `clear`.
- **Material order** is restored since RV-157 P6 (`Model.Reordered`). Two exceptions to byte-equality with a run from
  clear remain, accepted by the person (2026-12-11, RV-158 R2): what the script does not own (a hand-made mesh,
  material or part) stays, and in a script without `clear()` a material it no longer defines stays, as in M-35.
- **Docs.** `help scripts` gains the rerun rule and the answer's fields; `guide/scripts.md` gains a *A rerun builds only
  what changed* bullet under Part functions; `run_script`'s description names `rebuilt` and `kept` (one phrase
  shortened, under 3,686). `guide/tools.md` needed nothing.

- **After RV-157** (M-36's review, 2026-12-10): `detach` of a placed owner drops its placement from the record; the owner's instances stay the script's, and a rerun that no longer places the owner makes the next placement of its call the owner. Waystone's filter's ruling, not the person's, for the person to confirm. A body that defines a material is never kept (P1), and `Model.Reordered` also restores material order (P6).
