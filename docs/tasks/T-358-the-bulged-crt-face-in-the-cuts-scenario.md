---
description: >-
  scenario-cuts builds the CRT face through the tools, bulges its glass 4 mm, checks the depth and the fixed rim after save and reopen, and shows it in five frames worked from the geometry
---
# T-358 — The bulged CRT face in the Cuts scenario

**Status:** In Progress

**Pri:** P1

**Milestone:** M-45

**Batch:** — (standalone)

**Depends on:** T-357

**Verify:** scenario-cuts

## Goal

On the real `carve`, the CRT face is built and its glass bulged 4 mm with the rim fixed. The depth and the rim hold
after a save and a reopen. The bulge is seen in five frames whose every pixel is worked from the geometry.

## Scope

- **`scenarios/Carve.Scenario.Cuts/BulgeStage.cs`**, one line in `CutsStages.cs` after `TessellateStage`.
  - It builds `samples/crt-face.carve` through the tools, with the call sequence in T-357's `### As built`.
  - It checks the build:
    - the deepest vertex's offset along `bulge`'s reported axis is 0.004 within 1e-6 m;
    - every rim vertex and every vertex outside `glass` is unmoved bit for bit (from `get_mesh` before and after);
    - UVs and colours are kept;
    - `check` is silent.
  - It saves into the run folder and compares by content with `samples/crt-face.carve` (copied beside the scenario,
    as the Cuts scenario copies `boulder.carve`).
  - It reopens, and the same checks hold.
