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

### As built

- **The measure** (`Tessellation.RefineByError`): each corner of a measured triangle is read as `displace` moves its
  vertex: along `axis` or its area-weighted normal over all live faces, by its height (noise at the position; a graph's
  mean over the vertex's corners, so a seam vertex reads the mean). A point between the corners moves along their
  directions blended (barycentric, not normalised), by the field's height at its UV plus the blend of how far each
  corner's height is from the face's own. A triangle whose corners all move along the face's direction by the face's
  own height is measured exactly as before, bit for bit. A pinned corner keeps the old reading (along the face, unmoved).
  `Refining` now takes `Along` (face to direction) and `Rise` (position and UV to rise) in place of `Offset`, plus two
  optional init members: `Moved` (a corner's move by flat position) and `Measured` (the answer cache, kept by the caller).
- **Re-measured after the cut** (`Displacement.RefinedCut`): the normals and a seam's mean depend on the cut, so each
  round cuts and flips, works out every corner's real move on that mesh (`Remeasure`, with the same `AreaNormals` and
  `Heights` that `Displace` uses), and cuts again with those moves (looked up by the vertex's flat position) when any
  corner's move differs by more than a thousandth of the tolerance from what the measure used. Answers found over
  tolerance are kept across rounds, so the cut only grows; there are at most 8 rounds (a `shortcut:` comment marks the cap).
  With an axis and noise, one round suffices.
- **Flips held to the tolerance** (the person's choice, 2026-12-02, when the flip pass was found to break the tolerance
  even with an axis: 4 of 794 triangles on the cube top along +y, 18 of 812 without an axis): `HeightFlips.Flip` takes
  an optional `error` (a triangle's worst error under the same measure, `Displacement.Worst`, pinned-rim rules and
  RV-126's excusal included, and the tolerance). A flip is made only when its two triangles' worst error is within the
  larger of the tolerance and the worst of the pair it replaces: a pair within tolerance stays within it, and a pair
  already over it (a hard step that `min_edge` stops) may still flip to a better one. A first cut that refused every flip
  leaving a triangle over tolerance broke scenario-cuts' `feature-with` walls into slivers (the frame review caught it),
  so this rule replaced it. `Worst` reads the field once per point (neighbours' edge points coincide), keeps whole answers
  by corners, and stops past the bound it is given.
- **Cost**: `RefineTimingTests` (the 200,000-vertex budget case) takes 43 s against the base's 26 s, measured back to
  back on a quiet machine, in Debug; its 60 s bound is unchanged.
- `Displacement.RefinedCut` is internal: the flat, flipped mesh `displace` then moves, for tests.
- **Tests** (`RefineAlongDisplaceTests`, core-unit): the unit cube's top refined by noise with no axis and no pin is held
  per triangle, over the measure's 25 points, to the surface worked in the test from the flat cut (its own area-weighted
  normals and corner means). It checks that `displace` moved every corner that way, that over 50 border triangles were
  checked, and that border vertices move sideways. Two faces of a grid meeting at a UV seam (u 0.5 on one side, 0.75 on
  the other) and a sine field are held the same way. The cube test fails without the flip check (18 triangles over) and passes with flips off; the seam test passes either way.
- **Docs**: `displace`'s `Reference` (refine's paragraph: how the error is read, and flips kept within tolerance) and
  `guide/meshes-colours-and-surfaces.md`'s refine sentence. The help's cube-top example is pinned and documents no output
  numbers, so it has nothing to update; its test's bounds still hold.
- **Not verified**: flips are held per triangle to the measure's 25 samples, not to the continuous surface; a cut still
  changing after 8 rounds has not been seen, so the cap is untested.
