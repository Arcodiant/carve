---
description: >-
  Patina's scenario draws the four drawing samples in every swatch view, and holds 512 and 2048 to one layout
---
# T-380 — Drawn graphics seen in patina's scenario

**Status:** Done

**Pri:** P1

**Milestone:** M-48

**Batch:** — (standalone)

**Depends on:** T-377, T-378, T-379

**Verify:** scenario-patina, scenario-patina-drawing, patina-unit

## Goal

M-48's drawn marks are seen through patina's own tools, the way an agent sees them. The scenario covers each sample
flat, tiled, on the sphere and on the cube, and the same graph at 512 and at 2048. Every check is shown failing.

## Scope

- **`DrawingStage.cs`**, a new stage of `scenarios/Carve.Scenario.Patina`, listed in `PatinaStages.cs` under a stage
  group of its own, `drawing`. It runs as a new suite, `scenario-patina-drawing`, in `tests.json` (`--Patina:Stages=drawing`),
  because `scenario-patina` is near its 300 s guard (T-172). For each of `phosphor-trace`, `orbits`, `ringed-planet`
  and `bezel`, through patina's tools only (the scenario references no product library, RV-68):
  - `open` the sample, `check` it clean, `export` it at 512, and compare byte for byte with the committed PNGs.
  - Its `swatch` sheet at tiling 1. Every flat and tiled cell is worked from those texels, as `LibraryStage` does.
    In the tiled cell, the clip shows: no mark crosses a tile's edge.
  - The sphere at angles 0 and 90, and the cube view at tiling 1, judged as `LibrarySphere.cs` and
    `SwatchCubeCheck.cs` judge theirs.
  - A close view of each sample's clipped edge: the flat view of an `export` at 2048, cropped where the mark meets
    `rect`. No texel on the mark's far side of `rect`.
- **The size check:** phosphor-trace exported at 512 and 2048 through `export`, held to T-376's rule (2048
  box-filtered 4 x 4 within 4 levels of 512). Both frames go side by side in the run folder for a person to read.
- **The halo:** in phosphor-trace's `glow` output, the texels beside the trace are brighter than the bare screen, and
  no glow reaches past the image edge.
- **Breaks** made on the scenario side only and written to `drawing-breaks.txt`. Each must fail:
  - a u-mirror;
  - a half-image shift (the wrap the clip forbids);
  - the ring's back half drawn over the planet;
  - the 2048 export compared unfiltered.
- **`CLAUDE.md`:**
  - the Patina scenario's layout row;
  - the `src/Patina.Graphs` row, with what T-377 to T-379's As built listed;
  - the `tests/Patina.Graphs.Tests` row.
- **`guide/patina/samples.md`:** a check that the four rows are present and link their swatches.

## Notes

- **Context-heavy.** This task captures many new frames, so it is its own task, planned for an Opus member that may
  hand off. Take the frames from the suite's run (`cairn test artifacts scenario-patina-drawing`) and look at them.
  Do not run the scenario again to get them.
- **Settle frame checks from a measured frame.** Before writing a threshold, show the person a first frame of each
  sample in every view. A rule the existing library checks do not settle goes back to the person: antialiased
  lines broke the wireframe rule twice before (M-5, M-10).
- Add `scenario-patina-drawing` to this task's `**Verify:**` line once the suite is in `tests.json` (cairn lint refuses a suite not yet there). `scenario-patina` is named because `PatinaStages.cs` changes. A Vulkan start-up crash there is B-13: rerun
  it, and do not treat it as a failure of this task.
- M-48 adds no sound or motion, so no listening or real-time pass is owed. The person's look is at each sample's PNG
  (T-376 to T-379) and at this task's first frames.

### As built

Built by two agents, both on Claude Opus 5.5: the first wrote the stage, the suite and the docs and handed off at its tool-call
checkpoint; the second ran the frame review and the person's round, applied the ruling, verified and finished.