- **Frames** (as agreed in M-45's sketch). Each frame's pixels are worked from `get_mesh` by the Cuts ray test
  (`CutsGeometry.cs`), with the shed's camera, the Crate's `ColourRule.cs`, and `CutsChecks.cs`:
  1. `bulge-crt-shaded`: shaded from the three-quarter view, with the orange +x side in sight. It is held to a luma
     spread of at least 25 over sure face pixels (`RoomLook.ContrastFloor`'s rule; link or restate it in
     `CutsChecks.cs`).
  2. `bulge-crt-profile`: a grazing view from +x, zoomed on the glass. The silhouette rises above the rim line by
     the predicted number of pixels at three probes along it, worked from the geometry, with a flat-glass control
     that must fail.
  3. `bulge-crt-wireframe`: the lattice edges.
  4. `bulge-crt-checker`: the checker look, with the cells continuous across the glass (UVs kept).
  5. `bulge-crt-rim`: close on one rim corner, the fixed rim against the moved interior. The rim's own pixels are
     predicted, and so is the drop from the interior to the rim edge.
- **The wireframe rule** (ruled by the person at planning, 2026-12-18). Lattice edges may use M-41's 3/4-coverage
  allowance. Every other edge is held to the plain `ShedChecks.Line`. Move `TessellateStage`'s private
  `ThreeQuarters` rule into `CutsChecks.cs`, so this stage and T-359's share one copy. The stage prints how many
  edges needed the allowance.
- **A mark not symmetric about the view**: the orange +x side, with a check that a mirrored camera fails (the M-2
  and M-10 lesson).
- **Breaks** under a new `CARVE_CUTS_BREAK`, set on the scenario side only. Each must fail, and the results go in a
  table in the run folder:
  - `bulge-flat`: the glass predicted flat;
  - `bulge-sign`: the depth's sign flipped in the prediction;
  - `bulge-rim-moved`: one rim vertex predicted moved 1 mm.
- **Docs**: update `CLAUDE.md`'s `Carve.Scenario.Cuts` row with the stage.
- **Time**: measure scenario-cuts' run time before and after. If it is past two thirds of its timeout, ask the
  person before splitting the suite or raising the timeout.

## Notes

- **Ruled by the person at planning (2026-12-18):**
  - the sketch: sizes, colours and the five frames;
  - the contrast floor on shaded frames;
  - the wireframe allowance for lattice edges.
- **This task owns the shared helpers** T-359 reuses: the bulge probes, the contrast check, and `ThreeQuarters` in
  `CutsChecks.cs`. Write their names under `### As built`. T-359 depends on this task, so they do not collide.
- **Every frame has a positive pixel check, and every new check a break shown failing** (lesson of M-1, M-4 and
  M-42). A check that cannot fail goes back as a finding, not a pass.
- **Frame work fills context fast.** Plan a separate frame-review agent from the start (lesson of M-6, M-7 and
  M-21). Sonnet builds; a fresh agent reviews the frames.
- **Ask, don't land.** A tolerance, a probe's target, or a frame the sketch did not agree goes back to the person.
  So does any wish to replace a Done-when check with a proxy.

### As built

Built by Sonnet 5.5 (2026-12-20, two sessions). Files in `scenarios/Carve.Scenario.Cuts/`: `BulgeStage.cs` (build, numbers, dressing, `check`, 116 hard edges, the five frames, break table `bulge-breaks.md` in the run folder, save, byte compare with `samples/crt-face.carve`, reopen), `BulgeProbes.cs`, `CutsChecks.cs`, one line in `CutsStages.cs`; csproj copies the sample and links `CheckerColours.cs`; `tests.json` inputs; `CLAUDE.md`'s Cuts row. T-357's `### As built` is corrected: the sample's box is Core's `Primitives.Box`, built in the scenario by `define_mesh`, not `primitive`.

**Shared helpers for T-359** (`CutsChecks`): `ThreeQuarters` (moved from `TessellateStage`), `ContrastFloor` and `Contrast`, `Noted(Action)` (runs a check, takes its failures back, returns the count: the control helper), `Lit(hex, normal, Camera, point)` (the colour at a point, see below), a `Look` overload that gives the colour function the hit point. `BulgeProbes.cs`: `BulgePatch` (`Predicted(after, BulgeBreak)`, `Numbers`, `Silhouette`, `Boundary`, `Wire(frame, camera or View, solid, lattice, what)` returning lattice, allowed and plain counts, `ReadUvsAsync`, `DressingAsync`, `SilentAsync`, `Bounds`, `LineLift`), `BulgeBreak` (None, Flat, Sign, RimMoved), `CARVE_CUTS_BREAK` read by `BulgePatch.Selected`.

**Causes found.**
- *Rim camera, 1.5 px:* not `ViewFraming`/`Camera`. The wireframe draws each edge lifted off its faces along the mean of their normals (`LookMeshes.Lifted`, `LineLift` 0.004 in drawn units, 0.76 mm here). At zoom 8 that is whole pixels, more the further the edge is from the target. `Wire` now lifts the same way: the rim frame goes from 158 edge failures to 0. Product behaviour as designed; no engine need.
- *Two +y slab pixels 3 off the colour rule:* the model used one view vector for the specular, the renderer uses the eye-to-point vector under perspective. On the slab's +y face (a grazing view, a dark face where the specular is most of the variation) the pixel moves from (53,60,73) to (52,59,71) along it. `CutsChecks.Lit(..., camera, point)` works the specular (and the sky's) from the eye to the point, the light staying on the camera's axis. The limit stays 2; the earlier note that a per-point eye "fits worse" was wrong.
- *Wireframe:* the camera moved, no rule loosened. Wireframe frame direction (1, 0.8, 0.5): 3,737 lattice edges, 34 on the 3/4 allowance, none failing, 4 plain edges. Rim frame direction (1, 0.9, 0.7), zoom 8, target (0.14, 0.1, 0.011): 333 lattice edges (5 on the allowance), the corner's one plain edge. Only one plain edge exists at the corner in sight, so the frame asks for at least 1 (an own limit of mine, not the spec's).
- *Sample compare (settled by the person's ruling):* the `tessellate` tool reads `max_edge` as a float (0.01 arrives as 0.00999999978), `BulgeSamplesTests` used the double 0.01, and the box's 0.30 m edge sits on that boundary (1,288 against 1,406 new vertices). The samples were rebuilt: `BulgeSamplesTests.Cut` tessellates with `(double)(float)maxEdge` (a comment says why), for both `crt-face.carve` and `key-top.carve`, and both were regenerated with `CARVE_WRITE_BULGE_SAMPLES=1`; the depth, rim, unchanged-vertex and `check`-silent assertions pass unchanged. Filed as off-milestone bug B-39 (Minor): the tools' numbers are read as floats where `bulge` reads doubles.

**Frames** (as agreed in M-45's sketch). Each frame's pixels are worked from `get_mesh` by the Cuts ray test
  (`CutsGeometry.cs`), with the shed's camera, the Crate's `ColourRule.cs`, and `CutsChecks.cs`:
  1. `bulge-crt-shaded`: shaded from the three-quarter view, with the orange +x side in sight. It is held to a luma
     spread of at least 25 over sure face pixels (`RoomLook.ContrastFloor`'s rule; link or restate it in
     `CutsChecks.cs`).
  2. `bulge-crt-profile`: a grazing view from +x, zoomed on the glass. The silhouette rises above the rim line by
     the predicted number of pixels at three probes along it, worked from the geometry, with a flat-glass control
     that must fail.
  3. `bulge-crt-wireframe`: the lattice edges.
  4. `bulge-crt-checker`: the checker look, with the cells continuous across the glass (UVs kept).
  5. `bulge-crt-rim`: close on one rim corner, the fixed rim against the moved interior. The rim's own pixels are
     predicted, and so is the drop from the interior to the rim edge.
- **The wireframe rule** (ruled by the person at planning, 2026-12-18). Lattice edges may use M-41's 3/4-coverage
  allowance. Every other edge is held to the plain `ShedChecks.Line`. Move `TessellateStage`'s private
  `ThreeQuarters` rule into `CutsChecks.cs`, so this stage and T-359's share one copy. The stage prints how many
  edges needed the allowance.
- **A mark not symmetric about the view**: the orange +x side, with a check that a mirrored camera fails (the M-2
  and M-10 lesson).
- **Breaks** under a new `CARVE_CUTS_BREAK`, set on the scenario side only. Each must fail, and the results go in a
  table in the run folder:
  - `bulge-flat`: the glass predicted flat;
  - `bulge-sign`: the depth's sign flipped in the prediction;
  - `bulge-rim-moved`: one rim vertex predicted moved 1 mm.
- **Docs**: update `CLAUDE.md`'s `Carve.Scenario.Cuts` row with the stage.
- **Time**: measure scenario-cuts' run time before and after. If it is past two thirds of its timeout, ask the
  person before splitting the suite or raising the timeout.

## Notes

- **Ruled by the person at planning (2026-12-18):**
  - the sketch: sizes, colours and the five frames;
  - the contrast floor on shaded frames;
  - the wireframe allowance for lattice edges.
- **This task owns the shared helpers** T-359 reuses: the bulge probes, the contrast check, and `ThreeQuarters` in
  `CutsChecks.cs`. Write their names under `### As built`. T-359 depends on this task, so they do not collide.
- **Every frame has a positive pixel check, and every new check a break shown failing** (lesson of M-1, M-4 and
  M-42). A check that cannot fail goes back as a finding, not a pass.
- **Frame work fills context fast.** Plan a separate frame-review agent from the start (lesson of M-6, M-7 and
  M-21). Sonnet builds; a fresh agent reviews the frames.
- **Ask, don't land.** A tolerance, a probe's target, or a frame the sketch did not agree goes back to the person.
  So does any wish to replace a Done-when check with a proxy.

### As built

Built by Sonnet 5.5 (2026-12-20, two sessions). Files in `scenarios/Carve.Scenario.Cuts/`: `BulgeStage.cs` (build, numbers, dressing, `check`, 116 hard edges, the five frames, break table `bulge-breaks.md` in the run folder, save, byte compare with `samples/crt-face.carve`, reopen), `BulgeProbes.cs`, `CutsChecks.cs`, one line in `CutsStages.cs`; csproj copies the sample and links `CheckerColours.cs`; `tests.json` inputs; `CLAUDE.md`'s Cuts row. T-357's `### As built` is corrected: the sample's box is Core's `Primitives.Box`, built in the scenario by `define_mesh`, not `primitive`.

**Shared helpers for T-359** (`CutsChecks`): `ThreeQuarters` (moved from `TessellateStage`), `ContrastFloor` and `Contrast`, `Noted(Action)` (runs a check, takes its failures back, returns the count: the control helper), `Lit(hex, normal, Camera, point)` (the colour at a point, see below), a `Look` overload that gives the colour function the hit point. `BulgeProbes.cs`: `BulgePatch` (`Predicted(after, BulgeBreak)`, `Numbers`, `Silhouette`, `Boundary`, `Wire(frame, camera or View, solid, lattice, what)` returning lattice, allowed and plain counts, `ReadUvsAsync`, `DressingAsync`, `SilentAsync`, `Bounds`, `LineLift`), `BulgeBreak` (None, Flat, Sign, RimMoved), `CARVE_CUTS_BREAK` read by `BulgePatch.Selected`.

**Causes found.**
- *Rim camera, 1.5 px:* not `ViewFraming`/`Camera`. The wireframe draws each edge lifted off its faces along the mean of their normals (`LookMeshes.Lifted`, `LineLift` 0.004 in drawn units, 0.76 mm here). At zoom 8 that is whole pixels, more the further the edge is from the target. `Wire` now lifts the same way: the rim frame goes from 158 edge failures to 0. Product behaviour as designed; no engine need.
- *Two +y slab pixels 3 off the colour rule:* the model used one view vector for the specular, the renderer uses the eye-to-point vector under perspective. On the slab's +y face (a grazing view, a dark face where the specular is most of the variation) the pixel moves from (53,60,73) to (52,59,71) along it. `CutsChecks.Lit(..., camera, point)` works the specular (and the sky's) from the eye to the point, the light staying on the camera's axis. The limit stays 2; the earlier note that a per-point eye "fits worse" was wrong.
- *Wireframe:* the camera moved, no rule loosened. Wireframe frame direction (1, 0.8, 0.5): 3,737 lattice edges, 34 on the 3/4 allowance, none failing, 4 plain edges. Rim frame direction (1, 0.9, 0.7), zoom 8, target (0.14, 0.1, 0.011): 333 lattice edges (5 on the allowance), the corner's one plain edge. Only one plain edge exists at the corner in sight, so the frame asks for at least 1 (an own limit of mine, not the spec's).
- *Sample compare (OPEN, goes to the person):* the saved file is not byte equal to `samples/crt-face.carve`: 1,296 vertices against 1,414. The `tessellate` tool reads `max_edge` as a float (`MeshToolSupport.Number`), so 0.01 arrives as 0.00999999978, while `BulgeSamplesTests` tessellates with the double 0.01; the box's 0.30 m edge divides into a different number of pieces. `define_mesh`, `primitive` and Core's raw box all agree with each other, so the box is not the cause. No scenario call can send the double 0.01. Either the tool reads `max_edge` as a double (as `bulge` does for `depth`) or the sample is rebuilt with the float-widened 0.01; both are outside this task.

**Frames** (run 13, looked at): shaded, the slab, the orange +x side and the glass in the right colours, contrast 94 of 25, the mirrored camera fails 428 probes; profile, the orange +x side with the glass rising 10 px past the flat control at three probes (columns 245/246/246 against 256); wireframe, the dense lattice with the triangulation's notches and the slab's edges; checker, 10 cells straight across the glass with 3 light-over-dark pairs; rim, the rim line and the lattice dropping from it. Break table: flat, sign and rim-moved each caught, the real prediction clean.

**Time.** The stage takes 34 s; the suite's `run-scenario.ps1` timeout is its 300 s default and `tests.json` gave no other, so two thirds is 200 s and the suite is far inside it. `est-seconds` was 30 and the run is 45 to 60 s: set to 60. No split needed.

**Not checked:** `CARVE_CUTS_BREAK` run by hand on the server (the in-process table covers the three breaks); the person's review of the frames.
