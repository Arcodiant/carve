---
description: >-
  Review of T-299, round 3: checking RV-147's fixes
---
# RV-149 — Review of T-299, round 3: checking RV-147's fixes

**Status:** Answered

**Reviews:** T-299

**Round:** 3

**Previous:** RV-147

**Diff:** c1e13d56ab2ecfc888c669738b0b19d5f897975c against origin/main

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

### With no mesh, one well-formed query drops every malformed query argument's problems

`src/Carve.Server/QueryArguments.cs:102`: `noMesh` is checked before `errors`, so on an empty model
`move {"faces":{"where":"all"},"vertices":{"bogus":1},"by":[0,1,0]}` (or with the malformed one first, since the target
is only looked up on the first query that parses) is refused with `move: there is no mesh yet; ...` alone, and the
`vertices: expected ... got an object` line collected in the loop is thrown away. That is the drop RV-147's first finding
fixed for a target problem, back for the no-mesh case, and it is not how the tools answer it: `MoveTool.Run`
(`MoveTool.cs:81-89`) returns `Failed` with its argument problems first and only reaches `Edit`'s no-mesh line when there
are none. It also depends on whether any query is well-formed (all malformed: the target is never looked up and the
shape problems are listed). Checked by reading; not run. Small, malformed calls only. Fix: one condition,
`if (noMesh && errors.Count == 0) return MeshToolSupport.Error(...)`; with errors, `Failed` lists them as MoveTool would.

**Outcome:** fixed

Fix: The no-mesh answer is given only when no argument has a problem of its own (`noMesh && errors.Count == 0`), as the tools do; `A_query_on_an_empty_model_is_refused_as_an_id_list_is` now also holds that a malformed `vertices` beside a good query on an empty model is listed.

### Nit: the mesh-problem test does not pin "listed once" or "before"

`tests/Carve.Server.Tests/QueryArgumentTests.cs:89-92`: the comment says a mesh problem is listed once, beside query
problems "before or after it", but the call has one good query (`faces`) and a malformed one after it (`vertices`), and
the assertions are `Contains`. Two good queries on the two-mesh model (e.g. `faces` and `vertices` both `{"where":"all"}`)
with a count of `mesh: required` lines would pin "once"; a malformed `faces` with a good `vertices` would pin "before".
The code does both (the `Lazy` runs once); only the test is weaker than its comment.

**Outcome:** fixed

Fix: The test now counts the mesh problem (exactly one, with two good queries beside a malformed one) and runs the malformed argument both after and before the good query.

## Summary

Read `QueryArguments.Resolve` in full, `MeshToolSupport.MeshName`, `Absent`, `Failed`, `Error`, `NoMesh`, `Target` and
`Edit`, `Model.Target` (`src/Carve.Core/Model.cs:374`) and `MoveTool.Run`; ran `QueryArgumentTests` (11 passed).
RV-147's four Outcomes match the code. The `break` is gone: the target is looked up once through the `Lazy`, on the first
query that parses, and later arguments' shape and grammar are still checked. `mesh: 3` now goes through `MeshName` and is
refused from `Resolve` with no `faces` line (asserted). `mesh: null` reads as left out (`Absent`). A call with no query
argument, or with ids only, never touches the `Lazy` and passes through untouched; the arguments are rewritten only when
there are no problems. The `Lazy`'s closure over `errors` and `noMesh` is sound: it runs inside the loop, before either
is read after it, and `noMesh` is only set when the name was good and the model is empty. The new two-mesh test pins the
named mesh (the query matches only on `b`), and `A_query_on_an_empty_model_is_refused_as_an_id_list_is` holds the two
refusals equal. The As built refusals line is accurate except that, per the first finding, a no-mesh call also hides
the other query arguments' problems. One small finding (no-mesh check ordering, a one-condition fix) and one test nit.
