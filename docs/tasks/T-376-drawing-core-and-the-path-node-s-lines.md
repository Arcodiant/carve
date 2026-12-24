---
description: >-
  Patina draws antialiased lines and filled shapes into a mask clipped to a UV rectangle: the path node's line commands, with the phosphor-trace sample
---
# T-376 — Drawing core and the path node's lines

**Status:** Done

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

### As built

Built by two agents, both on Claude Opus 5.5: the first wrote the core, the node, the sample and their tests (to a
hand-off at about 57 tool calls); the second applied the person's rulings below, the room in `define_graph`, the
catalogue, the 8192 export and the docs. Frame reviews were on Sonnet.

**How T-377 to T-379 plug in.** A drawing node's `Parameters` is `[.. DrawingParameters.Shared, its own...]`, its
`CheckParameters` yields `DrawingParameters.Check(p)` then its own faults, and its `Evaluate` is one line,
`DrawingCore.Evaluate(e, size => its mark as polylines in UV)`. Curves are flattened by `Flattening.Arc(points, cu, cv,
ru, rv, tilt, start, sweep, size)` (n = ceil(|sweep| * sqrt(R / (8 * Tolerance))) steps, R the larger radius in texels: at most
Tolerance off at that size; T-378 set Tolerance to 1/256, first a quarter texel, n = ceil(|sweep| * sqrt(R / 2))). The core caches the prepared mark per node and size, so the mark function runs once.
`path`'s `A` command (T-377) adds a case to `PathData` and calls `Flattening.Arc`.

**The core** (`src/Patina.Graphs/Nodes/Drawing/`; the frame, the coverage rule, the flattening bound and the cap are in
`DrawingCore`'s and `PathData`'s doc comments):
- The frame: image UV, u right, v down, 0..1. `rect` only clips; `rotation` turns about its centre with `ShapeNode.SinCos`.
- Coverage, changed from the spec by the person's ruling S (below): a texel's coverage is the mean of 8 x 8 samples, each
  worked by the spec's rule at an eighth of a texel (stroke `clamp(0.5 + (w/2 - d), 0, 1)`, a stroke under one sample
  step `w * clamp(1 - d, 0, 1)`; fill by nonzero winding with the same half-step ramp; `both` the max). Where all 64
  provably agree (the texel wholly inside `rect` and more than 0.77 texel from every ramp) the centre alone is worked,
  so only texels at an outline or `rect`'s edge pay for 64.
- The clip is by area: each sample is weighted by the share of its eighth-texel square inside `rect`, so a texel with no
  area inside is exactly 0, and nothing is read across the image's edge.
- Segments are binned once per node and size into 32-texel cells by their reach (half the width plus a texel); each
  texel is worked from its own coordinates in double arithmetic, so the bytes are the same at every tile size and cap.
- The cap on `d`: 16,384 characters (`PathData.MostCharacters`); past it is a fault naming the length and the cap.

**The person's rulings** (2026-12-22):
- Round 1: the base colour PNG agreed, and option A: the 4-level size check (RV-68) is held on the drawn masks themselves
  (the trace and graticule) and on glow, and base_colour is held only to its PNG. The figure is not widened.
- The levels step (0..1 to 0.1..0.95) before the gradient map stays, so the base colour passes check's 20..245 rule.
- Round 2 (`G:\My Drive\artifacts\carve\M-48\T-376\round-2`): under centre sampling the masks missed the figure
  (graticule 128 levels where its edge lines sit on the clip and 63 where lines cross; trace 18 on slanted edges; glow 5).
  The person chose S: sample edge texels and take the mean. 4 x 4 samples left the trace at 4.5 levels, so the core uses
  8 x 8: trace worst 2.06, graticule 1.06.
- Round 3 (`round-3`): glow stayed at 4.75 levels (202 texels, at the waveform's peaks) whatever the trace did, which is
  blur's own discretisation at a 5-texel radius (blur's own size test allows 0.015 at 16 texels). The person chose G1:
  glow is held only to its PNG, as base_colour is. The size check now holds `trace` and `graticule`, read through extra
  named outputs on a test copy of the sample. Follow-up for blur, not filed: blur at small radii does not meet RV-68's
  4 levels across sizes.
- Round 4 (`round-4`): the remade base colour PNG approved as the reference, after a Sonnet frame review that found no
  defects.

**Room in patina's descriptions.** `define_graph`'s index is now the type names alone, comma-separated, and `nodes` gives
what each does (the per-type gists are gone). `define_graph` is 3,098 of its 3,686 characters with `path` listed: a
margin of 588. `NodeToolTests`' limit is unchanged. `path` has its description and a worked example (a clipped zigzag
as a named output), run as written by `NodeToolTests`.

**8192.** `PhosphorTraceBoundedMemoryTests` (`patina-regression`, beside `TransformDistanceBoundedMemoryTests`, whose
`ExportAsync` it shares) exports the sample's base colour at 8192 under the 2 GB peak. In Release it took 9.7 s, with a
peak working set of 618 MB. No time target is asserted.

**Docs.** `guide/patina/nodes.md` has a *Drawing* section (the shared frame and parameters once, then `path`),
`guide/patina/samples.md` has the sample, and `CLAUDE.md`'s `src/Patina.Graphs` row has `Nodes/Drawing/`.

**Tests.** `DrawingCoreTests`: the hand-worked texels are now areas under 8 x 8 samples (a horizontal and a diagonal
stroke, a round end, a filled square at 0.75 and 0.5625 on its edges and corners, a hole by nonzero, a quarter-texel
and a sixteenth-texel line, the clip at each edge, the arc bound, four broken copies). `PathNodeTests`: parsing,
rotation 90, tile and cap invariance, every fault and the cap, the sample's PNGs, its clipping, and the size check.
