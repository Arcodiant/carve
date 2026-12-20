---
description: >-
  Check of M-30's B-33
---
# RV-172 — Check of M-30's B-33

**Status:** Answered

**Reviews:** M-30

**Round:** 5

**Previous:** RV-171

**Diff:** 4e151705ae6cbe1e065b597ed1276ca627c2ef0e against b467a8394554c69261358c9e7091db416ff25169

**Reviewer:** claude-opus-5-5 (one reviewer: B-33's change only)

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings, saying
     what was found and where, with an **Outcome:** line left as —; the implementer fills each
     with `fixed`, `skipped: <reason>` or `no change needed: <reason>`, then sets
     **Status:** Answered. Several reviewers in one round write into this one file, each under
     its own `## Findings: <its part>` heading in place of ## Findings; every ### under any of
     them is a finding. See the cairn skill's references/artifacts.md and orchestration.md. -->

## Findings: B-33's change (claude-opus-5-5)

### A layer mask bake still goes into the cache uncounted
**Severity:** Nit
`Viewed`'s mask branch (`src/Carve.Server/GraphBakes.cs:212-222`) caches the mask PNG under `"mask:" + LayerMaskBake.Key(...)` with `Put(key, png)` but never adds it to `held`. So among the bakes one call can cache, this is the only kind the `counted`/`held` sum leaves out. Check 1 asks that nothing be left uncounted. The diff did not cause this: B-32's `held` skipped masks too, and B-33's text says only slots and flattens. But the new comment "the PNG bytes of every bake ... this call needs" and the warning's "the bakes this call needs" now claim a whole count.
Failure scenario: `render` with `layer`/`show: mask` on a layered material at 4096 worn by several meshes, beside graph materials whose slots come near the 512 MiB cap. Each mesh's 4096 grey mask goes into the cache, and with them the call goes past the cap and evicts entries, but `held` stays under the cap and nothing warns. The next render bakes again with no warning. The effect is small (a grey mask is a few MiB) and only matters close to the cap. Fix: `if (counted.Add(key)) held += png.Length;` after the mask's `Get`/`Put`, as `Slot` does.
**Outcome:** skipped: a Nit on the over-cap warning after four passes on it; filed to T-310's Notes, where the cache's budget is already tracked (closed per the project's rule on recurring Nits).

## Summary

A check of B-33 only. Both RV-171 answers hold; one Nit, filed to T-310.

RV-171's first answer holds. `counted` holds the exact strings the cache is keyed under: `GraphSlotBake.Key` for a slot and `LayerFlatten.Key` for a flatten, the same `key` passed to `Get`/`Find`/`Put`. Bytes are added on hit and on bake alike, and `held` sums the same `png.Length` / PNG sum that `Put` charges to `_bytes`. So a slot shared across meshes, kept levels, materials or packed slots (normal and occlusion share base colour's key and bytes; metallic-roughness has a key of its own) counts once, and each flatten counts once. The only cached bake left uncounted is the layer-mask view (Nit above).

RV-171's second answer holds. The warning reads "the bakes this call needs take N MiB, more than the bake cache keeps, so the next render bakes some again; lower their sizes", which fits plain slots and flattens alike, offers no "one mesh at a time", and names a remedy that works (lower the slot or stack size).

The new six-mesh test would fail on the old code. There the shared 4096 base colour is added on each of the six per-mesh `Resolved` calls, so held is 6B + 6c, above a cap of B + 6c, and the warning fires. Under the fix held equals the cap exactly, which does not pass `>`, because `Bytes` is the same PNG-length sum. The RV-170 case still warns: its test is unchanged apart from the text it asserts. I reviewed by reading the code and did not run the tests myself. The bug doc reports all 14 `LayeredBakesTests` and `cairn bug B-33 verify` passing.
