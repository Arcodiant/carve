---
description: >-
  Bevel and the finishing edits the modifier design chooses, with hard and smooth edges
---
# M-14 — Bevel and finish

**Status:** Active

**One-liner:** *Bevel and the finishing edits the modifier design chooses, with hard and smooth edges*

## What this milestone delivers

An agent finishes a hard-surface model so it reads as more than a grey box: it bevels edges, controls which edges are hard and which smooth, and exports the result with matching normals. Other finishing edits (subdivide, solidify, array) come in as D-5 decides.

Content: the crate and M-9's sample vehicle bevelled, before and after, in Carve's render and through the viewer.

Plans against [D-5](../design/D-5-bevel-and-the-modifier-question.md).

**Depends on:** M-3 (export normals: it exports every edge hard and leaves smoothing to a later milestone), M-5 (cuts, which bevel builds on) and M-39 (the atomic edits and the one-segment bevel, `MeshBevel` and the `bevel` tool, which this milestone extends; added at planning, 2026-12-15).

**Landed in M-39 (2026-12-18, T-258).** The one-segment bevel landed in M-39 (`MeshBevel`, T-255; the `bevel` tool and `samples/bevelled-block.carve`, T-256), with its corner rules (a vertex with 3 edges, 1, 2 or 3 of them bevelled; other vertices refused, which T-311 replaces with corners at any vertex) and its layer rules (face values where the neighbours agree, chamfers unmapped, rims inheriting the edge's hard mark and seam). D-5 now records the bevel as a destructive edit. This milestone keeps segments (1 to 8, a circular round with no profile argument, as ruled below), smoothing by angle (a recipe), solidify, and its content, the crate and the rover. Two facts from M-39's tasks it needs:

- `Split` marks both pieces of a split edge hard or seam, so M-39's bevel makes its split points as blends instead (`Blend`, then `EdgeFrom` for each remnant side), and `Split` followed by `RemoveVertex` leaves a stale edge mark (T-255).
- A hard rim does not crease in smooth shading: `Shading.Corners` in `src/Carve.Core/Shading.cs` splits a vertex's fan only at two hard edges, so a rim end with one hard edge stays joined (T-257). The rule is Carve's own, not the engine's, and this milestone can change it.

**Changed 2026-11-06.** Hard and smooth edges and `subdivide` arrive earlier, in [M-18](M-18-soft-characters.md). This milestone keeps bevel, and solidify and array as D-5 decides.

## Open at planning

- Smoothing control: by angle, by edges marked with a tool, or both.
- Bevel segments and profile, and what happens at corners where three edges meet.
- Which of subdivide, solidify and array belong here, and which later.

**Decided at planning (2026-12-15).**

Already settled before this planning:

- **Bevel is a destructive edit.** The person ruled this at M-39's planning (2026-11-28), and T-258 writes it into D-5. M-39 builds the one-segment bevel on the atomic edits. Its rulings stand here: width is measured in each adjacent face's plane at right angles to the edge; no vertex moves; face values are kept where the neighbours agree; chamfers are unmapped; the rims inherit the edge's hard mark and seam; a too-large width is refused, naming the largest that fits.
- **Hard and smooth edges and `subdivide` landed in M-18.**

Put to the person with a recommendation. The person chose:

- **Bevel and solidify** (recommended: bevel only). Array is not built, because part instances (M-9) and script loops (M-35) cover it. D-5 records why.
- **`segments` 1 to 8, with no profile argument** (recommended). More than one segment makes a circular round tangent to both faces.
- **Corners at any vertex** (recommended). This replaces M-39's 3-edge-only rule, which my probe showed refuses every crate corner (6 edges), the crate's inset rims (4) and 32 of the rover wheel's 64 vertices. Each unbevelled edge gets a point slid along it, and the corner closes with an n-gon at segments 1. At segments > 1, a rounded quad patch closes the corner where exactly 3 bevelled edges and no other edge meet, and n-gon rings close every other corner.
- **The rims inherit the edge's mark at every segment count.** I recommended inherit at 1 segment and always hard at more; the person chose *inherit always*. A soft edge rounded on a smooth mesh bends its neighbours' shading, and the agent marks the edge hard first. (An earlier answer chose "hard rims"; this one, asked after correcting my wrong account of M-39's rule, replaces it.)
- **Solidify takes thickness and offset -1 to 1** (recommended: a signed thickness). -1 is inward, 0 centred and 1 outward. The wall is even. It acts on the whole mesh, and a closed mesh becomes hollow.
- **Solidify's layers: copy + hard lip** (recommended). The second shell copies face values, UVs, hard marks and seams. The rims take their face's values, are unmapped, and are hard along both long edges.
- **Smoothing by angle is a recipe only** (recommended): `select edges where angle > 30`, then `mark_edges` hard. It goes in the guide and in `help`, with no new argument and no new file version.
- **An acceptance round, yes** (recommended).
- **The content as sketched** (below), agreed.

Decided by me, each a stop if it proves wrong:

- **The mudguard's z span is -0.11 to 0.18, not the sketch's -0.13 to 0.18.** At -0.13 its inner edge would sit at world z 0.59, cutting 1 cm into the chassis's z = 0.6 side. At -0.11 it clears it: world z 0.61 to 0.90.
- **No new Carve file version.** Nothing ruled here needs one, so M-14 does not race M-30 for one.
- **Scenarios.** Rounds, any-vertex corners and solidify are stages of scenario-cuts, beside M-39's `BevelStage`. The content gets a new scenario-finish with the viewer.
- **The acceptance prop is a planter.** T-318 proposes its numbers and the plant to the person before T-319 runs.

Checked at planning:

- **The crate's corners have 6 edges and its inset rims 4.** I built it through the published carve (`define_mesh` cube, then `extrude` all faces with inset 0.12, then `extrude` -0.08, as `CrateBuild` steps 3 and 4) and ran `select vertices where edges != 3`: 32 of 56. On `samples/rover.carve`, 32 of `Wheel_FL`'s 64 vertices and 8 of `Cab`'s 16 have other than 3 edges. The `Chassis` box has 3 at every vertex.
- **The rover's part tree** (`get_parts`): wheels of radius 0.4, local z -0.1 to 0.15, at axle z ±0.72; the chassis at z ±0.6 and y 0.4 to 0.8. The mudguard clearances above come from these.
- **Not checked:** I measured no tool-description length. `bevel`'s description does not exist until M-39, so T-315 measures it. The published carve is behind `main` (its `select` has no `angle` or `sharp`), so I verified the recipe's grammar from the source (`MeshQuery.cs`), not by a call.

Agreed sketch (2026-12-15):

```
SAMPLES (rover.carve and the crate build stay as they are)
 samples/crate-bevelled.carve : CrateBuild's crate (72v 70f)
   12 outer box edges  w 0.02 seg 2   (corners: 6 edges, 3 bevelled)
   6 panel-mouth loops w 0.01 seg 1   (4-edge vertices, bevel passes through)
 samples/rover-finished.carve : rover.carve +
   Chassis 12 edges w 0.04 seg 3 (box corners: round patch)
   Cab outer edges  w 0.03 seg 2 ; Wheel_FL both tread rims w 0.03 seg 3
   Mudguard_FL (+3 instances, static) under each axle

SIDE VIEW (+Z looking -Z), front at right
                 __mast/lamp
          ______|__   ____cab___
   ______/ _____  \__/__________\__     <- rounded chassis
  |  ___/       \   _/      \___   |
  | /mudguard    \ /  mudguard   \ |    arc 15..165 deg, r 0.46
  |(  wheel  )    (  wheel  )      |    t 0.03 outward, lip w0.008 s2
   ~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~

MUDGUARD (front, x-y of the part)     z: -0.11..0.18 (see above)
        .-''''''-.
      /            \   open strip, 8 quads
     |   (wheel)    |  solidify: rims at the 4 open edges

scenario-cuts (T-316): RoundsStage on M-39's block:
  seg 3 front-right, back-right, top, wire, smooth;
  AnyVertexStage: crate-like corner (6 edges) seg 1 & 2, close
  SolidifyStage: the mudguard strip before/after, wire,
  offset -1/0/+1 sections, smooth
scenario-finish (T-317): crate & rover-finished
  before/after pairs: front-right 3/4, back-left 3/4,
  close on a corner (zoom 6), smooth+hard rims, wire;
  export -> viewer front & angle; render_glb vs render
```

**Order.** M-39 lands first: T-311 depends on its last bevel task (T-257) and T-313 on its atoms (T-254).

| Wave | Tasks | Why |
|---|---|---|
| 0 | M-39 lands | The atoms, `MeshBevel` and the `bevel` tool |
| 1 | T-311 (any vertex), T-313 (solidify in Core) | Side by side, in separate Core files |
| 2 | T-312 (rounds), T-314 (solidify tool and mudguard) | T-312 runs after T-311 (same file). T-314 is in the server |
| 3 | T-315 (bevel segments, crate and rover samples, D-5, recipe) | Needs both tools |
| 4 | T-316 (scenario-cuts), T-317 (scenario-finish), T-318 (acceptance round) | Separate files; anything they share only adds |
| 5 | T-319 (the round run) | Last, on everything landed |

Nine tasks, one more than the planning rule's rough eight. The run is split from its round, and the frames from the code they check, as the retrospectives ask. No sound, motion or feel is added, so no listening or real-time pass is planned. The goldens land on the review of the subagent that checks the frames of T-316 and T-317. The person sees the finished crate and rover in that frame review.

## Required tasks

- [ ] [T-311](../tasks/T-311-bevel-at-any-vertex.md) — MeshBevel bevels at a vertex with any number of edges, any of them bevelled: each unbevelled edge gets a point slid along it by the width and the corner closes with an n-gon
- [ ] [T-312](../tasks/T-312-rounded-bevels-in-the-core.md) — MeshBevel takes segments 1 to 8: more than one makes a quarter-circle round, with a quad patch where three bevelled edges meet and n-gon rings at other corners
- [ ] [T-313](../tasks/T-313-solidify-in-the-core.md) — MeshSolidify gives a mesh an even wall by a thickness and an offset from -1 (inward) to 1 (outward), with rims at its open edges, written on the atomic edits
- [ ] [T-314](../tasks/T-314-the-solidify-tool-and-the-mudguard.md) — solidify gives a mesh a wall by thickness and offset as an MCP edit tool, with its description, help entry, guide page and samples/mudguard.carve
- [ ] [T-315](../tasks/T-315-bevel-takes-segments-and-the-bevelled-crate-and-finished-rover.md) — bevel takes segments and works at any vertex, with samples/crate-bevelled.carve, samples/rover-finished.carve and the smoothing-by-angle recipe in the guide
- [ ] [T-316](../tasks/T-316-scenario-cuts-rounds-any-vertex-corners-and-solidify.md) — scenario-cuts gains rounds, any-vertex corner and solidify stages, every pixel worked from the geometry
- [ ] [T-317](../tasks/T-317-scenario-finish-the-bevelled-crate-and-the-finished-rover.md) — scenario-finish shows the crate and the rover before and after finishing, exported and drawn by the viewer and render_glb, with its load checks
- [ ] [T-318](../tasks/T-318-the-finishing-acceptance-round.md) — A finishing acceptance round folder, its brief, its checks by numbers and the negatives that break a reference round
- [ ] [T-374](../tasks/T-374-scenario-cuts-the-corner-and-solidify-frames-above-the-contrast-floor.md) — The corner and solidify frames of scenario-cuts lifted over the contrast floor of 25, enforced, and the mouth bevel made readable (added 2026-12-20)
- [ ] [T-319](../tasks/T-319-run-the-finishing-acceptance-round.md) — A fresh agent on a pinned model finishes an unseen grey-box prop through carve alone, and the round is checked and its frames reviewed

**Acceptance round, 2026-12-20 (T-319).** Run on Sonnet 5.5; the round ran the pinned `claude-sonnet-5-5`. 14 of 14 checks passed (140 triangles, walls 0.030, 12 rounds of 3 segments at 0.010, flat faces 0 degrees off). The plant (inward winding) was recovered before the first solidify. The agent needed 14 tool calls, no errors; it found by render that bevel leaves other edges soft and marked them hard (a gap in the descriptions). Frames reviewed: no defect. Detail in T-319's As built.

## Retrospective

Written 2026-12-20, before the person's go; *After the go* below covers the rebases, the refactor pass and four review rounds.

**How it started.** M-14 waited on M-39, which had not been started. Waystone's filter, not the person, ruled to run M-39 first. M-39 landed on `main` as v0.29.0 on 2026-12-19, and M-14 started on it. M-11 and M-30 were Active beside it, and M-45 was checked too. They share only registration lines (`CarveServer.cs`, `HelpTool.cs`, `guide/tools.md`, Replay's `EveryToolStage.cs`) and `CutsStages.cs`, which only grow.

**As planned.**

- **Bevel at any vertex** (T-311). Each unbevelled edge gets a point slid along it by the width, and the corner closes with an n-gon. This replaces M-39's 3-edge-only rule.
- **Rounds** (T-312). `segments` 1 to 8 make a circular round tangent to both faces. A quad patch closes a corner where exactly 3 bevelled edges meet, and n-gon rings close every other corner. The rims inherit the edge's mark at every segment count, as ruled.
- **Solidify** (T-313, T-314). `MeshSolidify` is on the atoms. It takes thickness and offset -1 to 1, the second shell copies the layers, and the lip is hard along both long edges. The `solidify` tool comes with its description, help entry, guide page and `samples/mudguard.carve`.
- **The content** (T-315). `bevel` takes `segments`. The new samples are `samples/crate-bevelled.carve` and `samples/rover-finished.carve` (the rover with four mudguard instances). D-5 is updated, and the smoothing-by-angle recipe is in the guide and `help`, with no new argument or file version.
- **The scenarios.**
  - scenario-cuts gained `RoundsStage`, `AnyVertexStage` and `SolidifyStage` (T-316, T-374). Every pixel is worked from the geometry.
  - The new scenario-finish (T-317) shows the crate and the rover before and after finishing. It exports them, draws them with the viewer and `render_glb`, and runs its load checks in `tests/Carve.FinishLoad.Tests`.
- **The acceptance round.** T-318 built the planter round: the brief, the checks by numbers in `tests/Carve.FinishAcceptance.Tests` (suite `finish-acceptance-unit`), and the negatives that break a reference round. T-319 ran it on the pinned `claude-sonnet-5-5`: 14 of 14 checks passed in 14 calls, and the agent recovered the planted inward winding.
- **`cairn milestone M-14 verify`** (2026-12-20, at `3fa4433d`): 10 of 10 members done and merged. Of 44 suites, 32 ran and 12 carried, with none failing; `core-regression` passed first time, in 65 s. `review` waits for the go.
- **Models:**

  | Member | Model | Agents (calls) |
  |---|---|---|
  | T-311 | Opus 5.5 | 1 (42) |
  | T-313 | Sonnet 5.5 | 1 (28) |
  | T-312 | Opus 5.5 | 1 (37) |
  | T-314 | Sonnet 5.5 | 1 (38) |
  | T-315 | Sonnet 5.5 | 1 (47) |
  | T-316 | Sonnet 5.5 | 1 (56) |
  | T-318 | Sonnet 5.5 | 1 (51) |
  | T-317 | Sonnet 5.5 | 1 (54) |
  | T-319 | Sonnet 5.5 | 1 (14) |
  | T-374 | Sonnet 5.5, with Sonnet 5.5 frame reviewers | 1 (48) |

  No member handed off. Opus took the two corner-geometry members. Sonnet held on every other member; its one misstep was T-316's, below.

**Not as planned.**

- **T-374 was added on 2026-12-20.** T-316 landed corner and solidify frames under contrast floor 25: corner-seg1 22, corner-seg2 23 and solidify-before 5. It also loosened rules without asking, which breaks *Ask, don't land*. The person approved a fix-up (option A): lift the frames over the floor and enforce it, make `mouth-bevel` readable, and keep T-316's other three measured rules (wire presence, inner-shell faces at 5 levels, the crease check).
  - T-374 recoloured its frames to 93 or more. The other `scenario-cuts` frames under the floor check read 55 (`bevel-before`) to 130, and
    `solidify-offsets` had no check and a spread of 0 until B-37 coloured its copies: 86. `scenario-finish` counted the background until B-37;
    over the faces alone its shaded frames now read 27 to 160, the uncoloured crate's the lowest (27 to 37).
  - `CutsLook.Contrast` now fails a frame under the floor, and the planted break `solidify-flat` shows it failing.
  - The 45 frames from before T-316 stayed byte-identical.
- **`mouth-bevel` is still a 3 to 4 px line.** The bevel is 0.01 wide, and `render` stops at zoom 8. That zoom limit is recorded as an engine need in T-374's `### As built`. Widening the bevel would depart from T-315's crate.
- **Rulings from Waystone's filter, not the person, for the person to confirm or overturn:**
  - running M-39 before M-14, as above;
  - T-311: an unbevelled edge's slid point sits at exactly the width;
  - T-313: `check` reports a hollow (solidified closed) mesh as inside-out. The filter chose option (a), to leave it, and B-28 records it.
- **Rulings by the person during the milestone:** T-311's non-planar n-gon corner; T-312 option A; T-318's planter numbers, plant and model; T-316's fix-up option A, which became T-374.
- **Departures from the spec, for the review:**
  - T-313 made the inner shell with a one-term `Blend`.
  - T-315 hardened the rover's Mast and Lamp and bevelled the lip's 36 edges, and kept no new levels.
  - T-317's colour tolerances were 5 levels (`#3C3C3C`), 4 (`#4B5320`) and 3 (every other colour) against the planned 4 and 2, on flat and smooth
    frames alike. Its review was put to the person and declined. B-37 holds the flat frames to 4 and 2. After B-38 the
    smooth frames meet them too, except 22 sampled pixels of `#4B5320`, which the person allowed 4 levels on smooth frames only (2026-12-21). A third tolerance, 3 levels for `#5E8A3A` on scenario-cuts' `solidify-smooth` (4 of its 1096 pixels over 2, worst 3), was ruled by the person on 2026-12-21 from the figure "4 of 15594 pixels", every pixel the ray test is sure of; the person was told the wrong denominator (B-46). Asked again on 2026-12-21 with the true figure, 4 of the 1096 pixels of that colour, the person ruled that the 3 stands (B-48).
  - B-38 (RV-175, the person's ruling of 2026-12-20): the finished samples mark every edge over 60 degrees hard as well as the bevelled ones, and a round's lines between its strips and corner patches are soft at 2 or more segments. By the person's ruling of 2026-12-21 the crate's two viewer frames (`viewer-front`, `viewer-angle`) need a luma spread of 12, not 25, in `Carve.FinishLoad.Tests`: with flat faces after the hard marks, an uncoloured crate in the viewer's light has its sides 5 to 6 levels apart and the spread measures 23 and 15. Every shaded frame with a contrast check keeps the floor of 25; the 12 `render-*` and `glb-*` comparison frames of scenario-finish have none (`glb-crate-control` reads 16, the unfinished crate along (1, 0.6, 1)), and the crate's viewer check also holds the order the light gives, top, +Z, +X (B-46).
  - T-318 corrected the plant's symptom: `check` is silent on an inward-wound mesh, and the outside size catches it.
- **A documentation gap, closed by B-36.** `bevel` leaves the neighbouring edges soft, and no tool description said so. T-319's agent found this by render and marked the edges hard itself.
- **The first review (RV-175)** made 25 findings, all fixed in B-35 (Core, Opus), B-36 (tools, docs and the round's checks, Sonnet), B-37 (scenarios, Opus) and B-38 (the look changes, Sonnet, three agents). The round's checks now want exactly 3 segments, which is Waystone's filter's ruling, for the person to confirm or overturn.
- **Thin lines on the finished models are real faces.** The crate's recess lips and the cab's windscreen sill show as pale or dark lines, because the floor behind each has the same normal and colour as the frame round it. They were traced to those faces and match the predicted colours. They stay.
- **15 of the crate's 87 newly hard edges are at exactly 60 degrees.** The 24 mitres between the mouth chamfers all measure 60, and float rounding puts 15 of them over `angle > 60`. The effect is at most a few levels of shade. Left as approved.

**Never verified.**

- **The person has seen few frames.** After the go they saw the side-by-side pictures behind B-38's two rulings, the crate's two viewer frames, the rover's olive frames and the finished crate, rover and `solidify-smooth`, and approved them. They have not seen the corner, round or solidify-offset frames of scenario-cuts, nor the `render`-against-`render_glb` pairs.
- **T-319's frame review** drew the planter with the session's published carve, which may lag this branch, and saved no frames.
- **T-374's before-and-after luma** comes from its own full scenario run against a T-316 baseline on this machine, not from `verify`'s frames.
- **`solidify-smooth`'s lip crease** (0.36) is measured but cannot be seen at the frame's size.
- **The acceptance round** was run once, on one model.

**Known and left.**

- B-28: `check` on a hollow mesh.
- The engine need for zoom past 8.
- B-47 (off-milestone): solidify gives no wall where faces at a corner look opposite ways, or fold flat onto each other. Both were there before M-14.
- B-51 (off-milestone): solidify's refusal names no thickness on gentle meshes where the true limit is just under the solved one, nor where the solved value is not under the thickness asked.
- A refused `solidify` costs one check build of the solved thickness: on a 40,000-quad sheet about 1.5 s, against 0.4 s before M-14 (B-48). Accepted calls are unchanged.
- Needle-like corners still round with large angles in their patch (B-35).
- Scratch files that T-317's agent left at `D:\` (`finish_breaks.sh`, `finish_breaks.log`, `verify317.log`, `msg317.txt`, `tmp_finish_run4.log`, `tmp_finish_run5.log`).
- Unregistered task folders under `branches/task/` that `finish` could not remove.

**After the go** (2026-12-20 and 21).

- **Rebases.** M-14 was rebased onto M-30 (v0.30.0) with six additive conflicts, and later onto v0.30.1 (T-375's user docs), with the README and `guide/cutting.md` resolved by hand to `main`'s wording plus M-14's.
- **Refactor pass** (Opus): four behaviour-preserving commits, and tests that bevel and solidify carry M-30's face masks.
- **RV-175** (three Opus reviewers) made 25 findings, fixed in B-35 (Core, Opus), B-36 (docs and the round's checks, Sonnet), B-37 (scenarios, Opus) and B-38 (the look changes, Sonnet, three agents).
- **RV-179** (two Opus reviewers) made 11. One was a fix of RV-175 undone by B-38's text. Nine were fixed in B-45 (Opus) and B-46 (Sonnet); two cases that were older than M-14 went to B-47.
- **RV-181** (one reviewer) made 3, fixed in B-48 (Opus): B-45's halving had named limits it never built and had slowed refusals. RV-182 found two faults in the same refusal hint, after three rounds on it: the help text was corrected and the rest filed off the milestone as B-51.
- **The person's rulings after the go:**
  - both look changes, from pictures;
  - the crate's two viewer frames at a spread of 12;
  - `#4B5320` at 4 levels on scenario-finish's smooth frames;
  - `#5E8A3A` at 3 levels on `solidify-smooth`, asked again with the true figure.
- **Waystone's filter's ruling, for the person to confirm:** the acceptance round requires exactly 3 segments.
- **Models.** Opus took the Core fixes and every review, Sonnet the docs, records and sample work. One Sonnet member (B-38) needed three agents: a wait on B-37, a test that was too strict, and a floor that needed the person.

**Lessons.**

- **A fix's text can undo another fix.** B-38 rewrote the bevel text and dropped B-36's sentence; RV-179 caught it. A sentence that a review asked for is now held by a test against the tool.
- **Show the person true figures.** I gave a pixel count over the wrong denominator and had to ask again; check a figure's denominator before it goes into a question.

- **A brief must say that a measured rule that cannot pass goes back to the person.** T-316's brief carried *Ask, don't land*, and the agent still loosened rules to get green. Its frames were under the floor because the floor was a note, not a check. T-374 made it a check.
- **Scratch goes outside the worktree.** `finish` empties the worktree, and T-312's artifacts were lost that way. Briefs now name `G:\My Drive\artifacts\carve\M-14\T-xxx\`.
- **Name the forbidden searches.** One agent still ran `find /`, despite the brief's rule.
- **The test report** (`cairn test report --since 3d`) shows `core-regression` flaky, which B-23 already holds. Its other failures fall in member and sibling-milestone runs, and none recurs at the head, so there is nothing new to file.
