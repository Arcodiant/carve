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

### As built

Built by one agent on Claude Sonnet 5.5 (the task advised Opus for the arc conversion; the arc is worked by hand in tests and passed).

- `PathData` takes `C c S s Q q T t A a`. Béziers: n = ceil(sqrt(K * size / (8 * Tolerance))) equal steps of t, K the second-derivative bound (6 * the larger of |P0-2P1+P2|, |P1-2P2+P3| for a cubic, 2 * |P0-2P1+P2| for a quadratic), so a chord is within `Flattening.Tolerance`. `S`/`T` reflect only after C/S (resp. Q/T), else start at the pen. `A` is F.6.5/F.6.6 into centre form and then `Flattening.Arc`; a zero radius is a line, equal ends draw nothing, the last point is the exact end. Flags must be written apart from the next number (`1 0 1 x y`); run-together flags (`101`) are a fault, not parsed. The arc's angles use a series atan2 of its own (`PathData.Angle`), since the engine-free guard bans the platform's transcendentals (`Pow` and `Atan2` included).
- New faults: C/S/Q/A take groups of 6/4/4/7 numbers, an arc flag not 0 or 1, and the unknown-letter fault lists every command. The core is unchanged by this task (`Flattening.Tolerance` is T-378's 1/256).
- Measured miss, and how it went: at the T-376 bound of 0.25 texel the orbits' masks missed the 4-level size figure by up to 69 levels (chords lie inside their arc). Measured: 1/32 gave 10.4, 1/64 gave 4.56, 1/128 and finer pass. T-378 landed 1/256 before this was ruled on; with it all four masks (`inner`, `outer`, `planet`, `transfer`) pass at 4 levels, and the person's ruling on the tolerance is still pending (the orchestrator has it). Per the rulings, base_colour is held only to its PNG.
- The sample `orbits.texgraph` (512): orbits r 0.2 and 0.32 (two `A` each, width 0.005), a filled planet r 0.05, a transfer `C` from the inner orbit's top, clipped at rect u = 0.94, joined by `blend max`, a levels step 0.1..0.95, `gradient_map` black to `#ffb040`. The person approved the PNG in round 2 (round 1 asked where the transfer should go: its first draft ran from the outer orbit to the edge; the spec only says it leaves the top-right edge and is clipped, so it now leaves the inner orbit and links the two). A Sonnet frame review found no defects.
- Tests in `PathCurvesTests.cs`: collinear Béziers equal to the line, a quarter circle against the 8 x 8 mean of its distance ramp (within 4 levels), the four flag pairs, ellipse rotation in degrees, scaled radii, S/T against C/Q written out, relative against absolute, tile and cap invariance, the Bézier bound, every new fault, broken copies (sweep ignored, rotation as radians, S not reflecting, each shown failing its check), the PNG equal to the graph, the clip, and the size check on the four masks. `PathNodeTests`' unknown-letter row now says X and lists the commands.
- Docs: `NodeCatalogue.cs` path description and worked example (an S-shaped Bézier clipped by rect), `guide/patina/nodes.md` path entry, `guide/patina/samples.md` orbits.
- For `CLAUDE.md` (T-380): `PathCurvesTests.cs` and the orbits sample in the `Patina.Graphs.Tests` row and the samples list; `PathData` handles curves.
