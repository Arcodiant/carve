---
description: >-
  Split triangles where the sampled height differs from the flat triangle by more than a tolerance, between min_edge and max_edge, the border still shared with neighbours
---
# T-274 — Error-driven refinement for displacement

**Status:** In Progress

**Pri:** P2

**Milestone:** M-42

**Batch:** — (standalone)

**Depends on:** — (none)

**Verify:** core-unit, server-unit, scenario-cuts

## Goal

A displaced region gets its vertices where the height field has detail: triangles are split until the displaced
surface is within a tolerance (metres) of the field, so busy areas are dense and flat areas stay coarse.

## Scope

- Before starting, get the person's answer to D-9's *Where refinement lives* (a `refine` object on `displace`, or a
  `source` and `tolerance` on `tessellate`). Build whichever they choose; the rest of this scope holds for both.
- Arguments: `tolerance` (metres, above 0), `max_edge` (as `tessellate`'s, the cap), `min_edge` (above 0, at most
  `max_edge`, the floor). Selection by `faces` or `group`, as today.
- Start from `Tessellation`'s triangulation at `max_edge` (`src/Carve.Core/Tessellation.cs`). Then repeat: for each
  triangle, sample the displaced field at its edge midpoints and centre and compare with the flat triangle through
  its displaced corners; split the longest edge of any triangle over `tolerance` whose longest edge is above
  `min_edge`, keeping the triangulation constrained (`ConstrainedDelaunay`), until none is left. The same height
  read as `Displacement` (noise by position; a field by UV, the UV of a new point blended from the face's corners as
  `Tessellation`'s stencils already do).
- A split on a border edge adds its point to the neighbour's loop, as T-237 does; nothing outside the selection
  moves or splits (D-9, Invariant). Deterministic: no `System.Random`, no clock.
- The budget: settle D-9's *vertex budget* question with the person before landing; the 200,000 hard stop holds in
  every case.
- The result reports triangles left over `tolerance` because `min_edge` stopped them (a count and a warning).
- Content: a Cuts scenario stage (`scenarios/Carve.Scenario.Cuts`, a file and one line in `CutsStages.cs`): M-42's
  fixture slab, uniform tessellate against refined, in the wireframe and shaded, every pixel worked from the
  geometry as the other stages are. The tool description (held at 3,686 by `HelpToolTests`) with a worked example,
  its `help` reference, and `README.md`.
- Core tests on M-42's fixture: within tolerance at sample points, the flat half no denser than uniform at
  `max_edge`, fewer vertices than uniform at `min_edge`, neighbours unmoved and unsplit, closed mesh.

## Notes

Raised in a discussion with the person on 2026-12-01 about the jagged edges and lost detail of `tessellate` followed
by `displace`. Recommended there: refinement lives on `displace` (D-9, open). Error-driven refinement was ranked
first of the four techniques, as it fixes lost detail and wasted vertices together.

### As built

Built by three agents in turn, each on Claude Opus 5.5.

- **Where it lives.** A `refine` object on `displace` (`tolerance`, `max_edge`, `min_edge`), by the person (D-9). Core:
  `Tessellation.Refine(mesh, maxEdge, faces, Refining, out over)` tessellates at `max_edge` as `tessellate` does, then
  splits each triangle's longest edge above `min_edge` while the displaced surface departs from the flat triangle by
  more than `tolerance` (`ConstrainedDelaunay.RefineWhere`); a split on a loop edge redoes the cut with that point on
  the edge, so every face on it takes it. `Displacement.Displace(..., refine:)` refines, then displaces the pieces in
  one edit; the report's `over_tolerance` counts the triangles `min_edge` stopped, with a warning. T-275 and T-276 build
  on `Tessellation.Refine` and the `Refining` record.
- **Budget.** The 200,000 hard stop alone, by the person (D-9, *The vertex budget*): the start at `max_edge` is predicted
  and refused up front; refinement past 200,000 new vertices is refused with nothing changed.
- **`pin_border` (the filter's ruling, for the person to confirm or overturn).** Border edges may split (their points
  go into the neighbour's loop, on its plane), and the drop from the displaced surface to the pinned border is a cliff
  one small triangle wide, with no ramp: a slope is T-263's scope. The error reads the pinned border where it stays, so
  the triangles beside it split until the drop is within tolerance or `min_edge` wide. (The second agent's version read
  the border as if it moved; rim triangles then stayed up to `max_edge` wide and the refined shaded frame lost its
  relief near the rim. The capture review found it; the frame review after the fix passes it.)
- **Tolerance test (the person's ruling, 2026-12-01).** An independent 100 x 100 grid over the top checks the refined
  surface against the field, skipping only triangles touching the pinned rim (the cliff) and those `min_edge` stopped
  (reported); over 8,000 of the 10,000 points are checked and none misses. To pass the step's edge the error measure
  samples more: the barycentric lattice of order 6 less the corners (25 points, the edge midpoints and centre among
  them) in place of 7 points. A narrower test, on the measure's own points, was not landed. **Cost:** on the fixture
  (4 x 4 top, 0.005 / 0.3 / 0.04) a refine took 301 ms with 7-style sampling (order 3) and 934 ms at order 6; each
  triangle's answer is now kept while its corners are unchanged, which brings order 6 to 283 ms (order 3: 170 ms).
  1,480 vertices at order 6 against 1,330 at order 3.
- **Flat half.** The `max_edge` cap after refinement split with flips, and in the near-cocircular lattice a flip
  lengthened a neighbour past `max_edge`, cascading 23 extra points over the flat half. The cap now splits without
  flips (`ConstrainedDelaunay.Refine(..., legalize: false)`); refinement itself still flips. Smallest angle after
  refinement 8.0 degrees (uniform 25.7). The flat half is counted 0.3 in from x = 0 and x = 2 (the field wraps at
  x = 0; the ridge is cut at x = 2).
- **Content.** `RefineStage.cs` in the Cuts scenario: the slab displaced by noise with `pin_border`, uniform at
  `max_edge` 0.1 against refine {0.01, 0.4, 0.05}, wireframe and shaded, probes ray-tested; plus a height probe, the
  refined top within 0.03 of the uniform one on a 39 x 39 grid from 0.1 to 3.9. Noise rather than the fixture's field:
  a scenario cannot hold a height field. Frames reviewed by a subagent; no frame carried a choice for the person.
  The `displace` tool description (under 3,686) carries `refine` with a worked example on the cube's top; README's
  `displace` bullet gains the same.
