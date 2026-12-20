---
description: >-
  Follow-up review of M-30's B-32
---
# RV-171 — Follow-up review of M-30's B-32

**Status:** Answered

**Reviews:** M-30

**Round:** 4

**Previous:** RV-170

**Diff:** 6e1e3aa60180f313ec3eb2094ab7d1004600fd95 against b467a8394554c69261358c9e7091db416ff25169

**Reviewer:** claude-opus-5-5 (one reviewer: B-32's change only)

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings, saying
     what was found and where, with an **Outcome:** line left as —; the implementer fills each
     with `fixed`, `skipped: <reason>` or `no change needed: <reason>`, then sets
     **Status:** Answered. Several reviewers in one round write into this one file, each under
     its own `## Findings: <its part>` heading in place of ## Findings; every ### under any of
     them is a finding. See the cairn skill's references/artifacts.md and orchestration.md. -->

## Findings: B-32's change (claude-opus-5-5)

### A slot whose key is shared is counted once per use, so the cap warning fires when the cache holds it once
**Severity:** Minor
`held += png.Length` (`src/Carve.Server/GraphBakes.cs:151`) runs on every `Slot` call, cache hit or bake, with no check that this call already counted the key. `GraphSlotBake.Key` (`src/Carve.Graphs/GraphSlotBake.cs:96-112`) leaves out the mesh for a graph that does not read it, leaves out the material, and gives every slot but metallic-roughness base colour's packing. So one cache entry is counted many times in these cases:
- a non-mesh-reading slot of a material that reads the mesh through another slot (`Resolved` runs once per mesh and once per kept level, `GraphBakes.cs:236-249`);
- two materials that name the same graph, output and size;
- one output in base colour and emissive (or occlusion, or normal) of one material.

The flatten term (`:192`) does not have this problem because its keys are per mesh.
Failure scenario: a material with base colour, normal and roughness from `planks.texgraph` at 4096 (no mesh nodes, roughly 30-60 MB of PNG each, by RV-170's figures) and an occlusion slot from a `mesh_occlusion` graph at 1024. The material is worn by six crate meshes, or by two meshes with two kept levels each. The cache holds the three planks PNGs once (about 120-180 MB) plus six small occlusion bakes, well under 512 MiB, and every later render is a full hit. But `held` counts the planks slots six times (about 700 MB-1 GB). So every render that bakes anything warns "the bakes in this call take ... MiB, more than the bake cache keeps, so the next render flattens some again; lower the stack's sizes". The warning is false, and an agent that follows it lowers sizes it did not need to. Checks 2 and 4 ask for exactly this ("no false warning on an ordinary model"). Fix: count a key only the first time this call meets it (a `HashSet<string>` beside `keys`, or sum over `keys.Distinct()`).
**Outcome:** fixed

Fix: B-33, by Waystone's filter's answer (2026-12-20): Resolve counts each distinct cache key (GraphSlotBake.Key or LayerFlatten.Key) once per call; tested with six meshes sharing one graph material and no layers, which warned before the fix and does not now.

### Now that plain slots count, the warning can fire on a model with no layer stack, and it still names flattens and "the stack's sizes"
**Severity:** Minor
B-32 makes plain graph slot bakes count toward the warning (`GraphBakes.cs:151`), but the text at `GraphBakes.cs:415` still assumes a layered material: "so the next render flattens some again; lower the stack's sizes". RV-170's second finding asked for the warning to cover thrash that plain slots cause. That case can now happen with no layered material at all.
Failure scenario: a model with no layered material, where several meshes wear mesh-reading graph materials at 4096 (for example `weathered-iron` and `weathered-staves`, each slot keyed per mesh, so there is no double count). Their slots add up to more than 512 MiB. Before B-32 there was no warning. Now the reply says some flattens will be redone and tells the agent to lower "the stack's sizes". The model has no stack and nothing is flattened, so the only remedy the warning offers names nothing the agent can find. What works is lowering the graph slots' `size`. Check 1 asks for a remedy that can work, and here it cannot. Fix: word the remedy for both cases, for example "re-bakes some; lower the graph slots' or the layer stack's sizes".
**Outcome:** fixed

Fix: B-33: the warning reads "the bakes this call needs take N MiB, more than the bake cache keeps, so the next render bakes some again; lower their sizes", fitting plain bakes and flattens alike; the no-remedy test matches the whole text.

## Summary

A follow-up review of B-32 only. Its two findings went to the person as the fourth pass on the over-cap warning; Waystone's filter answered (2026-12-20): count each distinct cache key once per call, word the warning for plain graph bakes and flattens alike, and check the fix with one short review of that change.

RV-170's first answer holds: the warning no longer offers "render one mesh at a time", and for a layered material over the cap, "lower the stack's sizes" is a remedy that works. The new test fails on the old text.

RV-170's second answer holds in part. Plain slot bakes are now counted, and the new test fails on the old code: with a cap of the flatten's bytes plus 1, the old code warned only past the flatten bytes, so it stayed silent. Both new tests pass here, as do the other 11 `LayeredBakesTests`. But the count adds a shared slot key once per use, not once per entry, so an ordinary multi-mesh or kept-level model can get a false warning. And the text still speaks only of flattens and the stack, now that a model with no stack can trigger it.

T-310's Notes carry the RV-170 line (flatten only the drawn meshes, and a larger or adaptive cap).
