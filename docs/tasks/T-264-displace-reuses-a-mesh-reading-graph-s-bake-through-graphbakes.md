---
description: >-
  A second displace with the same mesh-reading graph on an unchanged mesh reuses the bake, keyed by graph bytes, output, size and mesh
---
# T-264 — displace reuses a mesh-reading graph's bake through GraphBakes

**Status:** Open

**Pri:** P3

**Milestone:** — (off-milestone)

**Batch:** — (standalone)

**Depends on:** — (none)

## Goal

A second `displace` with the same mesh-reading graph and output on an unchanged mesh reuses the evaluated field rather
than baking the mesh's maps and the graph again.

## Scope

- `DisplaceTool.OnMesh` (`src/Carve.Server/DisplaceTool.cs`) evaluates a mesh-reading graph on a fresh
  `MeshBakeSource` every call (T-236: "nothing caches it for `displace`"). Look it up first in a content-keyed cache
  keyed as `GraphBakes` keys a slot (`GraphSlotBake.Key`: the graph files' bytes, the output, the size and, for a graph
  that reads the mesh, the mesh and its occluders), so a changed file, output, size, mesh or occluder misses.
- What is cached is the float `HeightField`, not a PNG: `GraphBakes` holds 8-bit PNGs, and quantising a height to 256
  levels would change what `displace` does. Either `GraphBakes` gains float entries under its byte cap, or a sibling
  cache does the same; the implementer chooses, and the cap counts the floats.
- A displace that reuses the bake moves every vertex exactly as one that baked it (test, `unit`); one after the mesh
  changed (the first displace itself moves it) bakes again; the result says whether it baked, if the result already
  carries such a line, else nothing new is reported.
- README: only if what an agent can reach changes; say so in As built.

## Notes

- Raised in the discussion of Shoalward's requests 4 and 5 (2026-11-29): request 5 assumed `GraphBakes`' key would let
  a repeated `displace` reuse the bake; T-236 shipped without that. Reserved by the person's choice.
- Shoalward's use (tessellate, then one displace per patch) mostly changes the mesh between calls, so the gain is for
  repeated attempts after `undo` and for unchanged meshes; P3.
