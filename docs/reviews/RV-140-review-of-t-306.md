---
description: >-
  Review of T-306
---
# RV-140 — Review of T-306

**Status:** Answered

**Reviews:** T-306

**Round:** 1

**Previous:** —

**Diff:** 6d8c0e3642f7153ce236f3a05578f8f124783662 against origin/main

**Reviewer:** claude-opus-5-5 (two fresh agents: Core geometry; tools, scripts and docs)

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings, saying
     what was found and where, with an **Outcome:** line left as —; the implementer fills each
     with `fixed`, `skipped: <reason>` or `no change needed: <reason>`, then sets
     **Status:** Answered. Several reviewers in one round write into this one file, each under
     its own `## Findings: <its part>` heading in place of ## Findings; every ### under any of
     them is a finding. See the cairn skill's references/artifacts.md and orchestration.md. -->

## Findings

## Findings: Core geometry

### A plane through a ledge gives stray open edges, and an area that depends on the normal's sign

`PlaneCut.Section` (src/Carve.Core/PlaneCut.cs:187-194) takes an in-plane face's edge as soon as its neighbour is below
(`side[f] == -1`, across 0) *or* above (`side[f] == 1`, across 0). A face in the plane is fine when every neighbour is
on one side (the cube's top or bottom, which is all the tests use), but on a step or ledge, an in-plane face with a
wall below on one edge and a wall above on another, both sets of edges go in. The result is the outline of one side
plus loose edges of the other. Which side wins depends on the normal's sign, so the doc's claim that you get the same
area whichever way the normal points is false there. Input: an L-shaped prism, profile (0,0),(2,0),(2,1),(1,1),(1,2),(0,2)
extruded z 0..1, closed and wound outward, cut at y = 1 (the ledge from x 1 to 2 lies in the plane):

- normal +y: one closed loop of area 1, plus **three open 2-point polylines**; total area 1, length 7.
- normal -y: one closed loop of area 2, plus **one open 2-point polyline**; total area 2, length 7.

A closed solid should give no open polylines, and the area should not change when the normal is flipped. `plane_cut`
keeping either side warns about nothing on the same input. The rule also counts the ledge's inner edge (x = 1), which
lies inside the below side's cap, in every case. The test `A_plane_through_a_face_gives_its_outline` passes because a
cube's face has neighbours on one side only.

**Outcome:** fixed

Fix: a face lying in the plane now counts on the side its normal faces (the open side), so the L-block cut at its step gives one closed loop of area 2 with either normal and no open polyline; `A_plane_through_a_ledge_gives_the_solids_outline_either_way_round` holds both signs, and the cube's top and bottom still give their outlines. The `section` description and the XML doc say so.

### "Lands on the target to the float" does not hold when the mesh moves far

`Align.Place` (src/Carve.Core/Align.cs:46-51, claim at :16-17) searches 9 float offsets within ±4 ulps of
`target - bound`. When the bound is much larger in magnitude than the target, every `min + o` lands on the coarse grid
of the bound's ulp, so no offset reaches the target float. Input: a unit cube at y 100..101, `Place(.., axis 1, Min,
0.7f)`: the moved min.y is 0.69999695, not 0.7 (offset -99.3). So resting a lamp that starts 100 units up on a table
top at 0.7 leaves it 3e-6 inside the table. The Scope asks for "min.y equals the other's max.y, to the float", and the
test `A_box_rests_on_another_to_the_float` only covers a move from 3.37 down to 0.7, where the two values' grids are
close enough to meet. Moving every vertex by one float offset cannot always meet the target exactly, so either the
claim and the Scope line need narrowing, or the bound vertex needs a different approach.

**Outcome:** fixed

Fix: the offset is worked in double and each position rounded once (`MeshEdits.MoveAll`, Reposition with the same keeping of ids, layers and target deltas as move), so the min or max vertex lands on `(float)target` exactly; `A_far_move_still_lands_to_the_float` covers 100 to 0.7 and 0 to 12345.678. The nudge is gone.

## Findings: Tools, scripts and docs

No defects found in the tools, script integration, docs or tool tests. Checked: `align`'s argument parsing (`to` as a number, as an object with an extra, missing or wrong-typed field, as an array or null; `mesh` omitted with several meshes; an upper-case `axis` `"Y"`; a `to` out of float range), each refused with a message naming the argument; `to.mesh` naming the moving mesh or an unknown mesh; `section` with a zero normal, on an open quad (one open polyline, no area), through a face (outline, area 1), with `mesh` omitted while there are several, and with `verbosity` (refused); `section` refused in a script and journalling nothing (`JournalToolTests`); `align` written by `save_script` as `to: {"mesh": "plate", "side": "max"}` and replayed byte-identically (scenario-replay run by hand: passed); descriptions against what the code returns; the guide rows and paragraphs. Server tests touched: 75 passed.

## Summary

Two Core findings, both fixed with tests; the tools, scripts and docs part found nothing.
