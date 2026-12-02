---
description: >-
  Review of M-42
---
# RV-126 — Review of M-42

**Status:** Answered

**Reviews:** M-42

**Round:** 1

**Previous:** —

**Diff:** 4775e8abc9f1f396f0d2323796f22f25b0ce0d06 against origin/main

**Reviewer:** claude-opus-5-5 (three reviewers: refinement, flips and feature lines; decimation; the whole diff)

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings, saying
     what was found and where, with an **Outcome:** line left as —; the implementer fills each
     with `fixed`, `skipped: <reason>` or `no change needed: <reason>`, then sets
     **Status:** Answered. Several reviewers in one round write into this one file, each under
     its own `## Findings: <its part>` heading in place of ## Findings; every ### under any of
     them is a finding. See the cairn skill's references/artifacts.md and orchestration.md. -->

## Findings: refinement, flips and feature lines (claude-opus-5-5)

### With pin_border, over_tolerance counts the accepted rim cliff, and its warning's advice makes the count worse

**Where:** `src/Carve.Core/Tessellation.cs:429` (with `:403`), `src/Carve.Core/Displace.cs:229`
**Rubric:** correctness / docs match behaviour · **Severity:** important

`Measured` skips samples that lie on a pinned rim edge. It does not skip samples inside a triangle that has a pinned
rim corner or edge. The flat triangle there ramps down to the unmoved border, while the field stays at full height,
so the error is about 5H/6 for a rim drop of H. That cannot get under `tolerance` at any edge length. Every such
triangle splits down to `min_edge`, is counted in `over`, and triggers the warning "give a smaller min_edge to follow
the field closer".

