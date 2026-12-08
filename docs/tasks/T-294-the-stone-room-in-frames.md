---
description: >-
  scenario-room shows the stone room in cutaways, from below and close on its window, door and niche, every pixel worked from the geometry
---
# T-294 — The stone room in frames

**Status:** In Progress

**Pri:** P1

**Milestone:** M-36

**Batch:** — (standalone)

**Depends on:** T-293

**Verify:** server-unit, scenario-room

## Goal

The stone room can be looked at the way a game will show it, from inside, and every frame is checked against the
geometry, with a check that a wrong camera or a mirrored view fails.

## Scope

- **`FramesStage.cs`** in scenario-room, after the build stage. Its frames:
  - **Cutaways**: `render part: shell` from a high front three-quarter direction and from a high back-left one, showing
    the floor tiles, the window in the far wall, the door and the niche from inside.
  - **Ceiling from below**: `render part: ceiling`, view `-y` and a low slant, showing the five beams under the boards.
  - **Close frames**:
    - `window_north` with its glass, zoomed, from inside (direction +z, toward the wall's inner face) and at a slant;
    - `door_west` with its handle, from +x and from the front;
    - `niche_east` alone, from inside, showing its inward walls.
  - **Checker look**: on `floor` from above, the cells running on across tile gaps (`uv_offset`), and on `wall_north`
    from inside.
  - **Wireframe**: on `wall_north`, showing the window opening's reveals.
- **Every probe** is worked from the geometry by the Cuts ray test, with the shed's camera, the Crate's `ColourRule.cs`
  and the `CutsChecks.cs`, `ShapesChecks.cs` rules linked as scenario-shapes links them.
  - Each frame has a check that a mirrored or turned camera fails, which is why the window and door are off-centre.
  - Each shaded frame has a contrast check (M-42).
- **Breaks** added to `CARVE_ROOM_BREAK`: `mirror`, `uv-offset-ignored` and `niche-outward`, each failing in frames.
- **Frame review**: a separate agent looks at every frame itself, and the goldens are opened on that review.

## Notes

- `**Verify:**` gets `scenario-room` from T-293, which creates the suite. Planning could not name it, since `cairn lint`
  refuses a suite that `tests.json` does not have yet.

- The person agreed the layout and the cutaway approach: no new render camera; the walls and floor are drawn without
  the ceiling from a high angle, and the ceiling from below (2026-12-02).
- Name the shared frame rules at the start (the line rule, narrow faces, in sight) from a measured frame of this room,
  not by eye (M-10: the line rule took four rounds). A threshold the spec does not settle goes back to the person.
- This task draws many frames. Keep it apart from the script work (T-293). If the suite's time passes two thirds of
  its timeout, ask before splitting it by stage, as scenario-patina is split.

### Hand-off

Claude Sonnet 5.5 (claude-sonnet-5-5), first agent, stopped at the call checkpoint (about 60 calls). Not verified, not finished.

- **Done (uncommitted work now committed, WIP):** `scenarios/Carve.Scenario.Room/FramesStage.cs` (after `BuildStage` in `RoomStages.cs`), `RoomLook.cs` (lattice ray test over the room's own geometry, colour rule, checker, wireframe presence, contrast, coplanar-overlap skip), `RoomSolid.cs` (world solid from get_mesh placed by `RoomSpec`), `RoomSpec.cs` (`Is`, `Drawn`, `ToWorld`); csproj links `ShapesChecks.cs`, `ShapesPlan.cs`, `CheckerColours.cs`. 12 frames: cutaway front and back-left, ceiling below and slant, window from +z and slant (zoom 2, target), door from +x and the front view, niche, floor checker, wall checker, wall wireframe.
- **Shared code touched:** `Carve.Scenario.Shed/ShedGeometry.cs` `Camera` gains `zoom` and `target` (render's re-framing about the target: eye = look + unit * (distance + |look|)); `Carve.Scenario.Cuts/CutsGeometry.cs` `Solid.ReadAsync(driver, mesh)`.
- **Product bug fixed:** `RenderPump` checked a request's `target` against the bounds of the previously shown part (a render of `window_north` with a target right after `niche_east` was refused). Now checked only once the requested part is shown. No unit test yet (the scenario covers it); add one in server-unit.
- **Sample change (the filter's ruling, Waystone 2026-12-08, for the person to confirm):** beams `#4E3320` (darker oak), niche back wall (face 1) `#B9B4A6`. `samples/stone-room.carvescript` edited; **`samples/stone-room.carve` NOT yet regenerated** (the saved stage will fail its byte-compare until the run's `stone-room.carve` is copied over it; check `Carve.Scenario.Room` run folder `stone-room.carve`, and that T-293's `"carve": 13` holds). T-295/T-296 frames that show beams or the niche change.
- **Measured luma spreads after the recolour (floor pending, the person decides; filter said not to set 30 or 40):** cutaway front 95, back-left 85, ceiling below 29, ceiling slant 37, door +x 39, door front 45, niche 39, window from +z 110, window slant 107. Current `RoomLook.ContrastFloor = 40` is a placeholder and fails ceiling below, ceiling slant, door +x and niche; bring these figures with a recommended floor (about 25-29 clears all; door +x clears without a view change) to the person via Waystone, then set the constant.
- **Run 5 of the scenario printed the contrast lines but I did not read its failure list;** re-run `pwsh scripts/run-scenario.ps1 room` and read `check(s) failed`. Before the recolour, the only non-contrast failures were window-slant probes on the frame's x = 2.6 side face (the pane's edge is coplanar with it); a 4 mm coplanar skip was added and not yet seen to clear them.
- **Left:** regenerate `samples/stone-room.carve`; get the floor decided and set; run the three breaks (`mirror`, `uv-offset-ignored`, `niche-outward`) and see each fail in frames (none run yet); `tests.json` timing (suite run was about 55 s wall); rebase onto `origin/milestone/M-36` (T-295 landed `ExportStage.cs`, slnx/tests.json/CLAUDE.md rows: keep both); docs row in CLAUDE.md for the new files; frame review by a separate agent over all frames (not started; 0 images opened by me), including, as the orchestrator asked, the door's bottom edge against the floor and wall opening and the niche (T-295's Scry review suspected the door floats above the wall base; by the sample's numbers the door stands on y = 0, tiles top at 0.03, so a notch is not expected from Carve's geometry; unconfirmed); `cairn task T-294 verify`, `cairn lint`, `finish`.
- **Surprise:** `view: front` is the direction (1.6, 1.2, 2.2), not (1, 1, 1); the checker's tile UVs run backward in x (u = 0.99 - x) but continuous across gaps because the offset is a whole unit per two tiles.
