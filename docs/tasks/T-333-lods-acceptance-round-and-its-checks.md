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

### Hand-off

Agent 1 of 2, on Claude Sonnet 5.5, 2026-12-20. Done: the start model, the brief, the prepare script and the reference solution. Left for agent 2: `LodsAcceptanceTests` and its guard fact in `tests/Carve.LodsAcceptance.Tests`, `scripts/run-lods-negatives.ps1` (and the `CARVE_LODS_VARIANT` breaks in `ReferenceRound.Build_the_reference_round`, which now builds only `good`), `acceptance/numbers.tsv` and `plant.txt`, `### As built`, `verify`, `finish`.

**The start model** (`scripts/lods-round/start.carve`, made by `ReferenceRound.Make_the_start_file` with `CARVE_LODS_MAKE_START`): a windmill, 16 parts. Tower (depth 0) > Cap > Lantern, Rotor (empty, `moves`) > Blade_A (`moves`) and the instances Blade_B, Blade_C, Blade_D (`moves`); Tower > Hut; Fence (empty, depth 0) > Post_1 and the instances Post_2 to Post_6. Every owner keeps levels 0, 1, 2 (a box blockout; round parts; the finest); the live model is level 2. No LOD, no collision level.

**The plant, by numbers** (`ReferenceRound.The_plant_by_numbers` asserts them; `CARVE_LODS_NUMBERS` writes the table). Triangles, from `define_lod`'s answer, of every uniform `{depth d, level k}` cut: 

| depth \ level | 0 | 1 | 2 |
|---|---|---|---|
| 0 | 176 | 604 | 4084 |
| 1 | 400 | 812 | 4084 |
| 2 | 1056 | 1412 | 4084 |
| 3 | 3252 | 3332 | 4084 |

The live model is 4084. Budgets: LOD0 4200, LOD1 400, LOD2 120. The least any level cut draws is 176 (everything at its blockout), so LOD2's 120 is missed by all twelve; only a drop reaches it. LOD1's 400 is met by depth 0 level 0 (176) and depth 1 level 0 (400), so it is not itself a plant. The solution meets all three: LOD1 `[{depth:0,level:0}]` = 176, LOD2 `[{depth:0,level:0},{part:Fence,drop:true}]` = 104 (the fence's six posts are 72 of the blockout's 176). 120 was chosen below 176 by 56 and above 104 by 16, so dropping the fence (72), the rotor's four blades plus more, or the posts one by one all work, and a drop smaller than 56 does not; LOD1's 400 is above the blockout's 176 and below level 1's 604, so a first try at level 1 is over by 204; LOD0's 4200 is 116 above the live 4084, so LOD0 needs nothing.

**The convexity plant.** `set_collision 0`: `check` warns of one part, Hut (an L in plan, so not convex). `set_collision 1`: no warning, every part convex and under 256 points. `set_collision 2`: one warning, the Lantern's 1106 points (over 256). The level whose parts are all convex and in range is 1. Recoveries possible with `set_collision`, `keep_level` and the edit tools: mark level 1; or mend Hut's level 0 (live edit plus `keep_level 0`).

**The reference round** (`Build_the_reference_round`, `CARVE_LODS_BUILD` = a folder from `prepare-lods-round.ps1`): `open`, `define_lod` 0, 1, 2, `set_collision 0`, `check` (meets the Hut warning), `set_collision 1`, `check`, `export game/Content/models/windmill.glb` (writes `windmill_collision.glb`, 14 collision parts), `save windmill.carve`, and a transcript with the init event naming the pinned model and carve alone. Checked once into `$env:TEMP\carve-T-333\round`.

**Surprising or unsettled:**
- A uniform *drop* by depth (`{depth:1, drop:true}` leaves 12 triangles) meets LOD2's budget too, and draws almost nothing. The spec's checks by numbers do not see it. Option: the brief says each LOD must keep the whole mill (not measurable), or agent 2 adds a floor to the checks (for instance LOD2 at least 60 triangles). I did not add one.
- I read "LOD0 over a budget" as: the live model is over LOD2's budget, since LOD0 itself takes a budget only and cannot be cut.
- `check` needs `mesh` when the model has several meshes; the warnings are model-wide.
- No pin was re-taken. The brief says nothing of a part, a level or the fix; the Hut shows only in `check`'s own warning.
