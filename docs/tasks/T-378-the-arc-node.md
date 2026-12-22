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

### As built

Built by one agent on Claude Sonnet 5.5.

- `ArcNode` (`src/Patina.Graphs/Nodes/ArcNode.cs`, beside `PathNode`, registered in `NodeRegistry`): the shared drawing
  parameters, then `centre`, `radii`, `tilt`, `start`, `sweep` (default 360). One `Flattening.Arc` run; a sweep of 360 or
  -360 drops the repeated last point and is a closed polyline. Faults: a radius of 0, and a sweep of 0 with `fill` or
  `both`. Angles run from +u toward +v (clockwise as seen, v down); tilt turns the same way.
- **One change to the drawing core, needing the person's eye.** `Flattening.Tolerance` was 0.25 texel, so an inscribed
  circle at 512 lay up to a quarter texel inside the same circle at 2048: 67 levels at its edge in the size check (RV-68's
  4 levels), for a plain filled circle. At 1/64 it was still 5.25 levels; at **1/256** it passes (steps go up 16 times,
  about 750 for a full turn of radius 0.22 at 2048, well under `MostSteps`). Nothing was widened. `path`'s lines are
  unaffected (no PNG changed); T-377's `A` and T-379's corners take the same bound through `Flattening.Arc`.
- **The sample** `ringed-planet` (512): planet a filled `arc` r 0.22; ring rx 0.42, ry 0.12, tilt -15, width 0.012; back
  half (start 180, sweep 180, tone 0.7) blended under the planet by the planet's mask, front half (start 0, sweep 180,
  tone 0.9) over it by its own mask; `gradient_map` `#161a2e`, `#8b5a3c`, `#e0c890` at 0, 0.45, 0.9. The colours stay inside
  check's 20..245.
- **Tests** (`ArcNodeTests`): a circle against distance-worked texels, a half ellipse and tilt against hand-worked
  points (the wrong tilt sense and v-up sweep each differ), tilt 90 as the radii swapped, a negative sweep, the clip,
  fill of an open arc, tile/cap bytes, 2048 box-filtered 4 x 4 within 4 levels on three arcs, every fault, the sample's PNG
  and the ring behind the planet at its back half and over it at its front half. The "half ellipse equal to `path`'s `A`"
  test is against hand-worked polyline points, because `A` is T-377's and had not landed; with it landed, a test beside
  it can compare the two.
- Docs: `guide/patina/nodes.md` (`arc` in *Drawing*, with the angle direction), `guide/patina/samples.md`, the
  catalogue's `arc` entry and a worked example (`WorkedArc`); the type list in `GraphFaultTests` gained `arc`.
- **For T-380 / `CLAUDE.md`:** the `Nodes/Drawing/` row could say the drawing nodes (`path`, `arc`, T-379's) sit in
  `Nodes/` and `Flattening.Tolerance` is 1/256 texel for the size check.
