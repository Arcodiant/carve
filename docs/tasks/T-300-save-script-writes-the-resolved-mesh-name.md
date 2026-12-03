---
description: >-
  save_script writes mesh: with the resolved name on every statement whose call left it out, so a script means the same thing on a model with more than one mesh
---
# T-300 — save_script writes the resolved mesh name

**Status:** In Progress

**Pri:** P1

**Milestone:** — (off-milestone)

**Batch:** — (standalone)

**Depends on:** — (none)

**Verify:** server-unit, scenario-replay

## Goal

From scripting feedback, 2026-12-02 (issue 2). A call that left out `mesh` (allowed while the model has one mesh) is
written without it:

    extrude(faces: [1], distance: 0, inset: 0.2)

Run that script on a model with a second mesh and the statement is refused, because `mesh` is now required. The
worked example in `save_script`'s description and the `scripts` help topic shows `extrude(mesh: "mesh", ...)`, so the
docs and the output disagree for the common case.

## Scope

- When a call that takes `mesh` runs without one, the journal keeps the name it resolved to, and `save_script` writes
  it as `mesh: "<name>"`. Calls that named a mesh are written as sent.
- `save_script`'s description and the `scripts` help topic say so ("each value the JSON the call sent, with a left-out
  mesh filled in").
- **Tests**: a session that leaves `mesh` out, saved, then run on a model holding a second mesh, edits the right mesh.

## Notes

- Pins that move: `save_script`'s description, the `scripts` help topic. Name each one re-taken.

### As built

- `JournalCall.Entry(Model before)` (`src/Carve.Server/Journal.cs`): when the tool takes `mesh`, the call left it out and
  the model the call worked on (a `"mesh": null`, which every tool reads as left out, is dropped and filled the same;
  `ModelStore.PushLocked` passes `_current.Model`, before the step is set) has exactly one
  mesh, the entry gets `mesh: "<that name>"` as its first argument. Which tools fill is read once from the tool's schema
  (`JournalledTool`: every tool whose schema has a `mesh` property, except `open`, whose left-out mesh is the whole model).
  A tool added later that takes `mesh` with the usual "the one mesh" meaning gets this with no change; one whose left-out
  mesh means something else must be added to that exception.
- Decision the Scope left open: the filled `mesh` goes first, so the written statement matches the worked example
  (`extrude(mesh: "mesh", ...)`); calls that named a mesh are written as sent. The journal itself holds the filled name,
  so undo, run_script folding and `save_script` need nothing of their own.
- Pins re-taken: `save_script`'s description ("each value the JSON the call sent, with a left-out mesh filled in"), the
  `scripts` help topic (the same, and `open` as sent), `guide/scripts.md` (the sentence, and the gatehouse script's 66
  lines, was 43), `samples/gatehouse.carvescript` (every edit now names `mesh: "mesh"`; three statements now wrap),
  `JournalToolTests` (every tool's expected entry, the argument-order test), `RunScriptToolTests` (two pins),
  `SaveScriptToolTests.Awkward_numbers_are_written_as_sent`, `ScriptLanguageTests`' gatehouse digest (Core). `tests.json`:
  `core-unit` now lists `samples/*.carvescript` among its inputs, since that digest reads the sample and a pass had been
  carried past the sample's change (RV-134).
- New test: `SaveScriptToolTests.A_left_out_mesh_is_written_by_name_so_the_script_edits_the_same_mesh_beside_another`.
- Docs: `guide/scripts.md` changed; `guide/tools.md` and `README.md` needed nothing.
- Not verified: no frames (nothing visible changes). A call that resolves its mesh outside the store's lock and races a
  concurrent call adding a mesh would journal no name (the pre-step model then has two meshes); not tested.
