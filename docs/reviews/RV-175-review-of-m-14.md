---
description: >-
  Review of M-14
---
# RV-175 — Review of M-14

**Status:** Answered

**Reviews:** M-14

**Round:** 1

**Previous:** —

**Diff:** 671bd9e95e9cc8ff538142ac8f30d7744f50dbfa against 0e4b64da

**Reviewer:** three reviewers, each claude-opus-5-5: the Core geometry; the tools, docs, samples and acceptance round; the scenarios

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings, saying
     what was found and where, with an **Outcome:** line left as —; the implementer fills each
     with `fixed`, `skipped: <reason>` or `no change needed: <reason>`, then sets
     **Status:** Answered. Several reviewers in one round write into this one file, each under
     its own `## Findings: <its part>` heading in place of ## Findings; every ### under any of
     them is a finding. See the cairn skill's references/artifacts.md and orchestration.md. -->

## Findings: the Core geometry, T-311 to T-313 (claude-opus-5-5)

### Solidify refuses gently curved meshes: any vertex where two faces turn by about 0.08 to 0.81 degrees

`src/Carve.Core/MeshSolidify.cs:31`, `:68-69`, `:182` (rubric 1, correctness: a good input refused). `Mitre` returns the weakest eigenvalue of `N`, and a vertex under `TooParallel` (1e-4) is refused as a corner that "would run far off". For two planes the weakest eigenvalue is `1 - cos(angle)` and the sum of their normals has no part along it, so the corner does not run off: at 0.5 degrees the exact mitre is 1.0000095 x the share. Faces under 0.08 degrees apart merge (`SamePlane`) and faces over 0.81 pass, so only the band between is refused.

Confirmed in a scratch copy of Core:

- Two hinged quads at 0.01, 0.05, 0.9 and 2 degrees solidify; at 0.1, 0.3, 0.5 and 0.8 they are refused.
- `Primitives.Sphere(1, 64, 64)` is refused at 256 vertices.
- A 2 m, 20 x 20 quad dome is refused at 409, 405 and 120 vertices for a rise of 1, 5 and 20 cm.

The message says no thickness fits, so an agent has no way forward. `SolidifyTests.cs:320` pins the refusal at 0.5 degrees, so the suite holds the fault in place. The spec asks for a refusal of planes "too near parallel", but as a case of folding, which this is not.

Fix: judge the corner by how far it runs (the length of `Move`, for example over 100 shares), not by the eigenvalue, and change the test to a corner that really runs off. The fold check stays behind it.

**Outcome:** fixed

Fix: B-35. A corner is judged by how far it runs; the domes and the 64 x 64 sphere solidify.

### Solidify returns a shell with a face turned over, and nothing reports it

`src/Carve.Core/MeshSolidify.cs:81-91` (rubric 1 and 2). T-313's scope refuses "a moved face's area changing sign". `Turns` tests only whether an edge reverses (its dot with the old edge at or below 0). A corner can cross the opposite side of its face while every edge turns by less than 90 degrees.

Confirmed in a scratch run: a horizontal sheet and a wall meet at a 90-degree crease from (0,0,0) to (0,2,0). The sheet has a triangle on the crease with its third corner at (0.3, 1, 0). `Solidify(mesh, 0.4, 1)` succeeds. Face 0's normal goes from (0,0,1) to (0,0,-1), so it lies folded over its neighbours (a 180-degree edge). `MeshHealth` reports no problem and no warning. The same happens with the corner at 0.01 and thickness 0.02.

Fix: in `Turns`, also compare the moved loop's Newell vector with the face's normal and call it folded at or below 0. The area is not linear in the share, so the bisection's "folds once" shortcut then needs a second look. Add this mesh as a test.

**Outcome:** fixed

Fix: B-35. The first fold is solved exactly, for edges and for area, and refused.

### Rounded corners on prisms of other than 4 sides crease and bulge outside the solid as segments rise

`src/Carve.Core/MeshBevel.cs:221-257` (rubric 1). The patch puts its inner points on one sphere, at the mean of the three arcs' centres and radii. Off a square corner the arcs are not on that sphere, so the inner rings do not meet them. T-312's As built says a "far from square" patch is only sphere-like and that no content reaches it. The effect is larger than that, and it starts at ordinary shapes.