The person ruled to accept the cliff (T-263's ramp), and the 100 x 100 test skips rim triangles for that reason. The
report still counts them as "triangles `min_edge` stopped". The reviewer ran the help/README worked example (cube top,
noise 7/0.2/3, `pin_border`, refine 0.005/0.25/0.02) against the built Core:

- `over_tolerance` is **244**, with the warning.
- Following the warning (`min_edge` 0.005) gives **908**, and new vertices go from 766 to 1,889.
- Without `pin_border` it is 0.

So the documented example always warns, and the advice makes it worse. The tests don't catch this: they assert only
`NotNull` (`RefineTests.cs:66`, `:165`), `>= 0` (`DisplaceToolTests`) and `>= 0` (`RefineStage.cs:34`). Two possible
fixes: leave out of `over` the triangles whose excess comes only from pinned corners, or report them separately and
change the warning.

**Outcome:** fixed

A triangle over only because a corner is pinned is not counted (within tolerance with that corner displaced). Meshes unchanged; the help example asserts `over_tolerance` 0 and no warning, the DetailSlab grid test exactly 84 (the step's edge, `min_edge`-stopped), `RefineStage` 0 (`b901bec6`, Opus 5.5).

### Refine is very slow on a large selection: the budget is reachable, but the time is not

**Where:** `src/Carve.Core/Tessellation.cs:157`, `src/Carve.Core/HeightFlips.cs:50-53`
**Rubric:** performance near the 200,000 budget · **Severity:** important

Measured on the built Core (Debug): a single 6 x 6 quad, noise (7, 0.3, 5), axis y, refine {0.001, 0.2, 0.04} took
**272 s for 63,598 new vertices**. The same call at `min_edge` 0.025 did not finish in under 10 minutes, still well
under 200,000.

Not profiled, so these are candidates, not proven causes:

- **The cut loop at `:157`.** Any split on a loop edge redoes the whole cut. Without `pin_border` the selection's own
  edges split, so this is the usual case. A redo re-triangulates and re-measures every selected face from scratch (the
  `known` and `Corner` caches are per `Triangulate` call), for up to 64 passes.
- **`HeightFlips.Flip`.** Each pass sorts every edge of the whole mesh, not just the selection's. It re-evaluates 18
  field samples per candidate edge with no cache, for up to 64 passes.

All of this runs inside `store.Edit`, under the model lock. A mesh-reading graph adds a second full refine for the
dry run on the blank field. The retrospective's "Nothing was measured near the 200,000-vertex budget" understates it:
a call well inside the budget can take minutes or more.

**Outcome:** fixed

Profiled; `HeightFlips.Flip` took most of the time. Flips keep each edge's answer until a triangle beside it changes, an ordered worklist keeps the old pass order, field reads are cached; `Tessellation` keeps its error measure across the cut's redo passes and `RefineWhere` skips unchanged triangles. Release: the 6 x 6 case 297 s to 9.2 s; 158,699 new vertices in about 25 s; meshes byte-identical before and after on four cases; `RefineTimingTests` holds an 8 x 8 case under 60 s (`b901bec6`, Opus 5.5).

### FeatureLineTests does not check "no new check warnings" or "unsplit"

**Where:** `tests/Carve.Core.Tests/FeatureLineTests.cs:79-92`
**Rubric:** tests against the *Done when* · **Severity:** important

The *Done when* says: "In every case, faces outside the group are unmoved and unsplit … and the mesh is closed with no
new `check` warnings". The retrospective claims "in every case: closed, neighbours unmoved and unsplit, no new
warnings".

`Neighbours_are_unmoved_and_the_mesh_stays_closed` checks only `Closed`. It never compares
`MeshReport.Create(after).Warnings` with the slab's, and never checks `result.Split` (RefineTests does both, at `:90`
and `:100`). `HeightFlipTests` likewise has no warnings comparison. This matters most for the feature path: it is the
only one that inserts constraint points off the lattice, and `Tessellation.cs` drops lattice points only within 1e-6
of a feature segment. Near-degenerate triangles beside a contour are therefore possible, and no test would see the
warnings they cause.

**Outcome:** fixed

`FeatureLineTests` asserts only face 0 split and the check warnings equal to the slab's; `HeightFlipTests` gained `The_flips_add_no_check_warnings`. Both passed with no code change (`b901bec6`, Opus 5.5).

### Refine's error measure moves points along the face normal, the displacement along the vertex normal

**Where:** `src/Carve.Core/Displace.cs:216`
**Rubric:** correctness · **Severity:** nit

When `axis` is not given, `Offset` uses `mesh.FaceNormal(f)` for every point. `Displace` then moves each vertex along
its area-weighted normal over all live faces, including faces outside the selection (`Displace.cs:150-156`).

Without `pin_border`, points on the selection's border, and on edges between selected faces at an angle, move along a
different direction from the one the tolerance was measured on. On a cube top the side face (1 m²) outweighs the small
top triangles, so rim points move almost sideways. The "within tolerance" promise does not hold on those triangles.
The fixture is flat and pinned, so no test sees it. A field read at a UV seam differs in the same way: `Rise` reads the
face's own UV, while `Heights` takes the mean of the vertex's corners.

**Outcome:** skipped: aligning them changes refine's output whenever no axis is given, the documented cube-top example included, and a new vertex's normal is known only after the cut; filed as [T-282](../tasks/T-282-refine-measures-its-error-along-the-direction-displace-moves-each-point.md).

### feature_level errors are worded as metres, and the reference's error list leaves them out

**Where:** `src/Carve.Server/DisplaceTool.cs:185`, `:46`
**Rubric:** errors at the tool boundary / docs · **Severity:** nit

`feature_level` is parsed through `Metres`, so a string gives "refine.feature_level: expected a number of metres". It
is a 0-to-1 level, not metres.

The `Reference` "Errors" list names every refine refusal except the two `feature_level` ones that `Displace.cs`
makes: outside 0 to 1, and with a noise source.

**Outcome:** fixed

As the whole-diff finding on the same message and the `Reference` Errors list (95926147).

### The guide still says displace changes only positions

**Where:** `guide/meshes-colours-and-surfaces.md:12`
**Rubric:** docs match behaviour · **Severity:** nit

The `displace` bullet still says "Only positions change." just before the new `refine` sentence. With `refine`,
faces are cut and flipped. The tool description was corrected to "without refine only positions change"; the guide
was not.

**Outcome:** fixed

As the whole-diff finding on the same line (95926147).

### FeatureStage's last check cannot fail

**Where:** `scenarios/Carve.Scenario.Cuts/FeatureStage.cs:47`
**Rubric:** tests / readability · **Severity:** nit

`Equal($"feature_level: {n} vertices with it, {m} without", true, with.Vertices.Length > 0)` is always true. It
reads as a comparison but checks nothing. `missWithout` is measured and printed, but nothing asserts that the plain
refine is worse. So the stage would pass if `feature_level` did nothing, as long as the plain refine happened to stay
within 0.02 at the probes.

**Outcome:** fixed

The step is moved off the 0.5 lattice (outline at 73/64 and 183/64), where plain refine no longer follows it, and the stage asserts the share of the outline lying along mesh edges: at least 0.98 with `feature_level` (1.000 measured) and at most 0.9 without (0.812). Making it able to fail exposed a real bug, fixed in `68b1b463`: T-275's flips flipped away T-276's feature edges, leaving 0.910 with `feature_level`; flips now keep them, with a Core test that fails without the fix (Opus 5.5).

## Findings: decimation (claude-opus-5-5)

### Re-pricing drops still-valid candidates, so decimation stops early

**Where:** `src/Carve.Core/Decimation.cs:171-174`
**Rubric:** correctness · **Severity:** important

After a collapse u→v, the loop bumps `stamp[x]` for every x in `ring` (v and its neighbours). It then re-pushes only
the pairs `(x, y)` with x in the ring. A candidate `(y, x)` whose y is outside the ring (a 2-ring vertex collapsing
onto a 1-ring neighbour of v) now has a stale `StampV`. It is discarded at line 134 and never queued again. Its cost
has not changed, because only `q[v]` changed. That collapse is lost until some later collapse happens to touch y.
This has two effects:

- The `tolerance` stop is not the one the description promises ("until the next would cost more than tolerance").
  Cheaper collapses are left behind.
- With `max_faces`, the heap can run dry above the budget. The report then shows `faces_after > max_faces` and gives
  no warning.

The output is still deterministic, so no test catches this. Two fixes would work: bump only `stamp[v]`, since only
v's quadric changed and legality is checked again at dequeue; or also push `(y, x)` for every y in `nbr[x]`.

**Outcome:** fixed

After a collapse the pair (y, x) is pushed again for every y outside v's ring, so no valid candidate is lost; a `max_faces` the remaining collapses can't reach sets a warning "max_faces N not reached"; `A_collapse_two_rings_from_the_last_one_is_still_made` fails without the fix (`e00144f2`/`aa179841`, Opus 5.5). Then, by the filter's ruling (Waystone, not the person) that decimate's speed is fixed in M-42 too: profiled, 86% of a 574 s run was legality checks on fans grown to valence 569 by zero-cost ties; ties now break by the smaller valence, then ids. Release near the budget (192,832 vertices, tolerance 0.01): 269.5 s to 9.1 s; the output changed (4,676 to 4,610 faces) with every guarantee test passing; `DecimateTimingTests` holds it under 60 s (`eb94b38e`).

### Quadratic style key on a large group selection

**Where:** `src/Carve.Core/FaceStyle.cs:46-47`, called from `src/Carve.Core/Decimation.cs:83`
**Rubric:** performance · **Severity:** important

`KeyOf` runs once per selected face. Each call does two expensive things:

- It reads `style.Groups`, which allocates a fresh array of all groups on every call.
- It runs `g.Faces.Contains(face)` on each group's `IReadOnlyList<int>`, a linear scan.

The cost is therefore O(selected × total group size). The documented use is `{"group":"wear"}` on a region
tessellated dense, close to 200,000 vertices or about 400,000 triangles in the group. That makes about 1.6·10¹¹
comparisons before the first collapse. `HeightFlips` (line 39) uses the same helper, so it has the same cost. Build a
face→groups map once (or binary-search, since group faces are in id order) and read `Groups` once.

**Outcome:** fixed

`FaceStyle.KeyOf` reads a face-to-group-names map built once per style, the key string unchanged; keys for a 389,580-face group take 0.10 s, and `HeightFlips` gains the same (`e00144f2`/`aa179841`, Opus 5.5).

### A closed selection can collapse a tetrahedron into a doubled sheet

**Where:** `src/Carve.Core/Decimation.cs:181-184`
**Rubric:** correctness (manifoldness) · **Severity:** important

The link check counts shared neighbour vertices only. It does not check whether the triangle (v, a, b) already
exists. This matters when a whole closed component is selected with no hard edges, so nothing is pinned (for example,
every face of a tessellated cube or sphere with a small `max_faces` or a large `tolerance`). Such a component can
reduce to a tetrahedron, and on a tetrahedron every collapse passes:

- the shared-triangle count is 2;
- the common neighbours are {a, b}, so the count is 2;
- the flip test passes: on a regular tetrahedron the moved face's normal has dot +1/3 with its old normal.

The face (u,a,b) becomes (v,a,b) on top of the existing (v,b,a). The result is two coincident triangles of opposite
winding with zero volume, which breaks the "keeps the mesh manifold" promise. The usual guard is to refuse when the
link of the edge is not exactly the two apexes as faces, or when u has valence 3 and (v,a,b) is already a face.

**Outcome:** fixed

A collapse is refused when a moved face would land on a face v already has (the face part of the link condition); a tessellated cube collapsed to its floor stays closed with no coincident faces, a test that fails without the guard (`e00144f2`/`aa179841`, Opus 5.5).

### The "closed fan" condition in the summary is not checked

**Where:** `src/Carve.Core/Decimation.cs:14-15`, `64-78`
**Rubric:** correctness / readability · **Severity:** nit

The summary says a vertex is removable only when its faces form a closed fan. The code pins only on outside faces,
edges not shared by exactly two selected triangles, hard edges and seams. A bow-tie vertex (two closed fans meeting
at one vertex) passes all of these. Collapsing it onto a vertex in one fan rewires the other fan's faces to v. This
is rare on displaced input, but the doc comment says more than the code checks.

**Outcome:** fixed

A vertex is pinned unless its selected faces form one closed fan, as the summary says; two octahedra touching at a vertex keep it, a test that fails without the check (`e00144f2`/`aa179841`, Opus 5.5).

### The promised refusals have no test

**Where:** `tests/Carve.Core.Tests/DecimationTests.cs`
**Rubric:** tests that would fail without the change · **Severity:** important

The core fixture is one group of uniformly styled, continuously mapped triangles with no hard edges or seams. Several
rules could be deleted and every test would still pass:

- the signature check (lines 185-186);
- the UV-split checks (189-197);
- the hard-edge/seam pin (80);
- the flip/degenerate guard (201-208).

The description and the guide both promise these refusals ("skipped when it would … cross a hard edge, a seam, a UV
split, or a change of colour, material or group"). Each needs a small case on which it must refuse.

**Outcome:** fixed

A theory over colour, material, group, a UV split in u and v, a hard edge, a seam and a fan whose every collapse turns a triangle over, with plain and mapped controls; each rule deleted in turn fails its case (`e00144f2`/`aa179841`, Opus 5.5).

### The replay stage decimates a selection that cannot change

**Where:** `scenarios/Carve.Scenario.Replay/EveryToolStage.cs:93`
**Rubric:** tests (D-8 replay invariant) · **Severity:** nit

`decimate` gets `faces:[1]`, a single triangle. All of its vertices lie on faces outside the selection, so every
vertex is pinned and nothing collapses. The byte-for-byte replay therefore covers only a no-op `decimate`, never one
that tombstones vertices and faces or rewrites UVs. Selecting the whole tessellated face's triangles would exercise a
real collapse.

**Outcome:** fixed

`EveryToolStage` groups face 1 as "dense", tessellates it and decimates the group, whose inner points collapse (`e00144f2`/`aa179841`, Opus 5.5).

### As built claims a README change that is not in the diff

**Where:** `docs/tasks/T-277-quadric-decimation-with-a-pinned-border.md:54`
**Rubric:** docs · **Severity:** nit

The As built says "README: `decimate` in the verbosity list and a bullet". `README.md` is not in
`git diff origin/main...HEAD` and contains no "decimate". The verbosity-list entry went into `guide/dense-meshes.md`
and the bullet into `guide/meshes-colours-and-surfaces.md`. The record should name those files.

**Outcome:** fixed

T-277's `### As built` names `guide/dense-meshes.md` and `guide/meshes-colours-and-surfaces.md` (95926147).

## Findings: the whole diff (claude-opus-5-5)

### `displace` with `refine` returns every new id in full, at every verbosity

**Where:** `src/Carve.Server/DisplaceTool.cs:126` and `src/Carve.Server/DisplaceTool.cs:128`
**Rubric:** correctness (result budget) · **Severity:** important

T-274 made `displace` into a tessellating edit, but its result is still built the way a displace that only moves
vertices builds it:

- `created` is `{vertices = result.NewVertices, faces = result.NewFaces}`, the whole id lists.
- `split` is `Split(result.Split)`, the overload with no verbosity, so every face's whole `pieces` list goes out even
  at `summary`.

`tessellate` makes the same kind of edit and reports `created` as `{first, count}` ranges and `split` through
`Split(result.Split, level)` (`TessellateTool.cs:70-77`). That follows M-23's result-budget rulings RV-100 and RV-101,
which `guide/dense-meshes.md` documents. A refine on a dense region, which is what the milestone is for, can make
tens of thousands of faces, up to the 200,000-vertex budget. The answer then carries every one of those ids twice, so
it runs far past `DenseMeshBudgetTests.Budget` (2,000 characters) and swamps the agent's context.

No test covers this. `VerbosityToolTests` has a `displace` row only without `refine`, and the "split short only on
tessellate" branch at `VerbosityToolTests.cs:168` would let a refined displace through. The fix reuses tessellate's
`created` shape and the `Split(..., level)` overload, and adds a refine row to `VerbosityToolTests`.

**Outcome:** fixed

`created` is `{first, count}` ranges and `split` goes through `Split(result.Split, level)`, as `tessellate` does; the `displace` row of `VerbosityToolTests` is now a refine call (it fails without the fix; a second row would clash with `JournalToolTests`' key) and the refine test in `DisplaceToolTests` holds the answer to `DenseMeshBudgetTests.Budget` (95926147, Sonnet 5.5).

### CLAUDE.md's Cuts row leaves out two of the four new stages and `Slab.cs`

**Where:** `CLAUDE.md:95`
**Rubric:** docs match behaviour · **Severity:** important

The Cuts row now describes `DecimateStage.cs` (T-277) and `FlipStage.cs` (T-275, T-279). It does not mention:

- `RefineStage.cs` (T-274: uniform against refined, `over_tolerance`, the 39 x 39 height comparison);
- `FeatureStage.cs` (T-276: the step graph with and without `feature_level`);
- `Slab.cs`, which the refactor pass added and which the refine, feature, flip and decimate stages share.

The row says it lists every stage in the order of `CutsStages.cs`, and that file runs `DecimateStage`,
`RefineStage`, `FlipStage`, `FeatureStage`. The project's map of the scenario is therefore missing two members'
content. The next agent that adds a Cuts stage, or looks for where the refine or feature frames come from, is
pointed nowhere.

**Outcome:** fixed

The row names `RefineStage.cs` and `FeatureStage.cs` in `CutsStages.cs` order, and `Slab.cs` beside `CutsChecks.cs` (95926147).

### The guide still says displace changes only positions, next to `refine`, which adds faces

**Where:** `guide/meshes-colours-and-surfaces.md:12`
**Rubric:** docs match behaviour · **Severity:** nit

The `displace` bullet still says "Only positions change." The same bullet goes on to describe `refine`, which
tessellates and flips in the same edit, so the result has new vertices, new faces, `split` and reshaped neighbour
loops. The tool description was corrected to "without refine only positions change" (`DisplaceTool.cs:30`), but the
rebase's rewrite of the guide did not carry that correction across.

**Outcome:** fixed

`guide/meshes-colours-and-surfaces.md` says "Without `refine` only positions change." (95926147).

### `help {}` lists displace's reference by its old contents, and that reference's error list is incomplete

**Where:** `src/Carve.Server/HelpTool.cs:33`; `src/Carve.Server/DisplaceTool.cs:46`
**Rubric:** docs match behaviour · **Severity:** nit

The `help` entry's `Covers` text for displace is still "the result fields and every error". The reference now also
holds refine's rules, the worked refine example and the mesh-reading-graph paragraph that moved there. The
description's own `More:` line was updated to name them, but `help {}`'s index was not.

The reference's "Errors" list also misses three errors the Core raises:

- `refine.feature_level` outside 0 to 1;
- `feature_level` with a noise source (mentioned earlier in the reference, but not in the errors list);
- `refine: the selection's edges did not settle; give a larger min_edge` (`Tessellation.cs:223`).

**Outcome:** fixed

`HelpTool.cs`'s `Covers` names the result fields, mesh-reading graphs, refine's rules and every error; the `Reference` Errors list gains the `feature_level` and `pin_border` errors (95926147).

### Two guide pages were not updated for `decimate` and refine's results

**Where:** `guide/README.md:18`; `guide/dense-meshes.md:29`
**Rubric:** docs match behaviour · **Severity:** nit

- The guide index entry for `meshes-colours-and-surfaces.md` lists "subdivide, tessellate, displace" but not
  `decimate`, which T-277 documented on that page.
- The `verbosity: "full"` line in `dense-meshes.md` says `split`'s pieces are made whole only for `tessellate`. It
  does not mention `decimate`'s `deleted` lists, which are `{count, first}` at summary and whole at full (tested in
  `VerbosityToolTests`). The rebase added `decimate` to the verbosity tool list two lines above, but left this line
  as it was.

**Outcome:** fixed

`guide/README.md` lists `decimate`; `guide/dense-meshes.md`'s `verbosity: "full"` line names `decimate`'s `deleted` and refine's `split` (95926147).

### `refine.feature_level` with a wrong type is reported as "a number of metres"

**Where:** `src/Carve.Server/DisplaceTool.cs:322-323`
**Rubric:** error handling · **Severity:** nit

`feature_level` is read through the same `Metres(...)` helper as the three lengths. A wrong type such as
`"feature_level":"x"` therefore gets "refine.feature_level: expected a number of metres". It is a 0-to-1 height
level, not metres, so the message misdescribes the argument T-276 added.

**Outcome:** fixed

Its own message, "expected a number from 0 to 1", with a test in `DisplaceToolTests` (95926147).

## Summary

Round 1 of M-42's review, after the rebase onto `origin/main` and the refactor pass (`b2505db1`). The diff is about
2,700 lines over 40 files, mostly new Core geometry, so it was split by area between three reviewers on
claude-opus-5-5: refinement, flips and feature lines (T-274, T-275, T-276, T-279); decimation (T-277); and one pass
over the whole diff for what falls between members, the rebase's rewrite of the docs into `guide/`, and the refactor.
Twenty findings: nine important, eleven nits. The two that touch the milestone's promise most are refine's speed on a
large selection and `displace`'s unbounded result with `refine`.

**Answers** (2026-12-02): nineteen fixed, one skipped and filed as T-282. The fixes came from three fixers on their
own branches (refine and decimation on claude-opus-5-5, docs and the result's size on claude-sonnet-5-5), with three
rulings from the person (fix refine's speed in M-42; leave pinned-rim triangles out of `over_tolerance`) and one from
Waystone's filter (fix decimate's speed in M-42), for the person to confirm. Making `FeatureStage`'s check able to fail
found a bug no reviewer named: T-275's flips flipped away T-276's feature edges, fixed in `68b1b463`. Fixes were made,
so a round 2 review follows.
