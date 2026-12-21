---
description: >-
  Re-review of T-375: RV-177 answers
---
# RV-178 — Re-review of T-375: RV-177 answers

**Status:** Answered

**Reviews:** T-375

**Round:** 3

**Previous:** RV-177

**Diff:** b97d7cbb7768e52bce5f618571bbec013a451691 against 593bd1a4

**Reviewer:** Claude Opus 5.5

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings, saying
     what was found and where, with an **Outcome:** line left as —; the implementer fills each
     with `fixed`, `skipped: <reason>` or `no change needed: <reason>`, then sets
     **Status:** Answered. Several reviewers in one round write into this one file, each under
     its own `## Findings: <its part>` heading in place of ## Findings; every ### under any of
     them is a finding. See the cairn skill's references/artifacts.md and orchestration.md. -->

## Findings

None.

## Summary

Both RV-177 answers hold. `guide/asking-the-mesh.md:8` now names every non-shape flag in
`src/Carve.Core/MeshQuery.cs`'s per-kind flag tables: vertices `unattached` and `boundary` (on an open edge,
`OnOpenEdge`), edges `open`, `manifold`, `nonmanifold`, and faces `open` ("with an open edge", any of its edges
having one face) and `non_planar`; the remaining flags (`up`, `down`, `sides`, `vertical`, `horizontal`, `sharp`)
are on the next bullet. The descriptions agree with `src/Carve.Server/SelectTool.cs`'s text (lines 30, 32, 35).
RV-176's three outcomes are plain `fixed`, and `cairn lint` reports clean.
