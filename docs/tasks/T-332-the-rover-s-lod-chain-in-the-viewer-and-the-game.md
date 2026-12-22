---
description: >-
  The rover's LOD chain and collision file exported, each level drawn by the viewer through the engine's LOD group load, and Scry scenes that place the groups at three distances
---
# T-332 — The rover's LOD chain in the viewer and the game

**Status:** Done

**Pri:** P1

**Milestone:** M-12

**Batch:** — (standalone)

**Depends on:** T-330, T-331

**Verify:** viewer-cube, server-unit, scenario-lods, scenario-export, scenario-materials, scenario-parts

(B-53, 2026-12-21: scenario-export, scenario-materials and scenario-parts added, as they run the viewer this task rewrote; the milestone's verify ran all suites.)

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

### As built

Written by an agent on Claude Sonnet 5.5, 2026-12-21.

- **Export stage** (`scenarios/Carve.Scenario.Lods/LodsExport.cs`, after the reopen): `rover-lods.glb` and `rover-lods_collision.glb` into `game/Content/models`, the answer held to six groups, three LODs, the collision file and engine need 14's warning alone; four scenes in `game/Content/scenes` (`near`, `mid`, `far`, `collision`).
- **Viewer** `--lod <n>` (`ViewerOptions`, `ViewerSystem`; `run-viewer.ps1` passes it), tested by `ViewerLodTests` on a two-level fixture. `scripts/run-lods-scenario.ps1` runs the scenario, then the viewer at lod 0, 1 and 2 (front and angle at 512, a `viewer-side` at 2048), then `tests/Carve.LodsLoad.Tests` (10 checks, in `Carve.slnx`). `tests.json` `scenario-lods` runs the script; `CLAUDE.md` has the rows. Nothing was pinned or re-taken: the existing viewer frames and goldens are untouched (`--lod` is off by default).
- **Distances are worked per group.** The engine selects each group by its own bounds (largest side over the view height at the group's centre, 60 degree reference, lens ignored), so one distance cannot put every group at one level. `near` and `mid` are on the plane equidistant from Wheel_FL's centre and the Mast's, at 1.05 and 1.96 m (the middle of Wheel_FL's LOD0 and LOD1 bands; `near` has a 2.2 rad lens, so it is cropped, and its wheels are LOD0 only within about 1.4 m). The checks assert Wheel_FL in the middle of its band and the Mast at the same level there; the other wheels' levels are written in `distance-working.txt`, not asserted. `far` (orchestrator's change) is 9.2 m from the rover-lods group's centre, a 0.45 rad lens: that group (chassis and cab, 2.0 m) measures 0.183, the middle of LOD2, and every group is LOD2; the checks assert that, and rover-lods LOD0 in `near`.
- **The wheel's sides are fitted, not counted.** At 2048 the 24-gon's sagitta is 2 px and a prism seen in perspective has a hull of two caps, so the check fits the silhouette (rays from the wheel's centre, the 160 to 250 degree arc left out for the chassis's shadow) against the projected 8, 16 and 24 sided prisms: rms in px lod0 24 sides 0.69 (16: 2.59), lod1 16 sides 0.70 (24: 3.34), lod2 8 sides 0.73 (16: 13.68).
- **The collision scene draws a viewing copy.** `ModelParts` refuses a file whose parts have no material ("Part 'Chassis' has a mesh but no material"), and the exported collision file has none by design. So the export stage also writes `rover-lods_collision-view.glb`, the same nodes, meshes and buffer with one plain material, and `collision.json` draws that, 2.8 m beside the model; a check holds its nodes, accessors and buffer equal to the exported file's, and the checks of the exported file stay on it. No engine need: a game does not draw its collision file. The model there is not at LOD0 (the camera is 3.9 m off).
- **The mid scene's yellow lens is hidden by geometry.** The lens is a 0.14 m square facing +X at root x about -0.32; the `mid` camera is at x -0.306, about 1.9 m away, in the lens's plane: edge-on, about 0.15 px wide (22 px face-on). It shows in the viewer frames at LOD0 and LOD1. The mirror check (cab right of the lens) runs at LOD0 and LOD1 only: at LOD2 the lamp is dropped.
- **Checked.** Scry renders of `near`, `mid`, `far` and `collision` read in words by a Sonnet reviewer match `distance-working.txt` (near fine wheels, mid 16 sides, far 8 sides with no hub, window or lamp; the proxy follows the chassis, 8-sided wheel hulls and mast, its cab hull blockier than the model's); the viewer frames were reviewed (24, 16, 8 sides; lamp and window dropped at LOD2). The person approved the set (four Scry frames and T-331's LOD1, LOD2 and LOD0 frames) through Waystone.
- **Not checked.** The lug ring was not made out in Scry at `near` (cropped) nor in the viewer at 512 (a plain raised ring, no separate lugs, by the sample's design); no scene shows the rover whole at LOD0; the proxy wheel hulls' sides were not counted in the frame; the rear wheels are hidden in the collision frame.
