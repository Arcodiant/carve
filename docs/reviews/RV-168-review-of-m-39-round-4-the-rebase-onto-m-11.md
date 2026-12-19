---
description: >-
  Review of M-39, round 4: the rebase onto M-11
---
# RV-168 — Review of M-39, round 4: the rebase onto M-11

**Status:** Answered

**Reviews:** M-39

**Round:** 4

**Previous:** RV-167

**Diff:** 71bca45735bda77345d5cfb19a5e99cd339cccc8 against 9270d4ab

**Reviewer:** one reviewer, claude-opus-5-5, checking the rebase onto M-11 (0.28.0)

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

One Opus 5.5 reviewer checked the conflicts of the rebase onto M-11 and how M-11's relations meet `bevel`. Not run: a bevel on a model with relationships; no suite does that directly.

I compared the four conflicted files (`CarveServer.cs`, `HelpTool.cs`, `ToolHarnessTests.cs`, `CLAUDE.md`) at HEAD `8793f0f5` with `origin/main` (`9270d4ab`, which contains M-11's `6d6c62bc`) and with `f49086c8`, using word diffs. Against `main`, the only additions are bevel's: `BevelTool.Create()`, the help entry, count 64 to 65 with "T-256's bevel", and the Cuts and `samples/` row text. Against `f49086c8`, the only additions are M-11's: relate, unrelate, measure and cast_ray in the tool list and in help, and its CLAUDE.md rows. Nothing is lost or duplicated. The 63 `Create()` calls plus render and render_glb make 65, and so do `EveryToolStage`'s 47 model-changing and 18 other tools, with bevel and relate/unrelate in the first list and measure/cast_ray in the second. `guide/tools.md` has bevel's row and M-11's rows.

Interaction: relationships name parts, not vertex ids. `Relations` and `Measure` read triangle corners from `Model.Join`, so the vertices bevel deletes are never seen. The `relations` block is added for every tool by `JournalledTool` and `RelationsReport`, and bevel uses the same `MeshToolSupport.Edit` path as `move` and `scale`. scenario-measure runs those on the related rover, so bevel on a related model needs no separate path. M-39 did not change `Model.cs`, `MeshToolSupport.cs` or `CarveFile.cs`.
