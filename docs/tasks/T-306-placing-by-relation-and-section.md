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

### As built

- **`align`** (`src/Carve.Server/AlignTool.cs`, Core `Align` in `src/Carve.Core/Align.cs`): `align {axis, side, to, gap?, mesh?,
  verbosity?}`. `Align.Bound(mesh, axis, side)` is a mesh's min, centre or max on an axis (over the vertices its faces use,
  as the report's bounds); `Align.Place(mesh, axis, side, target, out offset)` and `Align.PlaceAgainst(model, moving, axis,
  side, toMesh, toSide, gap, out offset)` are the edit, `MeshEdits.Move` of every live vertex, so ids, layers and morph
  target deltas are kept as `move` keeps them. The result is the edit report plus `offset`. `MeshToolSupport.Edit` gained an
  overload taking `Func<Model, NamedMesh, EditResult>` for an edit that reads the model; the old one delegates to it.
- **`section`** (`src/Carve.Server/SectionTool.cs`, Core `PlaneCut.Section`, records `SectionLoop` and `SectionResult` in
  `src/Carve.Core/PlaneCut.cs`): `section {point, normal, mesh?}` returns `{loops:[{points, length, closed, area?}], area,
  length, axes:{u, v}, bounds:{min:[u,v], max:[u,v]}|null}`. It runs `PlaneCut.Cut` with keep both (the same split, not a
  second intersection) and chains the plane's edges with `PlaneCut.Chains`, the chain tracing split out of `Caps`, which
  now uses it too (its warnings unchanged). Refused as a script statement (`RunScriptTool.Refused`), a reader in the tests'
  lists.
- **Decisions the Scope left open:**
  - Which plane edges make the section: an edge on the plane whose two faces are not on the same side (below, above, or
    no face), wound as the cap of the side below would be. So a loop around solid is counter-clockwise about the normal
    (positive area) and a hole's clockwise, whichever way the normal points. A face lying in the plane counts on the side
    its normal faces (RV-140), so a plane through a cube's top or bottom, or through an L-block's ledge, gives the solid's
    outline there with either normal.
  - A plane that touches nothing is a success with no loops and `bounds: null`, not `plane_cut`'s refusal.
  - The plane's axes are `PlaneGeometry.Basis(normal)` (`u x v` = the normal), reported, and bounds are measured from `point`.
  - `to` naming an instance (no geometry of its own) is refused as an unknown mesh.
  - Already in place is a success with offset 0 and the mesh unchanged (still one undo step), so a script that aligns twice
    does not fail; `move` refuses a zero move. The offset is worked in double and each position rounded once
    (`MeshEdits.MoveAll`, internal: Reposition of every live vertex, kept as move keeps it), so a min or max lands on its
    target to the float however far the mesh moves (RV-140); the reported `offset` is that double rounded to float.
  - Bounds are each mesh's own coordinates (a part's own space), not the placed ones; placing parts stays `define_part`'s.
  - `gap` is added to the target along the axis whatever the side (negative to come under or inside).
- **Docs**: rows for both in `guide/tools.md`; `section` in `guide/asking-the-mesh.md`; `align` in `guide/cutting.md` beside
  `move`, `rotate` and `scale` (not `parts.md`, since it places meshes, not parts).
- **Tests**: `AlignSectionTests` (core-unit) and `AlignSectionToolTests` (server-unit), as the Scope lists; `EveryToolStage`
  rests the `post` on the `plate` with a gap. Tool count 57.
- **Not verified:** the empty-mesh refusal is unreachable (a mesh always keeps one face, `PolygonMesh.Create`), so it is
  guarded and untested; `section` on non-manifold meshes (an edge with more than two faces takes the first face each way)
  is untested.
