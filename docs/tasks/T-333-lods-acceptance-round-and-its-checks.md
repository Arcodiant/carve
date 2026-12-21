---
description: >-
  A round folder, brief and checks by numbers for a fresh agent who gives a part tree three LODs within budget and a collision mesh, with the checks shown failing broken copies
---
# T-333 — LODs acceptance round and its checks

**Status:** In Progress

**Pri:** P1

**Milestone:** M-12

**Batch:** — (standalone)

**Depends on:** T-328, T-329, T-330

**Verify:** server-unit

## Goal

Everything T-334's run needs before a fresh agent is started: the start model, the brief, the round folder and the
checks by numbers, shown passing a reference round and failing broken copies of it.

## Scope

- **The start model:** a part tree that is not the rover, with three kept levels, at least one part that moves, and
  an instance. Make it by scripted calls in `ReferenceRound` (as T-296's).
  - Its LOD0 must be over a budget that only a cut at a named part, or a drop, brings under. Then a uniform level
    cut alone cannot meet all three budgets.
  - Its blockout must hold a part that is not convex, so `check` warns. The brief asks for a collision mesh that
    `check` accepts, and recovering means marking a level whose parts are convex.
  - The brief does not name a part, a level or the fix.
- **`scripts/prepare-lods-round.ps1`** and `scripts/lods-round/`, as `prepare-generators-round.ps1`:
  - `start.carve`;
  - `prompt.txt` (three LOD budgets, a collision mesh the engine takes, export into `game/Content/models/`);
  - `.mcp.json` for carve published from this worktree;
  - `run-session.cmd`: `--model` pinned, default `claude-sonnet-5-5`, `--tools ""`, carve only.
- **`tests/Carve.LodsAcceptance.Tests`**, reading `CARVE_LODS_ACCEPTANCE_RUN` and skipped when it is unset. Figures
  go to `acceptance/numbers.tsv`.
  - The saved file holds LODs 0 to 2, each within its budget, with `LodTriangles` from the real tool in a linked
    `ToolHarness`.
  - Each LOD after 0 draws fewer triangles than the one before.
  - A collision level is set, and `check` gives no collision warning.
  - The `.glb` loads with `SplitParts`, and `FindLodGroups` gives a group per kept node, each with three levels, or
    fewer only where T-330's truncation says so.
  - The collision file's nodes resolve.
  - Every file-tool path is under the session's folder, and the init events name the pinned model and carve alone.
  - Whether the convexity warning was met, and how it was recovered from, goes to `acceptance/plant.txt`. It is
    recorded there, not failed.
  - Add the project to `dotnet-closure` of `server-unit`, and give it a suite `lods-unit`.
- **`scripts/run-lods-negatives.ps1`.** The reference passes, and breaks must each be caught by exactly their named
  checks:
  - an LOD over budget;
  - LODs out of order;
  - no collision level;
  - a non-convex collision level;
  - the chain missing from the `.glb`;
  - a path outside the folder;
  - another MCP server.
- **A guard fact:** no tool description or `help` text names a part of the start model (whole words,
  case-insensitive).

## Notes

- **Check the plant against the tool surface** before the brief is final (M-35): every recovery must be possible
  with `define_lod`, `set_collision`, `keep_level` and the edit tools. Keep the plant guessable neither from the
  brief's numbers nor from a refusal's or `help`'s text (M-2, M-4, M-5, M-21, M-34, M-36).
- **Run conditions go in the stop list:** `--tools ""`, the pinned model and `--strict-mcp-config` (M-3, M-28).
- **Not design-heavy, but long.** Plan one agent for the start model and the round, and one for the checks and the
  negatives.
- The run itself is T-334.
