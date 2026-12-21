---
description: >-
  RV-175: scenario-finish and scenario-cuts checks looser than ruled
---
# B-37 — RV-175: scenario-finish and scenario-cuts checks looser than ruled

**Status:** Fixed

**Severity:** Major

**Milestone:** M-14

**Verify:** scenario-cuts, scenario-finish

## Symptom

The scenario findings of [RV-175](../reviews/RV-175-review-of-m-14.md):

1. scenario-finish counts the background in its contrast check; three crate frames have a face spread of 15 against 25.
2. Its colour tolerances are 5, 4 and 3 where 4 (`#3C3C3C`) and 2 were ruled, on flat frames too.
3. `solidify-offsets` has no contrast check and a spread of 0.
4. Its normals and wireframe checks pass with 5 to 10 % of probes wrong.
5. The crate's viewer check would pass a flat silhouette, and its order half is missing.
6. `SolidifyStage` predicts copied colours from the product's own answer.
7. `rounds-soft` and `solidify-soft-lip` never reach the smooth frames, and two crease checks pass on no sample.
8. The mouth bevel's width and the 2-segment corner's arc are not checked.
9. A misspelt `CARVE_CUTS_ONLY` runs no stage and passes.

A smooth-frame number that cannot meet the ruled 4 and 2 goes to the person with its measured worst per colour.

## Cause

T-316 and T-317 set their checks to what the first frames passed. scenario-finish took background pixels into the luma spread, let a quad match
either diagonal, and gave its normals and wireframe probes a percentage to miss, because the probes ran into spikes and lines the geometry can place.
scenario-cuts read colours back from the product, treated a step it had not measured as no crease, and filtered stages without checking the names.

## Fix

By Opus 5.5 (`claude-opus-5-5`), one agent.

1. `FinishJudge.Shaded` counts face pixels only. The uncoloured crate has its own two directions, front-right (2.6, 2.5, 1) and back-left
   (-0.35, 0.8, -1), shared by before and after; the corner frame looks at the top corner where its three faces meet. The before frames read 29, 27
   and 28 (they read 15), the after frames 37, 36 and 36. The samples are unchanged.
2. Flat frames are held to T-94's 4 (`#3C3C3C`) and 2, and use both. A better prediction was tried for the smooth ones: `FinishWorld` now
   cuts a face as the product does (a fan about the last corner), so no quad may match either diagonal and no n-gon is skipped. It does not meet 4
   and 2, so 5, 4 and 3 stay (table below). *Correction 2026-12-21 (B-46): ruled 4 and 2, with 4 for `#4B5320` on smooth frames, and 3 for `#5E8A3A` on `solidify-smooth` (4 of its 1096 pixels, not 4 of 15594); 5, 4 and 3 do not stay.*
3. `solidify-offsets`: the copies are yellow, green and blue, their pixels are checked against those colours, and `CutsLook.Contrast` runs: 86.
4. Probes keep 4 px from every line or spike in sight, placed from the geometry. Normals (corner colours rounded to 8 bits, as the vertices hold them)
   and fills are held to `Exact` (2); any miss fails and is named, and none is left. The two undrawn edges had a real cause: the wireframe lifts a
   line 0.004 of the half-diagonal along its faces' mean normal, and where two parts touch that puts it inside the other part. Edges are
   now probed where they are drawn; 5 (before) and 1 (after) of the rover's probes are such lines, counted in the log and not expected.
5. The viewer check takes its percentiles over the crate's pixels (30.7 and 29.8), and the dead `sum` is replaced by the order: the +Z side, left of the
   nearest corner, is lighter than the +X side.
