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

### As built

Run on Sonnet 5.5 (`claude-sonnet-5-5`), one agent.

**What is there.** `scenarios/Carve.Scenario.Finish` (`FinishStages`, `CrateStage`, `RoverStage`, `ExportStage`, `FinishWorld`, `FinishJudge`), `tests/Carve.FinishLoad.Tests` (9 checks), `scripts/run-finish-scenario.ps1` (viewer on `crate.glb` and `rover.glb`, each with `viewer-front` and `viewer-angle`), suite `scenario-finish` in `tests.json` and the Verify line, CLAUDE.md rows. 20 frames: per model and state, front-right, back-left, corner (zoom 6; crate: the top corner at the right silhouette, rover: the chassis front corner by the front-left mudguard), `normals`, wireframe.

**Checks.** Shaded frames: every fourth pixel the ray test is sure of (itself and four neighbours show one face) equals `ColourRule` at the interpolated corner normal, with corner normals worked again from `get_mesh` and the hard edges `set_shading` reports (angle-weighted over faces joined across non-hard edges), luma spread 25 (background included), a mirror told. Quads whose corner normals differ are accepted on either diagonal. Normals look: the raw (un-normalised) interpolated normal, probes away from spikes. Wireframe: long edges in sight drawn, face middles the fill. After frames differ from before by at least 150 pixels. `render_glb` against `render`: 0 px differ at both views of both models; the control (finished model against the pre-finish file) fails D-6's rule (rover 9.6 %). Breaks all fail: mirror 34 checks, no-mudguard-instance 4, soft-rims 8, before-as-after 18.

**Departures from the Scope.** The Cuts ray test and `PartsWorld.cs` are not linked: smooth interpolated normals and the mudguard instances needed an own triangle ray test and a `get_parts` placement (`FinishWorld`). The viewer's crate frames are judged by light and shade only (the crate is uncoloured). Measured, not ruled: smooth low-albedo faces are allowed 5 (`#3C3C3C`) and 4 (`#4B5320`) levels, base 3 (flat T-94 ruling: 4 and 2). Crate-before corner frame was moved to the silhouette corner because a corner on the view's diagonal is a flat grey frame (luma spread 15, no mirror told). The normals look colours the un-normalised interpolated normal, and its spikes cover about half the rover's face middles, so those probes are skipped.

**Frame review.** One sonnet subagent opened all 20 frames once, per frame: no defect, nothing mirrored, before/after visible, mudguards present; the tyres read paler after (smooth shading, matched by the pixel check); rover-after-normals is the least tidy (dense spikes). Frames are from a local run of the committed code (the verify ran elsewhere); copies are in `G:\My Drive\artifacts\carve\M-14\T-317\frames\`.

**The person.** Waystone round 1 (T-315's three departures: Mast and Lamp hardened, the lip's 36 edges, no added levels, and the smooth low-albedo tolerance) was declined: no answer, not the filter's. Nothing was changed; the three departures and the tolerance stand until answered.

Not checked: the person's view of the frames; the normals look's smooth interior beyond spike-free probes; the crate viewer's order.
