---
description: >-
  Review of T-236 round 3, checking RV-109's answers
---
# RV-110 — Review of T-236 round 3, checking RV-109's answers

**Status:** Answered

**Reviews:** T-236

**Round:** 3

**Previous:** RV-109

**Diff:** 4a059ede58701474a9e45ed9efeba8ab3a49ef80 against origin/main

**Reviewer:** one fresh reviewer, claude-opus-5-5 (Claude Opus 5.5), checking RV-109's answers

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings, saying
     what was found and where, with an **Outcome:** line left as —; the implementer fills each
     with `fixed`, `skipped: <reason>` or `no change needed: <reason>`, then sets
     **Status:** Answered. Several reviewers in one round write into this one file, each under
     its own `## Findings: <its part>` heading in place of ## Findings; every ### under any of
     them is a finding. See the cairn skill's references/artifacts.md and orchestration.md. -->

## Findings

### The new test pins a stand-in of 0, not a stand-in of the midlevel

- **Where:** tests/Carve.Server.Tests/DisplaceToolTests.cs:307
- **Severity:** Nit
- **Rubric:** tests
- **What is wrong:** `The_checks_before_the_bake_refuse_nothing_the_displace_would_make` runs at `midlevel` 0, so it fails on the old 0.5 stand-in but passes on any stand-in of 0, such as `Blank(g, 0f)`. Every other mesh-reading displace call in DisplaceToolTests also passes `"midlevel":0` (`ByGraph`, line 143). So the fix, height = `mid`, is only pinned where `mid` is 0. If the stand-in regressed to a constant 0, the default midlevel 0.5 would sink every vertex by `amount x 0.5` in the dry run, and no test would catch it. A midlevel other than 0 and 0.5 pins it: for example a graph of 1 everywhere at `midlevel` 1 and amount 0.3 on the same L-block. A stand-in of 0.5 or 0 then moves every vertex 0.15 or 0.3 inward, and the real field moves nothing.

**Outcome:** fixed

How: the test also displaces by a graph of 1 at midlevel 1 and amount 0.3 on the same L-block. With the stand-in fixed at 0 (`Blank(g, 0f)`) it fails, and with `mid` it passes; both were run.

RV-109's two Outcomes hold. (1) `Blank(g, mid)` gives `amount x (h - mid)` = 0: a 1 x 1 field samples to its one value exactly (a probe of 200,000 random float values and UVs through `HeightField.Sample`'s arithmetic found no difference). `PolygonMesh.Edit` is pure, so the dry run changes nothing, and its `report` is overwritten by the real call. Every refusal the dry run can still make is one the real run makes the same way on the same mesh, because none of them reads the heights: amount, midlevel, axis, unknown ids, pin_border without faces or group, a selection left empty after pinning, every selected vertex with no normal and no axis, and vertices without UVs. A stranded vertex is left out of both runs alike. The coarse warning is only a warning, and the dry run's is thrown away. On the OnMesh failure path, `Blank(graph, 0.5f)` is never sampled, because the selection is empty. The only way the two runs differ is that the real run can refuse a fold, which RV-109 already expected. (2) The text before `"faces"` in define_mesh's cube is only the vertex list, so `[0,` becomes `[3,` and `[1,` becomes `[4,` on exactly each vertex's x: 'box' is the unit cube over x 3 to 4. The build is clean, and DisplaceToolTests and HelpToolTests pass 21 of 21.

## Summary

One Nit (the new test pins the stand-in only at midlevel 0); both of RV-109's Outcomes hold in the code.

