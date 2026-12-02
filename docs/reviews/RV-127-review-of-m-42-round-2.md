---
description: >-
  Review of M-42, round 2
---
# RV-127 — Review of M-42, round 2

**Status:** Answered

**Reviews:** M-42

**Round:** 2

**Previous:** RV-126

**Diff:** a2b7bc5447dc59b0c92b1f6ac4af64838128a176 against origin/main

**Reviewer:** claude-opus-5-5 (two reviewers: refine, flips, feature lines and docs; decimation)

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings, saying
     what was found and where, with an **Outcome:** line left as —; the implementer fills each
     with `fixed`, `skipped: <reason>` or `no change needed: <reason>`, then sets
     **Status:** Answered. Several reviewers in one round write into this one file, each under
     its own `## Findings: <its part>` heading in place of ## Findings; every ### under any of
     them is a finding. See the cairn skill's references/artifacts.md and orchestration.md. -->

## Findings: refine, flips, feature lines and docs (claude-opus-5-5)

### The reference's error list still leaves out "the selection's edges did not settle", though the answer says fixed

**Where:** `src/Carve.Server/DisplaceTool.cs:46` (the error is raised at `src/Carve.Core/Tessellation.cs:228`)
**Rubric:** docs match behaviour · **Severity:** nit

RV-126's whole-diff finding on `help {}` named three errors missing from the `Reference` "Errors" list: `feature_level`
outside 0 to 1, `feature_level` with a noise source, and `refine: the selection's edges did not settle; give a larger
min_edge`. The fix added the two `feature_level` errors and the `pin_border` ones, but not the third. `HelpTool.cs:33`'s
`Covers` now says "and every error", so `help {"tool":"displace"}` claims a complete list that is missing a refusal the
Core can return. RV-126's answers to that finding, and to the nit that points at it, say otherwise.

**Outcome:** fixed

"the selection's edges did not settle (give a larger min_edge)" is in `DisplaceTool.Reference`'s Errors list (`a79d4d37`).

### over_tolerance and the flip rules are documented as they were before the fixes

**Where:** `src/Carve.Server/DisplaceTool.cs:42`, `:44`; `guide/meshes-colours-and-surfaces.md:12`
**Rubric:** docs match behaviour · **Severity:** nit

Two fixes changed behaviour, and neither the reference nor the guide followed.

- **over_tolerance.** Since `b901bec6`, a triangle over tolerance only because a corner is pinned is not counted
  (`Excused`, `Tessellation.cs:475`). The reference (`:44`) still defines `over_tolerance` as "the triangles left over
  tolerance because min_edge stopped them", and the guide says it "counts the triangles `min_edge` stopped", while `:42`
  says the triangles beside a pinned border "split until the drop to it is within tolerance or min_edge wide". By the
  text, the rim triangles `min_edge` stops should be counted, and they now are not (244 before the fix, 0 after, on the
  help example).
- **The flip rules.** Since `68b1b463`, feature-line edges never flip (`HeightFlips.cs:78`). `:42` lists the edges that
  never flip as "border edges of the selection, hard edges, seams and edges between faces of different colour, material
  or group", without feature lines.

**Outcome:** fixed

The `Reference` and `guide/meshes-colours-and-surfaces.md` say `over_tolerance` leaves out triangles over only because a corner is on a pinned border, and name feature lines among the edges that never flip (`a79d4d37`).

### The new core-regression suite has no resources or time estimate, and the layout table does not name it

**Where:** `tests.json:55`; `CLAUDE.md:111`
**Rubric:** tests / docs match behaviour · **Severity:** nit

Every other suite in `tests.json` sets `"resources"` and `"est-seconds"` (for example `graphs-regression` at `:82`);
`core-regression` sets neither, though it runs `RefineTimingTests` (27 s in Debug) and the decimation regression class,
both CPU-heavy, so the runner cannot fit it to a CPU slot. `CLAUDE.md`'s `tests/Carve.Core.Tests` row says nothing of a
`regression` tier or suite; the `Carve.Graphs.Tests` row does name its.

**Outcome:** fixed

`core-regression` has `"resources": "cpu"` and `"est-seconds": 60` (it ran in 32 s); `CLAUDE.md`'s `tests/Carve.Core.Tests` row names `core-unit` and `core-regression` (`a79d4d37`).

**Answers checked** (claude-opus-5-5):

- **Hold:**
  - the pin_border `over_tolerance` count (0 on the help example, 84 on DetailSlab, meshes unchanged);
  - refine's speed. Byte-identical vertex bits, loops and UVs across `f0ac3427`, `b901bec6` and HEAD over 16 Release
    refine cases (pinned and not, with and without axis, faces at an angle, six quads at about 36k new vertices), except
    `feature_level` on the off-lattice step, which HEAD changes as intended. No stale cache: an edge's answer is keyed by
    its triangles' arrays, which a flip replaces; `ConstrainedDelaunay` marks every write.
  - the feature-line and flip "no new warnings" tests;
  - T-282's reason for the skip;
  - the `feature_level` type message;
  - "only positions change";
  - `FeatureStage` and the feature-edge fix (the new test fails with the kept set removed);
  - `displace`'s `created` and `split` (refine's new ids are contiguous ranges from `Tessellate`; flips and displace add
    none);
  - the Cuts row;
  - the guide pages.
