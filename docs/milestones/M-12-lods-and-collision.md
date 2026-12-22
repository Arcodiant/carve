---
description: >-
  LODs as cuts through the part tree with per-LOD budgets and a silhouette comparison render, a collision mesh, and an LOD chain in the .glb
---
# M-12 — LODs and collision

**Status:** Done

**One-liner:** *LODs as cuts through the part tree with per-LOD budgets and a silhouette comparison render, a collision mesh, and an LOD chain in the .glb*

## What this milestone delivers

An agent gets its LODs from the part tree it built, without decimating anything. An LOD is a cut through the tree: below a depth, or at named parts, a subtree is replaced by its coarser kept level. LOD0 is the fully refined model. Each LOD has a triangle budget, and a comparison render shows an LOD against LOD0 from the same view with the silhouette difference marked, so "does it still read at distance" is measured. The collision mesh comes from the blockout, or from a level the agent marks. The `.glb` carries the LOD chain and the collision mesh in a form Empyrean loads.

Content: M-9's sample vehicle with three LODs and a collision mesh, their comparison renders, and the exported chain shown through the viewer.

Plans against [D-2](../design/D-2-part-tree-and-hierarchical-modelling.md), its LOD and collision decisions.

**Depends on:** M-3 (export) and M-9 (the part tree and its kept levels). M-3's export is single-LOD; the chain is this milestone's (the person, in discussion, 2026-11-04).

## Open at planning

- How LODs and collision are encoded in the `.glb`: `MSFT_lod`, naming conventions (`_LOD1`, `_col`) or something else. This turns on what Empyrean's `IModelLoader` reads, which has not been checked.
- Whether Empyrean switches LODs and imports collision at all, or this raises engine needs.
- How the silhouette difference is measured and drawn.
- What happens at seams, where a coarser proxy meets refined siblings.

**Decided at planning (2026-12-15).** Every ruling is the person's, each on the option recommended to them, unless it
is marked as Waystone's filter. The filter's answers stand until the person confirms or overturns them.

- **Where LODs live.** In the model: `define_lod`, `delete_lod` and `set_collision` change it, are journalled and
  replayed (D-8), and are saved in the next free Carve file version. At planning that would be 15, on M-30's 14,
  which T-265 holds uncommitted. M-13's T-320 chooses its version the same way, at dispatch.
- **Cuts.** LOD0 is the live model, with a budget only. A later LOD is a list of cuts: `{part, level}`,
  `{depth, level}` (top level is depth 0), or either of those with `drop: true`, which leaves that subtree out.
  - A covered part draws its newest kept level ≤ L, and a part with none is not drawn.
  - *Derived by the planner:* where cuts overlap, the coarsest wins. LOD numbers are contiguous, because the engine
    refuses a gap.
- **Budgets** are triangles drawn, instances counted. Going over is a warning in `check`, `get_parts` and `export`,
  never a refusal.
- **Seams.** Nothing automatic. The comparison render's lost and gained pixels show a seam, and the agent mends the
  kept level.
- **Silhouette comparison.** `render {lod: n, compare: true}` draws a triptych: LOD0, LODn, and a difference map.
  - The map is grey where both cover, red where only LOD0 covers (lost) and cyan where only LODn covers (gained).
  - The caption gives the differing pixels as a share of LOD0's silhouette, lost and gained, and the triangles
    against the budget.
  - It is measured only, with no threshold. The size stands in for the distance.
- **The `.glb` chain.**
  - Every node the export keeps gets `<node>_LOD0..n` children, at the identity, which Empyrean 0.129.0 groups as a
    LOD group.
  - A model with moving parts warns, under **engine need 14** (LOD groups that move with their part under a split
    load). Until then a `LodGroup` scene draws the model at rest with its levels switching, and `ModelParts` draws
    the levels overlapped.
  - *Waystone's filter:* a kept node that draws nothing at an LOD ends its group at its last level that draws
    something.
  - *Waystone's filter:* a skinned or morphed model with LODs exports LOD0 only, with a warning, under **engine
    need 15**.
  - 2026-12-20: engine needs 10 to 13 were taken by the time T-330 landed (13 by M-47), so the two needs are 14 and 15.
