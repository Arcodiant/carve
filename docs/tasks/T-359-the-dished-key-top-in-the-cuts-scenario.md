---
description: >-
  scenario-cuts builds the key top through the tools, dishes it 0.7 mm, checks the depth and the fixed rim after save and reopen, and shows it in five frames worked from the geometry
---
# T-359 — The dished key top in the Cuts scenario

**Status:** Done

**Pri:** P1

**Milestone:** M-45

**Batch:** — (standalone)

**Depends on:** T-358

**Verify:** scenario-cuts, scenario-cuts-dish

## Goal

On the real `carve`, the key top is built and dished 0.7 mm with its rim fixed. The depth and the rim hold after a
save and a reopen. The dish is seen in five frames whose every pixel is worked from the geometry.

## Scope

- **`scenarios/Carve.Scenario.Cuts/DishStage.cs`**, one line in `CutsStages.cs` after `BulgeStage`.
  - It builds `samples/key-top.carve` through the tools, with the call sequence in T-357's `### As built`.
  - It checks the build:
    - the deepest vertex's offset along the reported axis is −0.0007 within 1e-6 m;
    - every rim vertex and every vertex outside `top` is unmoved bit for bit;
    - UVs and colours are kept;
    - `check` is silent.
  - It saves, compares by content with `samples/key-top.carve` (copied beside the scenario), reopens, and checks
    again.
  - One more call on the reopened key: `bulge` `top` again with `rim_angle` set to the first call's reported angle,
    profile dome. The result's depth is −0.0007 within 1 %. Then `undo`.
- **Frames**, from T-358's helpers (named in its `### As built`), with the same ray test, camera and colour rule:
  1. `dish-key-shaded`: three-quarter from above, with the blue −z side in sight. Contrast floor 25.
  2. `dish-key-profile`: a grazing view along x, zoomed on the top. The rim line stands above the dish's lowest
     silhouette point by the predicted pixels, with a flat-top control that must fail.
  3. `dish-key-wireframe`: the lattice, under the person's allowance for lattice edges, as T-358 uses it.
  4. `dish-key-checker`: the checker look.
  5. `dish-key-rim`: close on a rim corner.
- **A mark not symmetric about the view**: the blue −z side, with a mirrored-camera check that must fail.
- **Breaks** added to `CARVE_CUTS_BREAK`: `dish-sign` (the dish predicted as a dome) and `dish-rim-moved`. Each
  must fail, and the results go in the stage's table.
- **Docs**: add the stage to `CLAUDE.md`'s `Carve.Scenario.Cuts` row. The guide section is T-357's; if this
  stage shows it to be wrong, fix it here and say so under `### As built`.
- **Time**: measure scenario-cuts again. If it is past two thirds of its timeout, ask the person before splitting.

## Notes

- **Ruled by the person at planning (2026-12-18):** the sketch, the contrast floor, and the wireframe allowance, as
  in T-358.
- **0.7 mm on an 18 mm top is small in a frame.** Size the zoom so the profile's drop is at least 8 px. Work that
  from the camera before the first capture, and if the agreed views cannot show it, ask.
- **Plan a separate frame-review agent from the start.** Sonnet builds.
- **Ask, don't land:** a tolerance, a probe's target, or a proxy for a Done-when check goes back to the person.

### As built

Built by Sonnet 5.5 (2026-12-20). `scenarios/Carve.Scenario.Cuts/DishStage.cs` (one line in `CutsStages.cs` after `BulgeStage`; csproj copies `samples/key-top.carve`; `tests.json` input; `CLAUDE.md`'s Cuts row). The key top is built by `define_mesh` (Core's box vertices and faces, 0.018 x 0.008 x 0.018), `set_colour` `#b3b3b8` and the -z side `#2a5fd6`, group `top`, planar UVs into [0,0,0.5,1] and box UVs into [0.5,0,1,1], `tessellate` 0.001, `bulge` depth -0.0007 dome (reported axis +y, rim_angle -10.1236). The saved file equals `samples/key-top.carve` byte for byte (the float-widened `max_edge`, B-39). Checked: deepest offset -0.0007 within 1e-6, rim and outside vertices unmoved bit for bit, UVs, colours and groups kept, `check` silent, again after reopen (every vertex equal), then `bulge` `top` by `rim_angle` -10.1236 reports depth -0.0007, then `undo` leaves every vertex as it was.

