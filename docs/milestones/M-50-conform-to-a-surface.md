---
description: >-
  Project selected vertices onto another mesh along a direction or to the nearest point, at a signed offset, refused with the model unchanged when vertices miss
---
# M-50 — Conform to a surface

**Status:** Planned

**Depends on:** — (none; [M-45](M-45-bent-and-dished-surfaces.md)'s curved glass is the preferred test model)

**One-liner:** *Project selected vertices onto another mesh along a direction or to the nearest point, at a signed offset, refused with the model unchanged when vertices miss*

## What this milestone delivers

A raised trim strip or a separate film over curved glass has to follow another surface.
[M-31](M-31-strokes-volumes-and-decals.md) projects artwork; this projects geometry.

- Selected vertices projected onto a target mesh along a direction, or to the nearest surface point, within a maximum
  distance, at a signed offset along the target's normal.
- Vertices that miss are named, and by default a projection with any miss changes nothing.
- The strip's UVs are kept, and the target is untouched.

Content: a strip conformed to convex glass with a 0.2 mm gap, the offset checked at every projected vertex. Until
M-45 lands, any existing curved panel serves.

## Why

From the VT-82 terminal build's revised requests (2026-12-20, draft 6).

## Open at planning

- Which normal the offset follows where the target is smooth-shaded: the face's or the interpolated corner normal.
- Whether a partial projection is ever allowed, and how it is asked for.
- Whether the strip's edges between projected vertices are subdivided to follow the curve.

## Required tasks

Not planned yet.

## Retrospective