- **Collision.**
  - The blockout or a marked level (`set_collision`) is exported to a separate `<stem>_collision.glb`, one node per
    part (instances included), in root space at rest.
  - `check` warns of a part a hull cannot take: one that is not convex, has more than 256 points, or has fewer than
    4 points off one plane.
- **Content.** The rover is refined to level 2 as `samples/rover-lods.carve`. `samples/rover.carve` is untouched.
  - *Waystone's filter:* LOD2 drops the Lamp.
- **Acceptance.** There is an acceptance round, split into the round and its checks (T-333), then the run (T-334).
- **Order.** M-12 starts after M-30 has landed on `main`, since both touch `CarveFile.cs`, render and export. It does
  not run alongside M-13 either, whose T-320, T-322 and T-323 touch the same files.
- **Checked at planning, not left to a task:**
  - The pinned Empyrean 0.129.0's Geometry and Graphics docs: sibling `<stem>_LOD0..n` nodes are grouped
    (`ParsedParts.FindLodGroups`, `ModelLoadOptions.LodGroups`, `"LodGroup": "models/x.glb#stem"`), each level in
    root space, switched by screen height (0.5, then halving). There is no `MSFT_lod`, and node `extras` are not
    read. A split load refuses skinned, morphed and mirrored files. `ModelParts` draws `_LODn` nodes as parts.
  - Physics: colliders take a node by exact name (`file.glb#node`), in root space. A proxy inside the visual file is
    drawn too. A hull holds at most 256 points.
  - Scry drew a hand-made file's `Box_LOD0` from 3 m and `Box_LOD1` from 60 m through a `LodGroup` scene. The probe is
    in `artifacts/m12-probe/`.
  - SharpGLTF 1.0.7 has no `MSFT_lod`.

**The agreed sketches.**

```
COMPARISON   render {lod: 1, compare: true, size: 512}
+--------------+--------------+--------------+
|   LOD0       |   LOD1       |  difference  |
|  (shaded)    |  (shaded)    | grey  both   |
|              |              | red   LOD0 only (lost)
|              |              | cyan  LOD1 only (gained)
+--------------+--------------+--------------+
1536x512, view front, lod 1 against lod 0,
silhouette 312 of 18,420 px differ (1.69%): 280 lost, 32 gained; 608 triangles (budget 700)

THE ROVER'S LODS   (samples/rover-lods.carve; triangle counts are estimates, worked exactly by T-331)
LEVEL 2 (new, live): Wheel_FL 24-sided, hub boss + lug ring; Cab side windows on +Z and -Z
LOD  cuts                               Chas Cab Mast Lamp Whl   tris~  budget
0    live                               L0   L2  L0   L1   L2    1,250  1,500
1    Axle_F, Axle_R → L1                L0   L2  L0   L1   L1      610    700
2    depth 0 → L0, Lamp dropped         L0   L0  L0   —    L0      148    200

GLB          rover-lods.glb
rover-lods ├ rover-lods_LOD0..2   (Chassis + Cab)
           ├ Mast ├ Mast_LOD0..2  (Mast + Lamp; Mast only at LOD2)
           ├ Wheel_FL ├ Wheel_FL_LOD0..2   ┐ one glTF mesh per level,
           └ Wheel_FR / RL / RR (the same) ┘ shared by the four wheels
COLLISION    rover-lods_collision.glb (level 0)
rover-lods_collision ├ Chassis ├ Cab ├ Mast ├ Lamp ├ Wheel_FL ├ Wheel_FR ├ Wheel_RL ├ Wheel_RR
```

**Order.**

