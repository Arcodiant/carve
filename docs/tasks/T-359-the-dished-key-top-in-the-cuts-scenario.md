---
description: >-
  scenario-cuts builds the key top through the tools, dishes it 0.7 mm, checks the depth and the fixed rim after save and reopen, and shows it in five frames worked from the geometry
---
# T-359 — The dished key top in the Cuts scenario

**Status:** In Progress

**Pri:** P1

**Milestone:** M-45

**Batch:** — (standalone)

**Depends on:** T-358

**Verify:** scenario-cuts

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