Confirmed in a scratch run: regular prisms (radius 1, height 1), every edge bevelled at 0.05. The largest angle between adjacent faces, always at a corner face:

| Sides | k=1 (whole mesh) | k=4 | k=8 | Furthest outside the original faces, k=8 |
|---|---|---|---|---|
| 4 | 45.0 | 22.5 | 11.3 | 0 |
| 5 | 45.0 | 25.8 | 28.9 | 0.0005 |
| 6 | 45.0 | 28.1 | 41.2 | 0.0022 |
| 8 | 45.0 | 33.2 | 54.3 | 0.0041 |
| 16 | 45.0 | 45.3 | 66.0 | 0.0024 |

So on an octagonal prism at 8 segments the round has 54-degree creases and stands 8% of the width outside a convex solid. The mesh stays closed and consistently wound, and no test covers it: the patch tests use only box corners.

Fix: blend the inner points from the arcs themselves (a Coons-style or triangular patch over the three boundary arcs, which keeps the sphere on a box corner), or use the n-gon rings where the three arcs do not share a sphere within a tolerance. The second changes a ruled outcome, so it is the person's call. Add a hexagonal prism at 4 and 8 segments, asserting that no point lies outside the original planes and that the largest angle falls as segments rise.

**Outcome:** fixed

Fix: B-35. The ruled quad patch stays, blended from the three arcs; prisms of 5, 6 and 8 sides at 2 to 8 segments are tested. Needle-like corners still have large angles, recorded there.

### Solidify gives no wall where two closed parts of a mesh touch at one vertex

`src/Carve.Core/MeshSolidify.cs:65-71` (rubric 1). `Mitre` takes every face at the vertex, whichever fan it is in. Where two shells share only a vertex, their normals can cancel, so the vertex does not move.

Confirmed in a scratch run: two unit cubes sharing the corner (0.5, 0.5, 0.5), thickness 0.1, offset -1. The edit succeeds, and the shared vertex's second-shell copy is at (0.5, 0.5, 0.5), on the outer surface. The three inner faces of each cube at that corner are bent out to it, 0.0222 off their planes, and the wall is 0 thick there. `MeshHealth` shows it only as coincident vertices and non-planar faces.

Bevel refuses such a vertex (`Fan`); solidify checks edges only. Fix: refuse a vertex whose faces form more than one fan, as `vertices[n]`, or make one second-shell vertex per fan. Add a test.

**Outcome:** fixed

Fix: B-35. Refused as `vertices[n]`.

### Bevel at segments 2 or more refuses a flat 3-edge vertex with a message that names no input element

`src/Carve.Core/MeshBevel.cs:226-238` and `:372-379` (rubric 1, error paths). Where the three faces at a 3-edge vertex are coplanar, `Solve` divides by a zero determinant, and `Arc`'s centre (`:340`, `:358`) is infinite. The patch points become NaN and `Commit` refuses the edit.

Confirmed in a scratch run: a triangle split into three about an inner vertex, its three spokes bevelled at 0.1. Segments 1 succeeds. Segments 2 gives `vertices[23]: coordinate is not finite`; the input has 5 vertices. The same happens with the vertex raised by 1e-6, 1e-5 and 1e-4 on a triangle with sides of 3, and it works at 1e-3. No bad mesh gets out, but the agent cannot tell what to change.

Fix: where the determinant is near 0 relative to the edge lengths, close the corner with the rings, which need no solve, or refuse by the real vertex. Add a test.

**Outcome:** fixed

Fix: B-35. A flat 3-edge vertex works at every segment count.

### The fillet on a concave edge, ruled by the person, has no test

`tests/Carve.Core.Tests/BevelTests.cs` (rubric 2). The person's T-312 round 1 ruling (1) is that a concave edge rounds with the same arc and adds material. T-312's As built says it is untested. I found no fault: in a scratch run a hollow cube's 12 inner edges at 0.1 and segments 2 to 4 came out closed, with material added (volume 0.784 to 0.8028 at 2, 0.7993 at 4). A regression would not be caught.

Fix: add the hollow cube's inner edges at segments 3, asserting the arc's centre and radius and that the volume grows.

**Outcome:** fixed

Fix: B-35. The hollow cube's inner edges at 3 segments are tested.

### Every rounded corner patch on an all-hard box is outlined in hard edges

