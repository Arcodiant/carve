---
description: >-
  Review of T-278 round 3: checking RV-124's answer
---
# RV-125 — Review of T-278 round 3: checking RV-124's answer

**Status:** Answered

**Reviews:** T-278

**Round:** 3

**Previous:** RV-124

**Diff:** 63879d5f990c4c2f4bfb299f2d26758064a06e96 against origin/main

**Reviewer:** Claude (fresh subagent)

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings, saying
     what was found and where, with an **Outcome:** line left as —; the implementer fills each
     with `fixed`, `skipped: <reason>` or `no change needed: <reason>`, then sets
     **Status:** Answered. Several reviewers in one round write into this one file, each under
     its own `## Findings: <its part>` heading in place of ## Findings; every ### under any of
     them is a finding. See the cairn skill's references/artifacts.md and orchestration.md. -->

## Findings

### The rule omits a duplicate row as a failure

CLAUDE.md:283-287. Both `QuickReferenceTests` (tests/Carve.Server.Tests/QuickReferenceTests.cs:39, tests/Patina.Server.Tests/QuickReferenceTests.cs:21) fail when a tool has two rows (`Assert.Equal(rows.Count, rows.Distinct().Count())`). The rule names a missing row and a row naming no served tool, but not a tool listed twice. Minor: "a served tool has no row (or a row names no served tool)" could add "or has two".

**Outcome:** no change needed: the rule says what to update and why the test fails, not every assertion; a row listed twice fails its own `Assert.Equal` with a clear count, and a third round on wording in this one paragraph is not worth it (closed under the recurring-nit rule).

## Summary

The answer is true in substance. The paragraph now names the missing row, the stray row, differing `help` pointers, a `help` entry or topic named nowhere, and a broken link or anchor. It wraps at 82 characters or fewer like its neighbours, and the commit touched only CLAUDE.md and the RV-124 review file. One nit: the duplicate-row failure is not named. (The help-entry check accepts the pointer anywhere in tools.md, not strictly "on a row", which is close enough.)
