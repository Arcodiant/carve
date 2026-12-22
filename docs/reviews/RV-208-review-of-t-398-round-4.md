---
description: >-
  Review of T-398, round 4
---
# RV-208 — Review of T-398, round 4

**Status:** Answered

**Reviews:** T-398

**Round:** 4

**Previous:** RV-207

**Diff:** 6b3e0448dc0434e37fedf3b75378f063de84b402 against origin/main

**Reviewer:** a fresh Claude Opus 5.5 subagent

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

RV-207's one outcome holds. `RenderOutput.SizeProblem` (src/Carve.Server/RenderOutput.cs:35) now says `(the answer shows each frame or tile scaled down to 1024)`, and tests/Carve.Server.Tests/RenderOutputTests.cs:41 pins the whole sentence. The wording about the inline image now agrees across the change: the argument text (RenderOutput.cs:24) and the class doc (:9); render's description (src/Carve.Server/RenderTool.cs:193) and Reference (:230-234, with the worked sheet and comparison sizes 3073 x 2049 and 3072 x 1024); `Answer`'s caption, which gives the real shown size (RenderOutput.cs:87, pinned at RenderOutputTests.cs:177 and :189); guide/asking-the-mesh.md:13; and the As built's inline-rule and sheets bullets. render_glb's description (src/Carve.Server/RenderGlbTool.cs:58), guide/characters.md:28 and the shared refusal, which render_glb and the `uvs` path also give, are right for their single frame, since a lone frame is "each frame" too. The other pins of the refusal are prefix matches (RenderTests.cs:383, RenderOutputTests.cs:42 and :65, CubeScenario.cs:189), so the change breaks none of them. I found nothing else in the change that the earlier rounds missed.
