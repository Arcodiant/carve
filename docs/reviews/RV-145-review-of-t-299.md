---
description: >-
  Review of T-299
---
# RV-145 — Review of T-299

**Status:** Answered

**Reviews:** T-299

**Round:** 1

**Previous:** —

**Diff:** 003d2300e3c1a959f88caefcdb95be08300b9a84 against origin/main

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

### A non-string `mesh` beside a query gets the wrong refusal, and the target error drops the others

`src/Carve.Server/QueryArguments.cs:80-82`: a `mesh` that is not a string is read as left out, so on a model with
several meshes `move {"mesh":3,"faces":{"where":"all"},"by":[0,1,0]}` is refused with `mesh: required, since the model
has 2 meshes: ...` (from `Model.Target(null)`, `src/Carve.Core/Model.cs:374`) rather than the tool's own
`mesh: expected a string, got 3` (`MeshToolSupport.MeshName`). And `return error` there returns the target error alone,
dropping any problems already gathered for an earlier argument (a malformed `vertices` object, say). Checked by reading
`Resolve`, `MeshName` and `Model.Target`; not run. Small: only a malformed call is affected. Fix: when `mesh` is present
and not a string, return null from `Resolve` (leave the arguments as sent) so the tool refuses it as it does today; and
add the target error to `errors` rather than returning it alone.

**Outcome:** fixed

Fix: A `mesh` that is neither a string nor absent leaves every argument as sent, so the tool gives its own `mesh: expected a string` refusal; a target problem (several meshes, unknown name, no mesh) is added to the list beside the other arguments' problems rather than returned alone. `QueryArgumentTests.A_query_is_matched_on_the_named_mesh_and_a_bad_mesh_is_refused_as_without_one` covers the named mesh, the left-out one with two meshes and `mesh: 3`.

### get_weights is widened, and its nothing-matched refusal says "an edit"

`src/Carve.Server/QueryArguments.cs:87`: `Widen` matches get_weights' `vertices` (a reading tool, refused in scripts),
so a query matching nothing there is refused with "an edit needs at least one", which is wrong for a read; the guide
(`guide/asking-the-mesh.md`, `guide/scripts.md`) and ScriptsTopic say the query form is for tools that change the model.
Checked from `GetWeightsTool.cs:33-45` (vertices is an integer array, so `TakesIds` matches) and the as-built list naming
get_weights. Harmless otherwise. Fix: word the refusal without "edit" (e.g. "the call needs at least one"), or say in the
as-built note and guide that get_weights takes it too.

**Outcome:** fixed

Fix: The refusal now says "the call needs at least one". get_weights keeping the query form is deliberate (a read of the same id list; the schema rule is one shape, not a list of tools), and the task's As built names it among the widened tools.

## Summary

The change does what the scope asks: one shared place (`QueryArguments`, hooked into `MeshToolSupport.Create` and run by `JournalledTool` after the journal clones the arguments as sent), every faces/vertices/edges id argument of a model-changing tool widened in place with the other shapes left alone, resolution on `store.Current` so it sees a `run_script` batch's state (a statement's arguments dictionary is a fresh one per call, so the rewrite touches nothing shared), save_script writing the query, and both texts updated within the cut; the as-built notes match the code, including the disclosed window between resolving and the edit's lock on a direct call. I ran QueryArgumentTests, HelpToolTests, EditTool(Definition)Tests, DisplaceToolTests and the SaveScript/RunScript tests (130 passed); the loop_cut test is meaningful through its `move vertices` step (the extruded top's vertex ids shift after the cut), though its `extrude` step alone would pass with literal ids since face 3 keeps its id. The two findings are small: a misleading refusal for a malformed `mesh` beside a query, and get_weights' refusal wording.
