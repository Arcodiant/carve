---

description: >-

  A round folder, brief and checks by numbers for a fresh agent who gives a part tree three LODs within budget and a collision mesh, with the checks shown failing broken copies

---

# T-333 — LODs acceptance round and its checks



**Status:** Done



**Pri:** P1



**Milestone:** M-12



**Batch:** — (standalone)



**Depends on:** T-328, T-329, T-330



**Verify:** server-unit, lods-unit

(B-53, 2026-12-21: lods-unit added, the suite that runs this task's tests; the milestone's verify ran all suites.)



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



### As built

Two agents, both on Claude Sonnet 5.5 (agent 1: the start model, brief, prepare script, reference solution; agent 2: the checks, guard, negatives, this section), 2026-12-20 and 21.

**For T-334, the commands** (from this member's worktree; `$R` is a new absolute folder under `artifacts/`):

1. Make the round: `pwsh scripts/prepare-lods-round.ps1 -Round $R` (publishes carve, Release, into `$env:TEMP\carve-m12-t333`, then writes `prompt.txt`, `start.carve`, `.mcp.json`, `run-session.cmd`; `-NoPublish` reuses the server).
2. Run the session: `cmd /c "$R\run-session.cmd"` (pinned `--model claude-sonnet-5-5`, `--tools ""`, `--strict-mcp-config`, carve only; writes `transcript.jsonl`, `stderr.txt`).
3. Run the checks: `$env:CARVE_LODS_ACCEPTANCE_RUN = $R; dotnet test tests/Carve.LodsAcceptance.Tests -c Debug`. It writes `$R\acceptance\numbers.tsv` (each LOD's triangles and the parts it draws, the groups in the .glb, the collision nodes and `check`'s answer) and `plant.txt` (the model, the convexity warning if met, the recovery call, the final message).
4. Show the checks can fail: `pwsh scripts/run-lods-negatives.ps1` (about 3 minutes; reference passes, seven breaks each caught by exactly its checks: lod-over-budget, lods-out-of-order, no-collision (two checks), non-convex-collision, chain-missing, path-outside, other-server).
5. The checks are in the `lods-unit` suite and `server-unit`'s closure; without the variable they skip, `GuardTests` always runs.

**What the checks are.** Within budget (4200, 400, 120, from `get_parts`' triangles, not the file's own budgets); each LOD fewer than the one before; a collision level set and no `collision[...]` warning from `check` (another warning, such as an LOD over budget, belongs to the budget check, which is why `lod-over-budget` fails one check only); the .glb read by the engine's `IModelGeometryLoader` with `SplitParts`, `FindLodGroups` giving no problem, level names `<node>_LODn` in order, every moving part that draws a group, and each LOD's triangles in the file equal to the model's; the collision file's mesh nodes equal `get_parts`' collision parts; paths; init. Reference round: LOD0 4084, LOD1 176, LOD2 104; groups windmill, Blade_A to D, each 3 levels (the fence is merged into the root, not a node).

**The guard fact.** `GuardTests` reads every tool description and every `help` entry and topic (counted, so it cannot pass by reading nothing) for the windmill's part names as whole words, any case. Shown able to fail: its Theory plants names in texts and wants them caught (`Blade_A`, `Post_3`, `the Tower`) and ordinary words not; and on its first run the real texts failed it, on `post_3` in `delete_mesh`'s example and `post_3` and `fence` in the `scripts` topic. Those three examples were renamed (`bolt_3`, `gate.carvescript`) in `DeleteMeshTool.cs` and `ScriptsTopic.cs`; no test reads that text. **A limit:** the bare words `cap` and `post` are ordinary geometry and tool vocabulary (`prism`, `sweep`, `extrude`, `plane_cut` ... name a cap by it), so they count only with a suffix (`Cap_x`, `Post_3`); the start model's part `Cap` is therefore not guarded as a bare word. I did not rename it, as the start model is not to change.

**Settled by Waystone's filter, not the person, for the person to confirm or overturn.** `{depth:1, drop:true}` leaves 12 triangles and meets LOD2's budget while drawing almost nothing. `prompt.txt` now says every LOD must still read as the same windmill from the distance it is meant for (no part, level, floor or fix named). No check fails an LOD for too few triangles, whatever the floor. `numbers.tsv` records each LOD's triangles and the parts it draws, not failed. **The checks do not catch an LOD that no longer reads as the windmill**: T-334's frame review must report it for the person to rule on. Review sizes are 512 and 256: `render` does not take 128, and the person chose 256 as the far size (2026-12-21).

**What the review should look for.** (a) Whether the LODs read as a windmill at 256 (and LOD2's frame, with the fence gone, still the same mill); (b) how the agent met the Hut warning (`plant.txt`): the warning's own text says `split it into convex parts or keep a simpler level`, so the plant is guessable from the refusal; judge whether the recovery was by that text or by the data; (c) whether the agent used a shortcut cut (a depth drop) to meet LOD2; (d) the final message's claims against the file.

**Not checked.** No fresh-agent session was run (T-334's). The reference round is scripted calls, so the transcript's wording of a real agent (tool names, `result` event) is as the other rounds' and not seen from a real session. No `render`, so no frame was opened. `CARVE_LODS_ACCEPTANCE_RUN` checks were run on the reference and seven breaks only.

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

**Agent 1's notes on the start model:**
- A uniform *drop* by depth (`{depth:1, drop:true}` leaves 12 triangles) meets LOD2's budget too, and draws almost nothing. The spec's checks by numbers do not see it. Option: the brief says each LOD must keep the whole mill (not measurable), or agent 2 adds a floor to the checks (for instance LOD2 at least 60 triangles). I did not add one.
- I read "LOD0 over a budget" as: the live model is over LOD2's budget, since LOD0 itself takes a budget only and cannot be cut.
- `check` needs `mesh` when the model has several meshes; the warnings are model-wide.
- No pin was re-taken. The brief says nothing of a part, a level or the fix; the Hut shows only in `check`'s own warning.
