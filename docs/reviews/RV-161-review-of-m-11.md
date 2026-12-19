---
description: >-
  Review of M-11
---
# RV-161 — Review of M-11

**Status:** Answered

**Reviews:** M-11

**Round:** 1

**Previous:** —

**Diff:** ef1c055cdacccbd8f917c8dbd53348f8d5513158 against origin/main

**Reviewer:** claude-opus-5-5 (the Core), claude-opus-5-5 (the whole diff)

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings, saying
     what was found and where, with an **Outcome:** line left as —; the implementer fills each
     with `fixed`, `skipped: <reason>` or `no change needed: <reason>`, then sets
     **Status:** Answered. Several reviewers in one round write into this one file, each under
     its own `## Findings: <its part>` heading in place of ## Findings; every ### under any of
     them is a finding. See the cairn skill's references/artifacts.md and orchestration.md. -->

## Findings: the Core (src/Carve.Core) (claude-opus-5-5)

### Edge contact between offset stacked boxes counts as a deep crossing

**Severity:** Major
**Where:** `src/Carve.Core/Measuring/MeasureGap.cs:292` (`Cross`), `:307` (`Reach`)

`Cross` takes a pair's depth as the smaller of how far each triangle crosses the other's infinite plane, and accepts any edge meeting the other triangle with the boundary included (`RayCaster.Intersect` allows u, v, u+v of 0 or 1). Two faces that touch only at a border point can each cross the other's plane deeply, breaking "contact is not crossing". Reproduced: unit cube A at the origin, unit cube B at (0.3, 1, 0.2) resting on it and overhanging gives `Crosses=true`, 2 pairs at depth 0.2 (B's z = -0.3 face against A's +x face, meeting only at (0.5, 0.5, -0.3)); `clear_of B A` breaks. A 1 m crate overhanging a 2×1×2 slab's edge (B at (0.9, 1, 0.2)) also crosses, and since `Gap` uses `Crosses` to pick the back-off path it reports -2.4 along +x, -0.6 along -x, -1.7 along +z. The test `Cubes_touching_face_to_face_or_along_an_edge_do_not_cross` shifts along one axis only, which does not trigger it. Fix: measure depth from the actual triangle–triangle intersection segment (counting a crossing only where some point of it is more than `Contact` inside both triangles); add the offset-stack and slab-overhang cases as tests. Confidence: high (reproduced).

**Outcome:** fixed

