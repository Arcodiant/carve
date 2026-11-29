---
description: >-
  The checks, round folder and negatives for M-35's fence acceptance run, shown catching every planted break on a reference round
---
# T-249 — Fence acceptance checks and round

**Status:** In Progress

**Pri:** P1

**Milestone:** M-35

**Batch:** — (standalone)

**Depends on:** T-247

**Verify:** server-unit

**Perf:** skip: Carve declares no heavy suites

## Goal

Before any fresh agent runs, T-250's round is settled. The round folder, the two briefs and the run conditions are written, and the checks pass a reference round and fail every planted break.

## Scope

- **`scripts/prepare-script-round.ps1`**, modelled on `prepare-weathering-round.ps1`. It makes a round folder holding:
  - `start.carve`: a hand-made `gate` (keep) and a hand-made `post_3`, the planted fault (the person, 2026-11-28);
  - `prompt.txt` and `prompt-2.txt`;
  - `.mcp.json` for carve, published from this worktree;
  - `run-session.cmd`.
  Run conditions, written into the prompt and the command:
  - `--model` pinned, Opus 5.5 for round 1 and Sonnet 5.5 for round 2;
  - `--strict-mcp-config`, carve's tools allowed;
  - `--tools "Read,Write,Edit"`, with every file path held to the round folder;
  - the prompt on stdin.
- **Brief 1**:
  - open `start.carve` and write `fence.carvescript`;
  - a garden fence of N posts at spacing S, with N and S as parameters;
  - posts 0.1 m square and 1.0 m tall, named `post_<i>`;
  - two rails 0.05 m square at heights 0.3 and 0.8 m, from the first post to the last, named `rail_0` and `rail_1`;
  - build it at 5 posts, 1.8 m apart;
  - the file holds the client's gate, which must be kept as it is; anything else in it is an old attempt and may go;
  - save `fence.carve`.

  **Brief 2**, given in the same session after brief 1: the client now wants 7 posts at 2.4 m, done in the run call alone, with no edit to the script; save `fence-7.carve`. Write the exact texts here, in `### As built`, before T-250 starts.
- **`tests/Carve.ModelScriptAcceptance.Tests`**, reading `CARVE_MODEL_SCRIPT_RUN` and skipped when it is unset, `unit`, a `dotnet-closure` input of `server-unit`. Its checks, each settled with its numbers before round 1:
  - `fence.carve` and `fence-7.carve` are version 11. Their records name `fence.carvescript` with params whose values are (5, 1.8) and (7, 2.4).
  - Post centres are within 1 mm of i x S along one axis, and the rails span the first post to the last within 1 mm. Choose the axis and origin rule now and write them in the brief.
  - `gate` is byte-equal by content hash to `start.carve`'s.
  - No `post_3` hand-made mesh remains.
  - The script's bytes did not change between the first save and the end, read from `transcript.jsonl`'s file-tool calls.
  - The script, run from `start.carve` in a linked `ToolHarness` with each brief's params, gives each saved file by content.
  - Every file-tool path is under the round folder.
  - Whether the transcript met the `post_3` refusal is recorded, not failed (an agent may inspect the file first).
- **`scripts/run-model-script-negatives.ps1`**: a reference round, made by this task's own scripted calls and not by an agent, plus six broken copies:
  - the script edited for brief 2;
  - the gate changed;
  - `post_3` left;
  - a post off by 2 mm;
  - the params missing from the record;
  - a path outside the folder.
  It writes `negatives.tsv` with a `Caught` column, and exits 1 when the reference fails or a break passes.
- **`CLAUDE.md`**: Layout rows for the test project and both scripts.

## Notes

- Lessons carried from M-29 and M-34: settle every check's numbers against the reference before round 1. Call each tool as a fresh agent would on `start.carve` (`get_mesh {}`, `get_parts`, `run_script` with a clash) and record what it answers.
- The published copy in `.mcp.json` is built from this worktree, so no person's refresh step is needed for the round. After the milestone merges, refreshing `C:\tools\carve` is the person's step (`%LOCALAPPDATA%\carve-mcp\update.ps1 -Server carve`).
- Runs beside T-248. Both add to `Carve.slnx` (and T-248 to `tests.json`): on a conflict, keep both sides.
- **Ask, don't land.** For example, a brief whose wording leaves a check's number open.
- Hand off at about 60 tool calls. Rebase (never merge) onto `origin/milestone/M-35`. Run `finish` from inside the worktree and leave the folder. Warn yourself about backslashes in `.mcp.json` (`chr(92)`).