| Wave | Task | Kind | Depends on | Owns |
|---|---|---|---|---|
| 1 | T-327 the Core, the file | design-heavy (format, Core API) | T-265 (M-30) | `Lod.cs`, `Model.cs`, `CarveFile.cs` |
| 2 | T-328 the tools, `get_parts`, `check` | — | T-327 | `LodTools.cs`, `CheckTool.cs`, `guide/parts.md` section |
| 2 | T-329 render `lod` and `compare` | design-heavy (mask draw) | T-327 | `RenderTool.cs`, render files |
| 2 | T-330 the chain and the collision file | design-heavy (a format a game reads) | T-327 | `GlbParts.cs`, `GlbScene.cs`, `ExportTool.cs`, D-1's engine needs |
| 3 | T-331 the rover's LODs and scenario-lods | content, many frames | T-328, T-329 | `scenarios/Carve.Scenario.Lods`, `RoverLodsSpec.cs`, `samples/rover-lods.carve` |
| 3 | T-333 the acceptance round and its checks | — | T-328, T-329, T-330 | `scripts/lods-round/`, `tests/Carve.LodsAcceptance.Tests` |
| 3 | T-392 `render_glb` draws LOD0 (added 2026-12-20, the person) | — | T-330 | `render_glb` and `GlbScene.cs` |
| 4 | T-332 the chain in the viewer and Scry | game-side proof | T-330, T-331 | the viewer's `--lod`, `tests/Carve.LodsLoad.Tests`, `run-lods-scenario.ps1` |
| 5 | T-334 the acceptance run | a real run | T-331, T-332, T-333, T-392 | the rounds |

All three wave-2 tasks add rows to `guide/tools.md` and paragraphs to `guide/parts.md`'s *LODs and collision*. Each
resolves those files by keeping every side.

## Required tasks

- [ ] [T-327](../tasks/T-327-lods-and-the-collision-level-in-the-core-carve-file-version-15.md) — A model holds LODs as cuts through its part tree (a part or a depth to a kept level, or a part dropped), each with a triangle budget, and the level its collision mesh comes from, saved in the next free Carve file version
- [ ] [T-328](../tasks/T-328-define-lod-delete-lod-and-set-collision.md) — Agents define and delete LODs and mark the collision level through the tools, and get_parts and check report each LOD's triangles against its budget and every collision part a hull cannot take
- [ ] [T-329](../tasks/T-329-render-an-lod-and-the-silhouette-comparison.md) — render draws an LOD, and with compare draws LOD0, the LOD and their silhouette difference side by side, with the share of pixels lost and gained in the caption
- [ ] [T-330](../tasks/T-330-the-lod-chain-and-the-collision-file-in-export.md) — export writes each kept node's LODs as sibling <node>_LODn nodes that Empyrean loads as LOD groups, and the collision level as <stem>_collision.glb, one node per part
- [ ] [T-331](../tasks/T-331-the-rover-s-lods-through-the-tools-and-their-scenario.md) — The rover refined to a third level through the tools, given three LODs within budget and its blockout as collision, and seen at every LOD and in comparison renders, saved as samples/rover-lods.carve
- [ ] [T-332](../tasks/T-332-the-rover-s-lod-chain-in-the-viewer-and-the-game.md) — The rover's LOD chain and collision file exported, each level drawn by the viewer through the engine's LOD group load, and Scry scenes that place the groups at three distances
- [ ] [T-333](../tasks/T-333-lods-acceptance-round-and-its-checks.md) — A round folder, brief and checks by numbers for a fresh agent who gives a part tree three LODs within budget and a collision mesh, with the checks shown failing broken copies
- [ ] [T-334](../tasks/T-334-lods-acceptance-run.md) — Fresh agents, given only the tools and help, give a part tree three LODs within budget and a collision mesh and export the chain, and the round is checked and reviewed
- [ ] [T-392](../tasks/T-392-render-glb-draws-lod0-only-of-a-file-with-an-lod-chain.md) — render_glb draws only LOD0 of an exported file that carries an LOD chain, where today it draws every level on top of the others
- [ ] [B-49](../bugs/B-49-the-lods-acceptance-round-s-start-model-has-its-hut-inside-out-at-level-0.md) — the acceptance start model's Hut inside out at level 0: fixed and the rounds run again (the person, 2026-12-21)
- [ ] [B-52](../bugs/bugs\B-52-rv-189-s-code-findings-convexity-far-from-the-origin-and-inward-the-modelparts-overlap-warning-render-glb-s-chain-strip.md) — RV-189's code findings
- [ ] [B-53](../bugs/bugs\B-53-rv-189-s-docs-tracker-and-acceptance-findings.md) — RV-189's docs, tracker and acceptance findings
- [ ] [B-54](../bugs/B-54-rv-191-s-findings-export-s-overlap-warning-reason-and-check-s-description.md) — RV-191's findings: export's overlap warning reason and check's description

