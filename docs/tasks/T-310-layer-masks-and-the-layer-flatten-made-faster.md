---
description: >-
  a layered material's masks and flatten take far less time, so a 4096 stack's first render or export ends inside a client's 120 s wait
---
# T-310 — Layer masks and the layer flatten made faster

**Status:** Open

**Pri:** P2

**Batch:** — (standalone)

**Depends on:** — (none)

**Related:** M-40 (Parallel graph evaluation)

## Goal

A layered material's first `render` or `export` is flattened in a time a client waits for at every size a stack may
name, 4096 included.

## Scope

- **Measure first**: T-268's `LayerFlattenRegressionTests.The_crate_flatten_is_timed` (the 4096 case with
  `CARVE_FLATTEN_4096=1`), split into the base's slots, each layer's mask (`LayerMaskBake`, T-266) and the blend.
- **The masks**: the cost is theirs (at 1024 paint about 2 s, dirt about 5 s, mostly occlusion and the grime breakup).
  Make `LayerMaskBake.Image` faster: mesh maps shared across a stack's masks, and evaluation in strips as M-40 does for
  graph slots.
- **The flatten**: the per-texel blend in `LayerFlatten.Rgba` in strips, if the measure shows it matters.
- Every texel byte-equal to today's at every size and tile size; `scenario-materials` and `scenario-weathered` frames
  unmoved.

## Notes

- T-268 measured the crate's flatten at 0.8 s at 256, 9.7 s at 1024, and 148 s and 2.2 GiB at 4096, most of it the
  masks; 4096 is past `CarveProcess.BakeAnswer` (120 s). Waystone's filter answered that this is a known limit, landed as
  is with a line in the guide; this task is the follow-up.
- T-194 (carve's graph bakes evaluate in strips, M-40) is where `LayerMaskBake` would join M-40. Adding it to T-194 is
  the person's call when M-40 starts; T-194 is not changed by filing this.
- RV-165 (Graphs 3, "A layer's mask is neither cached nor shared") gives a concrete cause: `LayerMaskBake.Image`
  builds a new `MeshBakeSource` per call and mask images are cached only inside the whole flatten, so a paint-only edit
  traces occlusion again and two layers of the same rays trace it twice. Share one source per mesh and size across
  layers, and cache mask images by `LayerMaskBake.Key`.
- RV-170 (M-30): flatten only the meshes a render draws, and/or a larger or adaptive cap; today a render over the cap re-flattens on every call (Waystone's filter, 2026-12-20).
- RV-172 (M-30): a layer mask view (`render` with `layer` and `show: mask`) is cached but not counted in the over-cap warning's total (`GraphBakes.cs`, `Viewed`'s mask branch); count it as `Slot` does when this task works on the cache's budget.