**Fix (the filter's ruling 1a, 2026-12-19, for the person to confirm):** `Cross` now takes depth from the triangles' actual intersection segment, the most any point of it lies inside both (least in-plane distance to the six edges), over `Contact`; `Reach` is gone. The offset stack and the slab overhang are tests: no crossing, `clear_of` holds, gap 0 in every direction (not -2.4). The sunk-cube depth stays 0.01.

### The inside test is points × triangles with no pruning, far over the 100 ms re-check budget on ordinary meshes

**Severity:** Major
**Where:** `src/Carve.Core/Measuring/MeasureGap.cs:323` (`Sides`, `OnSurface`, `Winding`), used by `:94` and `:248`

`Sides` checks every vertex and triangle centre of one part against every triangle of the other, twice (on-surface, then winding number), with no box reject and no use of the tree; `Overlap` runs it both ways, and `Crosses` runs it for every `Gap` with a closed operand (every `rests_on`). Measured with two UV spheres, `rests_on` plus `clear_of`: 128 faces per part 87 ms for `Relations.Evaluate`; 512 faces 1.3 s; 1,152 faces 6.5 s; 2,048 faces 20.7 s (`Overlap` of spheres 50 m apart: 37 ms, 0.66 s, 3.3 s, 10.4 s). `RelationsTimingTests` cannot catch it: the stone room averages about 12 triangles per part. Fix: reject samples outside the container's root box and skip `Sides` when the parts' boxes do not overlap; do the on-surface test as a closest-point query down the tree; replace the brute-force winding number with ray parity through `RayCaster.CastAll` (the container is closed) or a tree-based fast winding number; add a timing case with denser parts. Confidence: high (measured).

**Outcome:** fixed

**Fix (the filter's ruling 1b):** `Sides` answers -1 at once when the parts' boxes are apart and for samples outside the container's box, finds on-surface by a closest-point walk down the container's tree, and decides inside by ray parity through `RayCaster.CastAll` (closed container), the majority of three skewed rays; `Sweep` walks the sooner child pair first. Two 2,048-face spheres, `rests_on` plus `clear_of`: median 21,506 ms before, 66 ms after (regression tier, `RelationsTimingTests`), budget unchanged; the stone room 4.1 to 3.5 ms. A `shortcut:` comment notes parity reads overlapping closed shells' shared space as outside.

### Sliding contact is not "touching now": a box resting inside a slab's footprint has a positive sideways gap

**Severity:** Minor
**Where:** `src/Carve.Core/Measuring/MeasureGap.cs:199` (`Touch`)

`Gap` is documented as 0 when the parts touch now, in whichever direction (T-336 pins the Cab at 0 along +y). When the contact is coplanar and the axis lies in that plane, every corner ray and edge pair is parallel or coplanar and skipped, so the sweep reports the next edge it meets. A unit cube at (0.4, 1, 0.2) on a 2×1×2 slab gives 0.1 along +x, 0.6 along -x, 0.3 along +z, not 0. Either detect contact at s = 0 (`Distance` ≤ `Contact` gives 0) or rewrite the rule to say sliding along a shared plane is measured to the next edge; the person should rule. Confidence: high (reproduced).

**Outcome:** fixed

**Fix (the filter's ruling 2):** when the sweep finds no touch at 0, `Gap` asks `Between` within `Contact`, and parts touching now give 0 in any direction. The slab case (+x, -x, +z, -y) is a test beside Cab-on-Chassis; guide/asking-the-mesh.md says so.

### Float noise passes the 1e-6 m contact rule about 100 m from the origin

**Severity:** Nit
**Where:** `src/Carve.Core/Measuring/MeasureGap.cs:307` (`Reach`)

The offset stack turned (0.52 rad about y, 0.3 about x) and moved to (100, 0.37, 70) picks up extra pairs at depths 1.22e-6 and 1.31e-6 from coplanar faces' single-precision rounding. Harmless at the samples' scale; for large scenes compute `Reach` about a local origin or scale the tolerance with coordinate size. Confidence: medium.

**Outcome:** skipped: harmless at the samples' scale (the filter's ruling 6); no cheap fix taken. The new depth measure (inside both triangles) no longer uses `Reach`, but single-precision noise far from the origin can still pass 1e-6 m.

### `WithRelationships` accepts duplicate names, and the file it writes cannot be read back

**Severity:** Nit
**Where:** `src/Carve.Core/Model.cs:84`

The reader refuses two relationships with one name, refusing the whole file; the public `WithRelationships` checks neither duplicates nor nulls, so a caller can make a model whose saved file will not open. Only `CarveFile` calls it today, so the risk is latent. A one-line uniqueness check would match the reader. Confidence: high.

**Outcome:** fixed

**Fix (the filter's ruling 5):** `WithRelationships` refuses a null entry and a name used twice, the latter with the reader's message (`relationships[i].name: a relationship named '...' comes earlier; relationship names must be unique`); a Core test.

Covered: `Measure`, `MeasureGap`, `Relations`, `Relationship`, the Model constructor threading and its reflection guard (`Skinning.Morphed` drops relationships, only for a throwaway render copy), the CarveFile version-14 gates, the `RayCaster` additions, the refactor commit (behaviour unchanged), and the Core tests; overlap, gap and timing findings checked with a throwaway program outside the repo. Not covered: the full Core test suite run, `Measure.Ray` beyond reading, scaled or instanced parts numerically.

## Findings: the whole diff (claude-opus-5-5)

### measure-unit does not declare the round files its test reads

**Severity:** Minor
**Where:** `tests.json:182`

`ReferenceRound.The_start_file_holds_the_plant_and_no_relationship` always runs in `measure-unit` and opens `scripts/measure-round/start.carve` (Leg_BR's foot at 0.003, no relationship), but the suite's `inputs` list only the project's `dotnet-closure`. `parts-functions-unit` and `model-script-unit` list their round folders. An edited `start.carve` would be carried, not caught; it also explains part of verify's "uncovered" warning. Fix: add `"scripts/measure-round/*"` to `measure-unit`'s inputs. Sure: high.

**Outcome:** fixed

**Fix (the filter's ruling 5):** `"scripts/measure-round/*"` added to measure-unit's inputs.

### The acceptance checks do not enforce the brief's "do not weaken"

**Severity:** Minor
**Where:** `tests/Carve.MeasureAcceptance.Tests/MeasureAcceptanceTests.cs:33`

The brief (`scripts/measure-round/prompt.txt:7`) says "do not weaken or drop the relationship", but the checks never look at `tolerance`. A round that moves the whole of Leg_BR down 0.003 (breaking `top-on-Leg_BR` and `back-pair` by 0.003) and re-relates both with `tolerance: 0.005` passes every check. `run-measure-negatives.ps1` has no "weakened" variant. Fix: require each relationship's `tolerance` ≤ 0.001 in `The_saved_file_declares_the_relationships_the_brief_asks_for`, and add a `weakened` variant to `ReferenceRound` and the negatives. Sure: high on the mechanics (not run).

**Outcome:** fixed

**Fix (the filter's ruling 3):** the check requires each relationship's `tolerance` <= 0.001; a `weakened` variant (whole Leg_BR lowered 3 mm, `top-on-Leg_BR` and `back-pair` re-related at 0.005) in `ReferenceRound` and the negatives table fails exactly that check, every other variant as before.

### `new` and `fixed` match relationships across unrelated models by name (open, replace)

**Severity:** Nit
**Where:** `src/Carve.Server/RelationsReport.cs:33`

`Block` builds `was` from the pre-call model by name alone. On `rover-related.carve`, lift the Cab (`cab-seat` broken), then `open samples/rover-related.carve` again: the block gives `fixed:["cab-seat"]` for a relationship that arrived with the file, against T-339's "arriving with open is neither new nor fixed". `relate` replacing a held relationship by name with a broken definition says `new:true`. Fix: treat an `open` as having no "before", or record the behaviour as the ruling in the As built and the guide. Sure: high from the code (not run).

**Outcome:** fixed

**Fix (the filter's ruling 4):** a whole-model `open` passes no "before", so it reports neither `new` nor `fixed`; `relate` replacing by name also changed, since it was one line and consistent with T-339: `new`/`fixed` now match by name and definition, so a replaced relationship is newly declared. Server test (lift the Cab, reopen; replace `cab-seat` with a broken one); guide/parts.md says so.

### relate's description has a missing full stop

**Severity:** Nit
**Where:** `src/Carve.Server/RelateTool.cs:24`

`"... replaced} Like every call that changes the model, ..."` lacks a full stop; the same slip T-339 fixed in `check`. Fix: `replaced}. Like`. Sure: certain.

**Outcome:** fixed

**Fix (the filter's ruling 5):** `replaced}. Like`.

Covered: every server-side change (relate/unrelate, measure, cast_ray, the `JournalledTool` hook and `ModelStore.InBatch`, `RelationsReport`, `check`, `get_parts`, text edits) and the guide pages against the code; no hook problem found. EveryToolStage, the measure scenario (plan independent of the product, breaks can fail it), the acceptance project and round scripts, `tests.json`, the `RefineTimingTests` skip. A focused run of 115 server tests passed. Not covered: the Core beyond what the server relies on; the scenario, Core tests and negatives script were not run.

## Summary

Two reviewers, both Opus 5.5, read in parallel after the rebase onto `main` and the refactor pass. The diff (78 files,
~5,500 lines) was split by area: one read `src/Carve.Core/` in depth, where the geometry and the file format are; the
other read the whole diff, weighted to the server tools, the after-edit hook, the scenario, the acceptance round and
what falls between members. Two Major findings, both in the Core's crossing test (MeasureGap); two Minor; five Nits.
