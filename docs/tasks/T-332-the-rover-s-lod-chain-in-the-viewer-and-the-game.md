---
description: >-
  The rover's LOD chain and collision file exported, each level drawn by the viewer through the engine's LOD group load, and Scry scenes that place the groups at three distances
---
# T-332 — The rover's LOD chain in the viewer and the game

**Status:** In Progress

**Pri:** P1

**Milestone:** M-12

**Batch:** — (standalone)

**Depends on:** T-330, T-331

**Verify:** viewer-cube, server-unit, scenario-lods

## Goal

The exported rover's LOD chain is shown loaded by the engine: the viewer draws each level through `LodGroups`, and
Scry scenes place the rover's groups at three distances, so the engine's own selection picks LOD0, LOD1 and LOD2.

## Scope

- **An export stage** in scenario-lods, after the reopen. It exports `samples/rover-lods.carve` into
  `game/Content/models/rover-lods.glb` and `rover-lods_collision.glb` in the run folder. The answer is held to:
  - six groups (`rover-lods`, `Mast`, four wheels), each with three levels;
  - the collision file named;
  - the moving-parts warning of engine need 14, and no other warning.
- **The viewer** (`spikes/Carve.ModelViewer`) gets `--lod <n>`. It loads with `ModelLoadOptions.LodGroups` and
  draws level n of every group (each level is already in root space), and nothing else of the file. A file with no
  groups is an error.
  - Its `view.json` lists each group and its level's triangles.
  - The fixture test in `tests/Carve.ModelViewer.Tests` covers the option, with a small two-level fixture.
- **`scripts/run-lods-scenario.ps1`**, as `run-parts-scenario.ps1`:
  - the scenario;
  - the viewer with `--sky` at `--lod 0`, `1` and `2`, front and angle;
  - then the checks of a new `tests/Carve.LodsLoad.Tests`, which read `CARVE_LODS_RUN` and are skipped when it is
    unset.
- **The checks:**
  - groups by name, through `IModelGeometryLoader.Load` with `SplitParts` and `FindLodGroups`, with no warning;
  - each level's triangles against the sample's `LodTriangles`;
  - `Mast_LOD2` holds the mast only;
  - the collision nodes by name, each resolving to a hull within 256 points;
  - `samples/rover-lods.carve` equal by content;
  - the viewer frames:
    - by hue: the yellow lens at LOD0 and LOD1 and not at LOD2;
    - by the wheel's outline: 24, 16 and 8 sides, counted from the silhouette's corners in the side frame;
    - by order: the cab right of the mast, which a mirrored view fails.
- **Scry scenes** in `game/Content/scenes/`: `near.json`, `mid.json` and `far.json`.
  - Each holds six `LodGroup` entities (`"models/rover-lods.glb#<stem>"`, all at the origin, since the levels are
    in root space), a camera, the ambient light and the sun, with no `MeshInstance` (as scenario-room's scenes).
  - Each camera distance is worked from the engine's default thresholds (0.5, 0.25, 0.125 of screen height, at its
    fixed 60° reference) and the rover's height, so each scene falls in the middle of its level's band. Write the
    working into the run folder.
  - Plus `collision.json`, which draws `rover-lods_collision.glb` with `ModelParts` so the proxy can be seen against
    the model.
- **Docs:** `CLAUDE.md`'s *Layout* rows (the load tests, the run script, the viewer option) and the README's run
  scripts, if it lists them.

## Notes

- **Makes the milestone's game-side proof.** A frame review agent draws the four Scry scenes with the Scry MCP
  (`open` the run's `game/Content`, then `render` each scene). It reports which level each shows, by the wheel's
  sides and the lamp, and that they are LOD0, LOD1 and LOD2. The frames go into the review artefacts.
  - Every M-3 to M-36 export was proven only in the viewer stand-in. This is the first proof that the engine's own
    selection switches Carve's levels. The person looks at the Scry frames.
  - Switching in motion (hysteresis, popping) is the engine's, not Carve's. No real-time pass is planned. If the
    person wants one, it is theirs to ask.
- **Not design-heavy.** Plan Sonnet or Opus, one agent for the code and the checks, and the frame review as its own
  agent.
- **Pins:** the viewer's existing frames for the crate, the rover and the materials scenarios (`--lod` is new and
  off by default). Ask before re-taking any.
- **`scenario-lods` is not in `tests.json` at planning** (T-331 adds it), so it could not stand in `**Verify:**` then: add it to this task's `**Verify:**` line as soon as the suite exists.

### Hand-off

