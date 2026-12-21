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

- How a path is written in a node's parameters (a list of points and commands, or one node per primitive).
- Whether a stroke's width is in pixels or UV units.
- Scalar operations on the U/V gradients for procedural curves: the request's separate follow-up, not needed by the
  tests above. In this milestone, later, or not at all.

## Required tasks

Not planned yet.

## Retrospective
