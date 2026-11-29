---
description: >-
  Review of T-236
---
# RV-108 — Review of T-236

**Status:** Answered

**Reviews:** T-236

**Round:** 1

**Previous:** —

**Diff:** 2a628197247c16cc85ff42070de4ebe62ba0208b against origin/main

**Reviewer:** two fresh reviewers, claude-opus-5-5 (Claude Opus 5.5): one on the source, one on the tests, scenario and docs

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings, saying
     what was found and where, with an **Outcome:** line left as —; the implementer fills each
     with `fixed`, `skipped: <reason>` or `no change needed: <reason>`, then sets
     **Status:** Answered. Several reviewers in one round write into this one file, each under
     its own `## Findings: <its part>` heading in place of ## Findings; every ### under any of
     them is a finding. See the cairn skill's references/artifacts.md and orchestration.md. -->

## Findings: the source

### The bake runs before every cheap argument check, under the write lock, and its refusal hides the agent's other errors

- **Where:** src/Carve.Server/DisplaceTool.cs:96-103
- **Severity:** Minor
- **Rubric:** correctness
- **What is wrong:** `amount`, `midlevel`, `axis`, unknown vertex, face and group ids, and `pin_border` misuse are all checked inside `Displacement.Displace`, and the edit lambda calls it only after `OnMesh` has evaluated the whole graph. I probed this with a scratch test under `artifacts/rv108-source/`, on the unit cube subdivided 3 levels and given box UVs. With a 1024 `mesh_occlusion` graph (64 rays, reach 0.5), `"amount":0` took 12.9 s to answer `amount: is zero`, and `"vertices":[99999]` took 12.5 s to answer `there is no vertex 99999`. All of that time is spent inside `lock (_write)`, so every other edit tool waits behind a call that was never going to edit. When the graph is refused on the mesh, `onMesh` is returned on its own (line 103), and the selection is replaced with `[]`, so the agent's other errors are never computed. The probe with `lid.texgraph` (a mask of a group the cube lacks) answered only `source.graph: mesh 'mesh' has no group 'lid'`. It gave that one problem for `"amount":0`, for `"midlevel":2`, for `"group":"nope"` and for `"vertices":[99999]`. Every other path in this tool lists all the problems in one answer. An agent here fixes one problem per round trip, and a bake that runs each time can take seconds.

**Outcome:** fixed

How: the edit first runs Displacement.Displace on a one-texel stand-in field, so every argument, selection and no-UV error is told, listed together as before, without baking; the mesh's maps are baked only when that dry run succeeds. A test holds amount 0 with a missing-group mask answering amount, not the group. The graph's own problem still comes alone, since it can only be found after the rest pass.

### A graph file changed between parse and edit escapes the output checks and is refused in .NET's words

