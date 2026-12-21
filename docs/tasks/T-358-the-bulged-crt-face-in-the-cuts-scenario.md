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

### Hand-off

Written by Sonnet 5.5 (2026-12-20) at the checkpoint. Code is committed but `scenario-cuts` does NOT pass yet; not finished.

**Done** (all in `scenarios/Carve.Scenario.Cuts/`): `BulgeStage.cs` (the build, numbers, dressing, `check`, hard edges (116), five frames, the break table `bulge-breaks.md`, save, byte compare with `samples/crt-face.carve`, reopen, `clear`), `BulgeProbes.cs` (shared helpers for T-359: `BulgePatch` (patch, rim, `Predicted(after, BulgeBreak)`, `Numbers`, `Silhouette`, `Wire`, `ReadUvsAsync`, `DressingAsync`, `SilentAsync`, `Bounds`, `Aimed`/`View`), `BulgeBreak`, `CARVE_CUTS_BREAK` read by `BulgePatch.Selected`), `CutsChecks.cs` gained `ThreeQuarters` (moved from `TessellateStage`), `ContrastFloor`/`Contrast`, `Noted` (run a check and take its failures back: the control helper) and a `Look` overload that gives the colour function the hit point. `CutsStages.cs` has the line; csproj copies `samples/crt-face.carve` and links `CheckerColours.cs`; `tests.json` inputs added; `CLAUDE.md` row done.
Working in the last local run (`run-scenario.ps1 cuts`, run 4): the build, numbers, UVs/colours kept, `check` silent, 116 hard edges, the sample compared equal by bytes, the profile silhouette (columns 245/246/246 against 256 for flat glass, a 10 px rise), the checker (10 cells, 3 light-over-dark pairs), the mirrored-camera control (429 failures), contrast 94 of 25, and the break table (flat, sign, rim-moved each caught by the numbers; profile catches flat and sign).

**Found.** (1) `primitive`'s box tessellates to 1,296 vertices, Core's `Primitives.Box` (which T-357's sample was built from) to 1,414, so the scenario builds the box with `define_mesh` (the same 8 vertices and 6 faces) to match the sample; `primitive` also writes seams the sample lacks. T-357's As built call sequence cannot be followed with `primitive`. (2) The same-rule wireframe check fails on 7 of 3,740 lattice edges: near-upright edges whose best pixel is half coverage ((182,183,183)), under M-41's 3/4 allowance. Needs a ruling (a half-coverage allowance would loosen it) or another camera. (3) Two slab pixels (face 3, +y top) are 3 off the colour rule's prediction (Exact is 2). (4) The rim frame (wireframe, zoom 8, target (0.14, 0.1, 0.011)): predictions from the shed `Camera` miss by about 1.5 px (158 edge failures, mostly left of the target); a hand-made aimed camera (`BulgePatch.Aimed`) gives 31. `ViewFraming.Frame` says the eye is at `target + direction * (distance + |target|)` as `Camera` has it, so the cause is not found. The zoomed profile frame (target on the axis) matches. (5) Spec choice: lattice edges are every edge used by a glass piece, rim pieces included (the +x rim pieces are near-upright and fail the plain rule); others are the slab's own edges (3 plain edges in the three-quarter frame).

**Left:** settle (2) to (4) (rulings or camera), the rim frame's rim-corner and drop checks only use `Wire` today (the drop control: 11 px at the interior), look at the five frames (one opened so far: the rim frame), `### As built`, `cairn lint`, `verify`, `finish`. Also the run time: the stage takes 32 s, the whole local run 45 s against an est-seconds of 30 (the suite's timeout was not read yet); `Contrast` and the variant checks are the cost. `CARVE_CUTS_BREAK` has not been run by hand; the in-process table covers the three breaks.
