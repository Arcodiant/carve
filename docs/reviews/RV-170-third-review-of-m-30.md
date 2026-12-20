---
description: >-
  Third review of M-30
---
# RV-170 — Third review of M-30

**Status:** Answered

**Reviews:** M-30

**Round:** 3

**Previous:** RV-169

**Diff:** 1ea84785bd863b56e04ba81ce85a53c317f6bdfb against b467a8394554c69261358c9e7091db416ff25169

**Reviewer:** claude-opus-5-5 (one reviewer: the RV-169 answers and the B-31 diff)

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings, saying
     what was found and where, with an **Outcome:** line left as —; the implementer fills each
     with `fixed`, `skipped: <reason>` or `no change needed: <reason>`, then sets
     **Status:** Answered. Several reviewers in one round write into this one file, each under
     its own `## Findings: <its part>` heading in place of ## Findings; every ### under any of
     them is a finding. See the cairn skill's references/artifacts.md and orchestration.md. -->

## Findings: the answers to RV-169 and the B-31 fix (claude-opus-5-5)

### The past-the-cap warning's first remedy, "render one mesh at a time", cannot work
**Severity:** Minor
RV-169's second finding (the cache thrash, raised before as RV-165 Graphs 2). B-31 adds a warning when one call's flattens take more than the cache cap (`GraphBakes.cs:257`, text at `GraphBakes.cs:413-414`): "...so the next render flattens some again; render one mesh at a time or lower the stack's sizes". But `render` always resolves the whole model: `SheetVersions.Render` calls `bakes.Resolve(store.Current.Model, cancel, view)` (`SheetVersions.cs:65`), and `Resolve` flattens the material on every mesh that wears it (`GraphBakes.cs:229-236`), whatever `mesh`, `part` or view the render names. `export` does the same (`ExportTool.cs:171`).
Failure scenario: a layered material whose graphs name 4096 on three meshes (about 200 MB of PNGs each, by RV-165's estimate, so 600 MB against the 512 MiB cap). `render` warns. The agent follows the advice and calls `render {"mesh":"crate2"}`. `Resolve` flattens all three meshes again, the cache evicts the first flatten again, the same warning comes back, and each later render still re-flattens one or more meshes (148 s each at 4096). The only remedy that works is the second one, lowering the sizes. The warning should give only that remedy, or `Resolve` should flatten only the meshes being drawn.
**Outcome:** fixed

Fix: B-32, by Waystone's filter's answer (2026-12-20): the warning now reads "the bakes in this call take N MiB, more than the bake cache keeps, so the next render flattens some again; lower the stack's sizes"; tested for its exact tail and the old remedy's absence. Flattening only the drawn meshes goes to T-310 (its Notes cite RV-170).

### Flattens evicted by the same call's other graph slots still thrash with no warning
**Severity:** Minor
RV-169's second finding. `held` counts only the flattens' PNG bytes (`GraphBakes.cs:99`, `:191`). The cache also holds every plain graph slot bake (`Put` at `GraphBakes.cs:150`) and the mask entries, and all of these count toward the same cap. A call whose flattens fit under the cap, but whose flattens plus its other graph slots do not, evicts a whole flatten (now one entry, so one 148 s miss). Nothing warns, because `held <= capBytes`.
Failure scenario: a layered material at 4096 on two meshes (about 400 MB, under 512 MiB) and, in the same model, a plain mesh-reading graph material at 4096 (for example `weathered-iron`, three slots of 30-60 MB). The first render puts both flattens, and then the iron slots push the cap and evict the first mesh's flatten. On the next render that mesh misses and is flattened again, and its put evicts the other flatten or the iron slots, which then miss in turn. No render reaches a full hit, and the reply's warnings say nothing about the cache. RV-169 suggested warning "when one `Resolve`'s puts exceed the cap". B-31 narrowed that to the flatten bytes, and its test (`LayeredBakesTests.A_meshs_flattened_slots_are_evicted_together_and_a_call_past_the_cap_warns`) has only layered slots in the cache. Counting every key this call uses (the `keys` list already holds them) would close the gap.
**Outcome:** fixed

Fix: B-32: the warning counts plain graph slot bakes' PNG bytes with the flattens'; tested with a call where the flatten alone fits and the flatten plus a plain slot does not. The cap is unchanged; a larger or adaptive cap goes to T-310.

## Summary

Round three. One Opus 5.5 reviewer checked RV-169's four answers and read B-31 in full. Three hold; the cache answer holds in part, and its two remaining gaps were put to the person as a third-round finding: Waystone's filter answered (2026-12-20) to fix the warning here and add the rest to T-310.

- Finding 1 (base PNG width not a layout size, Major): holds. `LayerFlatten.SizeOf` follows all five parts of the 2026-12-20 rule: the largest graph size or base PNG width, rounded up to a power of two, capped at 4096, floored at 1024 only when no graph names a size, and an all-256 stack stays at 256. Graph sizes are already powers of two from 64, so the result is always a layout size. The tests cover 1000, 32, 3000, all-256 and 2048 with a 512 graph, plus a real faces-masked flatten of a 1000-wide PNG, and the 1000 case fails on the old code. The guide and README state the rule. `define_layer` now judges UVs at `SizeOf` of `snapshot.Model`, which is the stored material after the new layer is added, and a sliver test fails without the change.
- Finding 2 (cache thrash past the cap, Minor): does not fully hold. This is its third round (RV-165 Graphs 2, RV-169), so it goes to the person, not to a fourth round. Storing a flatten as one entry is sound: the byte accounting, eviction, `LayerImage` sharing the key and `Count` now counting one entry per flatten are all correct and tested. But the over-cap warning's "render one mesh at a time" cannot work because `render` resolves every mesh, and a flatten pushed out by the same call's plain graph slots still thrashes without any warning. The remaining choice is the person's: a size cap or refusal, or flattening only the meshes drawn (B-31 chose neither).
- Finding 3 (`LayerImage` cache untested): holds. Unit tests cover the hit with a null `Baked` and one entry, the key shared with the 3D layer view for mask true and false, and `SheetVersions.Uvs` drawing a hit. Each would fail on the B-29 code.
- Finding 4 (no-channel layer reported as a broken mask): holds. `image {mask:false}` on a layer with no channels is refused, naming the layer and pointing to `mask:true`. `mask:true` still draws, and both are tested.
