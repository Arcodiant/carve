---
description: >-
  An arc node draws a tilted elliptical arc or filled ellipse by centre, radii, tilt and sweep, with the ringed-planet sample
---
# T-378 — The arc node

**Status:** In Progress

**Pri:** P1

**Milestone:** M-48

**Batch:** — (standalone)

**Depends on:** T-376

**Verify:** patina-unit, graphs-unit

## Goal

An `arc` node draws an elliptical arc, or a whole filled ellipse, from plain numbers. An exposed parameter can then
drive a gauge's sweep or a ring's tilt. The node shows this with a tilted ring passing behind a planet.

## Scope

- **`ArcNode.cs`** in `src/Patina.Graphs/Nodes/Drawing/`, grey output, no inputs. It takes T-376's shared `rect`,
  `width`, `fill` and `rotation` (the turn is about `rect`'s centre, as path's is), and also:
  - `centre`: `Floats` of 2, UV.
  - `radii`: `Floats` of 2, each 0..1.
  - `tilt`: degrees, the ellipse's own turn.
  - `start`: degrees.
  - `sweep`: degrees, -360..360; 360 is the whole ellipse.

  The arc is drawn by T-376's ellipse-arc flattening. `fill` on an open arc fills the chord's segment, as SVG fills an
  open path. Faults: zero radii, and a zero sweep with `fill`. Register it in `NodeRegistry`.
- **Tests** in `tests/Patina.Graphs.Tests/ArcNodeTests.cs`:
  - A whole circle against texels worked from its distance.
  - A half ellipse equal to `path`'s `A` for the same arc.
  - Tilt 90 equal to the radii swapped.
  - A negative sweep equal to the start moved and the sweep turned positive.
  - Clipping by `rect`.
  - Tile and size invariance (T-376's rule at 512 and 2048).
  - Broken copies: tilt in the wrong sense, the sweep from 3 o'clock with v up. Each must fail.
  - Every fault.
- **The sample `samples/graphs/ringed-planet.texgraph`**, at 512, as agreed in M-48's sketch:
  - The planet, a filled `arc` circle of radius 0.22 at the centre.
  - The ring, rx 0.42, ry 0.12, tilt -15, width 0.012.
  - The ring's back half (start 180, sweep 180) blended under the planet, and its front half (start 0, sweep 180)
    over it, so the ring passes behind the planet.
  - Coloured by `gradient_map` or `blend` `mix`.
  - PNGs by `tools/Patina.SampleGraphs`. Show the base colour to the person and have it agreed before it is
    committed.
  - A test holds the ring absent where its back half crosses the planet's disc and present where its front half
    does.
- **The catalogue:** description, worked example, index entry, within the limits T-376 left.
- **Docs:** `guide/patina/nodes.md` and `guide/patina/samples.md`.

## Notes

- Uses T-376's frame, coverage and flattening unchanged. State which way angles run (from +u toward +v, v down) in
  the description and the guide, so an agent can predict a sweep.
- Runs beside T-377 and T-379 and only adds to their shared files (catalogue, guide pages), so settle a conflict by
  keeping both sides. Do not edit `CLAUDE.md`. List what it should gain in As built, for T-380.
- A Sonnet member is enough.