6. `SolidifyStage` predicts copy and rim colours from its own spec and compares `get_mesh` with that before every shaded frame.
7. Every light step must be measured. `solidify-smooth` is also predicted from the corner normals (scenario-finish's judge, linked), because the ruled
   crease rule cannot tell a soft lip: drawn soft it still steps 0.141, over the 0.1. The crease rule is unchanged.
8. The mouth's eight rim points are checked 0.01 from the old edges, and the 2-segment strips against `RoundsPlan.Off` with k = 2.
9. A name in `CARVE_CUTS_ONLY` that is no stage fails, and the stages run are printed.

M-14's retrospective is corrected on both sentences.

**Smooth frames, for the person's ruling** (worst level off, and how many of the sampled pixels are over the ruled 4 and 2):

| Frame | `#3C3C3C` | `#4B5320` | `#B4B4B4` | `#D9C59A` | `#6B7B3A` | `#F2C12E` | uncoloured |
|---|---|---|---|---|---|---|---|
| crate-after-front-right | | | | | | | 3 (1 of 5471) |
| crate-after-back-left | | | | | | | 3 (6 of 5792) |
| crate-after-corner | | | | | | | 3 (7 of 15051) |
| rover-after-front-right | 5 (2 of 479) | 4 (13 of 444) | 3 (3 of 99) | 3 (1 of 1000) | 2 | 1 | 1 |
| rover-after-back-left | 5 (1 of 483) | 3 (8 of 467) | 3 (1 of 99) | 1 | 2 | | 1 |
| rover-after-corner | 1 | 3 (1 of 3872) | 1 | 2 | 2 | | |

Every pixel over the ruled levels is on a face seen at a slant (normal . view under 0.5). `ColourRule.SkySpecular`, fitted to flat quads, is the
likely source; that was not proved.

**Found, not changed.** In `rounds-smooth` the two hard rims draw the same frame, to the byte, as when they are marked soft: at each of their ends the
faces are still joined round the vertex through soft edges, so they share a normal (D-6's rule). `rounds-smooth`'s saturated faces are up to 8
levels off the corner-normal prediction, so it is held by the crease rule alone.

## Verified by

Each check on a planted break (`CARVE_CUTS_BREAK` with its stage alone, `CARVE_FINISH_BREAK`); the breaks rerun from before also fail:

| Item | Break | What fails |
|---|---|---|
| 1 | `flat-view` (T-317's direction) | the three `crate-before` spreads, 16, 16 and 15 |
| 2 | `levels` (3 levels off) | the flat frames' pixels, which 3 let pass |
| 3 | `solidify-flat` | four contrasts: 5, 14, 14 and `solidify-offsets` 0 |
| 4 | `one-miss` | one normals probe, one edge and one fill, for each model before and after |
| 5 | `A_flat_silhouette_or_a_mirrored_crate_fails_the_crate_check` | the spread, and the order |
| 6 | `solidify-swapped` (the copy's colours swapped after the call) | `get_mesh` against the spec, then the pixels |
| 7 | `rounds-hard-frame` (soft rims and segment edges drawn hard) | the crease rule: soft 0.131, over 0.1 and over the hard 0.105 |
| 7 | `solidify-soft-frame` (the lip drawn soft) | the smooth prediction, 704 of 15594 pixels; not the crease rule |
| 8 | `corner-bezier`, `mouth-wide` (0.02) | 48 arc points; the mouth's 8 rim points |
| 9 | `CARVE_CUTS_ONLY=RoundStage` | the name |

Frames compared by hash with a run of the branch as it was: of scenario-cuts' 60 only `solidify-offsets` changed, of scenario-finish's 32 only
the crate's ten before and after frames.

Frame review (one Sonnet subagent, the 11 changed frames, each opened once): no defect, nothing mirrored or cut off, before and after plainly the same
views. Weak: the crate's two upright sides are still close in tone (8 to 13 levels), the after frames more so, and the bevel is barely visible at zoom 1
(clear in the corner, normals and wireframe frames). `solidify-offsets` is three thin arcs whose radii only the pixel check can tell.

`cairn bug B-37 verify` (scenario-cuts, scenario-finish).
