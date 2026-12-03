---
description: >-
  Review of T-300, round 2
---
# RV-135 — Review of T-300, round 2

**Status:** Answered

**Reviews:** T-300

**Round:** 2

**Previous:** RV-134

**Diff:** `7c4bb9ed89940da06197c58056a585491cfa1bad against origin/main`

**Reviewer:** claude-opus-5-5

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

RV-134's three fixes are correct. The Core gatehouse digest is re-taken with a T-300 comment. `Journal.cs:56` fills a `"mesh": null` the same way `MeshToolSupport.Absent` reads it, and puts the name first. The save_script description names open's exception, and at about 2,635 characters it is well under 3,686.
The change as a whole is sound. Every step-making tool with `mesh` in its schema, other than open, resolves a left-out mesh through `Model.Target`, which picks the one mesh when there is exactly one. `delete_mesh` requires `mesh`, so it never fills. `PushLocked` passes the pre-step `_current.Model`. save_script is the journal's only consumer. Adding `samples/*.carvescript` to core-unit's inputs is right, since its tests read both samples.
