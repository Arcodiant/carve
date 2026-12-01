---
description: >-
  Review of BA-1 round 2: checking RV-121's answers
---
# RV-122 — Review of BA-1 round 2: checking RV-121's answers

**Status:** Answered

**Reviews:** BA-1

**Round:** 2

**Previous:** RV-121

**Diff:** 9a23d85843c32078cde6760be0367aa4e227e3d5 against origin/main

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

## Summary

One reviewer checked RV-121's answers against the fix commit (387cb1a4) and skimmed the batch's code diff against origin/main for anything the fixes broke.

All three fixes are correct and complete:
- **Acceptance-round launchers.** `prepare-script-round.ps1`, `prepare-shapes-round.ps1` and `prepare-weathering-round.ps1` now give every server entry `env = @{ UpdateCheck = 'false' }`, which reaches the server through EngineHost's environment configuration (`UpdateCheck.Key`). These three are the only scripts that write an `.mcp.json`, so no launcher is left with the check on.
- **`bounded-run.ps1`.** The prior value is saved before the `try` and put back in the `finally`; assigning `$null` removes the variable when it was unset, so the caller's session ends as it began, and the child still inherits `false`.
- **README.** The documented request now matches `UpdateCheck.cs`, `?per_page=100` included.

The fix commit changes nothing else in code, and the rest of the diff is as RV-121 reviewed it. No new findings.
