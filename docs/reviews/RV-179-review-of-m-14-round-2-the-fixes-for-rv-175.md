---
description: >-
  Review of M-14, round 2: the fixes for RV-175
---
# RV-179 — Review of M-14, round 2: the fixes for RV-175

**Status:** Answered

**Reviews:** M-14

**Round:** 2

**Previous:** RV-175

**Diff:** b5f8c03e44586fd5f010bedb3e3366b422f6ae87 against b49c7881

**Criteria:** 042ea56ba82273e243ebc26cd8a7ad80a72126a6 (with D-1, D-2, D-5, D-6, D-8)

**Reviewer:** two reviewers, each claude-opus-5-5: the fixes to the Core, tools, docs and round; the fixes to the scenarios

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD` with
     the tracker's docs/ left out (reviews.diff_patch_id computes it). Criteria: filled at reserve,
     a fingerprint of the reviewed item's acceptance criteria and the design decisions they cite;
     leave it as it is. Reviewer: the model or agent that reviewed. The reviewer writes one ### per
     finding under ## Findings, saying what was found and where, with an **Outcome:** line left as
     —; the implementer fills each with `fixed`, `skipped: <reason>`, `no change needed: <reason>`
     or `deferred to <ID> (owner: <who>): <reason>`, then sets **Status:** Answered. Several
     reviewers in one round write into this one file, each under its own `## Findings: <its part>`
     heading in place of ## Findings; every ### under any of them is a finding. See the cairn
     skill's references/artifacts.md and orchestration.md. -->

## Findings: the fixes to the Core, tools, docs and round (claude-opus-5-5)

Of the 16 RV-175 findings in the first two sections, 14 hold, one holds in part and one has come undone. **Undone:** "`bevel` says marking the edge hard keeps its neighbours flat". B-36 fixed the text and B-38 then removed it (first finding below). **In part:** "Solidify returns a shell with a face turned over". No face comes out turned over any more, but the largest thickness named can still be one that is refused (second finding). The other Core fixes hold on reruns in an unpacked copy of `d4ee7d34`: hinges of 0.1 to 2 degrees, domes and the 64 x 64 sphere solidify; 3-edge corners at 2, 4 and 8 segments (convex, 800 random shapes with face angles from 30 to 110 degrees) stay inside the solid, with angles falling as segments rise, and nothing jumps where the box formula gives way to the blend; the `SolidifyTests` and `BevelTests` pass. A hard cube at 3 segments keeps 24 hard edges, with or without seams, and through save, reopen and undo. The round's fixes hold: `run-finish-negatives.ps1` catches all 11 breaks and passes the good round. The rebase of `README.md` and `guide` lost nothing that should have stayed; `README.md`'s `solidify` paragraph went with the `bevel` one that T-375 had removed, and `guide/cutting.md` covers it.

### B-38 removed B-36's warning that a round's end edges come out soft, and the help now says the opposite for 1 segment

`src/Carve.Server/BevelTool.cs:28` (description), `:50` (help), `guide/cutting.md:7`, changed by `45d941a9`. Major; rubric 1, and an RV-175 finding marked fixed that no longer is. B-36's text said "The new edges where a round's strip ends meet the faces at its ends come out soft", and the help gave the counts (2 at 1 segment, 6 at 3). B-38 replaced this with a sentence about the lines between a strip and its *corner faces*, "inside one round surface". A lone edge has no corner face: its strip ends on the block's own end faces, at 90 degrees. Those edges are still soft and no text says so.

The help now also says "at 1 segment the new edges at the strip's two ends take what their faces' other sides agree on". That is true only of a corner polygon's sides, not of a lone edge's end.

Confirmed by a run on a cube with all 12 edges hard and edge `[1,2]` bevelled at 0.1. The 90-degree end edges left soft number 2 at 1 segment, 4 at 2 and 6 at 3. At 1 segment both faces' other sides are hard, so the help predicts hard. With two edges meeting in a mitre, the mitre line is soft too (82 to 90 degrees at 2 and 3 segments). `The_end_edges_of_a_round_come_out_soft_...` in `BevelToolTests` passes because it tests the behaviour, not the text.

This is the gap T-319's agent hit. The text still says to "mark the sharp ones hard after the bevel", but gives only the unlisted edges as the reason. Fix: put B-36's sentence back beside B-38's in all three places, limit the 1-segment clause to corner polygons, and pin the sentence in the test.

