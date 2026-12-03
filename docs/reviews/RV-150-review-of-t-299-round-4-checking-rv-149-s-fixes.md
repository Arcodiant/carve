---
description: >-
  Review of T-299, round 4: checking RV-149's fixes
---
# RV-150 — Review of T-299, round 4: checking RV-149's fixes

**Status:** Answered

**Reviews:** T-299

**Round:** 4

**Previous:** RV-149

**Diff:** 902509d29dfb7e5da91f84f72350e69efe0d595b against origin/main

**Reviewer:** claude (one fresh agent)

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings, saying
     what was found and where, with an **Outcome:** line left as —; the implementer fills each
     with `fixed`, `skipped: <reason>` or `no change needed: <reason>`, then sets
     **Status:** Answered. Several reviewers in one round write into this one file, each under
     its own `## Findings: <its part>` heading in place of ## Findings; every ### under any of
     them is a finding. See the cairn skill's references/artifacts.md and orchestration.md. -->

## Findings

### Nit: "no other problem" reads wider than the check

`docs/tasks/T-299-a-faces-vertices-or-edges-argument-takes-a-select-query.md:62` says that with no mesh "and no other
problem" the call gets `<tool>: there is no mesh yet; ...`, and RV-149's first Outcome says "only when no argument has a
problem of its own". `Resolve` (`src/Carve.Server/QueryArguments.cs:102`) only sees the query arguments, so on an empty
model `move {"faces":{"where":"all"},"by":"x"}` still gets the no-mesh line alone, where `move {"faces":[0],"by":"x"}`
gets `MoveTool.Run`'s `by:` problem (`MoveTool.cs:85-87`, before `Edit`). That is the already-stated "these come alone,
not beside the tool's own problems with its other arguments" rule, so the behaviour is as designed; only the wording
overclaims. Fix: say "no problem with a query argument" in the As built line.

**Outcome:** fixed

Fix: The As built line now says "no problem with a query argument"; the behaviour (other arguments' problems are the tool's, after the queries resolve) is as the task file's refusals paragraph already states.

## Summary

Read `QueryArguments.Resolve` in full and `MoveTool.Run`; ran `QueryArgumentTests` (11 passed). Both RV-149 Outcomes
match the code. The no-mesh answer is now given only when `errors` is empty, so a malformed or ungrammatical query
argument beside a good query on an empty model is listed by `Failed`, as `MoveTool.Run` lists its argument problems
before `Edit` gives its no-mesh line; with errors the no-mesh fact is dropped, which is also what the tool does. `noMesh`
and a target problem are exclusive (`noMesh` needs `problem is null`), and a query that matched nothing cannot sit beside
`noMesh`, so no other path changes. The new empty-model assertion fails under the old ordering (the old code returned
the no-mesh line alone), so it pins the fix. The two-mesh test now pins "once" (`Assert.Single` over the `mesh: required`
line with good `faces` and `edges` queries around a malformed `vertices`) and "before" (malformed `faces`, good
`vertices`). The As built line is accurate except for one wording nit: "no other problem" means no query-argument
problem. One nit, no correctness finding.
