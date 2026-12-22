---
description: >-
  scenario-pack's twelve views (fourteen captures, with `after-checker-below`) of the terminal before and after the pack, in the checker and uvs looks and through render_glb, each probe worked from the geometry, with breaks that fail them
---
# T-354 — scenario-pack frames

**Status:** Done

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

### As built

Built by one agent on Opus 5.5 (2026-12-20 to 21); the frames were checked by a second agent on Sonnet 5.5.

- **Stages** (`PackStages.cs`): `BeforeFramesStage` after the build (frames 1, 2), `AfterFramesStage` after the pack (3, 4, a new
  `after-checker-below`, 5 at 512, 256 and 1024, 6), `not-fitted` and `undone` inside `RefusedStage` (`AssertBytesEqual` against 3 and 1),
  and `GlbFramesStage` after the export (7, 8, 9). Files: `FramesStage.cs`, `GlbFramesStage.cs`, `PackLook.cs` (the `Terminal` solid and
  every check). Links added: `CutsGeometry.cs` (ray test), `ColourRule.cs`, `CheckerColours.cs`, `UvLayoutPixels.cs`, `CrateBuild.cs`,
  `ComparisonPng.cs`. The suite `scenario-pack` is now `resources: gpu`, `requires: vulkan`, with those inputs.
- **Probes.** A lattice every 6 px, each pixel named by the ray test over the four parts (door_b is door_a 0.06 m higher). The pixel must be the
  background or the mesh, and in a cell's middle half the column's hue (checker look) or `ColourRule.Lit` of the texel (frames 7 to 9). The same
  probes under a mirrored camera (x negated) and a turned one (x and z negated) must miss at least a tenth; they miss 22 to 66 %. The doors' middles
  are right of the frame's middle from the front (they span x 228 to 306), and no door is in sight from behind. The uvs frames are worked from the
  packed UVs by T-351's tint, hatch, window and legend rules, at least 3 px from every island edge and clear of the corner labels. A tile
  mirrored or turned must miss a tenth: it misses 16 to 87 %. Frame 2 has 3,488 hatched probes. Frame 5 has no orange pixel at any size.
- **Cells** (`CellSizes`): the colour steps along three lines of a face, read from the frame alone, measured in pixels with the foreshortening
  at the model's centre taken out. Before: housing 77.8, deck 57.6, door 11.5 (under a third, as required). After, from the front: 81.5 and 81.5;
  from the back left (housing left side and deck strip along z): 81.1 and 80.0; worked from the pack's density: 81.5.
- **Tolerances** (one question, approved by **Waystone's filter** as stated and **kept by the person** on 2026-12-21). Dark checker cells are within 3 under
  `ColourRule` (B-8; measured at most 3, light cells at most 2 and held at 2). B-8's Fix now names it. Mean cells are equal within 2 px, and each is
  within 2 px of the packed size.
- **Out of sight** (one question; **the person** rejected keeping the cameras as they were: "Just add the extra views you need"). The doors and the
  housing front are out of sight from the back left. They are seen in frames 1, 3, 6, 7 and 8, which hold them. The white cell (uv 0, 0) lay in
  no frame after the pack: it is on the housing's underside at the back-right corner (0.2, 0.05, -0.3), where it overhangs the deck. The new
  frame `after-checker-below` (direction 0.8, -0.5, -1.5) holds at least 10 probes there; it has 15, grey because the face looks down, white by
  the checker rule.
- **Frames 7 and 8 are byte-identical** (0 pixels differ under D-6's rule). The reviewing agent doubted it, so the break was made to prove it:
  `render_glb` draws the file, not the live model.
- **Breaks** (`CARVE_PACK_BREAK`, each run by hand and failing):
  | break | what it does | fails |
  |---|---|---|
  | `frame-mirror` | every camera predicted mirrored, every tile u mirrored | 12: every frame |
  | `cells-unequal` | frames 3 and 4 expect frame 1's cells (77.8, 57.6) | 4: both parts in both frames |
  | `glb-uvs-dropped` | the terminal exported before the pack is drawn by `render_glb` while the model is packed | 3: glb-front and glb-back-left probes, and D-6 (69,776 px differ) |

  T-353's three breaks still fail as before; `density-keep` now fails the cell checks too.
- **Run time**: the suite takes about 16 s here, far under two thirds of its timeout.
- **Frame set**: approved by the person through Waystone (2026-12-21), frames in `G:\My Drive\artifacts\carve\M-44\T-354\round-1`. The new
  below view came after that approval and was checked only by the Sonnet agent and by me. The agent took the grey white cell for the front face
  and failed the frame; I looked and kept it.
- No product change, no docs change beyond the layout row in `CLAUDE.md`. Known: at 256 the tile's gutters vanish into the island outlines.
