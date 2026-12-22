---
description: >-
  Patina's scenario draws the four drawing samples in every swatch view, and holds 512 and 2048 to one layout
---
# T-380 — Drawn graphics seen in patina's scenario

**Status:** In Progress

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

### Hand-off

Written by the first agent, on Claude Opus 5.5, at the tool-call checkpoint (about 60 calls). Not finished: the suite
fails one check (below), the person has not seen the first frames, no frame review has been run, and `verify` has not
been run.

**Done (committed):**
- `scenarios/Carve.Scenario.Patina/DrawingStage.cs`, stage group `drawing` in `PatinaStages.cs` (`base` leaves it out),
  suite `scenario-patina-drawing` in `tests.json` and on the `**Verify:**` line. Per sample: open, check clean, export
  512 byte for byte, sheet at tiling 1 cell by cell from the 512 texels (`SwatchStage.Under(.., 3 * 512)`), sphere 0/90
  (silhouette and `LibrarySphere` correlation at 512 texels), cube at tiling 1 by `SwatchCubeCheck.Judge`, the clip at
  2048 (phosphor-trace on its `trace` mask, since its glow spills past `rect`; orbits and bezel on base colour;
  ringed-planet has no `rect`, so its close view is the ring's back half behind the planet). phosphor-trace's `trace`
  and `graticule` masks are added as named outputs by `edit_graph` (the file untouched) and held 512 vs 2048
  box-filtered 4 x 4 within 4 levels; the halo; the breaks (`drawing-breaks.txt`).
- Helpers widened, defaults unchanged: `LibrarySphere.Tones(.., size)`, `SwatchTiling.Predict(.., size, whiteMin,
  blackMax)` (texels now classed by luma, three ways; the grid is 0/255 grey so it splits at 128 as before),
  `SwatchCubeCheck.Judge` and `FaceWrong` internal, with an optional list of wrong pixels.
- `StbImageWriteSharp` in the scenario's csproj (for the crops and the side-by-side pair).
- `guide/patina/samples.md` links each of the four `swatch.png`; `DrawingSamplesDocTests` (Patina.Server.Tests, unit)
  holds it; `guide/patina/samples.md` is in `patina-unit`'s inputs. The four `samples/graphs/<name>/swatch.png` are the
  sheets of local run 2 (`artifacts/scenarios/patina/2/frames/drawing-<name>-sheet.png`); recopy from the final run if
  a sheet changes.
- `CLAUDE.md`: the Patina scenario row, the `src/Patina.Graphs` row (drawing nodes, `Flattening.Tolerance` 1/256 and
  why, `PathData`'s curves), `tools/Patina.SampleGraphs` (the four samples), `tests/Patina.Graphs.Tests` (the drawing
  tests).

**Measured** (local runs 1 and 2, `artifacts/scenarios/patina/<n>/drawing-checks.tsv`): size check trace worst 3
levels, graticule 2, none over 4; halo 4,676 texels beside the trace all above the bare screen, no glow within 16 of
the edge; nothing past any clip, the mark reaching each edge; the ring's back half hidden over the disc and shown
outside it; spheres: silhouette clean (bezel 3 slate pixels inside, under 0.1 %), correlation 0.973 to 0.991 (rule
0.6) but u-mirrored still 0.973 (phosphor), 0.954 (orbits), 0.859 (bezel), 0.411 (ringed-planet): the sphere
correlation does not tell a mirrored drawing sample on three of four, so the u-mirror break is required only on the
sheet. All breaks were caught.

**The one failure, for the person:** bezel's cube: 21 of 3,218 judged pixels on the top face (0.65 %, the rule 0.5 %)
and 21 of 30,472 on the left are black-predicted at luma 60.2 to 68.4 (the rule 60). They lie along the cube's
silhouette: the top face's far edges and the left face's outer edge. `SwatchTiling.Predict` asks only that the right
and lower neighbours hit the sphere/cube, not the left and upper, so a pixel half on the slate is judged. Options:
(A) also require the left and upper neighbours on the same face (judges fewer pixels; the grid's figures would be
re-measured); (B) raise `BlackMax` for the drawing cube (loosens a threshold); (C) take the bezel's cube out of the
judged set. Recommend A. Not decided: goes to the person.

**Timing** (the filter's ask): orbits base colour exported through `export` at 2048 took 5.9 s and at 8192 125.9 s,
in the suite's Debug patina (run 1). For scale, `export`'s description gives the planks' four outputs at 8192 as 3 to
4 min in Debug (about 50 s an output), so orbits' one output is about 2.5 times a planks output. No figure from before
the 1/256 tolerance exists to compare. The 8192 export was then taken out of the suite: it put the run at 257 s
against the 300 s guard (run 2: 133 s). Say whether this counts as a real slowdown when asking the person.

**Left:**
1. Ask the person (round 1, `mcp__waystone__review`, files under `G:\My Drive\artifacts\carve\M-48\T-380\round-1`):
   the cube's edge rule (A/B/C above), with the first frames: a contact sheet per sample (sheet, sphere 0 and 90, cube,
   clip crop; run 2's frames and `drawing-*-clip-crop.png`, `drawing-ringed-planet-behind-crop.png`,
   `drawing-phosphor-trace-512-beside-2048.png`), the cube thresholds (`DrawingStage.CubeWhiteMin` 150,
   `CubeBlackMax` 60 on texel luma), and the timing.
2. Before that, a frame-review subagent over every new frame (Goal and Scope given to it).
3. Apply the ruling, run `cairn task T-380 verify` (scenario-patina reruns because `PatinaStages.cs` changed; B-13 is a
   Vulkan start-up crash there: rerun it), write `### As built`, `cairn lint`, `finish`, and check
   `git log origin/milestone/M-48` has T-380's merge.