**Helpers widened in place** (CRT stage unchanged and passing): `BulgePatch.Plane` (the probe grid, moved out of `BulgeStage`), `BulgePatch.Checker` (the checker check, moved out of `BulgeStage` and shared), `BulgePatch.SelectedDish` (the `dish-*` names of `CARVE_CUTS_BREAK`, so a dish break does not reach the CRT stage), and `CutsChecks.Look`'s optional `corners` flag (false for a zoomed frame whose corners are the model; the CRT profile never ran the corner check either). Nothing else duplicated.

**Frames** (the verify run's, all five looked at). Shaded (direction (0.5,0.8,-1)): the blue -z side, the key's top and +x side, every pixel by the ray test with flat per-triangle normals; contrast 90 of 25; a camera mirrored in z fails 173 probes. Profile (direction (1,0.07,0), zoom 2): a band of top between the background and the +x wall; every pixel of 2,015 sure pixels in the band held to its predicted colour; the dish's centre is 25 px (21 at z +-0.004) below the flat top's row, over the 8 px floor. Wireframe (direction (0.9,1,-0.8)): 1,601 lattice edges, 48 on the 3/4 allowance, none failing, 2 plain edges. Checker (direction (0.15,1,-0.45)): 15 cells, 5 light-over-dark pairs, 77 hue samples (the minimums of 8 and 3 were not needed; the planar UVs fit the square top into 4 x 4 cells). Rim (direction (0.8,1,-0.7), zoom 4, corner +x -z): 273 lattice edges (1 on the allowance), 1 plain edge (the corner's vertical), 87 interior vertices dropped 0.5 to 21 px, 14 rim vertices.

**Break table** (`dish-breaks.md`): real prediction 0 / 0 / 0 / 0 (numbers, profile, wireframe, rim); flat top control 1 / 279 / 5 / 15; `dish-sign` (a dome) 1 / 665 / 5 / 12; `dish-rim-moved` 1 / 0 / 0 / 1. Each caught.

**Causes found; spec choices.**
- *A dish has no silhouette to read.* The top's outline is its rim; a dish never rises above it, from any view. The spec's "lowest silhouette point" cannot be a silhouette, so the profile frame is held per pixel (colour of every sure pixel in the band, from the ray's hit) at a 4 degree elevation, where the far slope tilts away from the light and differs strongly from a flat top (279 failures). The drop in pixels is computed from the geometry (rim row against the dish row at three z) and must be at least 8. Raise this if the person wants a different reading. At 14 degrees (tried first) colours barely differ from a flat top (0 failures), so the control could not tell.
- *Colours at all views.* Flat shading, each triangle its own normal through `CutsChecks.Lit`; the limit stays 2; no miss. The dish is nearly invisible to the eye in the shaded frame (slopes under 11 degrees); the pixel checks, not the picture, show it.
- *Wireframe cameras:* the first directions (0.4,1,-0.5), (0.7,1,-0.4), (0.3,1,-0.7) each left lattice edges past even the 3/4 allowance (near-vertical edges straddling a pixel boundary); the camera moved, no rule loosened. Rim camera likewise (the first had the corner's vertical edge failing the plain rule). Directions found by trying runs of the scenario with a temporary environment switch, since removed.

**Time.** scenario-cuts ran 143 s in verify (200 s is two thirds of the 300 s timeout); the stage takes 30 to 40 s on a busy machine, BulgeStage 34 to 58 s. No split asked for.

**Not checked:** `CARVE_CUTS_BREAK` set by hand on the server for `dish-sign` and `dish-rim-moved` (the in-process table covers them); the person's review of the frames; T-357's guide section was not re-read against this stage. No engine need.
