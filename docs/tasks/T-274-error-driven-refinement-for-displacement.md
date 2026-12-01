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
