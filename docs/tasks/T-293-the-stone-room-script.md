---
description: >-
  samples/stone-room.carvescript builds the stone room from its part functions, and scenario-room runs it, checks its tree, reruns one function and saves it
---
# T-293 — The stone room script

**Status:** In Progress

**Pri:** P1

**Milestone:** M-36

**Batch:** — (standalone)

**Depends on:** T-290, T-291, T-284, T-285, T-286

**Verify:** core-unit, server-unit, scenario-room

## Goal

The agreed stone room comes from one script with its part functions, in Carve alone. A new scenario runs it, holds its
tree to a spec worked apart from the product, reruns it with one function changed, and saves it as a sample.

## Scope

- **`samples/stone-room.carvescript`**, LF line ends. The script declares these part functions:
  - `wall(...)`: a `wall` call;
  - `window(width, height, mullions = 1)`: the frame swept round the opening and the mullions as prisms, with a
    `glass` child `pane(width, height)`;
  - `door(width, height)`: a prism slab, with a `handle` child swept along a bent path;
  - `niche(width, height, depth)`: an inward `prism` box;
  - `beam(length)`;
  - `tile(size)`;
  - `boards(...)`: the ceiling slab.

  It places them as the agreed sketch (below), the tiles each with `uv_offset` equal to their position on x and z, so
  the floor's UVs run on across tiles.
- **Colours.** Flat face colours (`set_colour` in the bodies): stone grey walls, darker floor, brown beams and door,
  pale blue glass, iron handle. No textures: M-37 sizes them and M-38 makes glass.
- **`scenarios/Carve.Scenario.Room`** (joins `Carve.slnx`, a `regression` suite `scenario-room` in `tests.json`, a
  Layout row in `CLAUDE.md`), stages in `RoomStages.cs`, each a class in its own file:
  1. **Build**: the sample copied into the run folder and run. `RoomSpec.cs` holds the tree worked apart from the
     product: names, parents, translations, `instance_of` (beam_2..5 of beam_1, every tile of tile_0_0,
     `window_north/glass`, `door_west/handle`), the counts and bounds of each owner mesh. It is checked against
     `get_parts` and `get_mesh`, and `check` must be silent on every mesh, the niche's included.
  2. **Rerun**: the run's copy with `beam`'s depth changed, rerun. `rebuilt` names the five beams only, every beam
     instance's bounds follow, and the model equals a run of the edited script from `clear`. Then `undo`.
  3. **Refused**: a placement with scale [-1, 1, 1] in a copy is refused, naming the fix, and keeps nothing.
  4. **Saved**: saved as `samples/stone-room.carve` (version 13), compared byte for byte with the committed sample,
     reopened.
- `CARVE_ROOM_BREAK` on the scenario side (`beam-not-instanced`, `tile-offset-ignored`, `glass-misnamed`), each
  failing.
- **The suite.** `scenario-room` does not exist at planning, and `cairn lint` refuses an unknown suite. Add it to the
  `**Verify:**` lines of T-293, T-294 and T-295 in the same commit that adds it to `tests.json`.
- **Docs**: a worked section in [guide/scripts.md](../../guide/scripts.md) pointing to the sample, and the `samples/`
  row of `CLAUDE.md`.

## Notes

- **The agreed layout** (the person, 2026-12-02), in metres, y up:
  - Interior x 0..6, z 0..4, 3.0 high. Walls 0.4 thick outside it.
  - North wall (z -0.4..0): a window centred at x = 2.0, 1.2 wide, sill 1.0, 1.4 tall.
  - West wall: a door centred at z = 2.8, 1.0 wide, 2.1 tall.
  - East wall: a niche opening centred at z = 1.2, 0.8 wide, sill 1.0, 1.0 tall, filled by `niche(0.8, 1.0, 0.4)`
    inward.
  - Floor: 12 x 8 tiles `tile(0.48)` at 0.5 m pitch, y 0..0.03.
  - Five beams 0.20 x 0.25 at x = 1..5, y 2.75..3.0, running z 0..4.
  - Ceiling boards y 3.0..3.1.
  - `door_west` is `keep`.
