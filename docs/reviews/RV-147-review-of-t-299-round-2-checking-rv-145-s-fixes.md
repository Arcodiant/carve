---
description: >-
  Review of T-299, round 2: checking RV-145's fixes
---
# RV-147 — Review of T-299, round 2: checking RV-145's fixes

**Status:** Answered

**Reviews:** T-299

**Round:** 2

**Previous:** RV-145

**Diff:** 4e5867502024cba3586a58cf6d5c2715b93e27eb against origin/main

**Reviewer:** claude (one fresh agent)

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings

### A target problem still drops a later query argument's problems (the `break`)

`src/Carve.Server/QueryArguments.cs:84-88`: RV-145's Outcome says a target problem is now "added to the list beside the
other arguments' problems", and the task's As built says the same, but the `break` stops the loop, so only arguments
checked *before* the first good query are listed. Names run faces, vertices, edges, so on a model with two meshes
`move {"faces":{"where":"all"},"vertices":{"bogus":1},"by":[0,1,0]}` is refused with the `mesh: required ...` line alone;
the malformed `vertices` object (and any grammar fault in a later `where`) is never reported. Round 1's `return error`
dropped the earlier problems; this drops the later ones. Checked by reading the loop (move, rotate and scale take all
three names); not run. Fix: on a target problem record it once and keep looping, doing the shape and grammar checks for
the rest but skipping `MeshQuery.Select` (e.g. a `bool noTarget` checked before the `if (mesh is null)` block).

**Outcome:** fixed

Fix: The target is found once, lazily, on the first query that parses; a problem with it is listed once and the loop goes on, checking every later argument's shape and grammar and only skipping the match. Covered by the two-mesh `faces` + malformed `vertices` call in `A_query_is_matched_on_the_named_mesh_and_a_bad_mesh_is_refused_as_without_one`.

### With no mesh, a query call's refusal now differs from an id call's

`src/Carve.Server/QueryArguments.cs:86`: the fix swapped `MeshToolSupport.Target(...)` for `Model.Target` and lists
`MeshToolSupport.NoMesh` through `Failed`, so on an empty model `move {"faces":{"where":"all"},"by":[0,1,0]}` now reads
`move failed with 1 problem(s); the current mesh is unchanged:\nthere is no mesh yet; ...`, while
`move {"faces":[0],...}` (via `MeshToolSupport.Edit`, `MeshToolSupport.cs:312`) and round 1's query path both read
`move: there is no mesh yet; ...`. "The current mesh is unchanged" is also odd when there is none. Checked by reading
`Failed`, `Target` and `Edit`; no test covers the no-mesh case with a query. Small. Fix: when `problem` is null and the
target is null, return `MeshToolSupport.Error($"{tool}: " + MeshToolSupport.NoMesh)` as before (or leave the arguments
as sent with `return null` and let the tool say it).

**Outcome:** fixed

Fix: With no mesh at all `Resolve` returns `<tool>: there is no mesh yet; ...` as the tools do. `A_query_on_an_empty_model_is_refused_as_an_id_list_is` holds the query call's refusal equal to the id call's.

### `mesh: 3` beside a query is refused with a contradicting `faces` line too

`src/Carve.Server/QueryArguments.cs:82`: returning null leaves the query object in place, so MoveTool's `Ids`
(`MeshToolSupport.cs:430-433`) adds `faces: expected an array of integer ids, got an object` beside
`mesh: expected a string, got 3`, though the widened schema accepts that object. The new test only checks the `mesh`
line is contained, so it does not show this. It is what RV-145 suggested and only affects a malformed call, hence a nit.
Fix: either accept it and say so in As built, or (simplest) add `mesh: expected a string, got ...` to `errors`
(via `MeshToolSupport.MeshName`) and refuse from `Resolve` like the other target problems.

**Outcome:** fixed

Fix: `Resolve` reads `mesh` through `MeshToolSupport.MeshName`, so a non-string mesh is the tools' own `mesh: expected a string, got 3`, refused from `Resolve` with no `faces` line; the test asserts no `faces:` appears.

### The new test cannot tell the named mesh from the first one

`tests/Carve.Server.Tests/QueryArgumentTests.cs:80-83`: both meshes are the same cube, so a query resolved on mesh 0 gives
the same face ids as on `b`, and `MaxY` of the report (mesh `b`) is 1.5 either way. The name claims "a query is matched on
the named mesh", which the assertions do not pin. Fix: make `b` differ in a way the `where` sees (e.g. offset or a
different shape so `normal.y > 0.9` or a position test matches other ids), and assert on that. The two refusal
assertions do test what the name says.

**Outcome:** fixed

Fix: Mesh `b` is moved 5 m up first, and the query `min.y > 5.9` matches only on it: on `b` the top rises to 6.5, and on the first mesh the same query is refused as matching nothing.

## Summary

Read `QueryArguments.Resolve` in full, `Model.Target` (`src/Carve.Core/Model.cs:374`), `MeshToolSupport.MeshName`,
`Target`, `Failed`, `NoMesh`, `Absent`, `Ids`/`Pairs` and `MoveTool.Run`; ran `QueryArgumentTests` (10 passed). RV-145's
second finding is fixed as stated (the wording reads "the call needs at least one"; get_weights is named in As built).
The first is mostly fixed: a non-string `mesh` now reaches the tool's own `mesh: expected a string`, `mesh: null` is read
as left out (matching `Absent`), a bad or empty name gives the same `mesh: ...` text the tool would, and the arguments
dictionary is only rewritten when there are no errors, so nothing is left half-replaced. But the `break` means a target
problem is listed beside earlier arguments' problems only, not later ones, so the Outcome and the As built line
overstate it; the no-mesh refusal changed shape; the `mesh: 3` refusal carries a contradicting `faces` line; and the new
test does not pin which mesh a query is matched on. All four are small and touch malformed calls or test strength only.