- **The stage.** `scenarios/Carve.Scenario.Patina/DrawingStage.cs`, stage group `drawing` in `PatinaStages.cs` (`base` leaves it
  out), suite `scenario-patina-drawing` in `tests.json`. Per sample, through patina's tools only: open, check clean, export 512
  byte for byte against the committed PNGs, the sheet at tiling 1 worked cell by cell from the 512 texels, the sphere at 0 and
  90 (silhouette and `LibrarySphere`'s correlation), the cube at tiling 1 by `SwatchCubeCheck.Judge`, and the clip at 2048.
  phosphor-trace's clip is judged on its `trace` mask (its glow spills past `rect`); orbits' and bezel's on base colour;
  ringed-planet has no `rect`, so its close view is the ring's back half passing behind the planet. phosphor-trace's `trace`
  and `graticule` masks are added as outputs by `edit_graph` (the sample's file is untouched) and held 512 against 2048
  box-filtered 4 x 4 within 4 levels (T-376's rule; `base_colour` and `glow` are held only to their PNGs). The halo, and the
  breaks in `drawing-breaks.txt`: u-mirror, half-image shift, the ring's back half over the planet, 2048 unfiltered. RV-212
  added a break for each check that had none: a pixel painted outside the sphere, one texel past each rect changed, each mark
  cleared from the band inside its rect, the glow left out, the trace's rect opened to the whole image through `edit_graph`
  (blur wraps, so its glow reaches past the edge), the ring not drawn outside the planet's disc. RV-213 replaced RV-212's
  border check (and its `Rolled` break, a roll of the whole image), which could not fail on a core wrap, with `CheckWrap`: on
  that open-rect export the trace crosses the right edge, so the right column must hold it and the left 8 columns stay
  background; its break, "the trace wrapped across the image's edge", copies the right column's texels to the left column. A
  wrap made in the core is held by `DrawingCoreTests`' broken copy "the clip wrapping". The ring's check is `CheckRing`,
  called by the stage and its break alike.
- **Helpers widened, defaults unchanged:** `LibrarySphere.Tones(.., size)`; `SwatchTiling.Predict(.., size, whiteMin,
  blackMax)`: left null (every caller before T-380, TextStage among them) a texel is white at red 128 or more as before; given
  (the drawing cubes, 150 / 60, the person's ruling of 2026-12-23 in RV-212), texels are classed by luma three ways. Until
  RV-212 the defaults classed by luma at 128, which moved a few of TextStage's legend texels; `SwatchCubeCheck.Judge`/`FaceWrong` internal, with a list of wrong pixels.
  `StbImageWriteSharp` in the scenario's csproj for the crops and the 512-beside-2048 pair.
- **The cube's edge rules (the person's rulings A and D).** bezel's cube failed: 21 of 3,218 top-face pixels (0.65 %, the
  rule 0.5 %) and 21 of 30,472 on the left read luma 60 to 68 where black (60 or less) was predicted. Round 1 took A on the
  first agent's diagnosis that these pixels sit half on the background: `SwatchCubeCheck.ByFace` now judges a pixel only when
  its left, right, upper and lower neighbours all hit its own face (shared, so the grid's cube checks judge the same way).
  The rerun failed the same: the top face's pixels were none within 6 pixels of the background, on a smooth ramp towards the
  bezel's bright outline, the mip filter's blur at the top face's grazing angle. Round 2 took D: for the drawing cubes
  (`SwatchCubeCheck.Judge`), `SwatchTiling.Predict`'s `spread` is 2, so a texel of the other kind within twice the footprint
  keeps the pixel out (the grid's checks keep 1). No threshold moved; fewer pixels are judged. After it every drawing cube has
  0 wrong pixels; bezel's judged pixels are front 54,439, left 26,115, top 2,342 (top 3,218 before A and D).
  The suite's crops are pixel-identical to the close views the frame review and the person saw.
- **Close views, after the frame review:** the clip crops draw the first texel row or column past the `rect` red (that texel
  is held to the background), since on the trace mask the background is black on both sides and the edge could not be
  seen. The ring crop moved to the back half's 300 degree crossing of the disc (512 texels, 346, 177); before, it showed
  only the disc's edge.
- **Docs.** `CLAUDE.md`: the Patina scenario's layout row (the `drawing` group and its suite), the `src/Patina.Graphs` row
  (the drawing nodes, `Flattening.Tolerance` 1/256 and why, `PathData`'s curves), `tools/Patina.SampleGraphs` (the four
  samples), `tests/Patina.Graphs.Tests` (the drawing tests). `guide/patina/samples.md` links each sample's `swatch.png`
  (`samples/graphs/<name>/swatch.png`, the suite's sheets); `DrawingSamplesDocTests` in `patina-unit` holds it.
- **Measured** (`drawing-checks.tsv`): size check worst 3 levels (trace), 2 (graticule); halo 4,676 texels beside the trace,
  all above the bare screen, no glow within 16 of the edge; nothing past any clip and the mark reaching each edge; spheres'
  correlation 0.973 to 0.991 (rule 0.6). The u-mirrored sphere still correlates 0.973, 0.954 and 0.859 on three samples, so
  the u-mirror break is required on the sheet only.
- **Timing** (the filter's ask, T-378): orbits' base colour through `export` in the suite's Debug patina took 5.9 to 9.7 s
  at 2048 and 125.9 s at 8192, about 2.5 times one planks output at 8192. There is no figure from before the 1/256 tolerance
  to compare against. The 8192 export is not in the suite: it put the run at 257 s against the 300 s guard.
- **Frames looked at.** Run 2's frames were put together as one contact sheet per sample (sheet, sphere 0 and 90, cube,
  close view), plus the 512-beside-2048 pair and bezel's cube with the failing pixels circled. A frame-review subagent
  (Claude Opus 5.5) checked them against the Goal and Scope. It found the two close views above, which were fixed. Its
  other findings were measured and found not to be defects. Bezel's sphere 0 and 90 differ in 8,087 pixels. key3's tilt is by
  design. The outer 2 texels of every 512 export are one background colour, so no mark crosses a tile edge. It noted the
  trace's flattened segments at 2048 as a nit. The person then saw the same set in round 1
  (`G:\My Drive\artifacts\carve\M-48\T-380\round-1`).
- **Rulings.**
  - The person (round 1): the first frames are right. The cube's edge rule is A. The timing is fine ("All good; A"), so the
    8192 time is not counted as a real slowdown and nothing is filed for it.
  - The person (round 2, `G:\My Drive\artifacts\carve\M-48\T-380\round-2`): D, the mip spread for the drawing cubes
    (against B, raising the black limit to 70; C, leaving bezel's cube out; E, leaving the top face out). A stays.
  - The person (T-376, carried): coverage, and the size figure held on the drawn masks only, never widened.
  - The filter (T-378, carried): `Flattening.Tolerance` 1/256 texel.
