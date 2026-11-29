---
description: >-
  displace samples a graph at each corner's UV bilinearly; on an island border half the taps land in a touching island (box UVs leave no padding room), and the curvature bake on a flat-tessellated cube is about one texel wide, so worn edges come out chipped
---
# B-16 — A graph sampled at a vertex on a UV island border reads its neighbour

**Status:** Open

**Severity:** Minor

**Milestone:** — (off-milestone)

## Symptom

Found by T-236. scenario-cuts' `worn-edges-after` (a unit cube tessellated flat with box UVs, displaced by a
`mesh_curvature` wear graph at amount -0.3) wears every convex edge, but unevenly: the edges look chipped, a sawtooth
of edge vertices each sunk by more than 0.003 m by different amounts. With a `mesh_mask` of the top face, a vertex on the top's rim reads 0.5 instead of 1, and a bottom
corner of the cube reads 1/18 of the mask.

## Cause

Two things, both from before T-236:
- `Displacement` samples a `HeightField` bilinearly at each corner's UV. A vertex on a UV island's border is sampled
  half a texel into whatever lies beyond it. Box UVs (`project_uvs box`) pack the islands touching, so there is no room
  for `MeshBakeSource`'s 8-texel padding, and the sample takes in the neighbouring island's texels.
- On this mesh the curvature bake is a line about one texel wide at each hard edge, at width 0.04 and 0.15 alike, so
  how much wear an edge vertex picks up depends on where its UV lands in that line.

## Fix

To settle. Options: sample a corner's UV nudged just inside its own face; leave a gap between box islands; or find out
why the curvature width does not widen the line on a flat-tessellated mesh.

## Verified by