- **Where:** src/Carve.Server/DisplaceTool.cs:196-198, 214
- **Severity:** Minor
- **Rubric:** correctness
- **What is wrong:** For a mesh-reading graph, `Graph` checks that the output exists and is grey on the file as read at parse time. `OnMesh` then reads the file again under the lock and does not repeat either check. Suppose the agent saves the graph from patina between the two reads, which a patina and carve session alternating calls can do. If the output was renamed, `GraphEvaluator.Evaluate` throws `ArgumentException`, and the agent gets `source.graph: the graph has no h output; it has ... (Parameter 'output')`: the wrong argument (`source.output` in `Graph`'s wording) with .NET's parameter suffix appended. If the output became a colour output, `tile.Row(y)` is `Width * Channels` floats, and `CopyTo` into a span `Width` long throws `ArgumentException`. Because `IsCause` accepts any `ArgumentException`, that reaches the agent as `source.graph: Destination is too short. (Parameter 'destination')`. In both cases the model is unchanged. A file made unreadable in the same window throws `UnauthorizedAccessException`, which `IsCause` does not catch. That one leaves the tool as the SDK's generic invocation error, not a named problem. It is not a server crash, and the lock is released by the `lock` statement. I reasoned these through from the code and did not run them, because the race cannot be driven through the tool.

**Outcome:** fixed

How: OnMesh checks the re-read graph's output again (there, and grey) and refuses with GraphOutputException's own words naming the change, and an UnauthorizedAccessException is caught and worded as the other causes. Not driven by a test: the race cannot be reached through the tool.

### Refusing by selecting nothing is a detour; the problem can be the edit's own refusal

- **Where:** src/Carve.Server/DisplaceTool.cs:96-103, 189-204
- **Severity:** Nit
- **Rubric:** simplicity
- **What is wrong:** When `OnMesh` fails, the lambda still calls `Displacement.Displace` with `vertices: []`, a null face set, `pin` forced to false and a 1x1 stand-in field. It does this only so that Core refuses with `selection: matches no vertex`, a message that is then thrown away for `onMesh`. The comment at line 97 is needed to explain the trick. Returning `EditResult.Refused([new MeshError("source.graph", GraphSlotProblem.Cause(e))])` from the lambda would do the same in one line. It would flow through the existing `result.Errors` path, which would drop `onMesh`, its `ref` parameter, the extra early return and the three `onMesh is null ?` conditionals. The stand-in would then be needed only for the no-UV case, where it does real work.

**Outcome:** skipped: EditResult.Refused is internal to Carve.Core (InternalsVisibleTo Carve.Core.Tests only); making it public for one caller widens Core's API. The select-nothing refusal stays, with its comment.

### Every graph is now hashed whole just to learn whether it reads the mesh

- **Where:** src/Carve.Server/DisplaceTool.cs:285
- **Severity:** Nit
- **Rubric:** simplicity
- **What is wrong:** `GraphSlotBake.Read` exists to key the bake cache. It reads the top file again (a second parse), then reads every nested `.texgraph` and every `image` node's PNG, SHA-256-hashes all their bytes and parses each nested graph a third time. `Graph` keeps only `.ReadsMesh` from it and drops the hash. This now runs on the no-mesh-node path too. That path's behaviour is otherwise unchanged (`Unbound` plus the built-ins evaluate a mesh-free graph exactly as `BuiltIn` does), but it now pays the hashing cost for every graph, which for a graph with large image nodes is real I/O. It also adds a new refusal on that path when a nested file vanishes between the two reads. The answer is already in hand: the nested graphs are expanded inline by validation, so the `loaded` graph's analysis, or a public `HasMeshNode` over the files `GraphValidator.Files` lists, would give it without the hash.

**Outcome:** no change needed: Read hashes the graph and its nested files, which displace's own ReadFile has already read and validated (a nested file gone is a fault there first); for the graphs displace is meant for, a few kilobytes and perhaps a PNG, the cost is small beside evaluating at the graph's size.

Checked and found sound: the part tree (`Model.Target` returns only entries of `Meshes`, and refuses an instance or an empty part with its own message, so `new MeshBakeSource(model, target.Name)` always finds its mesh and its `ArgumentException` cannot fire). The no-UV stand-in (Core refuses with its usual `no UVs` wording before any bake). Every error path returns before `PushLocked`, so none of them changes the model. The new `Edit` overload keeps the old one's behaviour. The description stays under 3,686 characters (`HelpToolTests` passes).

<!-- end of the source findings -->

## Findings: the tests, scenario and docs

### The nested-file case passes with its mesh node unbound

- **Where:** tests/Carve.Server.Tests/DisplaceToolTests.cs:223
- **Severity:** Minor
- **Rubric:** tests
- **What is wrong:** `nested.texgraph` wraps `top.texgraph` (a `mesh_mask` of `top`), and the only assertion is `largest > 0.03`. If `ReadsMesh` missed the nested mesh node, `Graph` would evaluate the file at parse time on `GraphSlotBake.Unbound`. There `mesh_mask` is neutral 1 (`MeshMaskNode.Neutral`), so every vertex would rise the full 0.1, `largest` would be 0.1, and the test would still pass. Scope's "in it or a nested file" is therefore not tested. Asserting that some vertex off the top stays put would catch this, as would nesting `lid.texgraph` and expecting the refusal. (I reasoned this through and did not run it.)

**Outcome:** fixed

How: the nested graph's displace is now compared position for position with the top file's own, which an unbound mask (1 everywhere) would not equal.

### The first test asserts B-16's wrong rim value as expected

- **Where:** tests/Carve.Server.Tests/DisplaceToolTests.cs:184 (with the `rim++` condition above it)
- **Severity:** Minor
- **Rubric:** tests
- **What is wrong:** `rim > 0` holds only if a top-rim vertex rises *part* of the amount, strictly between 0 and 0.1. That partial rise is exactly B-16's symptom: the rim reads 0.5 when it should read 1. Fixing B-16 would make every rim vertex rise the full 0.1, `rim` would be 0, and this test would fail. The rim should be left unasserted, or the test should say it pins B-16 and link the bug. As written it passes for the bug and fails for the fix.

**Outcome:** fixed

How: the rim count is gone; cube-edge vertices are left out of the test, with a comment naming B-16.

### No test reaches the mesh being displaced when the model has more than one mesh, or reaches occlusion

- **Where:** tests/Carve.Server.Tests/DisplaceToolTests.cs:152-243
- **Severity:** Minor
- **Rubric:** tests
- **What is wrong:** Every mesh-reading case runs on a model with a single mesh, and none uses `mesh_occlusion`. Two As built claims are tested by nothing: that the nodes are bound to `new MeshBakeSource(model, target.Name)`, and that "occlusion is cast against every mesh of the model". A regression that bound `model.Meshes[0]`, or the default mesh in place of the `mesh` argument, would pass every test here. So would casting occlusion against the target mesh alone. (I reasoned this through and did not run it.)

**Outcome:** fixed

How: The_graph_reads_the_named_mesh_and_its_occlusion_sees_every_mesh: a first mesh without group 'top' and the named mesh displaced by its top mask (binding Meshes[0] would refuse), then mesh_occlusion with a plate above the cube: the top's middle rises less than the bottom's by more than 0.02, which occlusion cast against the target alone would not give.

### The overlapping-UVs refusal is in Scope but untested

- **Where:** tests/Carve.Server.Tests/DisplaceToolTests.cs:200-229; docs/tasks/T-236-displace-and-a-mesh-reading-graph.md:31-32
- **Severity:** Nit
- **Rubric:** tests
- **What is wrong:** Scope and the `Reference` error list both name "overlapping UVs" as a refusal for a mesh-reading graph that changes nothing. The truth-of-faults test covers the missing group, the bad parameter and the missing UVs, but not overlapping UVs.

**Outcome:** fixed

How: every face projected planar (overlapping UVs) is refused, in GraphSlotProblem's mesh wording, and changes nothing.

### The tools/list pin leaves the schema's types and bounds unpinned

- **Where:** tests/Carve.Server.Tests/DisplaceToolTests.cs:237-240
- **Severity:** Nit
- **Rubric:** tests
- **What is wrong:** The pin compares only the property names and `required`. A served schema that lost `midlevel`'s `minimum`/`maximum`, `axis`'s `minItems`/`maxItems` or `items`, a property's `type`, or a property description would still pass. `DefineMeshDefinitionTests` (line 81) already pins a whole schema by `GetRawText()`. Also, the final `Assert.Contains` on the description adds nothing that the `Assert.Equal` against `DisplaceTool.Text` two lines earlier does not already check.

**Outcome:** fixed

How: the whole served inputSchema is pinned by its SHA-256, the failure message carrying the schema and the new hash; the redundant Contains is gone.

### Two WornEdgesStage checks cannot fail

- **Where:** scenarios/Carve.Scenario.Cuts/WornEdgesStage.cs:57, 63
- **Severity:** Nit
- **Rubric:** tests
- **What is wrong:** The wear output passes through `levels`, so h is between 0 and 1, and with `midlevel` 0 the offset is `amount * h` along a unit normal. That makes "moved no more than amount" (line 63) and the `<= Amount * 1.0001` half of line 57 true by construction. Only the edge-inward and middles-unmoved checks really test the stage. (I reasoned this through and did not run it.)

**Outcome:** fixed

How: both removed; largest is held above 0.003 only, and the stage's comment no longer claims the bound.

### B-16 and As built give different minimum edge sinks

- **Where:** docs/bugs/B-16-a-graph-sampled-at-a-vertex-on-a-uv-island-border-reads-its-neighbour.md:17; docs/tasks/T-236-displace-and-a-mesh-reading-graph.md:94; scenarios/Carve.Scenario.Cuts/WornEdgesStage.cs:17
- **Severity:** Nit
- **Rubric:** docs
- **What is wrong:** B-16 says the sawtooth runs from 0.003 to 0.03 m. As built and the stage's doc comment both say the edges sink by 0.009 to 0.03 m. The stage's edge check fails at 0.003 or less (line 74), so if B-16's figure is right, the edge check is right at the measured minimum and a sample can fail at random. One of the two figures is wrong.

**Outcome:** fixed

How: the stage, As built and B-16 now say the same: each edge vertex sinks by more than 0.003 m (the check), by different amounts; no figure that nothing checks is given.

<!-- end of the tests findings -->

## Summary

Two Minor findings in the source (the bake before the cheap checks; a file changed between parse and edit) and three in the tests (the nested case unbound, B-16 asserted, no second mesh or occlusion) are fixed, with five Nits fixed, one skipped (Core's API) and one needing no change.
