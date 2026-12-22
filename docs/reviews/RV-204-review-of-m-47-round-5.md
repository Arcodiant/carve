---
description: >-
  Review of M-47, round 5
---
# RV-204 — Review of M-47, round 5

**Status:** Answered

**Reviews:** M-47

**Round:** 5

**Previous:** RV-203

**Diff:** 16997c8feed7c675536b924ba237cbe1d450e277 against origin/main

**Reviewer:** claude-opus-5-5 (one reviewer: the answers to RV-203)

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings, saying
     what was found and where, with an **Outcome:** line left as —; the implementer fills each
     with `fixed`, `skipped: <reason>` or `no change needed: <reason>`, then sets
     **Status:** Answered. Several reviewers in one round write into this one file, each under
     its own `## Findings: <its part>` heading in place of ## Findings; every ### under any of
     them is a finding. See the cairn skill's references/artifacts.md and orchestration.md. -->

## Findings

Read-only review of `22c27bb9`, which answers RV-203. No build or test was run, since the commit changes docs only.

### `LabelsWorld.Frame`'s summary credits the wrong review for dropping the spread check

- **Where:** `scenarios/Carve.Scenario.Labels/LabelsWorld.cs:138`, "...so none is checked on its own (RV-194)."
- **What is wrong:** RV-194 moved the spread check onto the label-face sites (`f73944cc`), and RV-198 dropped it
  (`7d6a5de3`), as the comment at `:209` says. The summary and the comment in the same method name different reviews.
- **Severity:** nit

**Outcome:** skipped: a review id in a code comment, with no effect on behaviour or on any check. The comment at `:209`
names RV-198 correctly. Fixing it would change the scenario's source and open another review round for one id.

### T-390's "Since the review" bullet calls the breakup a channel

- **Where:** `docs/tasks/T-390-graph-slot-parameters-in-carve.md:123`; `CheckTool`'s description (`:61`) has the same gap.
- **What is wrong:** a breakup's notes are worded `layers['<name>'].mask.breakup: ...` (`GraphSlotProblem.cs:142-146`,
  `LayeredBakesTests.cs:116`), not under a `<channel>`.
- **Severity:** nit

**Outcome:** fixed

*Answer:* the T-390 bullet now gives `layers['<name>'].mask.breakup: ...` for the breakup. `CheckTool`'s description
is not changed. It sits near its 3,686 cap, and its `help` Reference and the tests carry the exact form.

Checked, no finding:

- the commit's scope (docs and `CLAUDE.md` only);
- `CLAUDE.md`'s Labels row against `LabelsWorld`;
- T-390's bullet on `check`'s notes, layer notes, the prefix, the position wording and the UTF-16 limit, each against
  the tests;
- T-390's structure;
- T-397's comma.

## Summary

Round 5: one Opus 5.5 reviewer checked RV-203's answers, which all hold. Two new nits: one fixed in T-390's As built, and one comment attribution skipped. This round changes only tracker files, so the reviewed diff stands.
