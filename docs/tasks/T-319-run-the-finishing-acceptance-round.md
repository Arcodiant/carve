---
description: >-
  A fresh agent on a pinned model finishes an unseen grey-box prop through carve alone, and the round is checked and its frames reviewed
---
# T-319 — Run the finishing acceptance round

**Status:** In Progress

**Pri:** P1

**Milestone:** M-14

**Batch:** — (standalone)

**Depends on:** T-318, T-317

**Verify:** server-unit

## Goal

M-14's claim is shown: a fresh agent finishes a hard-surface prop so it reads as more than a grey box, and the round passes T-318's checks.

## Scope

- Make the round with `scripts/prepare-finish-round.ps1` at an absolute path outside `artifacts/`, with the model the person names at dispatch (default `claude-sonnet-5-5`), and run `run-session.cmd`.
- Run T-318's checks on the round folder (`CARVE_FINISH_ACCEPTANCE_RUN`) and keep `acceptance/numbers.tsv` and `plant.txt`.
- Draw the saved planter with `render` from the front and three-quarter, and the exported file with `render_glb`, for the person's frame review. Use the Acceptance scenario's frame step if it fits, or add a step there in the form of T-250's `FenceStep.cs`, with no comparison.
- Write the outcome into M-14's file under a dated note: pass or fail by check, the plant met or not, the model, and what the transcript shows the agent struggled with (by tool call).
- A failing check is not loosened. It goes back to the person with the numbers (*Ask, don't land*).

## Notes

- **A real run fills an agent's context**: this task is the run alone.
- Depends on T-317 so the round runs on everything M-14 lands, last.
- Files owned: the round folder (outside the repo), M-14's file's outcome note, and any frame step added to the Acceptance scenario.
- Run `finish` from outside the worktree.
