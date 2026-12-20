---
description: >-
  scenario-cuts gains rounds, any-vertex corner and solidify stages, every pixel worked from the geometry
---
# T-316 — scenario-cuts: rounds, any-vertex corners and solidify

**Status:** In Progress

**Pri:** P1

**Milestone:** M-14

**Batch:** — (standalone)

**Depends on:** T-315

**Verify:** core-unit, scenario-cuts

## Goal

Rounds, any-vertex corners and solidify are seen working on the real `carve` through the tools alone, each from enough sides that every corner case and layer ruling shows, with every pixel worked from the geometry.

## Scope

Three stages in `scenarios/Carve.Scenario.Cuts/`, each a class in its own file starting from its own `define_mesh`, with one line each in `CutsStages.cs` after M-39's `BevelStage`. The frames are the agreed sketch (M-14's file, 2026-12-15):

- **`RoundsStage.cs`**: M-39's block (1.0 x 0.6 x 0.6, six face colours, the top-front edge marked hard) with its four edges bevelled at width 0.1, **segments 3**. Frames:
  - `rounds-front-right`, three-quarter: the corner patch at top-front-right and the 1-edge end at bottom-front-right;
  - `rounds-back-right`: the 2-edge corner at top-back-right;
  - `rounds-top`, straight down;
  - `rounds-wire`: the wireframe with the new faces highlighted;
  - `rounds-smooth`: after `set_shading smooth`. The top-front round (hard rims) has creases at its rims and none between segments. The soft-edged rounds have no crease at either rim, as ruled (*inherit always*).
- **`AnyVertexStage.cs`**: a unit cube inset 0.12 on every face and recessed 0.08 (`CrateBuild` steps 3 and 4), its 12 outer edges bevelled at width 0.02. Frames:
  - `corner-seg1` and `corner-seg2`, segments 1 then 2 (undo between), each close on one corner (zoom 6) from a direction that shows the 3 chamfers and the inset diagonals' slid points;
  - `corner-seg2-wire`;
  - one panel mouth bevelled at width 0.01, segments 1 (the 4-edge pass-through), close.
- **`SolidifyStage.cs`**: the mudguard strip (T-314's: radius 0.46, 15 to 165 degrees, 8 quads, z -0.11 to 0.18). Frames:
  - `solidify-before` and `solidify-after` (thickness 0.03, offset 1), three-quarter from the front-left;
  - `solidify-wire`;
  - `solidify-offsets`: three copies at offsets -1, 0 and 1, side by side along x, seen end-on along -z, so each wall's place against the 0.46 arc shows;
  - `solidify-smooth`: after `set_shading smooth`, the hard lip as a crease;
  - then `undo` gives a frame byte-equal to `solidify-before`, and a refusal (thickness 0) changes nothing.
- **Pixels worked from the geometry**: `get_mesh`'s positions through the Cuts ray test (`CutsGeometry.cs`, `SeenNarrow` for strips a few pixels wide) and the Crate's `ColourRule.cs`. The checks:
  - each round segment's shade as the colour rule predicts for its normal, sampled **near its corners as well as its middle** (M-3);
  - the patch in sight in `rounds-front-right` and not in `rounds-back-right`;
  - every new edge drawn in the wireframes, under the wireframe line rule measured on these slopes first (M-41, M-43);
  - in the smooth frames, the luma step across a hard rim at least that across a soft one, with the threshold measured and put to the person, not guessed (M-29);
  - each shaded frame holds a luma spread of at least `RoomLook.ContrastFloor`'s 25 (M-42), or say why it cannot;
  - in `solidify-offsets`, the inner and outer radii of each copy where the predicted geometry puts them, to the pixel.
- **Breaks**, scenario side only, under `CARVE_CUTS_BREAK`: `rounds-mirror` (the predicted geometry mirrored in x), `rounds-bezier` (arc points predicted on a quadratic Bezier, not the circle), `solidify-inward` (offset -1 predicted for 1), `solidify-soft-lip`. Each must fail.
- Work each check against the geometry **before** running the real product, in a test of the scenario's own pixel code (M-4, M-9). Look at every frame yourself.

## Notes

- **Real runs and many new frames fill an agent's context**: this task is the frames alone. Plan two agents: the stages and checks, then the run and frame review.
- If the three stages push `scenario-cuts` near its time guard, say so. A suite of its own (by `--Cuts:Stages=`, as the weathered scenario splits) is the person's call.
- The goldens for these frames land on the review of the subagent that checks the frames. Its reviewer opens every new frame.
- **Bound by:** the agreed sketch and the rulings of 2026-12-15. A threshold the person did not rule goes back to the person once measured.
- Files owned: the three stage files, three lines in `CutsStages.cs`, additions to `CutsChecks.cs` for the breaks, and CLAUDE.md's `scenarios/Carve.Scenario.Cuts` row. Runs beside T-317 and T-318, which own other files.
- Run `finish` from outside the worktree.
