---
description: >-
  RV-171: the over-cap warning counts a shared bake once per use
---
# B-33 — RV-171: the over-cap warning counts a shared bake once per use

**Status:** In Progress

**Severity:** Major

**Milestone:** M-30

**Verify:** server-unit

## Symptom

The two findings of [RV-171](../reviews/RV-171-follow-up-review-of-m-30-s-b-32.md): B-32's over-cap warning adds a
slot's PNG bytes on every use, so a PNG shared by several meshes, levels, materials or packed slots is counted many
times and an ordinary model with no layers can warn falsely; and its text still assumes a layer stack.

Waystone's filter's answer (2026-12-20), for the person to confirm or overturn: keep counting every bake the call
needs, but add up each distinct cache key (the key `GraphBakes` caches under) once per call; keep B-32's remedy text
free of "render one mesh at a time"; word the warning for plain graph bakes and flattens alike (e.g. "the bakes this
call needs ... lower their sizes"). Tests: (a) six meshes sharing one 4096 graph material with no layers, whose one
bake fits under the cap, give no warning; (b) the RV-170 case, graph bakes plus flattens over the cap, still warns;
(c) the no-remedy test still passes. The cap stays as it is; the rest is T-310's.

## Cause

B-32 made plain graph slot bakes count toward the over-cap warning by adding `png.Length` to `held` on every `Slot`
call (`src/Carve.Server/GraphBakes.cs`), hit or bake, and a flatten's bytes on every `Layered` call. But one cache
entry serves many uses: `GraphSlotBake.Key` leaves out the mesh for a graph that does not read it, leaves out the
material, and packs base colour's key for the other slots, so a material that reads the mesh through one slot is
resolved once per mesh and kept level and counts its shared slots each time; two materials or two slots naming one
output count it twice. An ordinary model with no layer stack could warn while the cache held everything. The text
still spoke of flattens and "the stack's sizes", which names nothing on a model with no stack.

## Fix

Waystone's filter's answer (2026-12-20), not yet the person's: `Resolve` keeps a `HashSet` of the keys it has counted
and adds a slot's PNG bytes, or a flatten's (one entry since B-31), only the first time it meets that key, the exact
key it caches under (`GraphSlotBake.Key` for a slot, `LayerFlatten.Key` for a flatten). The warning now reads "the
bakes this call needs take N MiB, more than the bake cache keeps, so the next render bakes some again; lower their
sizes", which fits plain graph bakes and flattens alike and still offers no "one mesh at a time". The 512 MiB cap is
unchanged; flattening only the drawn meshes stays T-310's. Made by claude-opus-5-5 (Opus).

## Verified by

By claude-opus-5-5 (Opus). `LayeredBakesTests`:
`Six_meshes_sharing_one_graph_material_with_no_layers_count_its_shared_bake_once` (new: a 4096 base colour that reads
no mesh plus a 64 curvature occlusion slot, on six meshes, cap equal to the cache's bytes after one call: no warning;
it failed on the code before the fix with the warning found), `A_call_whose_slot_bakes_and_flattens_together_pass_the_cap_warns`
(RV-170's case still warns), `The_over_cap_warning_offers_only_a_remedy_that_works` (asserts the new text whole and
that "one mesh at a time" is absent), and `A_meshs_flattened_slots_are_evicted_together_and_a_call_past_the_cap_warns`
(its asserted text updated); all 14 pass. `cairn bug B-33 verify` (server-unit) passes.