- **The tree**: `room` > `shell` > {`walls` > {wall_north, wall_south, wall_east, wall_west}, `floor` > tiles,
  window_north, door_west, niche_east}, and `room` > `ceiling` > {ceiling_boards, beam_1..beam_5}.
  - The `shell` empty is the planner's addition to the agreed tree, so that `render part: shell` draws everything but
    the ceiling for T-294's cutaways. It is not yet confirmed by the person; confirm it before landing.
- Compute every number in `RoomSpec.cs` before writing a check around it (M-4, M-9: checks that could never pass).
- Measure the run's time. Read B-19's figures against about 120 parts; if the build stage passes 60 s, say so to the
  person.

### As built

Built by Claude Sonnet 5.5 (claude-sonnet-5-5), one agent.

- **`samples/stone-room.carvescript`** (LF): part functions `group` (empty parts), `stone_wall`, `pane`, `window(width, height, mullions = 1)`, `handle`, `door`, `niche`, `beam`, `tile`, `boards`; 116 parts as the sketch, with `shell`. Colours are literals inside the bodies (a body sees no top-level `let`); a fn may not call a tool, so a pure `fn rect(...)` makes outlines and each body calls `set_colour(faces: {"where": "all"})`. West and east walls, the door and the niche are turned a quarter (rotation [0, -0.7071, 0, 0.7071]). Run in 0.47 s (B-19 is far below 60 s).
- **Choices the spec did not settle.**
  - `shell`: kept, **the person's answer** (Waystone review, 2026-12-08: A).
  - The wall part is `stone_wall`, not `wall`: a part named as a tool and calling it in its body is refused as placing itself (T-288's check). Not filed; D-8 may want to say so.
  - Frame section 0.06 wide inward of the opening, 0.04 deep; one mullion 0.04 wide; pane 0.01 thick centred in the frame; door handle a 0.03 square swept (0,0,0), (0,0,-0.07), (-0.12,0,-0.07) on the room side; boards cover the walls' outer extent (-0.4..6.4 by -0.4..4.4).
- **Product change (needed for `check` silent).** `check` warned of UV overlap on every placed mesh: T-290's join dropped the tiling mark T-298 gave `prism`/`wall`/`sweep`. `ScriptPlacements` now marks a part's mesh tiling when all its body's meshes are (kept through a rerun's record), with a test in `RunScriptPartTests`. Nothing was loosened.
- **`rebuilt` is seven names, not five: Waystone's filter's ruling (2026-12-08), for the person to confirm or overturn.** The spec's "names the five beams only" predates T-291's ruling A (a key whose body placed children runs its body again, child keys kept), so `window_north` and `door_west` are listed though unchanged. The stage asserts exactly those seven, that their children are under `kept`, that the four meshes are byte-unchanged, and the model equals a run from `clear` (saved bytes equal). Option 2 (change T-291) was not filed.
- **Scenario `scenarios/Carve.Scenario.Room`** (slnx, Layout row, suite `scenario-room` in `tests.json`, added to the `**Verify:**` lines of T-293, T-294, T-295): `BuildStage`, `RerunStage`, `RefusedStage`, `SavedStage`, each its own file; `RoomSpec.cs` (tree worked from the sketch, with world bounds from a hand-written quarter-turn rule), `RoomWorld.cs`. A placement is owned by the script file that made it, so the refused stage edits the run's own copy and restores it (a second copy file is refused at line 73 as `room` is not its own). `CARVE_ROOM_BREAK` `beam-not-instanced`, `tile-offset-ignored`, `glass-misnamed` each fail (two fail on the following `check`/lookup of an absent name, one on the notes).
- **Saved**: `samples/stone-room.carve` (`"carve": 13`) is what the scenario saves, byte for byte.
- **Docs**: `guide/scripts.md` worked paragraph; `CLAUDE.md` Layout row and the `samples/` row.
- **For T-294 / T-295.** Parts: `room` > `shell` (render `part: shell` = all but the ceiling) and `ceiling`; owners are `tile_0_0`, `beam_1`; `window_north/glass`, `door_west/handle`, `niche_east` (inward, interior). The run folder holds `stone-room.carvescript`; add frame stages after `SavedStage`, or before it (the model is the room after any stage but the undone rerun). No textures: colours are flat face colours (stone #8A8D91, floor #55575B, oak #7A5230, glass #A9D4EA, iron #2B2B2E).
- **Not checked**: no frame was taken (T-294's); nothing was run through `export`.