`src/Carve.Core/MeshBevel.cs:218`, `:300-302` (a point for the person, not a break of a written rule). Each segment of a chamfer end takes the mark its two faces' other sides agree on. The ruling of 2026-12-15 covers the rims, and T-312's As built discloses this second case.

Confirmed in a scratch run: a cube with all 12 edges hard, bevelled at 0.1 with 3 segments. All 72 edges between a strip and a corner patch are hard, beside the 24 rims. In smooth shading a crease then runs across the round, between strip and patch, where the surface is meant to be continuous. Marking the edges hard before the bevel is what the milestone tells the agent to do.

Fix, if the person agrees: at segments above 1, give the strip-to-patch segments no origin, so only the rims are hard.

**Outcome:** fixed

Fix: B-38, the person approved it from pictures on 2026-12-20. At 2 or more segments the lines between a strip and a corner face are soft.

### Solidify's doc comment promises an exact wall that a corner of 4 or more planes does not get

`src/Carve.Core/MeshSolidify.cs:11-15` (rubric 1, a misleading statement). It says each shell's faces lie in the original's plane moved "by exactly that share", then that more than three planes give the least-squares point. Both cannot hold. The least-squares placement is what T-313's spec asks for, so only the claim is wrong.

Confirmed in a scratch run: a pyramid on a 4 x 2 base, 1 high, thickness 0.1, offset -1. At the apex the wall measures 0.0871 on two faces and 0.1102 on the other two, with no word in the result.

Fix: say in the comment that the wall is exact where at most three distinct planes meet and approximate elsewhere.

**Outcome:** fixed

Fix: B-35 (the comment) and B-38 (the tool text that said the same).

## Findings: the tools, docs, samples and acceptance round, T-314, T-315, T-318, T-319 (claude-opus-5-5)

### The finished crate and rover are smooth with 90-degree edges left soft, so their flat faces are shaded bent

`tests/Carve.Server.Tests/FinishSamplesTests.cs:87-99, 137-138, 158`, `samples/crate-bevelled.carve`, `samples/rover-finished.carve`. Rubric 1. Only the bevelled edges are marked hard, then the whole mesh is set smooth. Measured on the committed samples with `Shading.Corners`:

