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
