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
