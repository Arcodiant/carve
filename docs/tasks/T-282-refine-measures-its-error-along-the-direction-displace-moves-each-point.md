---
description: >-
  Refine's error measure offsets points along the face normal while displace moves each vertex along its area-weighted normal (and reads a seam's mean UV), so without an axis the tolerance does not hold on border and angled triangles
---
# T-282 — Refine measures its error along the direction displace moves each point

**Status:** In Progress

**Pri:** P3

**Milestone:** — (off-milestone)

**Batch:** — (standalone)

**Depends on:** — (none)

## Goal

`refine`'s tolerance holds on every triangle with no `axis` given: the error is measured along the direction
`displace` moves each point, and the height is read as `displace` reads it at a UV seam.

## Scope

- In `src/Carve.Core/Displace.cs` (`Offset`, `Rise`) and the refine measure, use the vertex's area-weighted normal
  over all live faces (as `Displace` does), not the face normal, and the mean of a seam vertex's corner UVs. A new
  vertex's normal is known only after the cut, so this needs the measure re-run, or the normal estimated, after it.
- Core tests: a cube top refined without `axis` and unpinned, within tolerance on the border triangles; a UV seam.
- It changes refine's output when no axis is given, the documented cube-top example included: update the example's
  numbers, and have the Cuts frames that change reviewed.

## Notes

RV-126 (M-42's review, 2026-12-01): skipped there because it changes refine's output. The fixture is flat and
pinned, so no M-42 test sees it.