## Retrospective

Written 2026-12-21 by the orchestrator (Claude Opus 5.5), before the person's go. The rebase onto `main`, the refactor
pass and the review come after it.

**As planned.**

- **LODs are cuts through the part tree, in the model and the file** (T-327): `{part|depth, level|drop}` cuts, coarsest
  wins, contiguous numbers, a triangle budget per LOD, and a collision level. Carve file version 16, written only when a
  model has them, so every committed sample still writes back byte for byte.
- **The tools** (T-328): `define_lod`, `delete_lod`, `set_collision`, journalled and replayed; `get_parts` and `check`
  report budgets, missing parts and parts a hull cannot take (convexity on `PolygonMesh.PlanarityTolerance`, no new
  number).
- **The comparison render** (T-329): `render {lod}` and `{lod, compare: true}`, a triptych from a flat mask draw, worked
  by hand on two boxes to the pixel; every existing frame compared was byte-identical.
- **The chain in the `.glb`** (T-330): sibling `<node>_LODn` children that Empyrean 0.129.0 groups, read back through the
  engine's loader, and `<stem>_collision.glb`, one node per part. A model with no LOD exports byte for byte as before.
- **Content** (T-331): the rover refined to level 2 through the tools, LODs of 1,248 / 608 / 148 triangles against
  1,500 / 700 / 200, saved as `samples/rover-lods.carve`; scenario-lods with every pixel worked from the geometry,
  0 wrong over 19 frames, and four breaks each failing for its own reason.
- **The game-side proof** (T-332): the viewer draws each level through `LodGroups`; Scry scenes at three distances show
  the engine's own selection switching Carve's levels. The person approved the Scry frames with the rover's.
- **Acceptance** (T-333, T-334, B-49): fresh Sonnet 5.5 sessions, carve only, gave the windmill three LODs within budget
  and a convex collision level and exported the chain; T-333's checks passed in all six rounds, and the person approved
  both sets.
- **`cairn milestone M-12 verify`** (2026-12-21, after B-49): 10 of 10 members done and merged; all 46 suites pass, 26 ran and 20 carried; it fails only on `review`, which comes after the go (and on `clean-tree`, for B-50's file, committed straight after). `uncovered` warns for CLAUDE.md and the two LODs round scripts, which no suite takes as inputs.
- **Models:**

  | Member | Model | Agents |
  |---|---|---|
  | T-327 | Opus 5.5 | 2, as planned (the Core, the file) |
  | T-328 | Sonnet 5.5 | 1 |
  | T-329 | Opus 5.5 | 1, and a Sonnet frame reviewer |
  | T-330 | Opus 5.5 | 3: a stop on the engine-need numbers, then the planned two |
  | T-331 | Sonnet 5.5 | 4, and an Opus diagnosis: a hand-off at the checkpoint, a stop for two rulings, a stop when the outline ruling did not fit, then the fix |
  | T-392 | Sonnet 5.5 | 1 |
  | T-333 | Sonnet 5.5 | 2, as planned |
  | T-332 | Sonnet 5.5 | 2, and Sonnet reviewers with Scry: a hand-off, then one stop on the collision scene |
  | T-334 | Sonnet 5.5 (sessions Sonnet 5.5) | 1 |
  | B-49 | Sonnet 5.5 (sessions Sonnet 5.5) | 1 |

  Sonnet held on every concrete member. Its one rework, T-331's colour miss, came from an explanation it guessed and
  did not test, which the person then ruled on; an Opus diagnosis of 20 calls found the real cause.

**Not as planned.**

- **Numbers taken at planning had moved.** Carve file version 15 was M-30's, so LODs took 16. Engine needs 10 and 11
  were taken before M-12 started; T-330 took 13 and 14, and M-47 then landed its own 13 on `main`, so they are **14**
  (LOD groups that move with their part under a split load) **and 15** (LOD groups from a skinned or morphed file).
- **T-392 was added** (the person, 2026-12-20): `render_glb` drew every level of a chained file overlapped, which the
  acceptance agents would have seen. It draws LOD0.
- **B-49 was added** (the person, 2026-12-21): T-333's start model had the Hut's level 0 inside out (signed volume
  -4.5). In T-334's three rounds every agent saw it in a render and marked level 1 without meeting the convexity plant,
  and the person had approved those rounds before it was found. Rounds 4 to 6 ran on the fixed model: two of three
  met `check`'s warning, all three recovered by marking level 1. A test now holds every start mesh and level outward.
- **The far size is 256, not 128**: `render` takes 256, 512 and 1024 (the person, 2026-12-21).
- **The person's outline ruling for T-331's colour check was not used.** It rested on the agent's guess that the
  wheel's edge bled into 9 pixels; none was on an outline. The cause was the scenario's prediction: the renderer lights
  each pixel from the camera's position, even in an orthographic draw, and the prediction used one view direction per
  frame. Lods' own judge now works the specular from each pixel to the eye, tolerance still 2; the shared ColourRule is
  untouched and the finding is noted on B-8 as a possible cause.
- **Each LOD group switches at its own distance.** The engine measures a group by its own bounds, so the rover's wheels
  reach LOD2 at about 4 m while its body is at LOD0; the Scry scenes were worked per group, and `far` moved to 9.2 m so
  every group shows LOD2.
- **Scry will not draw a file with no material** (`ModelParts`), so the collision scene draws a copy with one plain
  material, held equal to the exported file by a check. No engine need: a game does not draw its collision file.
- **Rulings by the person during the milestone:** T-330's four open cases (a gap ends the group; over 8 LODs warns;
  `render_glb` LOD0 in M-12; a part named like a level is refused); the far size; fixing the Hut and running again.
