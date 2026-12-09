---
description: >-
  Review of B-22, round 2: checking RV-154's answers
---
# RV-155 — Review of B-22, round 2: checking RV-154's answers

**Status:** Answered

**Reviews:** B-22

**Round:** 2

**Previous:** RV-154

**Diff:** b8239d243b8c27f5d8bb8364471fec0145303a1f against origin/main

**Reviewer:** Claude Opus 5.5 (claude-opus-5-5)

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings, saying
     what was found and where, with an **Outcome:** line left as —; the implementer fills each
     with `fixed`, `skipped: <reason>` or `no change needed: <reason>`, then sets
     **Status:** Answered. Several reviewers in one round write into this one file, each under
     its own `## Findings: <its part>` heading in place of ## Findings; every ### under any of
     them is a finding. See the cairn skill's references/artifacts.md and orchestration.md. -->

## Findings

### The new bullet's part-tree caveat names only `translation`, though the bullet also turns and scales

`guide/cutting.md:13`. The bullet RV-154's first answer added covers moving, turning and scaling a whole mesh. Its caveat says only "in a part tree place a part with `define_part`'s `translation` instead". For a whole-mesh `rotate` or `scale` in a part tree, the counterparts are `define_part`'s `rotation` and `scale` (`src/Carve.Server/PartTools.cs:125-126`, `guide/parts.md:5`). A whole-mesh `rotate` there turns the part's geometry about its local bounds' centre, not about the part's pivot. That can still be what someone wants, but it is not placing the part. What the caveat says is true, but it covers only one of the three verbs the sentence offers. Changing it to "`define_part`'s `translation`, `rotation` and `scale`" would cover all three. `align`'s caveat on line 14 is right to name only `translation`, because `align` only moves. Wording only. Nothing behaves wrongly.

**Outcome:** fixed

The bullet now names `define_part`'s `translation`, `rotation` and `scale` (794f526d).

## Summary

Both of RV-154's answers do what their Outcomes say. The `{"where":"all"}` sentence in `guide/cutting.md` is now its own bullet before `align`'s. It names `mesh`, and it starts "- To move", so the `GuideExample` helpers in `MergeBridgeToolTests`/`MergeBridgeToolDefinitionTests` (they match "- `<tool>` ") are unaffected. The refusal in `MeshEdits.Reposition` now writes `{"where":"all"}`, as the descriptions do. The two exact-text lines in `RotateScaleTests`, the `Assert.Contains` in `QueryArgumentTests` and the bug file follow it. No spaced `{"where": "all"}` and no old refusal text is left anywhere in src, tests, guide, samples, scenarios or README; only the bug file's quote and the tests carry the new text. The rest of the diff holds up. Only a string changed in `Carve.Core`, so it stays engine-free, and no behaviour changed. The descriptions stay under the 3,686-character cut, because `HelpToolTests` passes. "Like every edit here it works in the mesh's own coordinates" is true per the part-tree sentence every mesh tool shares (`PartTools.cs:16`). The regression test proves what the bug file claims: 16 vertices are taken by each of move, rotate and scale, the moved bounds' min is (5, 0, 3), the other mesh is still at x 0..2 after all three, and an empty move is still refused with the hint. I ran `RotateScaleTests` (Core, 28 passed) and `QueryArgumentTests`, `HelpToolTests`, `QuickReferenceTests`, `MergeBridgeTool*`, `MoveTests` and `RotateScaleToolTests` (Server, 55 passed). There is one new wording nit. The round-1 fix brought it in: the new bullet's part-tree caveat names only `translation`, though the bullet also offers turning and scaling.
