---
description: >-
  A finishing acceptance round folder, its brief, its checks by numbers and the negatives that break a reference round
---
# T-318 — The finishing acceptance round

**Status:** In Progress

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
