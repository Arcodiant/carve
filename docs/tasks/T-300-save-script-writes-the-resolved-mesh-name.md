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