Written by an agent on Claude Sonnet 5.5, 2026-12-21, at the checkpoint (code committed and `cairn task T-332 verify` PASS; the Scry review, the person's review, `### As built` and `finish` are left).

**Done.** Export stage (`scenarios/Carve.Scenario.Lods/LodsExport.cs`, after the reopen): `rover-lods.glb` and `rover-lods_collision.glb` into `game/Content/models`, the answer held to six groups, three LODs, the collision file and the one engine-need-14 warning; four scenes in `game/Content/scenes` (`near`, `mid`, `far`, `collision`). Viewer `--lod <n>` (`ViewerOptions`, `ViewerSystem`; `run-viewer.ps1` passes its value) with `ViewerLodTests` and a two-level fixture. `scripts/run-lods-scenario.ps1` (viewer at lod 0, 1, 2: front and angle at 512, a `viewer-side` at 2048). `tests/Carve.LodsLoad.Tests` (9 checks, in `Carve.slnx`). `tests.json` `scenario-lods` now runs the script; the `**Verify:**` line has `scenario-lods`; `CLAUDE.md` rows (the load tests, the script, the viewer option).

**Left.** (1) The Scry frame review: a Sonnet subagent opens `game/Content` of a run folder (`artifacts/scenarios/lods/<n>` in the worktree, or the copy in `G:\My Drive\artifacts\carve\M-12\T-332\round-1\game-Content`), renders near, mid, far and collision, and reports each wheel's sides and the lamp per scene; compare with `distance-working.txt` after, not before. Needs the Scry MCP (not tried yet). (2) The `mcp__waystone__review` (approve), one set of at most 8: four Scry frames, the T-331 512 comparison frames of LOD 1 and LOD 2 and one LOD 0 frame, wording as the brief says. (3) `### As built`, `cairn lint`, `finish`. (4) Re-copy the Scry frames to the round-1 folder before `finish`.

**Departures and findings to put in As built.**
- The scene distances are worked per group, not from the rover's height. The engine selects each group by its own bounds, so the rover's height would put Wheel_FL at LOD1 or LOD2 in the "near" scene. The cameras sit on the plane equidistant from Wheel_FL's centre and the Mast's, at 1.05, 1.96 and 3.9 m from both (the middle of Wheel_FL's band), with a wide lens in `near` (2.2 rad, since the LOD measure ignores the field of view). The checks assert Wheel_FL in the middle of its band and the Mast at the same level. By the rule, the `rover-lods` group (chassis and cab, 2.0 m) is LOD0 in `near` and `mid` and LOD1 in `far`; other wheels are written in `distance-working.txt`, not asserted. These are the engine's selection by size, so expect the Scry frames to show a chassis group a level finer than the wheels in `far`.
- The wheel's sides are not counted from silhouette corners: at 2048 the 24-gon's sagitta is 2 px and the silhouette of a prism seen in perspective is a hull of two caps. The check fits the silhouette (rays from the wheel's centre, dark grey, the arc 160 to 250 degrees left out because the chassis's shadow classifies dark) against the hull of the projected 8, 16 and 24 sided prisms. rms in px: lod0 24 sides 0.69 (16: 2.59), lod1 16 sides 0.70 (24: 3.34), lod2 8 sides 0.73 (16: 13.68).
- The mirror check (cab right of the lens) runs at LOD0 and LOD1 only: at LOD2 the lamp is dropped and the mast has no colour to read.
- Nothing was pinned or re-taken. The existing viewer frames and goldens are untouched (`--lod` off by default).

**Checked.** `cairn task T-332 verify`: VERIFY PASS (viewer-cube, server-unit, scenario-lods and the rest). Frames: none opened by me yet. Files written outside the worktree: `G:\My Drive\artifacts\carve\M-12\T-332\round-1` (viewer frames, distance working, wheel outline, export answer, `game-Content`).

**Update (Claude Sonnet 5.5, 2026-12-21).** The orchestrator's `far` change is in (commit 3122b326: far at 9.2 m from the rover-lods group's centre, lens 0.45 rad; every group LOD2, rover-lods measure 0.183; the checks assert it and rover-lods LOD0 in near). Suite re-run (run folder `artifacts/scenarios/lods/3`) and copied to round-1. Scry renders of near, mid and far match `distance-working.txt` (near wheels fine-faceted and the frame cropped, mid 16 sides, far 8 sides with no hub, window or lamp); frames in round-1/scry. **Stopped:** `scenes/collision.json` does not render: Scry says `Part 'Chassis' has a mesh but no material, and no fallback material was given` (the collision file's parts carry no material and a scene's `ModelParts` has no fallback field). The person's review is not asked, `### As built` not written, no `finish`.
