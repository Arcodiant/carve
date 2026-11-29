---
description: >-
  Review of T-236 round 4, checking RV-110's answer
---
# RV-111 — Review of T-236 round 4, checking RV-110's answer

**Status:** Answered

**Reviews:** T-236

**Round:** 4

**Previous:** RV-110

**Diff:** 6ab7b4898d0f28b36ba28798b3389f6b91bc69cc against origin/main

**Reviewer:** one fresh reviewer, claude-opus-5-5 (Claude Opus 5.5), checking RV-110's answer

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings, saying
     what was found and where, with an **Outcome:** line left as —; the implementer fills each
     with `fixed`, `skipped: <reason>` or `no change needed: <reason>`, then sets
     **Status:** Answered. Several reviewers in one round write into this one file, each under
     its own `## Findings: <its part>` heading in place of ## Findings; every ### under any of
     them is a finding. See the cairn skill's references/artifacts.md and orchestration.md. -->

## Findings

Nothing is wrong: RV-110's Outcome holds. With the stand-in as `Blank(g, mid)` (src/Carve.Server/DisplaceTool.cs:100) the build is clean and DisplaceToolTests pass 11 of 11. A probe (artifacts/rv111/probe) ran Core's `Displacement.Displace` on the L-block subdivided 3 levels with box UVs, at both of the test's calls (amount -0.3 at midlevel 0, amount 0.3 at midlevel 1), with a 1 x 1 field at each of 22 constants from -3 to 10 (0.001, 0.5, 0.999, 1.001 and 10 among them). Every constant other than the midlevel was refused in at least one call, so the test fails for each of them. The reason holds for any constant c: one of the two calls sinks every vertex by at least 0.15, the sink that RV-109 showed folds a face. The change adds no new problem. If the `Replace` that makes `full.texgraph` matched nothing, the second call would sink every vertex 0.3 and fail loudly, not pass silently. The second call runs on the mesh the first left unchanged, and `largest` is exactly 0 in both.

## Summary

No findings: the midlevel-1 case catches every stand-in constant other than the midlevel, and the change brings in nothing new.