- **Partly holds:** `help`'s `Covers`.
- **Does not hold:** the reference's error list (the first finding).

Not checked: the Cuts scenario was not run (it needs a GPU), so `FeatureStage`'s 0.98 and 0.9 rest on the fixer's
measurement and the matching Core test. `VerbosityToolTests` was not run without the fix.

## Findings: decimation (claude-opus-5-5)

### The face-part guard looks only at selected faces, so a tetrahedron with one unselected face still collapses to a doubled face

**Where:** `src/Carve.Core/Decimation.cs:232`
**Rubric:** link condition · **Severity:** important

The new check is `vf[v].Any(g => !twins.Contains(g) && moved.All(tri[g].Contains))`. `vf` holds only selected faces
(built at lines 54-66), while the vertex half of the link condition sees every live face (`nbr`). Take a closed
tetrahedron u, v, a, b and select the three faces on u: u is free (all its faces selected, each edge shared by two of
them), v, a and b are pinned, and the collapse u→v passes every test (two shared faces, two common neighbours, `vf[v]`
only the twins, flip dot +1/3). The moved face (v,a,b) then lies on the unselected (v,a,b), wound the other way: RV-126's
doubled sheet again, touching an unselected neighbour. Confirmed on a scratch copy of HEAD:
`Decimate(tetra, null, 1, [1,2,3])` returns faces `1,2,3 | 1,2,3`, `FacesAfter = 1`, no warning, `MeshReport.Closed`
true and no check warnings, so `check` does not see it either. Fix: test the moved face against every live face on v,
or refuse when u has valence 3 and its far triangle exists in the mesh at all (with two common neighbours, the only
shape in which a moved face can duplicate one). The "one closed fan" pin (lines 87-100) is correct.

**Outcome:** fixed

`Decimation.cs` maps each vertex to the live faces outside the selection on it, and `Legal` refuses a collapse whose moved triangle's corners all lie on one of those faces, as well as on a selected face. `A_valence_three_vertex_whose_far_triangle_is_unselected_is_kept` runs the reviewer's tetrahedron, failed before the fix (3 faces expected, 1 got), and passes with the mesh unchanged. Complete because a moved (v,x,y) can only coincide with a live face holding v, x and y, and every live face on v is now checked (`a79d4d37`, claude-opus-5-5).

### The tool description still says ties go to the lower vertex id

**Where:** `src/Carve.Server/DecimateTool.cs:23`
**Rubric:** docs match behaviour · **Severity:** nit

"Ties go to the lower vertex id, so a call is repeatable." Since `eb94b38e`, ties go first to the pair whose ends have
the fewest neighbours between them (`Decimation.cs:138`), then to the ids. The code's remarks (lines 24-26) were
updated; the description an agent reads was not, nor T-277 (Scope line 33, "ties broken by id", and `### As built`,
"Ties by lower u then v id"). The tie-break itself is sound: the key (cost, valence sum, u, v) is total and fixed at
push; valence changes only inside the re-stamped ring; it is secondary to cost, so `tolerance`, `largest_error` and
`max_faces` keep their meaning.

**Outcome:** fixed

`DecimateTool.cs` says ties go first to the pair with the fewest neighbours between them, then to the lower ids; T-277's Scope and `### As built` say the same (`a79d4d37`).

**Answers checked** (claude-opus-5-5): all seven decimation outcomes hold.

- **Re-pricing:** removing `Push(y, x)` fails `A_collapse_two_rings_from_the_last_one_is_still_made`. No candidate is
  lost, since a collapse changes legality only for pairs with an end in v's ring, all pushed again. Duplicates grow
  under 2x and are discarded lazily; peak heap memory not measured.
- **The `max_faces` warning** fires exactly when the heap runs dry above the budget before a cost over tolerance.
- **Style key:** the map is cached per immutable `FaceStyle`, and every `With*` makes a new one.
- **Tetrahedron:** removing the twin check fails the cube test, but see the first finding.
- **Closed fan:** removing the check fails `A_vertex_where_two_closed_fans_meet_is_kept`.
- **Refusals:** removing the signature check fails the colour, material and group cases.
- **Replay stage:** read, not run.
- **README claim:** fixed.
- **`DecimateTimingTests`:** 24 s in Debug. With the old tie-break it ran past 10 minutes, so the bound catches it. It
  is in `core-regression` only.

## Summary

Round 2 of M-42's review: two reviewers on claude-opus-5-5 checked RV-126's answers and read the fixes
(`git diff f0ac3427..HEAD`), split as round 1's refine and decimation parts, with the docs going to the refine side.
Five findings: one important (the decimation face guard sees only selected faces, so RV-126's doubled-face finding is
not fully closed) and four nits on docs and `tests.json`. Every other RV-126 answer was confirmed to hold.

**Answers** (2026-12-02): all five fixed in `a79d4d37` by one fixer on claude-opus-5-5; `core-unit`, `core-regression` and `server-unit` pass on it. A round 3 checks them.
