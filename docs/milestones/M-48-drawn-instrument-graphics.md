---
description: >-
  Polylines, Bézier paths, arcs and rounded rectangles drawn into a mask and clipped to a rectangle, for dials, orbits and screen overlays
---
# M-48 — Drawn instrument graphics

**Status:** Planned

**Depends on:** M-28

**One-liner:** *Polylines, Bézier paths, arcs and rounded rectangles drawn into a mask and clipped to a rectangle, for dials, orbits and screen overlays*

## What this milestone delivers

Antialiased line art drawn straight into a mask, beside [M-28](M-28-a-node-library.md)'s patterns. Today `shape`
draws one shape in every cell of a grid; this draws one mark where it is placed.

- Polylines, Bézier paths, elliptical arcs and rounded rectangles, with stroke width, fill and rotation.
- A mask placed and clipped inside a pixel or normalized UV rectangle: a mark crossing one edge stays clipped there
  and does not wrap to the opposite edge.

Content: a tilted ring partly hidden behind a planet, the same graph at 512 and 2048 with the normalized layout
matching, and a phosphor halo made with the existing `blur` and an additive `blend`.

## Why

From the VT-82 terminal build's revised requests (2026-12-20, draft 2). The CRT's rings and orbital lines were swept
meshes. The engine's overlay shapes (lines, circles, rings) draw on the GPU over a frame and give no pixels a graph
can keep, so Patina draws these itself.

## Open at planning

**Decided at planning (2026-12-20).** The person decided the first four points. The rest are defaults the plan
binds.

- **How a path is written.** A `path` node whose `d` is SVG path data (`M L H V C S Q T A Z`, absolute and
  relative). It covers polylines, Béziers and multi-part marks such as tick sets. Beside it are `arc` and
  `rounded_rect` nodes with plain numeric parameters, so an exposed parameter can drive a needle's angle or a gauge's
  sweep. All three share one drawing core.
- **Units.** UV only. A stroke's `width`, the clip `rect` and every point are in 0..1 image units, so a graph keeps
  its layout at every size. The rule in `NodeType`, that every parameter is relative to the image, stands.
- **Frame.** Coordinates are the image's own UV, with u right and v down as texel rows run. `rect` only clips: it does
  not move or scale the mark.
- **Scalar operations on the U/V gradients** are left for later: not in M-48, planned when VT-82 asks for them.
- **Coverage and clip (default).** Texel-centre sampling, a half-texel ramp at stroke and fill edges, and the nonzero
  fill rule. A texel outside `rect` is exactly 0, and nothing wraps.
- **Size agreement (default).** 2048 box-filtered 4 x 4 lies within 4 levels of 512, the export rule's figure (RV-68).
  If it does not hold, the measured worst texels go to the person and the figure is not widened.
- **Room in `define_graph`.** It was measured at 3,675 of its 3,686 characters on 2026-12-20. T-376 makes at least
  400 characters of room, enough for this milestone's three node types and M-47's text node.
- **The halo's wrap.** `blur` wraps, so the halo samples keep their marks clear of the image's edge. `blur` is not
  changed.

**The agreed sketches** (the person agreed all four, 2026-12-20). All are 512 square.

```
phosphor-trace (T-376)                 orbits (T-377)
+--------------------------------+     +----------------------+
|  +--------------------------+  |     |  +-------------\--+  |
|  |..:....:....:....:....:...|  |     |  |   .-~~~~-.    \ |  |
|  |  :  /\ :    :  /\:    :  |  |     |  | /  .--.   \    \|  |
|  |..:./..\:....:./..\....:./|--+     |  || ( () )  |     |\ clipped
|  |  :/   :\    : /  :\   :/ |  |     |  | \  '--'   /    /|  |
|  |  /    : \  _:/   : \  /  |  |     |  |   '-~~~~-'   _/ |  |
|  |..:....:..\/:....:..\/:...|  |     |  +-----------------+  |
|  +--------------------------+  |     +----------------------+
+--------------------------------+     circles by A round a filled
graticule w 0.002, waveform w 0.006    planet; a transfer Bézier
clipped at rect's right edge; blur     leaves the top-right edge
+ add halo, gradient_map to #40ff80

ringed-planet (T-378)                  bezel (T-379)
+----------------------+               +--------------------------------+
|       .-""""-.       |               |  .--------------------------.  |
|     .'########'.     |               | /                            \ |
|  .--/##########\--.  |               ||                              ||
| (   |##PLANET##|   ) |               | \                            / |
|  '--=============--' |               |  '--------------------------'  |
|     '.########.'     |               |  |  |  |  |  |  |  |  |  |  |  |
|       '-....-'       |               |  .----.  .----.  .----.  .--.  |
+----------------------+               |  '----'  '----'  '----'  '--'  |
planet r 0.22; ring rx 0.42 ry 0.12,   +--------------------------------+
tilt -15, w 0.012; back half under     bezel radius 0.06 w 0.01; ticks one
the planet, front half over it         path; four filled keys, one turned
                                       8 deg and clipped at rect's bottom
```

**Order.**

1. Wave 1: T-376, the core, the path node's lines and the room in the descriptions.
2. Wave 2, side by side: T-377 (path curves), T-378 (arc) and T-379 (rounded_rect). Each owns its node's files and
   only adds to the catalogue and the guide pages. Only T-376 and T-380 edit `CLAUDE.md`.
3. Wave 3: T-380, the scenario stage and suite `scenario-patina-drawing`.

The person looks at each sample's PNG before it is committed, and at T-380's first frames before their thresholds are
set.

## Required tasks

- [ ] [T-376](../tasks/T-376-drawing-core-and-the-path-node-s-lines.md) — Patina draws antialiased lines and filled shapes into a mask clipped to a UV rectangle: the path node's line commands, with the phosphor-trace sample
- [ ] [T-377](../tasks/T-377-curves-in-a-path.md) — The path node draws cubic and quadratic Béziers and elliptical arcs, with the orbits sample
- [ ] [T-378](../tasks/T-378-the-arc-node.md) — An arc node draws a tilted elliptical arc or filled ellipse by centre, radii, tilt and sweep, with the ringed-planet sample
- [ ] [T-379](../tasks/T-379-the-rounded-rect-node.md) — A rounded_rect node draws a stroked or filled rounded rectangle, turned about its centre, with the bezel sample
- [ ] [T-380](../tasks/T-380-drawn-graphics-seen-in-patina-s-scenario.md) — Patina's scenario draws the four drawing samples in every swatch view, and holds 512 and 2048 to one layout

## Retrospective
