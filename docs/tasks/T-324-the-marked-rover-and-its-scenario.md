---
description: >-
  The rover marked with its sockets and pivots through the tools, seen in the agreed frames, saved as samples/rover-marked.carve, exported and read back
---
# T-324 — The marked rover and its scenario

**Status:** Open

**Pri:** P1

**Milestone:** M-13

**Batch:** — (standalone)

**Depends on:** T-321, T-322, T-323

**Verify:** server-unit, scenario-parts

## Goal

M-9's rover reaches a game file with its attachment points and turning axes marked through carve's own tools, and
every marker is seen where the geometry says it is.

## Scope

- **A new scenario, `scenarios/Carve.Scenario.Sockets`**, joining `Carve.slnx`. Its suite is `scenario-sockets`
  (`regression`) in `tests.json`, and it is run by `scripts/run-sockets-scenario.ps1` in the manner of
  `run-parts-scenario.ps1`.
  - It links `RoverSpec.cs` and `RoverSpec.Model.cs`, and the Parts scenario's build. It builds the rover through the
    tools as scenario-parts does, then marks it through the tools alone.
  - Don't change scenario-parts' own stages.
- **The marks** (the person, 2026-12-15). Positions in each part's local space are worked from `RoverSpec`'s
  envelopes and written into a `MarkSpec.cs` apart from the product.
  - Sockets:
    - `Lamp_Beam` on `Lamp`, at its front face's centre, facing +x;
    - `Seat` in `Cab`, offset toward +z, so the rover is no longer left-right symmetric;
    - `Hitch` on `Chassis`, at its rear (-x) at axle height.
  - Pivots:
    - `Mast` about +y, free;
    - each of `Wheel_FL`, `Wheel_FR`, `Wheel_RL` and `Wheel_RR` about its axle (+z local), free;
    - `Lamp` about z with limits -30 to 45 degrees. `Lamp` is marked `moves`.
- **Before writing any check**, work out every marker's projected position in each frame from `MarkSpec` and the
  shared camera (`CameraPixels.cs`): the tripod ends, the axis ends, the arc and each label.
  - Put any overlap or crowding to the person in **one** question, with the measured positions.
  - Don't move a view or drop a marker to dodge one. That is the filter's ruling and M-9's lesson.
- **Frames** (agreed 2026-12-15; frame 7 as Waystone's filter ruled, for the person to confirm). All are on the shaded
  look, at the scenario's fixed size:
  1. `sockets-front`: the corner front, the whole rover, `sockets: true`.
  2. `sockets-back`: the corner back. The Seat's side is the mirror guard, so a mirrored camera fails it.
  3. `sockets-top`: `+y`. The Mast's axis is a dot and the wheel axes are lines.
  4. `sockets-side`: `+z`. The wheel axes are dots and the Lamp's arc is seen whole.
  5. `sockets-lamp`: `target` the Lamp, zoom 3. The arc and `Lamp_Beam`'s tripod.
  6. `sockets-seat`: `target` the Cab, zoom 3. The Seat is seen through the body.
  7. `marked-plain-front`: the marked rover without `sockets`, byte for byte equal to the unmarked rover (the same
     build before any mark) from the same corner view. Marking adds no geometry and changes no pixel.
  8. `reopened-front`: frame 1 again after `save` and `open`, byte for byte equal to frame 1.
- **Every pixel check is worked from the geometry and the marks** (the shared camera and the Crate's `ColourRule.cs`,
  linked). Each tripod arm has its colour near its projected end and each axis has cyan along it, as T-323's checks
  do. Labels are present.
  - Every frame has a positive check.
  - `CARVE_SOCKETS_BREAK` breaks it on the scenario side only: `mirror`, `seat-side`, `arc-reversed`,
    `socket-in-world` (the position read as model space) and `pivot-dropped`. Each must fail, with a break table.
- **The sample:**
  - The scenario saves `samples/rover-marked.carve`. It is new, and `samples/rover.carve` stays byte for byte as it
    is.
  - It is kept byte for byte equal to what the scenario saves, and compared with `MarkSpec` by content.
  - The scenario then exports it to `game/Content/models/rover-marked.glb` in the run folder.
- **Load checks, in a new `tests/Carve.SocketsLoad.Tests`** (reading `CARVE_SOCKETS_RUN`, skipped when unset; the last
  step of the suite, as `Carve.PartsLoad.Tests` is):
  - the `.glb` read through `IModelGeometryLoader.Load` with `SplitParts`: every part node as before, plus `Lamp` now
    a node, with no warning;
  - `SocketNodeProbeTests`' claim held on this file (the socket nodes absent from the split load, engine need 11);
  - the `.glb`'s JSON read by T-322's helper: every socket node's name, parent and transform, and every pivot's extras,
    equal to `MarkSpec` by value.
- **`CLAUDE.md`:** layout rows for the scenario, the load tests and the script, and the sample in the `samples/` row.
- **`guide/`:** the parts page names the marked rover as the worked sample.

## Notes

- **This is the milestone's content task.** It builds and checks the agreed frames, which fills an agent's context.
  Plan two agents (Sonnet 5.5): the build, the marks and the checks, then a frame-review agent that opens the frames
  itself and opens new goldens.
- **Pins:**
  - `samples/rover.carve` and the `RoverSpec` guards in `tests/Carve.PartsLoad.Tests` must not change.
  - scenario-parts' frames stay byte-identical.
  - Ask before re-taking anything else.
- No sound or motion is added, so the frames and the person's look at them are the whole review.
- Add `scenario-sockets` to this file's `**Verify:**` line in the commit that adds it to `tests.json` (it is not a suite at planning, so lint refuses it now).
