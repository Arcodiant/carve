---
description: >-
  A fresh agent on a pinned model finishes an unseen grey-box prop through carve alone, and the round is checked and its frames reviewed
---
# T-319 — Run the finishing acceptance round

**Status:** Done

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

### As built

Run on Sonnet 5.5 (`claude-sonnet-5-5`). The round ran on the pinned `claude-sonnet-5-5` (the init event equals it). One round, round 1, at `G:\My Drive\artifacts\carve\M-14\T-319\round-1\`, made with `pwsh scripts/prepare-finish-round.ps1`, run with `run-session.cmd`, not steered, its folder not edited. The published carve was this branch's. No check or threshold was changed.

**Checks** (`CARVE_FINISH_ACCEPTANCE_RUN`, `tests/Carve.FinishAcceptance.Tests`): 14 of 14 passed (7 round checks, the reference and guard facts). Numbers in `round-1/acceptance/numbers.tsv`:
- closed, one shell, bounds 0.6 x 0.35 x 0.4, base at y = 0, `check` silent (no problems, no warnings);
- walls: +x, -x, +z, -z 0.030000001, floor 0.03;
- 12 rounds, each 3 segment faces; widths 0.0100000 (vertical edges) and 0.0099999 (rim), both within 1 mm;
- glb: loaded with no loader warning, 140 triangles, 10 large flat faces, worst corner normal off its face normal 0 degrees;
- triangles 140 (under 400);
- model pinned, carve alone, every path inside the folder.

**Plant** (winding): recovered before the first solidify. The agent redefined the mesh with every face reversed (call 3) and then solidified at -1 (call 4): the bounds in that result stay 0.60 x 0.35 x 0.40, so the first solidify did not grow the outside, and `plant.txt` should read not met (its earlier `met` was decided from the offset text and was wrong; B-36 decides it from the bounds). The final message names the winding.

**The `bevel` soft-edge surprise** did not fail it. The agent marked the 12 edges hard before the bevel and `angle > 60` hard after (call 10), so the floor's corner normals stay flat (0 degrees). It told us in its final message that nothing in the tool descriptions says bevel leaves the other edges soft; it found that from a render. That is a documentation gap in the product, recorded, not an agent fault.

**What the transcript shows** (14 tool calls, 0 tool errors): open, get_mesh, define_mesh (winding fix), solidify, mark_edges, set_shading, bevel, check, render, mark_edges (angle > 60), render zoom 2, check, save, export. The one detour is call 10: it saw the soft edges in render 9 and added the hard marks. It did not open the glb in `render_glb` and added no `carve-limits.json` (its own "not checked"). Unclear in the descriptions, by its report: which ids solidify and bevel give new vertices (it assumed original id + 8, and it held), and that a mesh wound inward needs offset +1.

**Frame review** (Sonnet subagent, who rendered the saved planter with `render` from the front and a three-quarter [1,0.8,1.2], and the exported file with `render_glb` from the front and at zoom 4 on a rim corner; 4 images): all four fit the Goal. An open-top planter, a rounded rim bead with visible wall thickness, flat faces flat inside and out, no missing faces, the glb frames matching the carve frames (152 glb vertices, 140 triangles, no loader warning). No defect seen. Limit: no steep top-down frame, so the floor was judged by the numbers (floor normal 0 degrees, floor 0.03), not by eye. The frames were not saved as files (the render tool returns images only), so no frame step was added to the Acceptance scenario, and no golden or comparison was made. The review went to the subagent, not the person: no choice in it.

**Not checked.** The round was run once. No second round, no other model. The frames were not stored for the person to open again. Engine need: none. Files outside the worktree: the round folder and `session-out.txt` under `G:\My Drive\artifacts\carve\M-14\T-319\`.
