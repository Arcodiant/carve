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

**Verify:** scenario-patina, patina-unit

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
