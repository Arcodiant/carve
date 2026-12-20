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

### As built

Run on Sonnet 5.5 (`claude-sonnet-5-5`), one agent.

**What is there.** `RoundsStage.cs`, `AnyVertexStage.cs`, `SolidifyStage.cs` (one line each in `CutsStages.cs` after `BevelStage`), the shared `CutsLook.cs` (probes at every face's corners, 0.6 and middle; the narrow ray test; contrast; light step across an edge; the wireframe rule), `RoundsPlan.cs` (the arc's circle and the chord normals, worked in Core by `RoundsPlanTests` against `MeshBevel` before the product was run; the Bezier shown to differ there), and `CARVE_CUTS_ONLY=<stage class names>` in `CutsScenario.cs` to run chosen stages alone. 15 new frames: `rounds-front-right/-back-right/-top/-wire/-smooth`, `corner-seg1/-seg2/-seg2-wire`, `mouth-bevel`, `solidify-before/-after/-wire/-smooth/-offsets/-undone`. `scenario-cuts` runs in 85 s (guard 300 s), no suite of its own needed.

**Checks.** Rounds: answer ids (strips 6 to 17 by edge, patch 18 to 24), every strip vertex on its edge's circle at equal angles, strip colour from the chord's normal (not the mesh's), all faces' colours at Exact, the patch centre in sight front-right and not back-right, hard rims = the top-front round's two, none between segments or on soft rounds, smooth light steps. Any-vertex: counts 56/54, 72/74 (seg 1), 110 faces (seg 2), V-E+F = 2, the three slid points at 0.98, mouth 58 faces. Solidify: 36/34, rims 18, every vertex at the spec's radius (0.49 outer, 0.46 inner), the 36 lip edges hard, undo byte-equal, thickness 0 refused, and `solidify-offsets` radii read from the pixels within 1 px (measured: bands 235..239, 233..237, 231..236 against 235.1..239.0, 233.1..237.0, 231.2..235.1).

**Breaks, each shown failing** (scenario side, own stage alone): `rounds-mirror` 603 checks, `rounds-bezier` 78, `rounds-soft` 1, `solidify-inward` 123, `solidify-soft-lip` 1, `corner-mirror` 4159.

**Measured, for the person.** Smooth crease (light ratio off 1): hard rims 0.105, soft rims 0.030, between segments 0.032; the check is hard >= soft, soft and between under T-257's 0.1 (so the hard rims do crease a little, unlike T-257's block). Solidify smooth: lip 0.37 to 0.41, shell quads 0.02; check lip > 0.1 > shell. No new number beyond these was ruled by the person; confirm.

**Departures to confirm.** (1) Wireframe line rule (M-41/M-43), measured on these slopes: the brightest pixel within 1 px of an edge is nearer the line colour than either fill (the standard closest-pixel limit of 10 missed short edges by up to 24 where anti-aliased over orange). (2) Contrast floor 25 (M-42) is met by the rounds frames (110 to 130) but not by `corner-seg1` 22, `corner-seg2` 23 (uncoloured grey faces, three normals at zoom 6) and the solidify frames 5, 14, 14 (one olive strip); these are measured and printed, not failed. `mouth-bevel` 26. (3) Inner-shell faces (pointing down) are held to 5 levels, not 2: ColourRule's sky fit (0.009 linear) misses dark olive by 4 in blue. (4) Directions chosen to avoid grazing faces: back-right (0.75, 0.35, -1); solidify (-0.8, 1.2, 1) (front-left, from above). (5) The mouth bevel passes straight through: 4 strips, no corner polygons (58 faces), not 62.

**Fixes outside the stages.** `BevelStage` was failing on origin since T-315/T-311: the bevel answer lists `faces` per chamfer and corner, and a 4-edge vertex now bevels (its refusal step became an assertion it bevels). Core test link and `tests.json` input for `RoundsPlan.cs`; CLAUDE.md Cuts row.

**Frame review** (one sonnet subagent, 15 frames, each opened once). rounds-front-right OK (patch, 1-edge end, no holes). rounds-back-right OK (mitre, no patch). rounds-top OK, shows little of the corners. rounds-wire OK. rounds-smooth OK, no banding. corner-seg1, corner-seg2: no defect but low contrast, the inset diagonals hard to read (the waived contrast above). corner-seg2-wire OK. mouth-bevel weak: very pale, the mouth bevel barely distinguishable (contrast 26 passes; framing is the checks'). solidify-before/after/wire/undone OK. solidify-smooth: reads like after to the eye, the lip crease is measured (0.37) not visible; offsets: three thin arcs, the radii differences are about 1 px by 0.015 m steps, held by the pixel check. The review found no defect to fix.

**Existing frames.** All 45 existing Cuts frames are byte-identical to a run on `origin/milestone/M-14`'s code with only the BevelStage fix, same machine.

Not checked: the person has not seen the frames; goldens land on the review.
