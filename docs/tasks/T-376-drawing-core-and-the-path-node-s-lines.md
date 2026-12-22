---
description: >-
  Patina draws antialiased lines and filled shapes into a mask clipped to a UV rectangle: the path node's line commands, with the phosphor-trace sample
---
# T-376 — Drawing core and the path node's lines

**Status:** In Progress

**Pri:** P1

**Milestone:** M-48

**Batch:** — (standalone)

**Depends on:** — (none)

**Verify:** patina-unit, graphs-unit, patina-regression

## Goal

Patina can draw one mark where it is placed: a `path` node takes SVG path data made of lines and gives an antialiased
greyscale mask, stroked, filled or both, turned, and clipped to a UV rectangle it never wraps out of. The drawing
core it stands on is the one the arc, rounded_rect and path-curve tasks build on.

## Scope

- **The drawing core** (`src/Patina.Graphs/Nodes/Drawing/`, a folder of its own, one type a file):
  - The frame. Coordinates are the image's own UV, u right and v down as texel rows run, 0..1. The parameters every
    drawing node shares, defined once here and reused by T-377 to T-379:
    - `rect`: `Floats` of 4, `[u0, v0, u1, v1]`, each 0..1, default `[0, 0, 1, 1]`. `u0 < u1` and `v0 < v1`, a
      `CheckParameters` fault otherwise. `rect` only clips; it does not move or scale the mark.
    - `width`: the stroke's full width in UV units of the image's side, 0..0.25, default 0.004.
    - `fill`: `stroke`, `fill` or `both`, default `stroke`.
    - `rotation`: degrees, -360..360, default 0. The path turns about the centre of `rect`. Turn with `ShapeNode.SinCos`
      or a shared copy of it, never `Math.Sin`.
  - Geometry as segments. A mark is a list of closed or open polylines in UV. An elliptical arc (centre, radii, tilt,
    start angle, sweep) is flattened into it by a deterministic routine here. T-377's `A` command and T-378's arc node
    both call it, and T-379's corners too, so they share one mechanism. Flattening depends only on the parameters and
    the output size: at most a quarter of a texel off the true curve at that size.
  - Coverage. Each texel is sampled at its centre. Stroke coverage is `clamp(0.5 + (width/2 - d) / texel, 0, 1)`, with
    d the distance from the centre to the nearest segment and widths in texels at that size. A stroke narrower than
    one texel is not widened: its coverage is scaled by its width in texels, so a thin line fades rather than vanishes.
    Fill uses the nonzero winding rule (SVG's default), with the same half-texel ramp at the outline. `both` is the
    `max` of the two. Use float arithmetic only, with no `Math.Pow` or `Math.Exp`, and give the same bytes at every tile
    size.
  - The clip. A texel whose centre lies outside `rect` is exactly 0. Nothing is read across the image's edge: a mark
    crossing the right edge of `rect` leaves no texel at the left of the image.
  - Speed. Segments are binned once per evaluation by their bounds, widened by half the width plus one texel, so a
    tile tests only the segments that can reach it.
- **The `path` node** (`PathNode.cs`), grey output, no inputs: the shared parameters plus `d`, SVG path data with
  the line commands `M m L l H h V v Z z` (implicit repeats as SVG has them, commas or spaces). Any other letter is a
  fault naming its index and the commands known, for example
  `nodes['trace'].params['d']: command 4 'C' is not a path command here (M L H V Z, either case)`. A command with
  the wrong count of numbers is a fault naming the command's index. An empty `d` is a fault too. Choose a cap on the
  length of `d` (characters or commands), make going past it a fault, and record the cap. The node is version 1 of
  the file format (no `TexGraphFormat` entry), as `shape` is. Register it in `NodeRegistry`.
- **Room in patina's descriptions.** `define_graph` is at 3,675 of its 3,686 characters (measured 2026-12-20 from the
  served `tools/list`), so no type can be added to its index as it stands. Make at least 400 characters of room, so
  that this milestone's three types and M-47's text node fit. For example, cut the index to type names grouped by
  kind, and let `nodes` give each type's gist. `NodeToolTests` and `HelpToolTests`-style limits stay as they are.
  Record the margin left in As built.
- **The catalogue** (`NodeCatalogue.cs`): path's description, its gist if the index still has gists, and a worked
  example that `NodeToolTests` runs as written.
- **The sample `samples/graphs/phosphor-trace.texgraph`**, at 512, as agreed in M-48's sketch:
  - The screen rectangle is `rect` (0.08, 0.12)-(0.92, 0.88).
  - A graticule of thin lines, width 0.002.
  - A waveform polyline, width 0.006, that runs past the rectangle's right edge and is clipped there.
  - The trace is `blur`red (radius 0.01, `smooth`) and added back with `blend` `add`, then put through `gradient_map`
    from black to `#40ff80`.
  - Outputs `base_colour` and the named `glow`.
  - Its PNGs are made by `tools/Patina.SampleGraphs`. Show the base colour PNG to the person and have it agreed before
    it is committed as the reference.
- **Tests** in `tests/Patina.Graphs.Tests/DrawingCoreTests.cs` and `PathNodeTests.cs`:
  - Hand-worked texels for a horizontal line, a diagonal line, a filled square and a filled square with a square
    hole (nonzero against the winding).
  - A sub-texel line.
  - Clipping at each of the four edges of `rect`, with nothing on the opposite side of the image.
  - `rotation` 90 against the same path with its points turned by hand.
  - Tile-size and cap invariance (as `EvaluationTests` does).
  - Size agreement: the sample at 2048, box-filtered 4 x 4, against the sample at 512, per texel within 4 levels.
    This is the export rule's figure (RV-68). If it does not hold at the clip edges or along thin lines, bring the
    measured worst texels to the person. Do not widen the figure.
  - A table of broken copies: points mirrored, the clip wrapping, width taken as a radius, the winding rule flipped.
    Each must fail.
  - Every fault.
  - The sample's PNGs held equal to the graph and to `check`'s rules (`CheckSamplesTests` picks it up).
