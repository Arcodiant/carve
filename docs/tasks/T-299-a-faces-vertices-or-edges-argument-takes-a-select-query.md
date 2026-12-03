---
description: >-
  Any faces, vertices or edges argument may be a select query object instead of an id list, so a script statement keeps meaning the same elements after an earlier edit changes the topology
---
# T-299 — A faces, vertices or edges argument takes a select query

**Status:** In Progress

**Pri:** P1

**Milestone:** — (off-milestone)

**Batch:** — (standalone)

**Depends on:** — (none)

**Verify:** server-unit, scenario-replay

## Goal

From scripting feedback, 2026-12-02 (issue 1, highest impact). Script statements name faces and vertices by literal id,
so any edit earlier in a script that changes topology (`loop_cut`, a changed `extrude`, `delete`) shifts the ids every
later statement means: they point at the wrong elements or fail. The `scripts` help topic says "edit a script from the
end", which rules out the main reason to edit one. This works:

    move(faces: {where: "normal.y > 0.9"}, by: [0, 0.5, 0])

## Scope

- Every `faces`, `vertices` and `edges` argument on a model-changing tool accepts either today's id list or an object
  in `select`'s query form, resolved against the target mesh at the moment the call runs, giving ids in the shape the
  argument already takes. Resolve it in one shared place in the argument reading, not per tool.
- A query that matches nothing is refused as an empty id list is today, naming the argument.
- `save_script` still writes what the call sent: a call made with a query is written with the query, and a call with
  ids keeps its ids.
- Update `ScriptsTopic`'s *Ids are literal* sentence and `save_script`'s description to point at queries; keep each
  description inside its cut.
- **Tests**: a query argument on at least `move`, `extrude` and `delete`; a script that uses a query and keeps working
  after a `loop_cut` is put in earlier; a query matching nothing.

## Notes

- No variables or new syntax are needed: the query grammar exists (T-22).
- Not requested: variables, loops or other language features for this.

### As built

- `src/Carve.Server/QueryArguments.cs` is the one shared place. `Widen`, called from `MeshToolSupport.Create<T>` on every
  tool's schema, finds each `faces` / `vertices` argument typed as an array of integers and each `edges` argument typed as an
  array of arrays, and replaces it in place (same position) with `anyOf: [the id list, {"where": string}]`, its description
  extended by one sentence. Widened today: move, rotate and scale (vertices, edges, faces), mirror, extrude, tessellate,
  decimate, merge_faces, plane_cut, define_group, set_colour, set_material, unwrap, project_uvs (faces), displace and delete
  (vertices, faces), mark_edges (edges), set_weights and get_weights (vertices). get_weights is a read, kept on purpose since the rule is the argument's shape. define_mesh's and get_mesh's `faces` keep
  their shapes. A new tool whose argument has one of those shapes gets the query form with no change of its own.
- `Resolve` runs in `JournalledTool.InvokeAsync` through a new optional `prepare` hook, after the journal has cloned the
  arguments as sent and before the tool binds them: each query is parsed (select's grammar, `MeshQuery`), matched on the
  call's target mesh (`mesh` argument or the one mesh, `Model.Target`, on `store.Current`, so inside a `run_script` batch it
  sees the batch's state) and replaced in the request's arguments by the ids (`[[lo, hi], ...]` for edges). The tool then
  runs unchanged. `save_script` writes the journal, so a query is written as sent and ids stay ids.
- Refusals, as tool errors before the tool runs: a query matching nothing is `faces: the query "..." matches no faces of the
  mesh; the call needs at least one ...`; a target problem (several meshes and no `mesh`, an unknown name) is listed beside them, and a
  `mesh` that is not a string is `mesh: expected a string, got ...` as the tools word it, each listed once beside every query argument's own problems (RV-145, RV-147); with no mesh at all and no problem with a query argument the call gets the tools' own `<tool>: there is no mesh yet; ...` (RV-149); a grammar fault is `faces.where: at character N: ...`; an object that is not exactly `{"where": string}` is
  `edges: expected an array of [a, b] pairs or a query {"where": "..."} (...), got an object` (the old message for an object,
  extended; `EditToolTests` updated). These come alone, not beside the tool's own problems with its other arguments.
- Decision the scope left open: a query matching nothing is refused even where an empty id list would be accepted beside
  another argument (move with vertices and `faces: []`), so the refusal always names the argument.
- Docs: `ScriptsTopic`'s *Ids are literal* sentence and save_script's description point at queries (both under the cut);
  `guide/scripts.md`, `guide/asking-the-mesh.md` and the preamble of `guide/tools.md` say it. `DisplaceToolTests`' schema
  pin re-pinned for the widened `faces` / `vertices`.
- Tests: `QueryArgumentTests` (move faces, vertices and edges; extrude; delete; nothing matched; bad queries; save_script
  writes the query and the ids; a script whose extrude and move by query give the same top after a `loop_cut` is put in
  before them; which schemas are widened).
- Not covered: `loop_cut`'s `edge`, `bridge`'s `loops` and render's `highlight` (not named faces/vertices/edges at the top
  level). A direct (non-script) call resolves its query on `store.Current` just before the edit takes the store's lock, so
  a concurrent edit from another client between the two could change what it matches; within `run_script` the batch holds
  the lock throughout.