**Outcome:** fixed

Fix: B-45. The text is back in the description, help and guide, and a server test holds every sentence to the tool.

### Solidify can still name a "largest thickness that fits" that it then refuses, blaming a face the mesh does not have

`src/Carve.Core/MeshSolidify.cs`, `Folds` and `fits`. Minor (no bad mesh gets out), but it misleads the agent; rubric 1. `Folds` finds where an edge reverses or the area reaches 0. A face can cross itself before either happens, when a corner passes a side that is not next to it. `Commit` then refuses the edit with its own message.

Confirmed by runs, the first also through the `solidify` tool:

- An M-shaped prism, outline (0,0) (4,0) (4,2) (2,1) (0,2), height 3, 7 faces, offset -1. At 0.7 the tool says "the largest thickness that fits is 0.6334". At 0.6334, and at 0.5, it answers `faces[7]: face is self-intersecting ...`. The input's faces are 0 to 6, and no thickness is named. The real limit is 0.472.
- The same outline with its notch at (2, 0.3): it names 0.4201, and the real limit is 0.130.
- Random 4 x 4 quad sheets with heights up to 0.02: 117 of 300 named thicknesses are refused, and the real limit is down to 0.82 of the named one.

Where the named thickness is accepted, 1.0012 times it was refused in every case tried. The old code had the same gap (it named 0.7639 on the first prism), so B-35 did not cause it, but B-35 says "the smallest is the one named". Fix: in `Folds`, also solve for the first time a corner reaches a side not next to it (also a quadratic in the thickness) and take the smallest. Failing that, turn `Commit`'s refusal into one that names the input face. Add the M-shaped prism as a test.

**Outcome:** fixed

Fix: B-45. The named thickness is one solidify has built; accepted, 1.001 times refused, an input face named.

### Solidify gives a wall 0 thick at a corner where two of the faces look opposite ways, and calls it "approximate"

`src/Carve.Core/MeshSolidify.cs`, `Mitre`; `src/Carve.Server/SolidifyTool.cs:23`, `guide/cutting.md:9`. Minor; rubric 1. With four or more planes at a vertex, two opposite normals cancel in the least-squares sum, so the vertex does not move along either. The wall there is not approximate: it is gone.

Confirmed by a run on four unit cubes at (0,0,0), (1,0,0), (0,1,0) and (1,0,1), as one closed mesh, thickness 0.1, offset -1. The edit succeeds. The second shell's copy of the corner (1,1,1) is at (1, 0.9, 0.9), on the original's x = 1 planes. Wall thickness over the face corners runs from 0.000 to 0.100. `check` reports only the usual `inside-out`.

The least-squares placement is what T-313 specifies, so this is about what the agent is told. Fix: say that where faces at one corner look opposite ways the wall can shrink to nothing there, or give a warning when a corner's wall is far below `thickness` (under half, say).

**Outcome:** skipped: there before M-14, filed off the milestone as [B-47](../bugs/B-47-solidify-gives-no-wall-where-faces-at-a-corner-face-opposite-ways-or-fold-flat-onto-each-other.md)

### Solidify accepts faces folded exactly back on each other and gives them no wall

`src/Carve.Core/MeshSolidify.cs`, `FarOff` and the `m[k, k] < 1e-9` skip in `Mitre`. Minor; rubric 1. A crease folded to within about 0.8 degrees is refused as running far off. When the fold is exact, or within rounding of it, the direction it would run in is dropped, so the vertex moves 0 and passes the test.

Confirmed by runs:

- A two-sided card (faces `[0,1,2,3]` and `[3,2,1,0]`) at thickness 0.1 and offsets -1, 0 and 1: accepted, and all 8 vertices stay at z = 0. The result is two coincident cards with no wall.
- A wedge 1 long and 1e-6 high at its open end, thickness 0.05, offset 1: accepted, and its sharp edge does not move in x or z. Heights of 1e-4 to 1e-2 are refused.

The old code did the same, so this is a gap left in the fix, not a new fault. `check` calls the card a `duplicate-face`, but `solidify` says nothing. Fix: refuse a vertex where two of its planes are opposite within rounding and the dropped direction is the one between them, with the same message. A test needs only the card.

**Outcome:** skipped: there before M-14, filed off the milestone as [B-47](../bugs/B-47-solidify-gives-no-wall-where-faces-at-a-corner-face-opposite-ways-or-fold-flat-onto-each-other.md)

