---
description: >-
  displace knows the mesh-input node types and tells an agent truly why a mesh-reading graph cannot displace, or what it does with one, with its tools/list entry pinned
---
# T-236 — displace and a mesh-reading graph

**Status:** In Progress

**Pri:** P2

**Milestone:** — (off-milestone)

**Batch:** — (standalone)

**Depends on:** — (none)

## Goal

`displace` meets M-29's mesh-reading graphs truthfully. Given a graph with a mesh-input node it either says plainly
that such a graph cannot be used to displace, and why, or evaluates it with a stated meaning; it no longer calls a
valid graph faulty or sends the agent to patina to fix it.

## Scope

Settled by the person (2026-11-28): `displace` evaluates a mesh-reading graph on the mesh being displaced, as it is
before any vertex moves.

- `displace` reads every graph with `Carve.Graphs`' mesh node types known (`GraphSlotBake.Unbound`), so a real fault
  (a bad parameter on a mesh node) is named as one and a valid graph is not called faulty.
- A graph with a mesh node, in it or a nested file, is evaluated with its mesh nodes bound to a `MeshBakeSource` of
  the mesh being displaced, under the store's lock; a mask naming a group or material the mesh lacks, or overlapping
  UVs, is refused in `GraphSlotProblem`'s wording and changes nothing.
- The description says what it means; the result fields and the errors move to a `help` entry, so the description
  stays under 3,686. `displace`'s tools/list entry is pinned by a test, and the stale test and its stray doc comment
  are replaced.
- A Cuts stage (`WornEdgesStage`) shows it: a cube's edges worn in by a curvature graph. README updated.

## Notes

- **From RV-90,** the review of M-29's rebase onto `main` (2026-11-26), where M-29 met T-223's `displace`, three
  findings filed here by the person's choice in place of a fix and another review round:
  - *(Minor)* given a valid mesh-reading graph (`samples/graphs/weathered-iron.texgraph`, output `wear`), `displace`
    refuses and leaves the mesh unchanged, but answers `node 'curv': unknown type 'mesh_curvature'; the types are ...;
    fix them in patina`. The graph is valid and patina opens it with no fault. The same for a mesh node in a nested
    file, and for one with a bad parameter. `DisplaceToolTests.A_mesh_reading_graph_is_refused_and_changes_nothing`,
    added by the rebase, pins that wording.
  - *(Nit)* `displace`'s tools/list entry is pinned by no test: being in `PartToolsListTests.NewTools` keeps it out of
    the digest, the gap RV-82 closed for `help` and `bake`. Its description is 3,180 characters, under the limit.
  - *(Nit)* the new test's doc comment sits after `[Fact]`, attached to nothing.
- **To settle:** whether `displace` refuses a mesh-reading graph (knowing the mesh node types through `Carve.Graphs`'
  registry, in `GraphSlotProblem`'s wording) or evaluates it on the mesh being displaced (its own curvature and
  occlusion, which change as it displaces). The second is a feature, and a design question.
- `displace` reads a graph with its own loading and not `GraphSlotBake`; M-29's rebase agent was told not to rewire it.

### As built

- **The decision** (the person, 2026-11-28, asked in session): `displace` evaluates a mesh-reading graph on the mesh being
  displaced, rather than refusing it.
- **Reading.** `DisplaceTool` reads every graph with `GraphSlotBake.Unbound` (the built-ins plus the mesh node types), so a
  valid mesh-reading graph is no longer called faulty, and a mesh node's bad parameter is a real fault (`has 1 fault(s)`,
  not `unknown type`). Whether a graph reads the mesh, nested files included, comes from `GraphSlotBake.Read(...).ReadsMesh`.