- **Rulings by Waystone's filter, for the person to confirm or overturn:** the version-list tests re-pinned to 16/17
  (numbers only); an LOD above 0 with no cuts accepted and drawn live; T-328's three tools added to the tool-list pins
  (count 68 to 71); the acceptance brief's "must still read as the same windmill" sentence, with no triangle floor;
  T-331's per-pixel specular in place of the outline rule.
- **Chosen by members where the spec was silent, not ruled:** an LOD 0 with no budget kept as given, and LOD 0 removable
  only when no higher LOD exists (T-327); a pixel covered if any of 4 samples is, `part` captions counted against the
  whole LOD's budget, `bones` allowed with `compare` (T-329); a collision part named `<file>_collision` refused, and a
  stale `_collision.glb` left in place when the collision level is cleared (T-330); T-392's frame test on two boxes,
  since the rover's levels nest inside LOD0 and cannot show the overlap.
- **T-329's review frames were lost**: they were in its worktree's ignored `artifacts/`, which `finish` emptied. Later
  briefs said to copy frames to `G:` before `finish`.

**Never verified.**

- Switching in a running game: hysteresis, popping, or moving parts under `ModelParts` (engine need 14). Only single
  Scry frames at fixed distances.
- No physics hull or `MeshCollider` was built from a collision file; it was read through the engine's loader and the
  hull rules by Carve's own `check`.
- No scene shows the whole rover at LOD0 (its wheels leave LOD0 beyond about 1.4 m), and the lug ring was not made out
  in Scry or the viewer.
- `export` does not warn of textured faces without UVs in a coarse level, nor repeat `check`'s hull warnings; the
  moving-parts warning covers `moves` parts, not `keep` parts or every part in scene mode.
- A gapped group that the engine leaves out is drawn whole by `render_glb`; untested.
- Whether an LOD still reads is judged by eye only; round 4's LOD2 (a blocky tower, rotor lost) was the weakest, and
  the person approved it.

**Known and left.**

