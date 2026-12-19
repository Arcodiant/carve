---
description: >-
  Crossed thin parts with a micro-tilt count as crossing: Reach is measured across the whole plane
---
# B-26 — Crossed thin parts with a micro-tilt count as crossing: Reach is measured across the whole plane

**Status:** Open

**Severity:** Minor

**Milestone:** — (off-milestone)

## Symptom

Found by RV-163 (M-11's review, round 3). Two 2×0.02×0.02 m planks crossed at right angles (A along x lying on B along z), A turned θ about (1,0,1): θ = 0 does not cross; θ = 1.5e-6 gives `Crosses=true`, depth 1.04e-6, and `clear_of` breaks ("A crosses B") though the deepest pierce over the overlap is about 2e-8 m; θ = 1e-5 crosses at depth 7.1e-6 with a local pierce of 1.4e-7 m, still under `Measure.Contact` (1e-6 m).

## Cause

`MeasureGap.Cross` (`src/Carve.Core/Measuring/MeasureGap.cs` about :309, :341) takes `Reach` as how far each triangle reaches past the other's infinite plane, including parts of it far outside the other triangle. Same class as RV-162's tilted cube, which the segment-depth-and-Reach rule fixed for compact faces.

## Fix

Measure the pierce only where the triangles overlap: e.g. require segment depth × sine of the angle between the planes over `Contact` (gives the sunk cube 0.01, a rod ~0.05, the tilted cube 2.5e-7, so the existing cases pass), or clip each triangle to the other's prism before `Reach`. Add the crossed planks as a test. Filed off M-11 by the person's call (2026-12-19).

## Verified by
