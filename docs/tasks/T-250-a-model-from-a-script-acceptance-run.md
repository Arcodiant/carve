---
description: >-
  Fresh agents on Opus 5.5 and Sonnet 5.5 write a fence script from a brief, then meet a changed brief by parameters alone
---
# T-250 — A model from a script acceptance run

**Status:** Done

**Pri:** P1

**Milestone:** M-35

**Batch:** — (standalone)

**Depends on:** T-248, T-249, T-261

**Verify:** server-unit

**Perf:** skip: Carve declares no heavy suites

## Goal

Two fresh agents each write a fence script from brief 1 and meet brief 2 by parameters alone, through an ordinary client, and T-249's checks pass on both rounds.

## Scope

- **Round 1**, on Opus 5.5 (`claude-opus-5-5`) and **round 2**, on Sonnet 5.5 (`claude-sonnet-5-5`). Each uses `prepare-script-round.ps1` and runs exactly as T-249's `### As built` fixes it: model pinned, strict MCP config, `--tools "Read,Write,Edit"` held to the round folder, prompts on stdin. The run conditions are this task's stop list. A change to any of them goes back to the person before the round.
- Run T-249's checks on each round folder (`CARVE_MODEL_SCRIPT_RUN`), and keep each folder under `artifacts/` with the transcript, `acceptance/` numbers and the two saved files.
- **Render** each round's `fence.carve` and `fence-7.carve` front and three-quarter through the scenario harness's Acceptance scenario route or the staircase scenario's camera, not a throwaway script. A frame-review subagent opens them.
- **Report**, in `### As built`, for each round:
  - calls, `help` calls, errors met (and whether the `post_3` refusal was met and how it was handled);
  - whether the script used params, a loop and a `fn`;
  - what the agent found unclear.
  Name the product problems found as candidate follow-on tasks for the person. Do not reserve them.

## Notes

- **A real run fills an agent's context.** Do not combine this with code changes. If a round shows a product fault, stop and report; do not fix it here.
- A failed check is reported as it stands. Loosening a check or rerunning with changed conditions is the person's call.
- Hand off at about 60 tool calls (a round takes many). Run `finish` from inside the worktree and leave the folder.

### As built

Orchestrated by Claude Opus 5.5 (`claude-opus-5-5`), in one agent. Round 1 ran on `claude-opus-5-5` and round 2 on `claude-sonnet-5-5`, each read from its transcript's init event and pinned with `--model`. The run conditions are T-249's, unchanged: `prepare-script-round.ps1` (carve published Release from this worktree to `%TEMP%\carve-m35-t249\carve`), `--strict-mcp-config`, `--tools "Read,Write,Edit"`, prompts on stdin. The rounds ran in `%TEMP%\carve-m35-t250\round-1` and `round-2` and are kept, with `transcript.jsonl`, `acceptance/` and the saved files, in `artifacts/T-250/round-1` and `round-2`.

**`run-session.cmd`** ran as built (brief 1 with `--session-id`, brief 2 with `--resume`, one `transcript.jsonl`, empty `stderr.txt`); no fix was needed. One effect of it, recorded and not changed: `--resume` starts a new carve server, so brief 2 begins on an empty model. Both agents ran brief 2's `run_script` into it, saw the gate missing from the result, then `open`ed `fence.carve` and reran.

**Ruling (2026-11-29, through `mcp__waystone__review`; the answer did not say it was the filter's, so it is taken as the person's).** Round 1 first failed one check, the replay. T-249 wrote it before `delete_mesh` existed and expected an agent to mend `start.carve` with its file tools. Round 1's agent cleared `post_3` with `delete_mesh` instead. The question and both options are in `artifacts/T-250/round-1/q1-replay-check.md`. **The answer: A.** The replay now repeats any `delete_mesh` the transcript made before its first `run_script`, and is still compared by content. That is its own commit. The same commit fixes the `post_3` refusal record, which is a record and not a check: it read "met" for any agent that called `help scripts`, because that topic quotes the refusal. It now reads error results only, and the reference transcript marks its error results to match. `run-model-script-negatives.ps1` still catches all six breaks, and the reference passes.

**Ruling (the person's, 2026-11-29, RV-114 scenarios F1): only a good run counts.** The replay check repeats every `delete_mesh` made before the agent's first `run_script` that succeeded; a refused run keeps nothing, so it does not end the window. The check reads each call's result from the transcript and skips a `run_script` whose result is an error. The reference round now takes that path (refused, `delete_mesh post_3`, run again), so `run-model-script-negatives.ps1` fails without the ruling's window.

**Checks:** 11 of 11 pass on both rounds, after the ruling. Neither round met the `post_3` refusal.

**Round 1 (Opus 5.5).** 14 tool calls across both briefs (8 and 8 turns, 25 s each), 1 `help` call (`scripts`), and 1 error: an `undo` in brief 2 ("nothing to undo"), on the fresh server.
- Brief 1: `open`, `help scripts`, one `Write` of the script, `delete_mesh post_3`, `run_script {n:5, s:1.8}`, `check`, `save`.
- Brief 2: `run_script {7, 2.4}` and `save` on the empty model (no gate), a failed `undo`, `open fence.carve`, the run again, `save` over `fence-7.carve`, `get_parts`.
- The script uses params, a `for` loop over posts and another over the rails (from a list `ys`), and `fn box`.
- Unclear to it: that a resumed session had lost the model.

**Round 2 (Sonnet 5.5).** 15 tool calls (11 and 6 turns, 19 s and 12 s), 1 `help` call (`scripts`), and no errors.
- Brief 1: `open`, `help scripts`, one `Write`, `delete_mesh post_3`, `run_script` with no params (the defaults 5 and 1.8, recorded as params), a trial `run_script {3, 2.5}` then `undo`, `check gate`, `render`, `save`.
- Brief 2: as in round 1 but with no `undo`: the run on an empty model, `get_parts`, `open fence.carve`, the run again, `save`.
- The script uses params, a `for` loop, `fn corners`, and an `if n > 1` guard for the rails.
- Unclear to it: the same lost model.

**Frames.** The Acceptance scenario got a new step for this run, `FenceStep.cs`, which runs when `CARVE_MODEL_SCRIPT_RUN` is set. It draws `fence.carve` and `fence-7.carve` with `render` at 512, from the front (0, 0, 1) and from the staircase scenario's three-quarter direction (0.6, 0.35, 1). Copies of the frames are in each round's `acceptance/frames/`. Round 2's four frames are byte-equal to round 1's. A frame-review subagent opened the four and found them all as meant, with no defect:
- 5 and 7 posts, evenly spaced;
- two rails at about 0.3 and 0.8, ending at the end posts;
- the gate left of `post_0`, with its gap.

It noted that at 512 px the frames cannot confirm the cross-sections; the 1 mm checks do. None of the frames carries a choice, so nothing went to the person. The scenario has no goldens.

**Candidate follow-on tasks for the person** (not reserved):
1. `help scripts` uses this round's own names in its example ("line 12: define_mesh: 'post_3' was made by hand ... or was made by fence.carvescript"), so it tells the agent the planted fault. Give it a neutral example. Both agents read it first and went straight to `delete_mesh`, so this run cannot tell whether an agent would find the fault unaided.
2. A carve server that starts empty gives no sign of it: `run_script` on an empty model succeeds silently. The agents saw it only from the missing gate. A note in the run result when no file is open would help, as would `--resume` keeping the model, which is a harness matter.

**README:** nothing changed; no product behaviour changed. CLAUDE.md: the Acceptance scenario's Layout row names the fence step.