- **Bounded memory.** Export the sample at 8192 in a `patina-regression` class beside `TransformDistanceBoundedMemoryTests`
  (the 2 GB peak asserted). Measure the time in Release and record it in As built. A time target goes to the person.
- **Docs.**
  - `guide/patina/nodes.md`: a *Drawing* section with the shared frame and parameters once, then path.
  - `guide/patina/samples.md`: the sample's row.
  - `CLAUDE.md`'s `src/Patina.Graphs` layout row: the drawing core.

## Notes

- **Decided by the person at planning (2026-12-20):**
  - SVG path text for `path`, with separate numeric `arc` and `rounded_rect` nodes.
  - UV units only. The rule in `NodeType`, that every parameter is relative to the image, stands.
  - Coordinates in image UV, with `rect` only clipping.
- **Design-heavy.** This task decides the parameter shape, the coverage rule and the flattening the other four build
  on. Write the frame, the coverage formula, the flattening bound and the `d` cap into the `DrawingCore` doc comments
  and into As built, because T-377 to T-380 work from them.
- **Go back to the person** on any rule the spec does not settle and on any loosened check. That covers the 4-level
  size rule, a coverage rule other than the one above, and a time target at 8192.
- **Leave the halo's wrap alone.** `blur` wraps, so a glow near the image's edge would reach the far side. The sample
  keeps its trace inside a rectangle clear of the edges, and `blur` is not changed here.
- Expect a hand-off near 60 tool calls. Commit the core and its tests first, then the node and the sample, then the
  descriptions and docs.

### Hand-off

Written by the first agent (Claude Opus 5.5) at about 57 tool calls.

**Done and committed:**
- The drawing core in `src/Patina.Graphs/Nodes/Drawing/`: `DrawingParameters` (rect, width, fill, rotation, and the rect fault),
  `DrawingFrame`, `Polyline`, `Flattening.Arc` (n = ceil(|sweep| * sqrt(R / 2)) steps, R the larger radius in texels: at most
  0.25 texel off), `DrawingCore` (coverage, nonzero fill, clip, 32-texel cell binning, prepared once per node and size in a
  `ConditionalWeakTable` keyed by the node's `NodeParameters`), `PathData` (M L H V Z either case, cap 16,384 characters,
  commands counted from 1). The frame, formula, bound and cap are in the doc comments.
- `PathNode` (`src/Patina.Graphs/Nodes/PathNode.cs`), registered in `NodeRegistry`. How T-377 to T-379 plug in: Parameters
  `[.. DrawingParameters.Shared, own...]`, CheckParameters yields `DrawingParameters.Check(p)`, Evaluate is
  `DrawingCore.Evaluate(e, size => mark in UV)`; curves call `Flattening.Arc`.
- Tests: `DrawingCoreTests` (hand-worked lines, square, hole, sub-texel, clip at each edge, arc bound, four broken copies) and
  `PathNodeTests` (parsing, rotation 90, tile/cap invariance, every fault, the cap, sample PNGs, clipping in the sample,
  size agreement). All pass except the size agreement (below).
- The sample `samples/graphs/phosphor-trace.texgraph` and its PNGs. A levels step (0..1 to 0.1..0.95) sits before the
  gradient map so base colour passes check's 20..245 rule; `CheckSamplesTests` passes for it.

**The person's review, round 1** (`G:\My Drive\artifacts\carve\M-48\T-376\round-1`, after a frame review on Sonnet that found no
defects): the note was "Agree", to a review asking to agree the base colour PNG and recommending option A below. Read
as: the PNG is agreed, and option A is chosen.
- Measured: glow worst 5 levels (384 channel values, at the waveform's sharp peaks); base_colour worst 43 (7,501 over 4:
  2,640 at the clip edges, which fall between texels, and 4,861 along the trace, from the sample's add-then-clamp).
- Option A: hold the size check on the drawn masks themselves (the graticule and trace path outputs, before blend and
  levels) and on glow; base_colour is held only to its PNG. If the masks or glow still exceed 4 levels (glow's peaks are at
  5), the worst texels go back to the person. The figure is not widened.

**Left:**
1. Rework `At2048BoxFilteredItAgreesWith512WithinFourLevels` to option A (evaluate the `trace` and `graticule` nodes' masks,
   e.g. with an extra named output in a test copy of the graph, or a test graph of the same two paths). Bring any failure to the person.
2. Room in `define_graph` (at least 400 characters) and the catalogue entry for path with a worked example (`NodeToolTests`).
3. The 8192 export in a `patina-regression` class beside `TransformDistanceBoundedMemoryTests`, its Release time recorded.
4. Docs: `guide/patina/nodes.md` Drawing section, `guide/patina/samples.md` row, `CLAUDE.md`'s `src/Patina.Graphs` row.
5. `### As built`, `cairn task T-376 verify`, `cairn lint`, `finish`.

**Surprising:** `tools/Patina.SampleGraphs -- --canonical` rewrites every sample's line endings; run it without `--canonical`.
Nothing written outside the worktree except the review images under `G:\My Drive\artifacts\carve\M-48\T-376\round-1`.