- B-40 to B-44 (from T-334 and B-49's rounds): `check` on a multi-mesh model, the moving-part overlap told only by
  `export`, duplicated text in `get_parts`, `render` and `export`, kept levels not checked for winding, `set_collision`
  unable to leave a part out. B-50: `check`'s convexity hint says "keep a simpler level" where the convex level was
  the finer one.
- B-8: the shared ColourRule's one view direction may be why M-9's dark wheels need tolerance 4.
- Stale worktree folders that `finish` could not remove, each unregistered from git: `branches/task/T-327` to
  `T-334`, `T-392`, `branches/bug/B-49`.
- The test report (`cairn test report --since 2d`) shows no new flake from M-12: `core-regression`'s one is B-23's refine timing, `patina-unit` one flaky run, and the failures counted against `scenario-cuts`, `server-unit` and `adhoc` are other branches' or members' runs before a fix. Nothing filed from it. `scenario-lods` takes 100 to 240 s, the longest of M-12's new suites.

**For the next plan.**

- **Read every number a member will take from the live branches at dispatch, not at planning**: file versions and
  engine needs both moved under M-12, the engine needs twice.
- **Have a start model checked for winding and validity before a plant is built on it.** A test that every mesh and
  level is outward would have caught B-49 before six agent sessions were spent.
- **A member who explains a check's failure must test the explanation before it goes to the person.** T-331's ruling
  rested on an untested guess; a 20-call diagnosis would have come before the question.
- **Copy review frames out of a worktree before `finish`**, in every brief from the start.
- **Plan the LOD distances per group** in any future scene work: the engine selects each group on its own size.

**After the go** (2026-12-21).

- **Rebase onto `main`** (Sonnet 5.5): from 1a114cab to 8d85631c, with `--rebase-merges` to keep the members' merges;
  five conflicts, all in `guide/parts.md` and D-1's engine needs, each resolved by keeping both sides. `main` held
  engine need 13 (M-47) and no file version 16, so M-12's numbers stand. Published with a lease on the old tip.
- **Review, round 1:** RV-189, four Opus 5.5 reviewers (the Core and file format; render; the tools and export; the
  whole diff). 19 findings, 3 Major. The code findings are fixed in B-52, the docs, tracker and acceptance ones in B-53.
  B-52 (Opus 5.5, one hand-off) showed each new test failing on the old code; its GPU job found one finding's premise
  overstated (the old refusal test failed, by a lookup throwing, rather than passing). B-53 (Sonnet 5.5) added the
  acceptance check for brief item 3 and an eighth negative; the kept rounds still pass.
- **Review, round 2:** RV-191, Opus 5.5 on the code fixes, Sonnet 5.5 on the docs. Every round-1 answer held; two Minor
  findings, both wording B-52 left behind (export's overlap warning still blamed a moving part; check's description
  lacked the inward warning). Fixed in B-54 (Sonnet 5.5), which also read in the engine's `PlanParts` that a split load
  splits the root's own levels too.
- **Review, round 3:** RV-192, Sonnet 5.5: no findings.
- **Second rebase** (Opus 5.5): the first `finish` stopped on conflicts with M-14, merged meanwhile. Rebased from
  6a7d5e4d onto c4bee99d keeping both sides (tool list and its pin, now 72; CLAUDE.md rows; Carve.slnx); no
  renumbering. All 48 suites ran and passed. **Review, round 4:** RV-195, Sonnet 5.5, on the rebase alone: no findings.
- Left: the overlap warning fires only when a part has its own node, so a chain on the root alone is not warned of
  (round 3's note; not checked with a real load).

### Refactor pass

Sonnet 5.5, 2026-12-21, after the rebase. Two commits, each claimed to change no output:

- 68c330e0: `CombinedAtLod` and `OffsetAtLod` share one subtree filter (`LodOccurrencesUnder`), and
  `Model.LodTriangles(lod, part)` takes a part, so render's caption no longer counts triangles itself.
- 7442725d: `LodReport.Over` holds the over-budget comparison for `define_lod` and `get_parts` (RV-189 found that
  `OverBudget` keeps its own copy; B-52 makes it call `Over`).

Assessed and left: the hull queries in Server (RV-189 has since asked them moved to Core, B-52); two budget strings that
are different output; `GlbCollision` and `LodChain`, single-use; points computed twice in `LodReport` and
`GlbCollision.Parts` called twice in export, costs only. Backed by `cairn milestone M-12 verify` on 7442725d: every
suite passed (4 ran, 42 carried), failing only on `review`; and a clean `dotnet build -warnaserror`.
