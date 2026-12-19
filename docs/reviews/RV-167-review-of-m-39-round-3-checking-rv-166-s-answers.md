---
description: >-
  Review of M-39, round 3: checking RV-166's answers
---
# RV-167 — Review of M-39, round 3: checking RV-166's answers

**Status:** Answered

**Reviews:** M-39

**Round:** 3

**Previous:** RV-166

**Diff:** 48a7e1b6c890ec32072cae60d8fe04bfaed79f2e against b467a839

**Reviewer:** one reviewer, claude-opus-5-5, checking RV-166's five answers and commit `8f28c807`

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings, saying
     what was found and where, with an **Outcome:** line left as —; the implementer fills each
     with `fixed`, `skipped: <reason>` or `no change needed: <reason>`, then sets
     **Status:** Answered. Several reviewers in one round write into this one file, each under
     its own `## Findings: <its part>` heading in place of ## Findings; every ### under any of
     them is a finding. See the cairn skill's references/artifacts.md and orchestration.md. -->

## Findings

No findings.

## Summary

One Opus 5.5 reviewer checked RV-166's five answers; all hold, and `8f28c807` broke nothing found (server-unit passed, with the description length check).

- Nine RV-164 Fix lines name commits not on the branch: holds. Every hash in a `Fix:` line of `docs/reviews/RV-164-review-of-m-39.md` is an ancestor of HEAD `821cba55` by `git merge-base --is-ancestor`. That is 20 hashes, including `92d98478` on line 152.
- CLAUDE.md Cuts row "from three sides": holds. The row now names front-right, back-right, above and left, plus the wireframe with the new faces highlighted, then smooth, then undone. This matches `scenarios/Carve.Scenario.Cuts/BevelStage.cs:81-96, 110-128` and its summary at `:15-17`.
- README bevel line leaves out smooth: holds. `README.md:17` now reads "on the coloured block, smooth with its top-front edge hard". That matches `tests/Carve.Core.Tests/BevelSampleTests.cs:36`: six colours and `MeshShade.Of(ShadingMode.Smooth, [(2, 3)])`, with [2,3] being the top-front edge. The example-call pin at `BevelToolTests.cs:54` still holds.
- `Place`'s summary: holds. `src/Carve.Core/MeshEditor.cs:61-63` now says "a blend of live vertices, new ones included". The code checks `remade` terms with `LiveVertex` (`:71`, `:247-252`), which accepts any id below `VertexCount` that is not removed, so new vertices are accepted.
- `bevel`'s reflex refusal wording: holds. `src/Carve.Server/BevelTool.cs:28` now reads "a face corner of 180 degrees or more at a bevelled vertex". This matches `src/Carve.Core/MeshBevel.cs:84-95`: the check runs for every corner of every face at a vertex in `corners`, before the `!bin && !bout` skip. The 3,686 limit holds: `BevelToolTests.cs:51` passes in server-unit (PASS, J-20261219-101216-39554d).

Nothing else in `8f28c807` is broken. The diff touches only those five places. No stale copy of the old wording remains outside docs/reviews, and server-unit passes.