- **Evaluating.** A graph that reads no mesh is evaluated at parse time, as before. One that does becomes a private
  `MeshReadingGraph` source, evaluated by `DisplaceTool.OnMesh` inside the edit, under the store's write lock, with its mesh
  nodes bound to `new MeshBakeSource(model, target.Name)`. The maps come from the mesh as it is before any vertex moves
  (the same as its normals), at the graph's own size, padded 8 texels as every `MeshBakeSource` map is. Occlusion is cast
  against every mesh of the model. The output itself is not padded again; it is sampled as any graph's is.
  A failure there (a `mesh_mask` naming a group or material the mesh lacks, overlapping UVs, a file gone since it was
  parsed) is refused in `GraphSlotProblem.Of("source.graph", e)`'s wording and changes nothing. A mesh with no UVs gets a
  stand-in field, so `Displacement` refuses it in its own words, as for any graph.
- **Order of checks (RV-108, RV-109):** before baking the mesh's maps, the edit runs `Displacement.Displace` once on a
  one-texel stand-in field at the call's midlevel. That dry run moves nothing, so every argument, selection and no-UV error
  is told first, together as before. Only when it succeeds is the graph evaluated on the mesh, under the lock. The graph's own
  problem comes alone, since it can only be found after the rest pass. The re-read graph's output is checked again, in case
  the file changed in between.
- **Reviews:** RV-108 (two reviewers, 11 findings: 9 fixed, 1 skipped for Core's API, 1 needing no change), RV-109 (2 fixed),
  RV-110 (1 Nit fixed) and RV-111 (none).
- **For later tasks:** `ModelStore.Edit(tool, name, Func<Model, NamedMesh, EditResult>, ...)` is a new overload for an edit
  that reads the model beside its mesh; the old one delegates to it.
- **Description and help.** The description gains one sentence on mesh-reading graphs. The full result fields and the
  error list moved to `DisplaceTool.Reference`, served by `help {"tool":"displace"}` (a new `HelpTool` entry), because
  the description was already about 3,670 characters and the sentence took it to 4,104, over the 3,686 limit. The
  description now ends with the worked example and then the `More:` pointer.
- **Pinned.** `DisplaceToolTests.Displaces_tools_list_entry_is_pinned` holds the served description equal to
  `DisplaceTool.Text`, plus the schema's property names and `required`. The digest RV-90 mentions was deleted by T-197,
  so there was no `NewTools` list left to take `displace` out of. The stale test and its stray doc comment are replaced by
  `A_mesh_reading_graph_is_evaluated_on_the_mesh_before_it_moves` and
  `A_mesh_reading_graph_displaces_and_its_real_faults_are_named_truly` (weathered-iron's `wear`, a nested file, a bad
  parameter, a missing group, no UVs).
- **Content.** `WornEdgesStage` in scenario-cuts (`worn-edges-before`, `worn-edges-after`).
- **README:** the `displace` paragraph names mesh-reading graphs and the help entry. The help list names `unwrap` and
  `displace`, and its count is corrected to eleven; it had said nine since `unwrap`'s entry was added.
- **The frames:** a subagent reviewed `worn-edges-before` and `worn-edges-after`. Wear shows only along the convex
  edges, the face middles are pixel-identical, and the silhouette is still a cube; the edges look chipped. That look went
  to the person as a review on 2026-11-28 (round 1, `G:\My Drive\artifacts\carve\off-milestone\T-236\round-1`) with
  options A (accept it, file the cause), B (nudge the sampling in this task) and C (a mask emboss instead). The review
  came back commented, with no choice and no note, so A, the recommendation, was taken by default. The cause is B-16.
- **Found, not fixed (bake and sampling, not displace; B-16):** a vertex on a UV island's border samples half a texel into its
  neighbour. Box UVs pack islands touching, with no room for padding, so a mask's rim corner reads 0.5 rather than 1, and
  a bottom corner of the cube read 1/18 of a top-face mask. Every graph source sampled this way before this change. On
  the flat-tessellated cube, the curvature bake is a line about one texel wide at each hard edge at widths 0.04 and 0.15
  alike, so worn edges sink unevenly (each by more than 0.003 m at amount 0.3, which the scenario holds). The tests assert only what holds despite this.
- **Not verified:** `displace` with a mesh-reading graph on a part tree's part or a kept level (it binds `target.Name`, a
  model mesh). A mesh-reading graph at a large size: the occlusion bake's time is the slot bake's, and nothing caches it
  for `displace`.
