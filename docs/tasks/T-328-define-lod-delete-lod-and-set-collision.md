---
description: >-
  Agents define and delete LODs and mark the collision level through the tools, and get_parts and check report each LOD's triangles against its budget and every collision part a hull cannot take
---
# T-328 — define_lod, delete_lod and set_collision

**Status:** In Progress

**Pri:** P1

**Milestone:** M-12

**Batch:** — (standalone)

**Depends on:** T-327

**Verify:** server-unit, scenario-replay

## Goal

An agent defines an LOD's cuts and budget, deletes the highest LOD, and marks the collision level, all through MCP.
`get_parts` and `check` tell it whether each LOD keeps to its budget and whether each collision part will make a hull
in Empyrean.

## Scope

- **`define_lod {lod, budget?, cuts?}`**: a new file (`LodTools.cs`), listed where `Program`/`CarveServer` lists
  tools.
  - `cuts` is a list of `{part, level}`, `{part, drop: true}`, `{depth, level}` or `{depth, drop: true}`.
  - LOD 0 takes a budget only.
  - Defining an existing LOD replaces it. Every refusal is T-327's rule, named by argument, with the model unchanged.
  - The answer gives the LOD's triangles against its budget.
- **`delete_lod {lod}`** removes the highest LOD. Removing a middle one is refused with a pointer to the highest.
- **`set_collision {level}`** sets the collision level, and `{level: null}` clears it. The answer lists the parts the
  collision mesh takes and the points each has.
- **All three change the model.** Each is undoable, journalled and a statement of an exported script (D-8). Add them
  to `EveryToolStage`'s `ModelChanging` list in scenario-replay, and give the script interpreter their statements.
- **`get_parts`** adds an `lods` section. Each LOD gives its number, cuts, triangles and budget, and whether it is
  over budget. A `collision` section gives the level and, per part, its points and whether it is convex.
- **`check`** warns, never refuses:
  - an LOD over its budget, by how many triangles;
  - a cut naming a part the model lacks;
  - a collision part that is not convex, has more than 256 unique points (`ConvexHullCollider.MaxHullPoints`,
    Physics 0.129.0), or has fewer than 4 points not all in one plane (the engine's hull rules, physics guide
    *Convex-hull colliders*).
  - The convexity test uses a tolerance the Core already has (a planarity or `check` tolerance). Name it in
    `### As built`. If no existing tolerance fits, ask; do not pick a new number.
- **Docs**:
  - `guide/parts.md` gets a section *LODs and collision*;
  - `guide/tools.md` gets a row for each new tool, and the `get_parts` and `check` rows say what they now report;
  - each description stays at 3,686 characters or less, with the rest in a `Reference` served by `help`.
- **Tests (`server-unit`, on `ToolHarness`)**:
  - every worked example in each description, run as written;
  - every refusal;
  - undo;
  - a script round trip;
  - each `check` warning just inside and just outside its rule, with a broken copy that must be caught: a
    non-convex box with a dented face, a 257-point cylinder, and a flat collision part.

## Notes

- **Not design-heavy:** the format and the rule are T-327's. A Sonnet member can do it if T-327's `### As built` is
  complete; plan one agent.
- **Decided at planning** (the person, 2026-12-15): the tool names and the shape of `cuts` follow the agreed
  example (the milestone's sketch).
- **Pins:**
  - `tools/list` digests;
  - `QuickReferenceTests`;
  - `HelpToolTests`' length check;
  - scenario-replay's `ModelChanging` plus `NotModelChanging` equal to `tools/list`.

  Ask before re-taking any of them.
- Runs beside T-329 and T-330. It owns `LodTools.cs`, `CheckTool.cs`, `get_parts` and `guide/parts.md`. All three
  add rows to `guide/tools.md`, so resolve that file by keeping every side.
