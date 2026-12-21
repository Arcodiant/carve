---
description: >-
  A finishing acceptance round folder, its brief, its checks by numbers and the negatives that break a reference round
---
# T-318 — The finishing acceptance round

**Status:** Done

**Pri:** P1

**Milestone:** M-14

**Batch:** — (standalone)

**Depends on:** T-315

**Verify:** core-unit, server-unit

## Goal

A round can be run that shows a fresh agent finishing a hard-surface prop it has not seen, through carve alone, and the round is judged by numbers that a scripted break fails.

## Scope

- **The prop**: a grey-box planter: an open-topped box with walls, as a single-surface start file (`scripts/finish-round/planter-start.carve`, written by a test, never by hand). It must be finished with `solidify` (the walls get thickness), `bevel` with segments (the rim and outer vertical edges rounded), hard edges where flat faces meet rounds, and `export`. Its dimensions, and the brief's numbers (wall thickness, round width, a game's triangle budget), are this task's to propose. **Put them to the person before the round runs**, with the plant.
- **The plant**: one fault the agent cannot foresee from the descriptions or `help`, whose fix is not printed in any refusal (M-34, M-36). Check it against the tool surface (M-35). Propose it to the person with an alternative. Record whether it was met in `acceptance/plant.txt`; meeting it is not failed.
- **`scripts/prepare-finish-round.ps1`**, as `prepare-generators-round.ps1`: a round folder at an absolute path outside `artifacts/`, holding the start file, `prompt.txt` (from `scripts/finish-round/`), `.mcp.json` for carve published from this worktree, and `run-session.cmd`. The session has `--model` pinned (`-Model`, default `claude-sonnet-5-5`), carve as the only MCP server (`--strict-mcp-config`) and `--tools ""`.
- **Checks, `tests/Carve.FinishAcceptance.Tests`** (reads `CARVE_FINISH_ACCEPTANCE_RUN`, skipped when unset; `unit`; a `dotnet-closure` input of `server-unit`; suite `finish-acceptance-unit` in `tests.json`):
  - the saved file holds the planter, closed, with `check` giving no problem (the real tool in a linked `ToolHarness`);
  - every wall within 1 mm of the brief's thickness, measured face to face;
  - the rounded edges present (each has at least 2 segment faces between its rims) at the brief's width within 1 mm;
  - in the exported `.glb`, loaded with no warning, each large flat face's corner normals equal its face normal within 1 degree (the hard rims);
  - triangles under the brief's budget;
  - in `transcript.jsonl`: the init event names the pinned model and carve as the one server, and every file path is under the session's folder.

  Numbers go to `acceptance/numbers.tsv`.
- **`ReferenceRound`**: scripted calls that make a good round (`CARVE_FINISH_ACCEPTANCE_BUILD`). And a fact, run always, that no tool description or `help` text names the planter or its pieces (whole words, case-insensitive).
- **`scripts/run-finish-negatives.ps1`**: the checks pass the reference and fail each of at least five breaks (walls too thin, edges chamfered not rounded, soft rims bending a flat face, budget exceeded, another MCP server). A break is caught only when exactly its named checks fail. Writes `acceptance/negatives.tsv` and exits 1 when a round is not as expected.
- CLAUDE.md rows for the scripts and the test project.

## Notes

- **Stop at the proposal**: the prop's numbers and the plant go to the person before T-319 runs anything. A brief must not state an outcome the person has not ruled (M-7).
- Files owned: `scripts/finish-round/`, the two scripts, `tests/Carve.FinishAcceptance.Tests/`, and additions to `Carve.slnx`, `tests.json` and CLAUDE.md.
- Runs beside T-316 and T-317.
- Run `finish` from outside the worktree.

### As built

Run on Sonnet 5.5 (`claude-sonnet-5-5`), one agent.

**The person's answers** (`mcp__waystone__review`, 2026-12-20, the person's own, not the filter's; option files in `G:\My Drive\artifacts\carve\M-14\T-318\round-1\`): numbers A, plant A, model `claude-sonnet-5-5`, each as recommended.

