---
description: >-
  The stone room exported in scene mode is read back through the engine's loader node by node and drawn in Scry from inside
---
# T-295 — The stone room in a game

**Status:** In Progress

**Pri:** P1

**Milestone:** M-36

**Batch:** — (standalone)

**Depends on:** T-293, T-292

**Verify:** server-unit, scenario-room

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
- **Each scene draws the room through `ModelParts`**: `{ "Model": "models/stone-room.glb" }` with
  `"initialisers": ["ModelParts"]` on the room's entity.
  - The engine spawns one child entity per glTF node, each primitive in the file's own material, with nothing
    restated in the scene. Probed on carve's four-colour cube, 2026-12-02 (D-1, row 10).
  - Never a `MeshInstance` naming the `.glb`: that draws every primitive in the first material.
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

  `RunContent.cs` is linked. The tests also hold each scene to the form above: one `ModelParts` entity naming the
  room's `.glb`, and no `MeshInstance` naming it.
- The suite `scenario-room` runs the script, as the parts suite does. Add the test project to `Carve.slnx` and its
  row to `CLAUDE.md`'s Layout.

## Notes

- `**Verify:**` gets `scenario-room` from T-293, which creates the suite. Planning could not name it, since `cairn lint`
  refuses a suite that `tests.json` does not have yet.

- **Scry as the game** is the person's decision (2026-12-02), replacing the model viewer. `ModelParts` was
  suggested on Empyrean-Issues#94 and probed that day through Scry 0.2.4, which runs Empyrean 0.137.3, not Carve's pinned 0.129.0. A difference between the
  Scry frames and `render_glb` that comes from the engine version goes to the person, not into a workaround.
- The milestone's item 7: "the exported room read back through the engine's loader, node by node".
- An engine refusal or warning here that the docs did not predict is an engine need for D-1, recorded and put to the
  person, never worked around silently.
- Shares scenario-room with T-294: T-294 adds `FramesStage.cs`, this task adds `ExportStage.cs`, and each adds one
  line in `RoomStages.cs`. A conflict is settled by keeping both sides.

### As built

Built by Claude Sonnet 5.5 (claude-sonnet-5-5), one agent, with two Sonnet 5.5 frame-review subagents.

- **`ExportStage.cs`** (after `SavedStage`): `export mode: scene` into `game/Content/models/stone-room.glb` (a clean report, 117 nodes, "a node for each part"); `game/Content/scenes/inside-window.json` (camera 1.6 m at (3, 1.6, 3), yaw 18.4, looking at the window), `inside-door.json` (camera (2, 1.6, 3.8), FOV 1.9 rad, door left and niche right), `outside.json` (camera (-4.5, 4, -4.5), yaw -131, the north and west faces); each has an ambient (0.5) and a shadowed directional light and one `ModelParts` entity with `"initialisers": ["ModelParts"]`. `render_glb` against `render` from `-z` and `-x`, orthographic, under D-6's frame rule: 0 differing pixels both; the control (the file from the north against the model from the west) fails (51,284 pixels). `differences.tsv` and `compare/` triptychs in the run folder. `ComparisonPng.cs`, `CrateBuild.cs` and `CameraPixels.cs` are linked.
- **`tests/Carve.RoomLoad.Tests`** (7 checks, skipped when `CARVE_ROOM_RUN` is unset), **`scripts/run-room-scenario.ps1`** (no viewer step), `Carve.slnx`, `tests.json` (`scenario-room` runs the script; new inputs), `CLAUDE.md` Layout rows. The model compared against is the scenario's saved `stone-room.carve` (itself byte-compared with the sample by the scenario); `Write` is given each file's own folder, as it relativises the script path.
- **Choices the spec did not settle.** Views `-z` and `-x` (the window and door faces) are the two directions. Camera angles were worked from the sketch; the first `outside` yaw faced away and drew black (found by the review, fixed). The check on the frame rule's rows is read from `differences.tsv`.
- **Scry review** (Sonnet 5.5 subagents, raster, 1024x576, all three scenes load and draw, no Scry refusal). Scry returns inline PNGs only, so **no frame files were saved**; the person's pass must render them again (open `<run>/game/Content`, run 7 was the last). Findings on the final scenes, not fixed here (they are the model's, T-293, or Scry's engine version, so they go to the person): the window and door sit where the sketch puts them, colours read as the materials, the beams show as notches along the wall top; but (1) the door's bottom edge floats above the wall base with a small notch under it from outside, and a black wedge shows at the bottom-left beside the door from inside; (2) the niche is barely readable from inside; (3) the floor shows a few long lines but no readable 12 x 8 grid at that distance (the gap is 0.02 m); (4) no handle visible from outside (it is on the room side, as built). Not judged: whether (1) is geometry or Scry 0.137.3 against Carve's 0.129.0.
- **Surprise.** `render` and `render_glb` of a part-only model (no current mesh) log `fail: RenderSystem ... The current mesh could not be put in the scene: NullReferenceException at MeshReport.Create` per call; the frames still draw and the run passes. Not filed.
- **Docs.** Nothing needed: the guide already says `mode: scene` and `ModelParts`; no help text changed.
- **Not checked**: traced lighting; a pixel look by me (the review is by subagents' words).
