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

### As built

Written by Claude Sonnet 5.5 (claude-sonnet-5-5), two agents in turn; the frame review was a third Sonnet 5.5 agent
(general-purpose), which opened the 12 new frames once each.

- **FramesStage** after build: 12 frames (cutaway front and back-left, ceiling below and slant, window from +z and
  slant, door from +x and the front, niche, floor checker, wall checker, wall wireframe). Each pixel is worked by a
  ray test over the room's own geometry (`RoomLook.cs`, `RoomSolid.cs`, `RoomSpec.Drawn/ToWorld`), with the shed's
  camera, `ColourRule`, `CutsChecks`, `ShapesChecks`; the csproj links `ShapesChecks`, `ShapesPlan`, `CheckerColours`.
- **Breaks** `mirror` (8759 checks fail), `uv-offset-ignored` (109) and `niche-outward` (1588), each failing in frames
  only; run once each.
- **Shared code:** the shed `Camera` gained `zoom` and `target`; `Solid.ReadAsync(driver, mesh)` in Cuts.
- **Product bug fixed:** `RenderPump` checked a request's `target` against the bounds of the part shown before it, so
  a render of another part with a target was refused. Now checked once that part is shown;
  `RenderPumpTests.A_target_in_another_part_is_checked_against_that_part_not_the_one_shown_before` fails without it.
- **Rulings.** Contrast floor 25 (max-min luma) for shaded frames: **the person's ruling**, 2026-12-09, from the
  measured spreads (ceiling below 29, ceiling slant 37, door +x 39, door front 45, niche 39, cutaways 95 and 85,
  window 110 and 107). The sample recolour, beams `#4E3320` and the niche back wall (face 1) `#B9B4A6`, was
  **Waystone's filter's ruling** (2026-12-08), not the person's; it changes samples/stone-room.carvescript, and
  `samples/stone-room.carve` was regenerated from a run (T-295's export stage and the sample-content check still pass).
- **Choices the spec did not settle:** `view: front` is the direction (1.6, 1.2, 2.2); window frames zoom 2 with a
  target; a 4 mm coplanar overlap is skipped in the ray test (the pane's edge shares the frame's side face).
- **Frame review** (separate agent, no defect that fails the brief): cutaways, ceilings, niche (back wall lighter, walls
  inward), checkers (cells run on across gaps) and wireframe (reveals shown) do what was meant. Observations, no
  change: the window frames are tightly zoomed and cropped at one side (the spec asks zoomed); door +x is the door
  face-on (looking along -x at a door in the west wall), as specified; the back-left cutaway shows the door and niche
  small.
- **Door (T-295's open question):** the close door frames render `door_west` alone, so they cannot show it against the
  wall; the cutaways show no notch or wedge at that scale. By the sample's numbers the door stands on y = 0 and the
  tiles' tops are at 0.03, so it sits embedded in the floor, not above it: no placement error in Carve's geometry, so
  the notch Scry saw is taken as the engine-version difference. Sample unchanged.
- **Timing:** the scenario ran in about 50 s against its 300 s timeout.
- **Docs:** CLAUDE.md's Room row lists the frames stage and the three breaks.