- **Numbers A.** Outside 0.60 x 0.35 x 0.40 (x -0.3..0.3, y 0..0.35, z -0.2..0.2), open top, the floor and four walls 0.030 thick going inward, 12 edges (the 4 outer vertical and the 8 rim edges) rounded 0.010 wide in 3 segments, flat faces kept flat by hard edges, under 400 triangles. The reference round exports 140 triangles.
- **Plant A, as it works.** The start file `scripts/finish-round/planter-start.carve` (5 faces, one mesh `planter`) is wound inward. The option file guessed `check` would say inside-out; it does not. `solidify`'s default offset -1 grows the second shell against the normals, i.e. outward, so the planter comes out 0.66 x 0.38 x 0.46 and `check` is silent (its notes say `size 0.66 x 0.38 x 0.46` and `base at y = -0.03`). Offset 1 keeps the outside and is right. The outside-size check catches an unrecovered round. No description or help names it; the guard fact covers the words planter and flowerpot only (winding is already documented).
- **Second surprise, not a planted fault.** `bevel` leaves the new edges where a round meets an unrounded face (the floor) soft, so under `set_shading smooth` the floor's corner normals bend 49 degrees. The reference marks `angle > 30` hard before and after the bevel. An agent that does not will fail the glb check; that is recorded, not designed.

**Kit.** `scripts/prepare-finish-round.ps1 -Round <absolute folder> [-Model claude-sonnet-5-5] [-Servers <dir>] [-NoPublish]` (run with `pwsh`; Windows PowerShell 5 refuses `utf8NoBOM`) writes `prompt.txt`, `planter-start.carve`, `.mcp.json` and `run-session.cmd` (`--tools ""`, `--strict-mcp-config`, carve only). **T-319 runs:** `pwsh scripts/prepare-finish-round.ps1 -Round 'G:\My Drive\artifacts\carve\M-14\T-319\round-1'`; then `cmd /c "<round>\run-session.cmd"`; then `$env:CARVE_FINISH_ACCEPTANCE_RUN='<round>'; dotnet test tests/Carve.FinishAcceptance.Tests -c Debug --nologo` (numbers in `acceptance/numbers.tsv`, the plant in `acceptance/plant.txt`). The agent opens `planter-start.carve` and must save `planter.carve` and export `planter.glb`.

**Tests** (`tests/Carve.FinishAcceptance.Tests`, 7 checks with the run folder, plus the reference and guard facts): closed within the outside size and `check` silent (real tool, `ToolHarness`); five wall thicknesses within 1 mm (face to face); the 12 rounds, each with 2 or more segment faces, and the width within 1 mm from where the walls stop; the glb loaded by the engine's loader with no warning and each large flat face's corner normals within 1 degree (own .glb reader); triangles under 400; the init event's model equals the pinned one, carve alone, every `path` inside the folder; the plant recorded. The guard fact is shown failing: theory facts feed it "A Planter.", "(planters)" and "the flowerpot, then", each of which it must find, and one that only contains a word, which it must leave.

**Negatives** (`pwsh scripts/run-finish-negatives.ps1`): the good round passes and six breaks each fail exactly the check they name: thin-walls (0.025), chamfered (1 segment), soft-rims (no hard marks, bends the floor), over-budget (8 segments and the floor edges rounded: 756 triangles; 8 segments alone is 340, under budget), other-server, path-outside. 7 of 7 rows as expected.

**Not checked.** No agent run (T-319's). No negative for an unrecovered plant (the reference's edge selection assumes the 0.60 outside). The checks' numbers on the person's own agent run are unseen; the thresholds are set from the reference only. Engine need: none. Not run: the `verify` suites beyond this member's.

**Later (B-36, 2026-12-20).** The Scope's "at least 2 segment faces" was written before the person's Numbers A ruling (3 segments) and is replaced by it, by Waystone's filter's ruling (not the person's; for the person to confirm or overturn): each of the 12 rounded edges has exactly 3 segment faces. The negatives are now eleven (B-36 added two-segments, flat, old-glb, bent-rim and unrecovered; over-budget fails the rounds check as well, as 3 segments cannot reach 400 triangles cleanly).
