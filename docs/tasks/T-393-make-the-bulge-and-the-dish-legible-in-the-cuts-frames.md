---
description: >-
  The CRT face's bulge and the key top's dish are made visible in scenario-cuts' frames, by a glossy highlight, a normals frame or a clearer profile, each worked from the geometry
---
# T-393 — Make the bulge and the dish legible in the Cuts frames

**Status:** In Progress

**Pri:** P1

**Milestone:** M-45

**Batch:** — (standalone)

**Depends on:** T-359

**Verify:** scenario-cuts

## Goal

A person looking at M-45's frames, without numbers, sees that the CRT glass bulges outward and that the key top is
dished inward. Today every pixel check passes, but in the shaded and profile frames the 4 mm bulge and the 0.7 mm
dish are nearly invisible: dark glass on a dark background, and slopes under 11°. A fresh frame reviewer and the
person (Waystone review, 2026-12-21, rejected) both found the frames unconvincing. The person's suggestions: "some
sharp specular option", or rendering normals.

## Scope

- **Try these, and keep what makes the curvature plain:**
  - **A glossy surface.** A material on the glass (and on the key top) with low roughness, if Carve's materials
    (`define_material`, `set_material`) give a sharp specular highlight that bends across the curved face in
    `render`'s shaded look. Real CRT glass is glossy, so this is also truer content. If the samples change, rebuild
    them (`CARVE_WRITE_BULGE_SAMPLES=1`) and keep `BulgeSamplesTests` passing.
  - **A `normals` frame** of each piece (`render` mode `normals`), where the facing colour changes across the
    curved face.
  - **A clearer profile**: an edge-on view where the arc stands against a contrasting background, or a contrasting
    band behind the key's grazing view.
- **Each new or changed frame is worked from the geometry**, with T-358's helpers (`BulgeProbes.cs`, `CutsChecks.cs`)
  and the colour rule. A highlight is predicted from the material's parameters, not fitted. Each new check gets a
  break (`bulge-*` and `dish-*` under `CARVE_CUTS_BREAK`) shown failing in the stage's break table, and a flat-face
  control that must fail.
- **A legibility check in numbers where one can be stated**: for example, the spread of predicted colour across the
  curved face against a flat face's, so a frame that shows no curvature fails.
- **Docs**: the `Carve.Scenario.Cuts` row in `CLAUDE.md`. If the samples' content changes (a material), also
  `guide/meshes-colours-and-surfaces.md`'s `bulge` bullet.
- **Time**: scenario-cuts stays under two thirds of its 300 s timeout (about 141 s now). Ask before splitting it or
  raising the timeout.

## Notes

- **Ask, don't land.** A changed tolerance, contrast floor, wireframe rule or colour limit goes back to the person.
  So does a change to the agreed sketch's sizes or colours. A material on the glass adds to the sketch rather than
  changing it, but say so in `### As built`.
- **The person judges legibility.** Before `finish`, send the before and after frames to the person with Waystone's
  review tool.
- Added mid-milestone by the orchestrator on the person's rejection of the frames (2026-12-21).

### Hand-off

Opus 5.5, 2026-12-21, at the checkpoint (about 60 tool calls; code committed and verified, the person's review still to come).

**Done.** Candidates measured first (a throwaway numpy script in `$TEMP/t393/measure.py`, the colour rule restated, per triangle of each sample against the same face flat):
- *Glossy material.* At the existing views the highlight never reaches the face (|dL| at most 2 luma). At a view turned so the half vector meets the axis at the face's centre, roughness 0.3 gives a mean |dL| of 21 (CRT) and 25 (key), half the area past 25 luma: legible in numbers. **Not built:** the colour rule cannot predict it within 2. Its sky reflection (`SkySpecular`) is a fit to measured black quads at roughness 1 only; the engine's specular IBL (split-sum: a prefiltered sky cube sampled at a mip set by roughness, times a BRDF LUT) at roughness 0.3 has no stated numbers, so it would have to be measured and fitted again, which the spec forbids; and at roughness 1 every alpha mapping agrees, so the GGX roughness mapping has never been tested. No engine need recorded: nothing is missing from the engine, the colour rule would need a new measurement.
- *`normals` look.* Exact (unlit), but the CRT's normals tilt at most 4.3 degrees: its colours span 182 to 193 in R and G, mean change from flat 3 levels, none at 10. The key's (9.8 degrees) span 172 to 201, mean 7.4. Too faint to read as a curve; not built.
- *Section (clearer profile).* Built: the piece `plane_cut` through x = 0 keeping below (capped, the cap the default grey), seen edge-on from +x, orthographic at 1024, then `undo`. The cap's outline is the curve against a straight edge: the CRT's cap is a vertical bar bowed out on its glass side (edge moves 10 px across the nine scans at y = -0.09 to 0.09; cap 126 luma from the background), the key's cap dips under the straight far rim with the far half of the dish between (edge moves 27 px; cap 45 luma from the far top).

**Files.** `scenarios/Carve.Scenario.Cuts/Section.cs` (new: `CaptureAsync`, `Cast`, `Sure`, `Predicted`, `Found`, `Check`, `Legible`); a sixth frame and a `section` column in the break table in `BulgeStage.cs` (`bulge-crt-section`) and `DishStage.cs` (`dish-key-section`); `Solid.Inside` in `CutsGeometry.cs` made internal (widened in place); `CLAUDE.md`'s Cuts row. No material added, no sample changed, the guide untouched.

**Checks.** The prediction is the uncut predicted solid: a ray along -x meets the cap when the first surface past x = 0 (more than 1 micron past, so a lattice edge on the cut is not counted) faces away from it. Along each of nine scans the cap's first pixel in the frame (the first pixel whose luma is nearer the cap's than what lies beyond) is the prediction's within 1; the sure pixels from 12 before to 12 after are the background, the cap (`ColourRule.Lit` of the default grey facing +x) or the face's colour (key: flat triangles with the one orthographic view direction), within 2. Legibility: the edge moves at least 8 px (T-358/T-359's floor) and the cap stands at least `ContrastFloor` 25 from what lies beyond. Caption counts are plane_cut's reported counts (and `closed` must be true). Undo is checked vertex for vertex against the mesh before the cut.

**Break tables (verify run).** bulge: real 0, flat 10, sign 10, rim-moved 0 (caught elsewhere). dish: real 0, flat 10, sign 10, rim-moved 1.

**Surprising.** Two prediction misses, both in the ray test, not the product: a key scan along the 1 mm lattice line z = 0 (and later one other pixel) fell through the far slope on an edge shared by two triangles (even-odd in floats rejects both), reached the far side face from within and read as the cap. The key's scans are now a quarter millimetre off the lattice, and the cap's start needs three pixels running.

**Left.** (1) The person's Waystone review (kind `approve`): before frames `artifacts/M-45/T-393/round-1/before/` (the ten round-1 frames), after frames `.../after/` (the twelve of this verify run; the ten old frames are byte-identical to before, only `bulge-crt-section.png` and `dish-key-section.png` are new). No frame has been opened by an agent yet. (2) Time: the last verify reported scenario-cuts `ran 300 s` including an 81 s build on a busy machine (BULGE 60.8 s, DISH 48.2 s against 50 and 43 the run before); measure the scenario alone against the 200 s line before `finish`. If it is over, `Predicted` can scan a window round the found edge instead of from the frame's edge. (3) `### As built`, `cairn lint`, `finish`.
