---
description: >-
  The path node draws cubic and quadratic Béziers and elliptical arcs, with the orbits sample
---
# T-377 — Curves in a path

**Status:** In Progress

**Pri:** P1

**Milestone:** M-48

**Batch:** — (standalone)

**Depends on:** T-376

**Verify:** patina-unit, graphs-unit

## Goal

A `path` draws smooth curves: SVG's `C S Q T A` commands, either case, so an orbit, a transfer trajectory or a
bent cable is one node.

## Scope

- **The parser** in `PathNode` (T-376's) takes `C c S s Q q T t A a` as SVG defines them, with reflected control
  points for `S`/`T` and implicit repeats.
  - `A`'s endpoint form (rx, ry, x-axis rotation, large-arc, sweep, end point) is turned into centre form as SVG's
    implementation notes (F.6.5) do, with out-of-range radii scaled up (F.6.6). It is drawn by T-376's ellipse-arc
    flattening.
  - Béziers are flattened to the same bound as T-376's (a quarter texel at the output size) by a deterministic
    subdivision that depends on the parameters and the size only.
  - The fault for an unknown letter now lists every command.
- **Tests** in `tests/Patina.Graphs.Tests/PathCurvesTests.cs`:
  - A Bézier whose control points are collinear, equal to the straight line.
  - A quarter circle by `A`, against `rect`-clipped texels worked from the circle's distance.
  - Each of the four `large-arc`/`sweep` flag pairs, drawing the arc on the expected side.
  - `S` and `T` equal to `C` and `Q` with the control points written out.
  - Relative against absolute forms.
  - Tile-size invariance.
  - Size agreement at 512 and 2048 under T-376's rule.
  - Broken copies: the sweep flag ignored, the arc's rotation in radians, `S` not reflecting. Each must fail.
  - Every new fault.
- **The sample `samples/graphs/orbits.texgraph`**, at 512, as agreed in M-48's sketch:
  - A screen `rect`.
  - Two circular orbits by `A` around a small filled planet.
  - A transfer Bézier that leaves the rectangle's top-right edge and is clipped there.
  - Coloured by `gradient_map`.
  - PNGs made by `tools/Patina.SampleGraphs`. Show the base colour to the person and have it agreed before it is
    committed.
- **The catalogue:** extend path's description and worked example to show a curve, and keep `define_graph` and
  `nodes` within their limits.
- **Docs:** `guide/patina/nodes.md`'s path entry and a row in `guide/patina/samples.md`.

## Notes

- Uses T-376's frame, coverage and flattening as written in its As built. Do not change them here. A change to the
  core goes back to the person and to T-376's design.
- Runs beside T-378 and T-379. All three add to `NodeCatalogue.cs`, `guide/patina/nodes.md` and
  `guide/patina/samples.md`, and only add, so settle a conflict by keeping both sides. Do not edit `CLAUDE.md`. List
  what it should gain in As built, and T-380 writes it.
- The SVG arc conversion is fiddly: an Opus member is advised.
