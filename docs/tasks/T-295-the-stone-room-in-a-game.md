---
description: >-
  The stone room exported in scene mode is read back through the engine's loader node by node and shown by the viewer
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
exported file back through Empyrean's own loader, node by node, and by drawing it.

## Scope

- **An `ExportStage.cs`** in scenario-room, after the saved stage:
  - `export mode: scene` writes `game/Content/models/stone-room.glb` into the run folder;
  - `render_glb` is compared with `render` from two directions under D-6's frame rule (`ComparisonPng.cs` linked),
    with a control that must fail.
- **`scripts/run-room-scenario.ps1`**, as `run-parts-scenario.ps1`: the scenario, then the viewer on the content folder
  with `--sky` (two frames), then the checks.
- **`tests/Carve.RoomLoad.Tests`**, reading `CARVE_ROOM_RUN` and skipped when it is unset:
  - the `.glb` read through `IModelGeometryLoader.Load` with `SplitParts`;
  - every part a node, by name, in pre-order, with its parent and local TRS equal to the part's;
  - `door_west`, `door_west/handle`, `window_north/glass` and the five beams present;
  - the beams sharing one `ParsedPartMesh`, and the tiles with distinct offsets each with their own (engine need 9's
    interim);
  - the merged bounds equal to the model's;
  - no loader warning;
  - `samples/stone-room.carve` compared by content.

  `RunContent.cs` and `FramePixels.cs` are linked.
- The suite `scenario-room` runs the script, as the parts suite does. Add the test project to `Carve.slnx` and its
  row to `CLAUDE.md`'s Layout.

## Notes

- `**Verify:**` gets `scenario-room` from T-293, which creates the suite. Planning could not name it, since `cairn lint`
  refuses a suite that `tests.json` does not have yet.

- The milestone's item 7: "the exported room read back through the engine's loader, node by node".
- An engine refusal or warning here that the docs did not predict is an engine need for D-1, recorded and put to the
  person, never worked around silently.
- Shares scenario-room with T-294: T-294 adds `FramesStage.cs`, this task adds `ExportStage.cs`, and each adds one
  line in `RoomStages.cs`. A conflict is settled by keeping both sides.
