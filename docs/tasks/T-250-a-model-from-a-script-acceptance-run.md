---
description: >-
  Fresh agents on Opus 5.5 and Sonnet 5.5 write a fence script from a brief, then meet a changed brief by parameters alone
---
# T-250 — A model from a script acceptance run

**Status:** In Progress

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
