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

### Hand-off

Written at the call checkpoint by the implementing agent (Claude Opus 5.5), 2026-12-01. Code committed in c6331e7c.

**Done.**
- Budget put to the person (Waystone review, `G:\My Drive\artifacts\carve\M-42\T-274\round-1`, three option notes):
  they picked (a), the hard stop alone. Recorded in D-9. Implemented: the `max_edge` start is predicted as `tessellate`
  does; refinement passing 200,000 new vertices is refused with a `refine` error.
- Core: `ConstrainedDelaunay.RefineWhere` (splits the longest edge above `min_edge` of every inside triangle a predicate
  calls over, constraints too, reporting constraint splits; returns the count left over, -1 at the hard stop).
  `Tessellation.Refine` (internal entry point, the step T-275/T-276 extend) runs `Tessellate` with a `Refining`
  (tolerance, min_edge, offset delegate). Error per triangle: 7 samples (edge midpoints, centre, halfway from the centre
  to each corner), the 3D distance from the displaced surface to the flat triangle through the displaced corners. A
  split loop edge is recorded as a fraction along its mesh edge and the whole cut is redone (a pass loop, at most 64)
  so every face on the edge and every neighbour loop takes it; plain `tessellate` settles in one pass, unchanged.
  `Displacement.Displace(..., refine: Refinement)` validates, refines, displaces the faces and their pieces, and returns
  one `EditResult.Made` (one undo); `DisplaceReport.OverTolerance` and a warning.
- Server: `displace` takes `refine` {tolerance, max_edge, min_edge}; result `over_tolerance`. The graph-reading-mesh
  sentence moved from the description to `Reference` to make room (HelpToolTests passes; was 3,255 before the change).
  `Reference` holds refine's rules and a worked example (unit cube top, face 3, noise). Schema hash re-pinned (intended).
- README displace bullet: refine, its example, `over_tolerance`, the budget.
- Fixture `TestMeshes.DetailSlab()` / `DetailField()` (T-277 had not landed one when written).
- Tests: `RefineTests` (8, Core, on the fixture: within tolerance on a 100 x 100 sample grid except on triangles whose
  longest edge is at most min_edge; flat half no denser than uniform at max_edge; under a quarter of uniform at
  min_edge; sides unmoved and unsplit; closed; deterministic; over_tolerance warning; errors; hard stop; noise across a
  shared edge; the help example) and one server test. Core Refine/Tessellate/Displace and server Displace/Help pass.

**Surprising.** With `pin_border`, holding pinned border points at zero offset in the error measure made refinement
never settle (the field jumps at a border it cannot meet; the help example hung). The error now reads the border as if
it moved, and border edges may split (their points stay on the neighbour's plane, pinned). Recorded in `Reference`. A
rule the spec did not spell out: say it to the person in As built.

**Left.**
- Cuts scenario stage (`scenarios/Carve.Scenario.Cuts/RefineStage.cs` and one line in `CutsStages.cs`): the fixture
  slab, uniform tessellate against refined, wireframe and shaded, every pixel worked from geometry; then the capture
  review by a subagent (hash-compare first).
- `cairn task T-274 verify` (core-unit, server-unit, scenario-cuts) not yet run; `cairn lint`; `### As built` (README
  change, budget ruling, pin_border rule, model); `finish`.
- Not checked: the full test suites.
