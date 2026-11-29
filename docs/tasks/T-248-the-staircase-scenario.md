---
description: >-
  A scenario runs the staircase sample at 4, 8 and 12 steps beside a hand-made landing, seen from two views with every pixel worked from boxes
---
# T-248 — The staircase scenario

**Status:** In Progress

**Pri:** P1

**Milestone:** M-35

**Batch:** — (standalone)

**Depends on:** T-247

**Verify:** server-unit, scenario-stairs

**Perf:** skip: Carve declares no heavy suites

## Goal

On the real `carve`, the staircase sample is shown at three settings of `steps` beside a hand-made mesh that no rerun touches. Each frame is checked pixel by pixel from the boxes, and saved as the committed `samples/stairs.carve`.

## Scope

- **`scenarios/Carve.Scenario.Stairs`**, suite `scenario-stairs` (`regression`, in `tests.json` and `Carve.slnx`), stages in a `StairsStages.cs` list:
  1. **Build.** Copy `samples/stairs.carvescript` into the run folder. `define_mesh` the hand-made `landing`, a box clear of the staircase at 4, 8 and 12 steps in both views and seen in every frame (the agreed sketch is schematic; write the box's numbers down). `run_script` it at the default (8).
  2. **Three settings.** At `params: {steps: 4}`, then 8, then 12, take the right side view (the sketch) and a three-quarter view each: six frames. After each run, `get_mesh` checks the landing is unchanged.
  3. **Hand edit and detach.**
     - `move` a vertex of `step0`, rerun, and check the warning names `step0` and the step is rebuilt.
     - `detach` `step1`, rerun at 8, and check the refusal names `step1` and its line, with the model unchanged.
     - `undo` back.
  4. **Budgets and errors.**
     - `steps: 50000` passes the face budget: check the refusal names it and its line, and that the model is unchanged.
     - A copy of the script with a bad line (in the run folder) gives the line-accurate error.
  5. **Saved.** `save` as version 11 and compare by content with `samples/stairs.carve` (committed here). Reopen and check the frames are byte-identical. Change the run folder's script copy and `open` again: the out-of-date note names it.
- **Pixels**: every pixel of the six frames is worked from the boxes by a ray test. Link the Cuts scenario's `CutsGeometry.cs` or the shed's checks and camera, and the Crate's `ColourRule.cs`, as the other scenarios do. Count each step's riser in the side view.
- **Breaks**: `CARVE_STAIRS_BREAK` on the scenario side only, never in the product: steps off by one, rise ignored, landing moved, and a frame predicted at the wrong setting. Each must fail. Write them to `breaks.tsv`.
- **`CLAUDE.md`**: the scenario's row in the Layout table, and `samples/stairs.carve` and `stairs.carvescript` in the samples row. **`README.md`**: the sample.

## Notes

- **Fills an agent's context with frames**: the frame review is its own subagent, which opens every frame itself. No frame here carries a choice for the person unless the review finds one. If it does, stop and ask.
- `scenario-stairs` does not exist at planning, so `cairn lint` refuses it on this line: add it to `**Verify:**` in the same commit that adds the suite to `tests.json`.
- Size the scenario: if it passes about 120 s on the runners, split its stages into two suites as T-172 did.
- Reads T-246 and T-247's `### As built`.
- **Ask, don't land.** A tolerance or region that a check needs and this file does not give goes back to the person.
- Runs beside T-249. Both add to `Carve.slnx` and `tests.json`: on a conflict, keep both sides.
- Hand off at about 60 tool calls. Rebase (never merge) onto `origin/milestone/M-35`. Run `finish` from inside the worktree and leave the folder.

### Hand-off

Sonnet 5.5 (`claude-sonnet-5-5`), about 44 calls, stopped on a question the spec does not settle.

**Done (committed, builds):** `scenarios/Carve.Scenario.Stairs` (`StairsStages.cs` the list, `StairsWorld.cs` the boxes, ray-test prediction, risers counted from pixels and the `CARVE_STAIRS_BREAK` breaks, `Stages.cs` the five stages), `Carve.slnx`, the `scenario-stairs` suite in `tests.json` (est 60 s), and `scenario-stairs` on `**Verify:**`. The run got through Build, the six frames and the Edit stage (hand edit, detach, undo) to the budget stage with no recorded failure up to there; the checks of those stages were not read from a finished run (no `check(s) failed` summary was ever reached).

**Blocker:** `steps: 50000` (the only way to pass 250,000 faces with this sample: at least 41,667 meshes) does not finish in over 600 s on this machine; the run is stopped by the runner's 300 s limit (exit 124) long before the 120 s the Notes allow. It is the engine, not the scenario: the cost grows with the number of meshes. The spec's budget stage cannot run as written. Options for the person: (a) a copy of the script in the run folder that makes a few meshes with many faces (not `steps: 50000`); (b) the engine's per-statement face count made cheap (an engine need); (c) drop the face-budget refusal from the scenario (unit tests hold it). Nothing was decided.

**Also not settled:** the spec names `step0`/`step1`; the sample names steps `step1`..`stepN`, so the scenario edits `step1` and detaches `step2`.

**Left:** the budget stage; `samples/stairs.carve` (copy the run folder's `stairs.carve` after a clean run; the scenario compares bytes, it holds `"script": "stairs.carvescript"` since it is saved beside the script copy); the four breaks run and `breaks.tsv` (not written); the frame review subagent; README and CLAUDE.md (Layout row, samples row); `cairn lint`, `verify`, `finish`. No image was opened.
