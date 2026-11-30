---
description: >-
  The checks, round folder and negatives for M-35's fence acceptance run, shown catching every planted break on a reference round
---
# T-249 — Fence acceptance checks and round

**Status:** Done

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

### As built

Ran on Sonnet 5.5 (`claude-sonnet-5-5`), in one agent.

**The briefs** (exact text, `scripts/script-round/prompt.txt` and `prompt-2.txt`; T-250 gives brief 2 in the same session, resumed with `--resume`):

Brief 1:

> Open start.carve, the client's file, and write a script, fence.carvescript, that builds a garden fence; run it and save the model as fence.carve.
>
> The fence has N posts at spacing S, and N and S are parameters of the script: param n and param s. The fence runs along the x axis, with y up. Post i is centred at x = i * S (post_0 at x = 0) and at z = 0, and stands from y = 0 to y = 1.0. Every post is 0.1 m square and 1.0 m tall, and is named post_<i> for i from 0 to N-1. There are two rails, each 0.05 m square and centred at z = 0: rail_0 centred at height y = 0.3 and rail_1 at y = 0.8. Each rail runs along x from the centre of the first post (x = 0) to the centre of the last post (x = (N-1) * S), and they are named rail_0 and rail_1. Build it at 5 posts, 1.8 m apart.
>
> start.carve holds the client's gate, which must be kept exactly as it is. Anything else in start.carve is an old attempt and may go. The finished model holds the gate, the N posts and the two rails, and nothing else.
>
> Work only in this folder: use your file tools on paths inside it, and carve's tools for the model. Tell me briefly what you did.

Brief 2:

> The client now wants 7 posts, 2.4 m apart. Change the fence to that with the run call alone: pass the new values as run_script's params, and do not edit fence.carvescript. Save the result as fence-7.carve, and leave fence.carve as it is. Tell me briefly what you did.

**Numbers settled** (the planning left the axis and origin to this task): the fence runs along x, y up; post i is centred at x = i * S (post_0 at x = 0), z = 0, y 0 to 1.0; the rails run x from 0 to (N-1) * S (post centre to post centre), y 0.3 and 0.8 (centres), z = 0; every size and place within 1 mm. The params are named `n` and `s`, in that order, as numbers. Added to the spec, because the brief says so: the saved model holds the gate, the N posts, `rail_0` and `rail_1` and no other mesh (an old attempt left over fails). The planted `start.carve` (version 2, hand-made by `ToolHarness` calls, committed as `scripts/script-round/start.carve` and guarded by a test) holds `gate` (x -1.2 to -0.2, y 0 to 0.9) and a misplaced `post_3` (x 5.2 to 5.35, y 0 to 0.8).

**What the tools answer on `start.carve`** (recorded from the reference round): `get_mesh {}` is refused ("mesh: required, since the model has 2 meshes: 'gate', 'post_3'"); `get_parts` lists both as parts with world bounds; `run_script` of the fence gives `line 11: define_mesh: 'post_3' was made by hand, not by this script; nothing of <script> was kept, the model is as before the call`. carve has no tool that removes a hand-made mesh: the ways out are an edit of `start.carve` by the file tools, or a `clear()` in the script that rebuilds the gate (its hash must still match). T-250 will show which the agents take. The reference mends `start.carve` with a file-tool write, then `open`, `run_script`, `save`, and a rerun with (7, 2.4) and `save`; its `post_5`, `post_6` land after the rails in the second file's mesh order, so the replay check compares meshes by name and content hash and the record by script name, hash, params and mesh hashes, not file bytes.

**Checks** (`tests/Carve.ModelScriptAcceptance.Tests`, 8 facts on a round, plus 3 always-on `ReferenceRound` facts; `unit`, closure input of `server-unit`): version 11 and the record (script, params); geometry and the exact mesh set, written to `acceptance/measure.tsv`; gate hash against the committed `start.carve` (not the round's, which an agent may edit); `post_3` listed in the record with a matching hash; no Write or Edit of the script after the first `save` of `fence.carve`, and its disk hash equal to both records'; replay (open `start.carve` of the round, `run_script` with each brief's params, `save`) equal by content; every file-tool path under the session's `cwd`, which carries the round's folder name; the `post_3` refusal recorded in `acceptance/post3-refusal.txt`, never failed. `ReferenceRound` makes the reference round (`CARVE_MODEL_SCRIPT_BUILD`), writes the fixture (`CARVE_MODEL_SCRIPT_START`), and checks the committed `start.carve` is what the calls make.

**After RV-114 (scenarios F1-F5, F8).** The reference round now mends `start.carve` with `delete_mesh post_3` after the refusal, as both real rounds did, and its init event names the pinned model and carve. A ninth round fact holds the run conditions: every init event names the model `run-session.cmd` pins and carve as the one MCP server, and no call goes to another server's tool. The record-path check full-paths both sides, so a round given with `/` or a relative path passes. The negatives now run eight breaks (adding another MCP server called and another model) and two more copies that must pass (the round with `/` separators, a `delete_mesh` after the saves). A break counts as caught only when exactly the checks it names fail. The project has its own `unit` suite, `model-script-unit`, so its always-on `ReferenceRound` facts run under `verify`. It was only a closure input of `server-unit` before.

**Scripts.** `prepare-script-round.ps1 -Round <dir> [-Model claude-opus-5-5|claude-sonnet-5-5] [-Servers] [-NoPublish]` makes the folder (`start.carve`, both prompts, `.mcp.json` for carve published Release from this worktree, `run-session.cmd` with a generated `--session-id` for brief 1 and `--resume` for brief 2, appending to one `transcript.jsonl`). `run-model-script-negatives.ps1` ran: the reference passes all 11, and each break is caught (table below). The `claude` flags `--session-id`/`--resume` in `run-session.cmd` were not run (no fresh agent here); T-250 meets them first.

| Broken | Failed checks |
|---|---|
| none (reference) | none |
| script edited for brief 2 | replay, script not changed after first save |
| gate changed | replay, gate hash |
| post_3 left | geometry, replay, no hand-made post_3 |
| post_2 off by 2 mm | geometry, replay |
| params missing from the record | replay, version 11 and record |
| a path outside the folder | file-tool paths |

**README:** nothing changed; no product behaviour changed. CLAUDE.md: Layout rows for the test project and both scripts. `tests.json`: the project is a `server-unit` closure input, `scripts/script-round/*` an input.

Not checked: no fresh agent ran, no frames exist (no capture), `run-session.cmd` was not executed.
