---
description: >-
  The stone room exported in scene mode is read back through the engine's loader node by node and drawn in Scry from inside
---
# T-295 — The stone room in a game

**Status:** Open

**Pri:** P1

**Milestone:** M-36

**Batch:** — (standalone)

**Depends on:** T-293, T-292

**Verify:** server-unit

## Goal

The stone room reaches a game with the door, the beams and the glass as named nodes. This is proved by reading the
exported file back through Empyrean's own loader, node by node. The person and the frame review then look at it from
inside, in Scry, as a game's own scene would draw it.

## Scope

- **An `ExportStage.cs`** in scenario-room, after the saved stage:
  - `export mode: scene` writes `game/Content/models/stone-room.glb` into the run folder;
  - beside it, `game/Content/` is made a Scry content folder: scenes in `game/Content/scenes/`, each naming the `.glb`,
    with an ambient and a directional light. The scenes are:
    - `inside-window.json`: a camera at eye height (1.6 m), inside the room, looking at the window;
    - `inside-door.json`: the same, looking at the door and the niche;
    - `outside.json`: a camera outside the room, three-quarter view;
  - `render_glb` is compared with `render` from two directions under D-6's frame rule (`ComparisonPng.cs` linked),
    with a control that must fail.
- **Each scene restates the export's materials** in the `MeshInstance`'s `SubmeshMaterials`, one inline lit colour
  (`{ "Color": "#RRGGBB", "Lit": true }`) per material, in the order the file has them.
  - This is the interim for engine need 10 (D-1): a scene file otherwise draws every primitive in the model's first
    material.
  - A scene's hex is a *linear* colour, and carve's colours are sRGB, so each is converted.
  - Read the order and colours from the written `.glb`, not from the export's result line.
- **The Scry look is for review, not a check.** Scry is a user-level MCP server outside this repo, and the queued
  runners cannot reach it.
  - The frame-review agent opens `game/Content` with Scry and renders each scene with `lighting: raster` (repeatable),
    1024 x 576.
  - It saves the frames beside the run's other evidence and judges them against the agreed sketch: the window and door
    where the sketch puts them, the beams overhead, and the colours as the materials.
  - The person's pass looks at the same frames, and may render with traced lighting as well.
  - A scene Scry refuses (a missing resource, a load failure) is a failure of this task.
- **`scripts/run-room-scenario.ps1`**, as `run-parts-scenario.ps1`: the scenario, then the checks. There is no viewer
  step: Scry takes its place.
- **`tests/Carve.RoomLoad.Tests`**, reading `CARVE_ROOM_RUN` and skipped when it is unset:
  - the `.glb` read through `IModelGeometryLoader.Load` with `SplitParts`;
  - every part a node, by name, in pre-order, with its parent and local TRS equal to the part's;
  - `door_west`, `door_west/handle`, `window_north/glass` and the five beams present;
  - the beams sharing one `ParsedPartMesh`, and the tiles with distinct offsets each with their own (engine need 9's
    interim);
  - the merged bounds equal to the model's;
  - no loader warning;
  - `samples/stone-room.carve` compared by content.

  `RunContent.cs` is linked. The tests also hold each scene's `SubmeshMaterials` to the `.glb`'s materials, by
  count, order and colour.
- The suite `scenario-room` runs the script, as the parts suite does. Add the test project to `Carve.slnx` and its
  row to `CLAUDE.md`'s Layout.

## Notes

- `**Verify:**` gets `scenario-room` from T-293, which creates the suite. Planning could not name it, since `cairn lint`
  refuses a suite that `tests.json` does not have yet.

- **Scry as the game** is the person's decision (2026-12-02), replacing the model viewer. Engine need 10 was probed
  that day through Scry 0.2.4, which runs Empyrean 0.137.3, not Carve's pinned 0.129.0. A difference between the
  Scry frames and `render_glb` that comes from the engine version goes to the person, not into a workaround.
- The milestone's item 7: "the exported room read back through the engine's loader, node by node".
- An engine refusal or warning here that the docs did not predict is an engine need for D-1, recorded and put to the
  person, never worked around silently.
- Shares scenario-room with T-294: T-294 adds `FramesStage.cs`, this task adds `ExportStage.cs`, and each adds one
  line in `RoomStages.cs`. A conflict is settled by keeping both sides.