- crate: 84 soft edges over 60 degrees (from vertex 32 up, the recesses and slats), worst corner normal 72.5 degrees off its face normal;
- `Cab`: 12 (the windscreen inset), worst 72.5;
- `Wheel_FL`: 32 (inside the tread rims), worst 49.9;
- `Mudguard_FL`: 12 (at the strip's four corners), worst 45.

T-315 did use the angle recipe on `Mast` and `Lamp`, "so their corners do not melt" (its departure 1), but not on these meshes. T-315's Scope asks for only the bevelled edges hard, so this follows the letter of the spec, but it misses the milestone's aim (which edges are hard, which smooth), and the milestone file says no person has seen the frames. The byte-equality test and scenario-finish both take the marks as they are, so neither can catch it. Confirmed by a scratch run on the numbers; I rendered no frame. Fix: put it to the person; after the bevels, mark the remaining sharp edges hard (`angle > 60`, as T-319's agent did), rewrite both samples and re-review the frames.

**Outcome:** fixed

Fix: B-38, the person approved it from pictures on 2026-12-20. Every edge over 60 degrees is hard in both samples.

### `bevel` says marking the edge hard keeps its neighbours flat, but the faces at the ends of the round still bend

`src/Carve.Server/BevelTool.cs:28` (description), `:50-51` (help), `guide/cutting.md:7`. Rubric 1. "Mark an edge hard before rounding it on a smooth mesh to keep its neighbours flat" holds only for the two faces along the edge. The new edges where the strip's ends meet the end faces are left soft, even if every edge of the mesh was hard. Confirmed by a scratch run: the worked block, all 12 edges hard and smooth, edge `[1,2]` bevelled at 0.1:

- 1 segment: end faces 4 and 5 bend 33.7 degrees, and 2 end edges over 60 degrees are soft;
- 3 segments: they bend 49.2 degrees, and 6 such edges are soft.

The help's list of soft edges ("between segments, inside a patch and between rings") omits these. This is a more exact form of the retrospective's documentation gap: T-318 measured it (49 degrees on the planter's floor) and T-319's agent found it only by render. Any other unmarked edge also stays soft, which is not said either. Fix: say in the description, the help and the guide that the round's end edges come out soft and unlisted edges keep their mark, so mark the sharp ones hard after the bevel. The description is 3,199 characters, so it has room. Whether the Core should mark the end edges instead is a question for the person.

**Outcome:** fixed

Fix: B-36. The description, help and guide say which edges stay soft; tested.

### The smoothing-by-angle recipe in `bevel`'s help makes the round's own segment edges hard

`src/Carve.Server/BevelTool.cs:53`, `guide/meshes-colours-and-surfaces.md:13`, D-5 line 55. Rubric 1. The grammar is right (`angle > 30` parses, and `mark_edges` takes the list). But a 90-degree edge in n segments has 90/n degrees between segments: 45 at 2, and 30 at 3, where float rounding decides. Run after a bevel, the recipe therefore facets the round it is documented beside. Confirmed by scratch runs:

- one edge at 2 or 3 segments: every edge of the mesh becomes hard and every corner takes its face normal, so the round is fully faceted; at 4 segments it is not;
- worked example 2 (3 segments): all 14 edges at 30 degrees read as over 30;
- `ReferenceRound.cs:101` runs the recipe after its 3-segment bevel, so the acceptance round's good reference is patchy: 14 of its 52 round faces are fully faceted. T-319's agent used `angle > 60`, and none of its are.

`BevelToolTests` runs the recipe only on an unbevelled block. The person ruled the 30, so keep it for a mesh with no rounds. Fix: add that after a bevel the threshold must be above 90/segments (`angle > 60` for 2 or more), use that in `ReferenceRound`, and test the recipe on a 3-segment round. `HelpTool.cs:44`'s index line for `bevel` also omits the recipe that the description promises.

**Outcome:** fixed

Fix: B-36. The note, `angle > 60` in `ReferenceRound`, a test on a 3-segment round and the index line.

### Four planters that break the brief pass all the acceptance checks

`tests/Carve.FinishAcceptance.Tests/FinishAcceptanceTests.cs:90, 122, 135`, `scripts/finish-round/prompt.txt`. Rubric 1 and 2. I added four variants to a scratch copy of `ReferenceRound` and ran the checks on each. All four passed 15 of 15 (one of the 15 was my own probe):

- **flat shading**: the brief says "shaded smooth"; a flat mesh has corner normals equal to its face normals, so the normals check passes at 0 degrees;
- **`planter.glb` exported before the bevel** (28 triangles, no rounds): the `.glb` is never compared with `planter.carve`, and its flat-face floor is 5 where a good round has 10;
- **a bent rim top** (10.4 degrees off): the brief says no "rim top may be bent", but the rim top is about 0.02 m2, under the 0.05 m2 cut, so it is never measured;
- **2 segments**: the brief says 3 and the check wants 2 or more. T-318's Scope says "at least 2", so this one is as specified.

T-319's result still stands: I read its transcript, and it set smooth shading, used 3 segments, exported after its last edit, and its rim top measures 0 degrees off. Fix: require smooth shading, compare the `.glb`'s triangles and bounds with the saved mesh, include the rim top, ask the person about 3 against 2 segments, and add each as a negative.

**Outcome:** fixed

Fix: B-36. Each fault now fails, with a negative for each. Exactly 3 segments is Waystone's filter's ruling, for the person to confirm.

### `solidify`'s description says every edge round a rim is hard, but the short edges between rims are soft

`src/Carve.Server/SolidifyTool.cs:24` ("every edge round them is hard"), `guide/cutting.md:9` ("hard-edged"). Rubric 1. Only the two long edges of a rim are hard, as ruled ("hard along both long edges") and as the tool's own help says. Where two rims meet at a corner of the opening, the edge through the wall is soft. Confirmed by a scratch run: a quad solidified at 0.1 leaves 0-4, 1-5, 2-6 and 3-7 soft at 90 degrees, and under smooth shading all four rims bend 45 degrees. On the worked mudguard, 0-18 and its like are also missing from `hard_edges`. Fix: say "hard along both shells; the short edges where two rims meet stay soft, so mark them hard if the opening has corners".

**Outcome:** fixed

Fix: B-36.

### Help, guide and D-5 say a bevel's hard rims never crease, but they do wherever rims run on

`src/Carve.Server/BevelTool.cs:51`, `guide/meshes-colours-and-surfaces.md:13` ("draw no line of their own"), `docs/design/D-5-bevel-and-the-modifier-question.md:41, 55`. Rubric 1. `Shading.Corners` splits a vertex where two hard edges meet, which is every vertex of a rim that continues into another rim. That split is also what keeps the neighbour flat, so "keeps neighbours flat, but no crease" contradicts itself. Confirmed by a scratch run: the block with all 12 edges hard and bevelled at 1 segment steps 35 to 45 degrees across each of the six rims I sampled. The statement is true only at a rim end with one hard edge, which is M-39's case. The D-5 line 41 text predates this milestone; line 55, the help and the guide repeat it. Fix: "a hard rim creases where it meets another hard edge at both ends; a rim end with no other hard edge stays joined".

**Outcome:** fixed

Fix: B-36.

### `plant.txt` records that T-319's first solidify grew the outside, and it did not

`tests/Carve.FinishAcceptance.Tests/FinishAcceptanceTests.cs:172`. Rubric 1 and 7. `met` is true for any first offset other than the text `1`. It ignores a winding fixed beforehand, and `1.0` would also count as met. In T-319's transcript the agent reversed the faces with `define_mesh` (call 3) and then solidified at -1 (call 4), with bounds still 0.60 x 0.35 x 0.40. `plant.txt` nevertheless says `met (the first solidify grew the outside) True`, and T-319's As built repeats "met". The milestone note, "recovered before the first solidify", is right. Confirmed from the round folder. Fix: decide it from the bounds in the first solidify's result, and correct T-319's line.

**Outcome:** fixed

Fix: B-36. `met` is read from the first solidify's bounds; T-319's record is corrected.

### No negative breaks the size, closed and `check` test, the only one that catches the plant

`scripts/run-finish-negatives.ps1:33-39`. Rubric 2. I ran the script on a scratch copy: 7 of 7 rows came out as expected. But no row expects `The_planter_is_closed_within_its_outside_size_and_its_check_is_silent` to fail, so the check that is meant to stop an unrecovered plant has never been shown failing. T-318's As built admits the missing negative. Fix: add a variant that keeps the default offset on the inward start (outside 0.66 x 0.38 x 0.46), with the reference's edge queries made independent of the size.

**Outcome:** fixed

Fix: B-36. Negative `unrecovered`.

## Findings: the scenarios, T-316, T-317, T-374 (claude-opus-5-5)

### scenario-finish counts the background in its contrast check, so three crate frames at a spread of 15 pass the floor of 25

`scenarios/Carve.Scenario.Finish/FinishJudge.cs:133` (and `:173`) adds background pixels to the luma minimum. The background is luma 52, so any frame with a face brighter than 77 passes, however flat the model is. The sibling rule (`RoomLook.Contrast`, `CutsLook.Contrast`) counts face pixels only. The doc comment at `:113` does not say the background is in; T-317's `### As built` does ("background included"), but not as a departure. Rubric 1 and 2, and *Ask, don't land*.

Confirmed on the frames of `cairn test artifacts scenario-finish`. The log prints `luma 52..` for all 12 shaded frames. Measured over face pixels only (background and a 2 px rim left out):

| Frames | Face-only spread |
|---|---|
| `crate-before-front-right`, `-back-left`, `-corner` | **15** (199 to 214) |
| `crate-after-front-right`, `-back-left`, `-corner` | 38, 38, 35 |
| rover, all six | 132 to 160 |

In `crate-before-front-right` the crate's two upright sides are the same shade and the edge between them cannot be seen. T-317 says the before-corner frame was moved to the silhouette because it read 15; the move brought background into the frame, and the faces still read 15. No break shows this check failing.

Fix: count only pixels with `id >= 0`. The three crate-before frames will then fail, so they need a colour or another direction (as T-374 did), or a ruling from the person.

**Outcome:** fixed

Fix: B-37. Face pixels only; the crate has its own directions and reads 27 or more.

### scenario-finish loosens the colour tolerance for every face, flat frames included; the retrospective reports only part of it

`scenarios/Carve.Scenario.Finish/FinishStages.cs:69` passes a base tolerance of 3, and `FinishJudge.cs:152` adds 2 for `#3C3C3C` and 1 for `#4B5320`. The ruling of 2026-11-18 (T-94, quoted at `scenarios/Carve.Scenario.Parts/PartsWorld.cs:67`) is 4 for `#3C3C3C` only and 2 everywhere else.

| Face | Ruled | Here |
|---|---|---|
| `#3C3C3C` | 4 | 5 |
| `#4B5320` | 2 | 4 |
| every other colour, and the uncoloured crate | 2 | 3 |

- The third row is missing from the milestone's retrospective ("5 and 4 levels against the planned 4 and 2"), so the person has not been told of it there. T-317's `### As built` mentions "base 3" in passing.
- The reason given is smooth shading, but the numbers also apply to the flat `before` frames. The log's worst differences there are 1 (crate) and 4, 3, 1 (rover), and scenario-parts holds the same flat rover to 4 and 2. The log does not split the worst by colour, so I did not confirm that the flat frames pass at 4 and 2, only that it is likely.

*Ask, don't land*. Fix: use 4 and 2 on the flat frames, and put all three smooth numbers to the person with the measured worst per colour (the after frames read 3 on the crate and 5, 5, 3 on the rover).

**Outcome:** fixed

Fix: B-37 holds the flat frames to 4 and 2. The smooth frames are held to them too, with 4 for `#4B5320`, ruled by the person on 2026-12-21. A third, 3 levels for `#5E8A3A` on `solidify-smooth`, was ruled the same day from "4 of 15594 pixels"; the figure is 4 of the 1096 pixels of that colour (RV-179, B-46).

### `solidify-offsets` is a shaded frame with no contrast check, and its spread is 0

`scenarios/Carve.Scenario.Cuts/SolidifyStage.cs:147` captures the frame and never calls `CutsLook.Contrast`. T-374's Scope asks for a failing check "on every shaded frame of the three stages and `BevelStage`", and T-316's for 25 "or say why it cannot". Rubric 1 and 2.

Confirmed on the suite's frame: every face pixel I measured has luma 211, a spread of 0, and the log has no `CONTRAST solidify-offsets` line. A spread of 0 is expected (uncoloured end faces with one normal, seen end-on), but nothing records that. The retrospective's "every frame is now at 93 or more" is therefore wrong; `bevel-before` also reads 55.

Fix: colour the three copies differently and check the frame, or record the exemption with the person's agreement. Correct the retrospective's sentence.

**Outcome:** fixed

Fix: B-37. Three colours, checked, spread 86; the retrospective is corrected.

### scenario-finish's normals and wireframe checks let 5 to 10 % of their probes be wrong, and this is not reported

`scenarios/Carve.Scenario.Finish/FinishJudge.cs:205` passes the normals look with up to 10 % of probes wrong, each allowed 6 levels (`:197`). `:249` passes the wireframe with 5 % of edges not drawn, and `:250` with 10 % of face middles not the fill colour. `CutsLook.Wire` fails on any one miss, with fills held to `Exact` (2) against 12 here (`:244`); the Crate's normals look is held to 2.

The slack is in use. The log of the passing run reads:

- `rover-after-wire`: 52 of 53 edges, **55 of 60** fills
- `crate-after-wire`: 36 of 38 fills
- `rover-before-wire`: 91 of 92 edges, 58 of 60 fills
- `rover-after-normals`: 51 of 52 probes

The misses are discarded without being named, and the lost fills are not listed even on failure. T-317's `### As built` lists its measured departures and does not mention these. *Ask, don't land*. I did not find the cause of each miss; the fill test uses a four-neighbour ray test and does not keep away from drawn lines, so probes near a line are likely.

Fix: skip probes within a few pixels of a projected edge, as `CutsLook.Looked` does with `exclusion`, then fail on any miss. If some must stay, put the number to the person.

**Outcome:** fixed

Fix: B-37. Probes keep clear of drawn lines and any miss fails.

### The crate's viewer check would pass a flat white silhouette

`tests/Carve.FinishLoad.Tests/FinishLoadTests.cs:184-203`, `The_crate_frames_are_a_crate_with_light_and_shade`, takes its luma percentiles over the whole image. The viewer's background is black, so 2,000 bright pixels and the 2 % to 98 % gap are met by an unshaded blob. On the suite's frames the whole-image gap is 227 in both views; over the crate's own pixels it is 31 and 30.

T-317's Scope asks for the viewer frames "by hue and order (as `PartsLoad` does)". The order half is missing: `sum`, the x total for the crate's centre (`:190`, `:196`), is added up and never read. The `### As built` admits the order was not checked. Rubric 2.

Fix: take the percentiles over the crate's pixels (they pass 25 today), and either check the handles' side or remove `sum`.

**Outcome:** fixed

Fix: B-37. The crate's own pixels, and the order of its sides. The spread floor of those two frames is 12 since B-38, ruled by the person on 2026-12-21.

### Solidify's copied colours are predicted from the product's own answer

`scenarios/Carve.Scenario.Cuts/SolidifyStage.cs:54-59,72` reads each face's colour from `get_mesh` after `solidify` and predicts the pixels from that. If `solidify` left the second shell uncoloured or swapped its colours, `get_mesh` and `render` would agree and the stage would pass. The ruling "the second shell copies face values, the rims take their face's values" is not checked here, though T-316's Goal is that each layer ruling shows. T-374 brought this in when it made the strip two-coloured, and its As built says so. Rubric 2.

Found by reading; I did not run a broken product. `tests/Carve.Core.Tests/SolidifyTests.cs:200-204` does check the copied colours in Core, so the gap is in the scenario only.

Fix: predict the colours in the stage (faces 0 to 7 `Quad[k % 2]`, copy `8 + k` the same, each rim its neighbour's) and compare `get_mesh` with that first.

**Outcome:** fixed

Fix: B-37.

### The soft-rim breaks never reach the smooth frames, and two crease checks pass when nothing was measured

- `rounds-soft` (`scenarios/Carve.Scenario.Cuts/RoundsStage.cs:147`) and `solidify-soft-lip` (`SolidifyStage.cs:115`) only change the expected list of hard edges in the `set_shading` answer. Each fails exactly 1 check, as T-316 records. Neither shows that `rounds-smooth` or `solidify-smooth` can fail.
- Those two frames have no colour prediction (`flat: false` returns null for every face), so the light steps are their only shading check. scenario-finish does predict smooth frames, so it can be done.
- `Worst` returns -1 when no edge could be sampled (`RoundsStage.cs:152`, `SolidifyStage.cs:118`). The hard rim and the lip are guarded by `>= 0`; the soft rims, the edges between segments and the shell quads are not, and -1 passes `< 0.1`.

Rubric 2. The checks did measure in the suite's run (0.030, 0.032 and 0.018), so this is a gap, not a false pass today. The person's ruling on the crease rule itself is not in question.

Fix: require every step to be `>= 0`, and add a break that draws the frame with the edges soft (`mark_edges hard: false` before the capture) and must fail the crease check.

**Outcome:** fixed

Fix: B-37. Every step must be measured, and two breaks draw the changed frame.

### The width of the mouth bevel and the arc of the 2-segment corner are not checked against the geometry

`scenarios/Carve.Scenario.Cuts/AnyVertexStage.cs:91-116`. The pixels are predicted from `get_mesh`, so a bevel of the wrong size moves the prediction with it. For segments 1 and 2, `Slid` fixes the rims at 0.98, but nothing holds the 2-segment middle points to the circle, as `RoundsStage` does with `RoundsPlan.Off`. For the mouth, only the face count (58), closedness and V - E + F are checked: a mouth bevelled at 0.02 instead of 0.01 would pass. Rubric 2.

Found by reading. I did confirm that the new faces are sampled: I worked the ray test again on the run's `get_mesh`, and 10 probes land on the mouth's strips and 4 to 34 on each new face in sight at the corner.

Fix: check that the mouth's rim points lie 0.01 from the old edge, and hold the 2-segment strips to `RoundsPlan.Off` with k = 2.

**Outcome:** fixed

Fix: B-37.

### A misspelt `CARVE_CUTS_ONLY` runs no stage and passes

`scenarios/Carve.Scenario.Cuts/CutsScenario.cs:27-29` filters the stages by class name and does not check that a name matched. `CARVE_CUTS_ONLY=RoundStage` runs nothing, records no failure and succeeds. `PatinaStages.For` throws on an unknown selection. The variable exists for break runs, where a run of nothing would read as "not caught", and a value left in the environment shortens a suite run with no message. Found by reading, not run. Rubric 1.

Fix: fail when a name matches no stage, and print which stages ran.

**Outcome:** fixed

Fix: B-37.

## Summary

25 findings: 8 on the Core geometry, 8 on the tools, docs, samples and round, 9 on the scenarios.
