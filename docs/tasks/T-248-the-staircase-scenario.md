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

### As built

Models: Sonnet 5.5 (`claude-sonnet-5-5`) for both agents and the frame-review subagent.

- `scenarios/Carve.Scenario.Stairs` (`StairsStages.cs` list, `StairsWorld.cs` boxes, ray-test prediction, riser count, breaks; `Stages.cs` the five stages), suite `scenario-stairs` in `tests.json` and `Carve.slnx`, `samples/stairs.carve` (version 11, byte-compared), README sentence on the sample, CLAUDE.md Layout and samples rows. Runs in about 13 s.
- Steps are named `step1`..`stepN` (T-246's sample, by the filter's `str` ruling); the spec's `step0` wording yields to the sample, so the hand edit moves `step1` and the detach is of `step2`.
- **Budget stage, the filter's answer (for the person to confirm or overturn):** few big meshes. A script in the run folder defines three boxes, each subdivided to 98,304 faces (294,912 in all); the refusal names 250,000 faces and its line, and the model is unchanged. It does not use `steps: 50000`: that needs about 41,667 meshes and ran past 600 s, since each statement's cost grows with the number of meshes (run_script of the sample: 250 steps 0.3 s, 500 1.9 s, 1000 6.9 s, 2000 50.2 s). Filed as B-19, off-milestone. `samples/stairs.carvescript` is untouched.
- **Landing colour**: five faces `#4a7a9b`, the +X face left the default grey. The Crate's colour rule reads a coloured +X face 2 or 3 too dark in a channel in the three-quarter view (measured with three colours, and with the prediction taken from the grey +X face of the last step as the Cuts do), past the 2 of `Exact`; no tolerance was loosened, the face is simply predicted as grey. Engine/rule need: `ColourRule.Lit` is off by 2-3 on a coloured +X face at three quarters.
- **Breaks** (`CARVE_STAIRS_BREAK`, scenario side only): `steps-off-by-one`, `wrong-setting`: fail (get_mesh mismatch); `rise-ignored`: fails (1942 checks); `landing-moved`: fails (the saved file differs). The clean run is exit 0. No `breaks.tsv` is committed (other scenarios keep none in the tree).
- **Frame review** (subagent, 8 frames): no defect; steps count right in the side views (4, 8, 12), landing distinct and apart from the stairs; the 12-step frames are the tightest (landing 8 px from the foot, a gap of 0.24). Reopened frames equal the 8-step ones. No choice for the person.
