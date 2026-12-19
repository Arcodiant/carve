---
description: >-
  Bend or bulge a selection by a signed depth or angle with its rim fixed, for convex glass and dished key tops
---
# M-45 — Bent and dished surfaces

**Status:** Planned

**Depends on:** M-41

**One-liner:** *Bend or bulge a selection by a signed depth or angle with its rim fixed, for convex glass and dished key tops*

## What this milestone delivers

A direct modelling edit for curved surfaces whose dimensions are easy to state and change, such as a convex CRT face
or a shallow dish on a key top.

- An edit that takes a selection, a local axis, a signed depth or bend angle, a falloff and an optional pinned
  boundary.
- UV coordinates and material assignments are kept.
- Later, possibly: a small control lattice for asymmetric shapes.

Content: a tessellated panel whose centre moves 4 mm outward with its rim fixed, and a key top dished 0.7 mm inward.
After save and reopen, the depths are as requested and the boundary vertices have not moved.

## Why

From the VT-82 terminal build's feature request, filed as
[carve#3](https://github.com/Arcodiant/carve/issues/3) (2026-12-18). Today [M-41](M-41-wear-on-hard-surfaces.md)'s
`tessellate` and `displace` with `pin_border` can approximate these shapes with a graph, but the depth is not given
directly, so it is harder to state and revise.

## Open at planning

- Whether this is a new edit or a mode of `displace` with an analytic profile in place of a graph.
- The falloff shapes offered, and how the depth is measured (along the axis, or along each vertex's normal).
- Whether a selection with too few vertices to bend is refused, or tessellated first.

## Required tasks

Not planned yet.

## Retrospective