### The advice to use `angle > 60` after a bevel holds only for edges that turn 90 degrees or less

`src/Carve.Server/BevelTool.cs` (help, "Smoothing by angle"), `guide/meshes-colours-and-surfaces.md:13`, D-5's recipe line. Minor; rubric 1. The text says the segment edges sit at 90 / segments, so `angle > 60` is safe at 2 or more segments. They sit at the edge's own turn / segments, and an edge sharper than a square one turns more.

Confirmed by a run at 2 segments: an edge of 45 degrees between its faces leaves 67.5 degrees between segments, so the recipe marks the middle of the round hard and facets it. An edge of 60 degrees (a triangular prism's) leaves 60.00, where rounding decides. At 3 segments both are safe (45 and 40). Fix: say "above the edge's turn / segments (90 / segments on a square edge)", and that an edge sharper than 60 degrees needs 3 or more segments or a higher threshold.

**Outcome:** fixed

Fix: B-45. The rule is the turn divided by segments, with the 45-degree example.

### Two guide lists that name the editing tools leave out `solidify`

`guide/dense-meshes.md:22-24` lists the tools that take `verbosity`; `solidify` takes it and is missing. `guide/README.md:17` lists what the Cutting page covers and also omits it. Minor; rubric 1 and the project's rule that the user docs keep up with the tools. T-375 rewrote the first list on `main`, and the rebase did not add M-14's tool to it. Confirmed by reading. Fix: add `solidify` to both.

**Outcome:** fixed

Fix: B-45.

## Findings: the fixes to the scenarios (claude-opus-5-5)

All nine RV-175 scenario findings are fixed in code; three leave a remainder, reported below. At `d4ee7d34`, in a scratch copy, scenario-finish with its viewer and load checks passes (10 passed, 0 skipped), and so do `RoundsStage`, `AnyVertexStage` and `SolidifyStage`. (1) Contrast is over face pixels: the crate's frames read 27 to 36, and `flat-view` fails the three `crate-before` frames at 16, 16 and 15. (2) The tolerances are 4 and 2, with 4 for `#4B5320` on smooth frames; exactly 13 + 8 + 1 = 22 of its pixels are over 2, as the retrospective says. The records are stale. (3) `solidify-offsets` reads 86, with 43 to 51 probes on each copy. (4) Every normals, edge and fill probe hits, and enough remain: normals 64, 67, 120 and 41; edges 104, 144, 246 and 127; fills 52, 41, 82 and 61. The undrawn rover edges are 5 and 1, as stated. (5) The viewer check takes the crate's own pixels and compares its two sides; it does not order the top. (6) The colours come from the spec. (7) Every step must be measured, and the two frame breaks change the drawn frame. (8) The mouth and the 2-segment arc are held to the geometry. (9) `CARVE_CUTS_ONLY=RoundStage` fails and prints 0 of 17 stages. The tolerances by colour string reach no frame they were not meant for: `#5E8A3A` is on no rover or crate face. The misses of up to 8 levels in `rounds-smooth` are the light model on faces seen at a slant (normal . view mostly under 0.3), not the product: a normals frame of the same mesh, added in the scratch copy, matched 56 of 56 probes within 2.

### The pixel count given for the unruled 3 levels on `#5E8A3A` has the wrong denominator: it is 4 of 1096, not 4 of 15594

`scenarios/Carve.Scenario.Finish/FinishJudge.cs:93` says "4 of 15594 pixels". 15594 is every grid pixel the ray test is sure of, background and the other colour included. The frame has 1096 judged pixels of `#5E8A3A`, and 4 of them are over 2 levels (worst 3). B-37's table for the other colours counts pixels of that colour ("13 of 444"), so this one looks about 14 times rarer than it is beside them. The person is about to rule on it. The milestone's retrospective does not mention this third tolerance at all, and RV-175's outcome says the smooth frames are held to 4 and 2 "with 4 for `#4B5320`" only. Rubric 1, and *Ask, don't land*. Confirmed by a run that counted the pixels per colour.

Fix: put "4 of 1096, worst 3" to the person, and correct the comment. Record the ruling in the retrospective beside the other tolerances.

**Outcome:** fixed

Fix: B-46. The records give 4 of 1096 and say the person was told the wrong figure.

### `CLAUDE.md` still says the smooth frames are held to 5, 4 and 3

`CLAUDE.md:99` (the `Carve.Scenario.Finish` row): "to T-94's 4 and 2 levels flat and 5, 4 and 3 smooth". Since `0ad6bbcd` the code holds smooth frames to 4 (`#3C3C3C`), 4 (`#4B5320`) and 2. B-37's Fix ("so 5, 4 and 3 stay") and B-38's Verified by ("tolerances stay 5 / 4 / 3, for the person's ruling") say the same, with no note that the ruling came. A later agent reading the project's own rules would take the looser numbers as allowed. Rubric 7. Confirmed by reading and by the run's log, which prints each colour's limit.

Fix: correct the `CLAUDE.md` row, and add one line to each bug file: "Ruled 2026-12-21: 4 and 2, with 4 for `#4B5320` on smooth frames".

**Outcome:** fixed

Fix: B-46.

### The crate's viewer check passes a crate whose top is the darkest face, and its break does not test the floor of 12

`tests/Carve.FinishLoad.Tests/FinishLoadTests.cs`, `CrateHasLightAndShade`. In `viewer-angle` the faces read 226 (top), 218 (+Z) and 212 (+X). The spread of 15 is mostly the top against a side, but the only order checked is +Z over +X by 3. I lowered the top's pixels by 20 levels in the run's own frames, which makes it the darkest face: both frames still pass (spreads 18 and 17). The old floor of 25 had the same hole, at 30 levels; the ruled 12 widens it. `A_flat_silhouette_or_a_mirrored_crate_fails_the_crate_check` paints every pixel 218, a spread of 0, so it would fail at any floor above 0 and shows nothing about 12. Bent shading would pass too: B-37 measured the crate before the hard marks at 30.7 and 29.8. That case is caught elsewhere, by the comparison with the sample and by the corner normals. Rubric 2. The dark top was confirmed on the frames with the check's rule written again in Python, not through the xunit test.

Fix: leave the ruled 12, and also require the top's commonest luma to be above +Z's in `viewer-angle` (8 levels today). Add a darkened top as a third planted break.

**Outcome:** fixed

Fix: B-46. The order of top and sides is worked out from the viewer's light; an evenly lit crate fails the floor of 12.

### "Every render frame keeps the floor of 25" is not true of the comparison frames, which have no contrast check

`docs/milestones/M-14-bevel-and-finish.md:185`, B-38's Fix and the comment on `CrateHasLightAndShade` all say it. `scenarios/Carve.Scenario.Finish/ExportStage.cs` (`PairAsync`, `CompareAsync`) captures 12 shaded frames (`render-*` and `glb-*`) and judges none of them for contrast. `glb-crate-control` reads 16 over the crate's pixels (198 to 214): it is the unfinished crate along (1, 0.6, 1), the direction B-37 replaced for reading 15. The other crate comparison frames read 37, but only through the narrow bevels; between their 1st and 99th percentiles they read 18 to 20. RV-175's first finding was about this view, and B-37 changed it only for the frames `ShootAsync` takes. Rubric 1. Confirmed by measuring the run's frames.

Fix: give the crate's `CompareAsync` `CrateStage.Views`, and check the contrast there. Otherwise limit the sentence to the before and after frames, and put the exemption to the person.

**Outcome:** fixed

Fix: B-46. The records now say which frames carry the floor; no floor was lowered.

### `RoundsStage` passes when the lines between a round's strips and its corner patch are drawn hard, the fault B-38 fixed

`scenarios/Carve.Scenario.Cuts/RoundsStage.cs`, step 5. It checks that no edge between two segments of one strip is hard and no soft round's rim is. It never looks at the strip-to-patch lines, though B-38 names scenario-cuts in its `Verify:` and the stage has a corner patch beside a hard edge. I marked those 9 lines hard before `rounds-smooth` was drawn. The light steps moved (hard rims 0.105 to 0.115), so the frame changed, and the stage still passed with exit 0. The product is right today (0 of the 9 are hard), and `BevelTests.A_hard_cube_rounded_at_3_segments_is_outlined_by_its_rims_only` holds the rule in Core, so this gap is in the scenario only. Rubric 2. Confirmed by a run.

Fix: add the strip-to-patch edges to the "is hard" checks, expecting 0.

**Outcome:** fixed

Fix: B-46. A break marks the 9 lines hard and fails.

## Summary

11 findings, 1 Major (a fix of RV-175 undone by B-38) and 10 Minor. 24 of RV-175's 25 fixes hold, and 1 holds in part.
