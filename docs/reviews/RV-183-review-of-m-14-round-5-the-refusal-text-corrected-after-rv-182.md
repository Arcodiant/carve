---
description: >-
  Review of M-14, round 5: the refusal text corrected after RV-182
---
# RV-183 — Review of M-14, round 5: the refusal text corrected after RV-182

**Status:** Answered

**Reviews:** M-14

**Round:** 5

**Previous:** RV-182

**Diff:** 261b62993659b4a4f983b05ed3d803e8f44ad508 against b49c7881

**Criteria:** 6ecf49458821bdda395069ad0b1376b469210c20 (with D-1, D-2, D-5, D-6, D-8)

**Reviewer:** one reviewer, claude-opus-5-5: the refusal text after RV-182

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD` with
     the tracker's docs/ left out (reviews.diff_patch_id computes it). Criteria: filled at reserve,
     a fingerprint of the reviewed item's acceptance criteria and the design decisions they cite;
     leave it as it is. Reviewer: the model or agent that reviewed. The reviewer writes one ### per
     finding under ## Findings, saying what was found and where, with an **Outcome:** line left as
     —; the implementer fills each with `fixed`, `skipped: <reason>`, `no change needed: <reason>`
     or `deferred to <ID> (owner: <who>): <reason>`, then sets **Status:** Answered. Several
     reviewers in one round write into this one file, each under its own `## Findings: <its part>`
     heading in place of ## Findings; every ### under any of them is a finding. See the cairn
     skill's references/artifacts.md and orchestration.md. -->

## Findings: the refusal text after RV-182 (claude-opus-5-5)

The help sentence matches `Fits()` exactly (a value is named only if `solved > 0 && solved < thickness` and its one build succeeds, and a value not under the thickness asked is never built), but the new code comment gives a reason for the skip that the code does not support.

### The comment says the skip keeps a refusal to one extra build, but building the solved value would also be one build

`src/Carve.Core/MeshSolidify.cs:136-137`. The comment now reads "a value not under the thickness asked is not tried, to keep a refusal to one extra build, though it may build". But `Fits()` memoises one `Build(solved)` in `builds` (line 140), so dropping the `solved < thickness` test would still cost at most one extra build per refusal. RV-182 says the same of its own suggested fix ("build it (still at most one extra build)"). The build count is the same either way, so the stated reason is false, and it would mislead whoever picks up B-51 into thinking that trying the value costs more. Suggested fix: state the skip without a cost reason, for example "a value not under the thickness asked is not tried, though it may build (RV-182, B-51)", or give the real reason: the message names it as the largest thickness that fits, which a value at or above the one asked cannot honestly be called.

**Outcome:** skipped: a comment's stated reason, the fifth round on this hint; recorded in [B-51](../bugs/B-51-solidify-s-refusal-names-no-thickness-on-gentle-meshes-where-the-true-limit-sits-just-under-the-solved-one.md), whose fix rewrites that code

## Summary

The help sentence matches the code. One finding, on a code comment's stated reason.
