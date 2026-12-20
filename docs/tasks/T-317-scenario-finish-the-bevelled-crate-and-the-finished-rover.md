---
description: >-
  scenario-finish shows the crate and the rover before and after finishing, exported and drawn by the viewer and render_glb, with its load checks
---
# T-317 — scenario-finish: the bevelled crate and the finished rover

**Status:** In Progress

**Pri:** P1

**Milestone:** M-14

**Batch:** — (standalone)

**Depends on:** T-315

**Verify:** core-unit, server-unit, scenario-finish

## Goal

M-14's content is seen as a game would see it. The crate and the rover are finished through the tools, compared before and after in Carve's render, exported, and drawn by the viewer and by `render_glb` with normals that match.

## Scope

- **New scenario `scenarios/Carve.Scenario.Finish`** (joins `Carve.slnx`), stages in `FinishStages.cs`, each its own file:
  - **`CrateStage.cs`**: the crate built by `CrateBuild` (linked), frames `crate-before-*`, then finished by the calls `FinishSamplesTests` makes (T-315), frames `crate-after-*`, saved and compared by content with `samples/crate-bevelled.carve` (copied beside the scenario);
  - **`RoverStage.cs`**: `samples/rover.carve` opened, frames `rover-before-*`, then finished as T-315's sample (mudguards included), frames `rover-after-*`, saved and compared by content with `samples/rover-finished.carve`;
  - **`ExportStage.cs`**: both exported into `game/Content/models/` of the run folder. `render_glb` is compared with `render` front-right and back-left under D-6's frame rule (`ComparisonPng.cs` linked from the Orcward scenario), with a control that must fail it.
- **Frames**, per model, before and after each (the agreed sketch, 2026-12-15):
  - front-right three-quarter;
  - back-left three-quarter;
  - close on a corner (zoom 6): a crate corner, and the rover's chassis front corner with its mudguard;
  - smooth with the hard rims, the `normals` look;
  - the wireframe.

  The rover is asymmetric (the cab forward, the mast aft), so a mirrored frame fails. For the crate, hold its handles' side.
- **Viewer**: `scripts/run-finish-scenario.ps1` runs the scenario, then the viewer on its content folder with `--sky` (`viewer-front`, `viewer-angle` for each model), then the checks, as `run-parts-scenario.ps1` does.
- **Load checks, `tests/Carve.FinishLoad.Tests`** (reads `CARVE_FINISH_RUN`, skipped when unset; a skipped check fails the script):
  - each `.glb` read through `IModelGeometryLoader.Load` with no warning. The rover with `SplitParts`: the four mudguards present by name, the mudguard instances on one glTF mesh where D-2's export rule shares them;
  - triangle counts equal Carve's;
  - every corner normal equal to Carve's `Shading` within 1e-4 (M-18);
  - a flat face beside a hard-rimmed round keeps its face normal at its corners;
  - the viewer frames by hue and order (as `PartsLoad` does);
  - both samples compared by content.
- **Pixels worked from the geometry**: the Parts scenario's world placement (`PartsWorld.cs`, linked) with the Cuts ray test and `ColourRule.cs`; shading sampled near the corners of faces as well as their middles; each shaded frame holds a luma spread of at least 25 (M-42).
- **Breaks**, scenario side, `CARVE_FINISH_BREAK`: `mirror`, `no-mudguard-instance` (a mudguard predicted without its turn), `soft-rims` (the predicted normals with the rims soft), `before-as-after`. Each must fail.
- `tests.json`: suite `scenario-finish` (`regression`), run by the script; once it is in `tests.json`, add it to this task's `**Verify:**` line (it cannot be named before it exists: `cairn lint`). CLAUDE.md: rows for the scenario, the script and the load checks.
- Work each check against the geometry before running the real product (M-4, M-9). Look at every frame yourself.

## Notes

- **Many new frames, a real run and a viewer**: plan two agents. The first builds the scenario, checks and script. The second runs it and reviews the frames.
- The goldens for these frames land on the review of the subagent that checks the frames. Its reviewer opens every new frame.
- No sound, motion or feel is added, so no listening or real-time pass is planned. The person sees the finished rover and crate in the frame review.
- **Bound by:** the agreed sketch and the rulings of 2026-12-15. A threshold not ruled goes back to the person once measured.
- Files owned: everything under `scenarios/Carve.Scenario.Finish/`, `tests/Carve.FinishLoad.Tests/`, `scripts/run-finish-scenario.ps1`, and additions to `Carve.slnx`, `tests.json` and CLAUDE.md. A conflict that only adds keeps both sides.
- Run `finish` from outside the worktree.
