---
description: >-
  An align tool that places a mesh by its bounds against a value or another mesh, and a section query that cuts at a plane and measures
---
# T-306 — Placing by relation, and section

**Status:** In Progress

**Pri:** P3

**Milestone:** — (off-milestone)

**Batch:** — (standalone)

**Depends on:** — (none)

**Verify:** core-unit, server-unit, scenario-replay

## Goal

An agent places a mesh by how it relates to something ("rest the lamp on the table", "centre the ring on the hull")
without working out the offset, and measures a cross-section ("is this wall 0.2 thick", "is this opening closed") as
numbers rather than by eye.

## Scope

- **`align`**, a tool that changes the model: `align {mesh, axis, side, to, gap?, verbosity?}`.
  - `axis` is `x`, `y` or `z`; `side` is `min`, `centre` or `max` of the mesh's bounds on that axis.
  - `to` is a number, or `{mesh, side}` naming another mesh's bound on the same axis. `gap` (default 0) is added
    along the axis.
  - It moves every vertex of the mesh by the one offset that makes the bound equal the target, as one `move` of the
    whole mesh does (morph targets handled as `move` handles them), and reports the offset. "Rest on" is
    `align {mesh: "lamp", axis: "y", side: "min", to: {mesh: "table", side: "max"}}`.
  - Refused, naming the argument: an unknown mesh; `to` naming the mesh itself; an empty mesh.
  - A script statement like any tool that changes the model.
- **`section`**, a query (changes nothing; refused as a script statement like `select`):
  `section {mesh, point, normal}`.
  - Cuts the mesh with the plane and returns its loops: each with its point count, length, whether it is closed, and,
    when closed, its signed area in the plane (holes negative by winding); then the total area, the total length, and
    the bounds of the cut in the plane's own axes.
  - An open mesh may give open polylines; they are listed with `closed: false` and no area.
  - Shares the plane intersection `plane_cut` already uses, not a second one.
- **Texts**: each tool's description, a row each in [guide/tools.md](../../guide/tools.md), `section` in
  [guide/asking-the-mesh.md](../../guide/asking-the-mesh.md) and `align` in [guide/parts.md](../../guide/parts.md) or
  beside `move`.
- **Tests**: `align` rests a box on another box (min.y equals the other's max.y, to the float), centres on a value,
  and honours `gap`; `section` of a unit cube at y = 0.5 gives one closed loop of area 1 and length 4, of a hollow
  box two loops whose areas sum to the wall area, and of an open mesh an open polyline. `EveryToolStage` calls
  `align`.

## Notes

- From the discussion of 2026-12-02 comparing Carve with Forma's `on`, `align` and `section`. D-3 already aims at
  relations ("the wheels rest on the ground"), stated and checked after every edit; this task is the immediate half,
  placing once, and does not add stored relations or checks.
- Agreed by the person in that discussion: a task, not only an open question in D-3.
- It takes a tool per measure for `section`, one of D-3's open questions ("one measuring tool with a kind, or a tool
  per measure"). That choice goes back to the person before building if D-3 has settled it otherwise by then.
- Left out: placing parts (their `translation` is `define_part`'s), and Forma's `clearance` (D-3's own measures).
