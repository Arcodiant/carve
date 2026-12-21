---
description: >-
  scenario-pack's eleven frames of the terminal before and after the pack, in the checker and uvs looks and through render_glb, each probe worked from the geometry, with breaks that fail them
---
# T-354 — scenario-pack frames

**Status:** In Progress

**Pri:** P1

**Milestone:** M-44

**Batch:** — (standalone)

**Depends on:** T-351, T-353

**Verify:** server-unit, server-regression, scenario-pack

## Goal

The pack is seen. Before the pack the three parts show different checker sizes and an overlapping tile. After it they
show one checker size and a clean shared tile, and the exported `.glb` drawn by `render_glb` shows the same cells as
`render`.

## Scope

- **The agreed frames**, at 512 unless noted, as stage files added to `PackStages.cs`:
  1. `before-checker`: checker look, three-quarter front.
  2. `before-uvs`: uvs look, `meshes` all three; the overlaps are hatched.
  3. `after-checker`: checker look, three-quarter front.
  4. `after-checker-back-left`: checker look.
  5. `after-uvs`: uvs look, `meshes` all three, with the legend. Also at 256 and 1024.
  6. `doors-close`: checker look, zoomed on the two doors.
  7. `render-material`: render, shaded, with the checker-PNG material, from the front.
  8. `glb-front`: `render_glb` of the exported file, same view as 7.
  9. `glb-back-left`: `render_glb`.
  10. `not-fitted`: after the refused fixed-density call, byte-equal to frame 3.
  11. `undone`: after `undo`, byte-equal to frame 1.
- **Probes worked from the geometry**: the Cuts ray test, the shed's camera, the Crate's `ColourRule.cs`,
  `CheckerColours.cs` and `UvLayoutPixels.cs`, all linked. In every frame:
  - a positive pixel check, and a check that a mirrored or turned camera fails (both doors are on the right half, and
    the checker's white cell is at uv (0, 0));
  - in frames 3 and 4, the checker cell size in pixels measured on the housing front and the deck top, equal within
    the stated tolerance;
  - in frame 1, unequal cells, the door's markedly smaller.
- **Frame 5's tints and hatch** are probed from the packed UVs by T-351's palette and hatch rule. No pixel of frame 5 is
  hatched: the deck's share is inside one mesh, which the hatch does not mark. Frame 2's hatched pixels are probed
  where the before-layouts of different meshes overlap.
- **Frames 7 and 8** are compared under D-6's rule (a pixel differs past 4 of 255 luma; the frame fails past 0.5 % or a
  connected patch past 50 px), with `ComparisonPng.cs` linked from the Orcward scenario. Mipmaps on, as engine need 8
  requires.
- **Breaks** under `CARVE_PACK_BREAK`, added beside T-353's:
  - `frame-mirror` (a probe set for the mirrored camera);
  - `cells-unequal` (frame 3's expected cell size taken from frame 1);
  - `glb-uvs-dropped` (the comparison run against frame 1).
  - Each must fail, with a table.
- **Measure scenario-pack's run time.** If it passes two thirds of its timeout, ask before splitting.

## Notes

- Decided at M-44's planning (2026-12-18), by the person: this frame list, as sketched in M-44's file; cell size by
  pixels on the housing and deck, the door by numbers (T-353).
- **Frame-heavy**: Opus or Sonnet to build. A second agent reviews the frames, opening all of them at every size
  itself, and the person approves the new frame set before T-354 lands.
- Name the check rules before writing them. Measure the checker's light and dark cell values under `render` and under
  `render_glb` on these parts first: dark checker cells on a lit face may hit B-8's low-albedo `ColourRule` miss. Put
  every tolerance that differs from an existing shared rule to the person in one question.
- Work every frame's probes through the ray test before writing the check. If a feature the frame list relies on is out
  of sight (a door from the back left), put each miss to the person in one question rather than moving a camera.
- No sound, motion or feel is added, so no listening or real-time pass. The person's frame approval is the gate on
  these goldens.
