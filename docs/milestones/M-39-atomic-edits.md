---
description: >-
  Every mesh edit is a sequence of a small set of atomic operations in the kernel, proved by a bevel written on them alone
---
# M-39 — Atomic edits

**Status:** Done

**One-liner:** *Every mesh edit is a sequence of a small set of atomic operations in the kernel, proved by a bevel written on them alone*

## What this milestone delivers

The kernel names the handful of atomic edits that every mesh operation is made of, and one new operation is written on them alone, as a tool an agent can call.

- An atomic edit API in `Carve.Core`: a vertex from a blend of sources or an offset, a face from a source face, an edge split into a chain, removal, and a face's loop rewritten. Each keeps the mesh valid and carries every attribute layer (T-71).
- The existing edits (move, extrude, subdivide, the cuts, merge, bridge, delete) expressed as sequences of atoms, with every existing frame and file byte for byte as before.
- One new operation written on the atoms and nothing else, exposed as a tool. It is the test: is it shorter and safer this way?
- A written answer for [D-8](../design/D-8-scripts-the-call-journal-and-atomic-edits.md): how much of an operation is atoms and how much is geometric decision, and so whether a language over the atoms is worth building.

Content: the new tool shown on a sample, with its description and worked example.

## Estimated size

About **5 tasks**:

1. The atomic set, named and tested, each atom shown to keep a mesh valid.
2. The existing edits moved onto it, under the byte-identical guard.
3. The new operation in the Core.
4. Its tool, sample and scenario.
5. The findings written into D-8.

## Why

Raised in the discussion of 2026-11-22 (the person's idea: identify the most atomic operations and define the exposed mesh operations in terms of them, to make new ones simpler to create). T-71's `EditProvenance` is most of the set already; T-71 itself came out of an earlier discussion of a stack language over mesh primitives, which was not built.

The edits run 150 to 570 lines each today, and most of that is geometric decision and refusal text. What this milestone finds out is how much the atoms shorten.

## Open at planning

- **Which operation.** Bevel is the one T-71's paper run was about, and [M-14](M-14-bevel-and-finish.md) plans it against D-5, which is not written. An inset or a poke is mostly topology and needs no design doc. Either this milestone takes a small operation and M-14 builds bevel on the atoms afterwards, or the two are planned as one.
- Whether moving the existing edits is in scope here, or only the API and the new operation.
- The moved-vertex UV rule T-71 left open (decision 3): a bevel needs it.
- Two tiers of atom, element-at-a-time and whole-array (D-8, *GPU acceleration waits for a measurement*): name both now, or only the first?

**Decided at planning (2026-11-28).** Each decision below was put to the person with a recommendation, and the person chose:

- **The operation is a one-segment bevel**, a destructive edit, so D-5's destructive-or-modifier question is settled as destructive (T-258 writes it in). M-14 keeps segments, profile, smoothing by angle, and the crate and rover, built on the atoms.
- **Every existing edit moves onto the atoms**: move, rotate, scale, extrude, displace, subdivide, plane cut, loop cut, knife, tessellate, merge, bridge, delete and mirror.
- **One tier, element-at-a-time.** The whole-array tier is not named; D-8 keeps it waiting on T-184.
- **M-39 runs after M-10 has landed**, because M-10's rotate, scale and mirror edit the same Core files. They are moved too.
- **The moved-vertex UV rule**: a bevel never moves a vertex. Each new vertex is a blend or an edge split, and the old vertex is removed. T-71's decision 3 (a moved vertex keeps its corner UVs) stands, and `move` is unchanged.
- **Corners**: only at a vertex with 3 edges, of which 1, 2 or 3 are bevelled (an end, a mitre, a triangle patch). Any other vertex is refused by id. Width is the distance from the old edge, in each adjacent face's plane, at right angles to the edge.
- **Layers on the bevel's new faces**:
  - colour, material and groups only where the neighbouring faces agree (otherwise none);
  - chamfers and corner triangles unmapped;
  - both rims inherit the bevelled edge's hard mark and its seam.
- **The byte guard**: Core edit goldens, committed before any edit moves (Carve file bytes and `EditResult` on a corpus of fixtures), plus every scenario suite in the moving tasks' verify. There is no separate hand hash run of every scenario.
- **The sample and its stage** (agreed sketch below): `samples/bevelled-block.carve`, shown in a new `BevelStage` of scenario-cuts.

Agreed sketch: a box x -0.5..0.5, y 0..0.6, z -0.3..0.3, bevel width 0.1 on four edges (top-front, top-right, top-back, front-right vertical), deliberately not symmetric:

```
TOP VIEW (looking down; front at the bottom)

  x=-0.5                           x=+0.5
   +-------------------------------+\
   |  top-back chamfer             | \   <- TBR corner: 2 edges, a mitre
   +-------------------------------+  |
   |                               |  |
   |          top face             |  |  <- top-right chamfer
   |                               |  |
   +-------------------------------+  |
   |  top-front chamfer            | /   <- TFR corner: 3 edges, a triangle
   +-------------------------------+/
   ^ TFL / TBL: 1 edge, the chamfer ends on the left face

FRONT VIEW (looking at -z)

   +-----------------------------+\
   |   top-front chamfer         | \  <- triangle patch at TFR
   +-----------------------------+  |
   |                             |  |
   |        front face           |  | <- front-right vertical chamfer
   |                             |  |
   +-----------------------------+--+
                       BFR: 1 edge, ends on the bottom face
```

Frames: before; after from the front-right and back-right three-quarter views, from the top and from the left; the wireframe with the new faces highlighted; smooth-shaded with the hard rims; undo; and a refusal at a vertex with 4 edges.

**Order.**

| Wave | Tasks | Why |
|---|---|---|
| 0 | M-10 lands | Its rotate, scale and mirror are in the move |
| 1 | T-251 (atoms API), T-252 (edit goldens) | Side by side: the API is called by nothing yet, and the goldens are taken from today's code |
| 2 | T-253 (move to subdivide), T-255 (bevel in the Core) | Side by side, in different files; both may add to `MeshEditor.cs`, keeping both sides |
| 3 | T-254 (cuts to mirror), T-256 (bevel tool and sample) | T-254 is serial after T-253 (shared Core files); T-256 is in the server |
| 4 | T-257 (bevel stage) | The frames, on their own |
| 5 | T-258 (D-8's answer, D-5, M-14) | Once every measurement is in |

No sound, motion or feel is added, so no listening or real-time pass is planned. The new goldens land on the review of the subagent that checks T-257's frames.

## Required tasks

- [ ] [T-251](../tasks/T-251-the-atomic-edit-api.md) — Carve.Core names the atomic edits (a vertex blended or offset, a vertex placed, a face from a source face, an edge split into a chain, removal, a face's loop rewritten) in MeshEditor, each keeping the mesh valid and carrying every layer
- [ ] [T-252](../tasks/T-252-edit-goldens-today-s-output-of-every-edit-pinned.md) — Every mesh edit's output on a corpus of fixtures is pinned as Carve file bytes and its EditResult, a unit-tier guard that the move onto the atoms keeps byte for byte
- [ ] [T-253](../tasks/T-253-move-rotate-scale-extrude-displace-and-subdivide-on-the-atoms.md) — Move, rotate, scale, extrude, displace and subdivide are sequences of atomic edits, every edit golden unchanged
- [ ] [T-254](../tasks/T-254-the-cuts-tessellate-merge-bridge-delete-and-mirror-on-the-atoms.md) — Plane cut, loop cut, knife, tessellate, merge, bridge, delete and mirror are sequences of atomic edits, every edit golden unchanged, and no edit builds a mesh any other way
- [ ] [T-255](../tasks/T-255-a-one-segment-bevel-in-the-core-on-the-atoms-alone.md) — MeshBevel chamfers edges by a width on the atomic edits alone, with mitres and triangle corners at three-edged vertices and hard rims from a hard edge
- [ ] [T-256](../tasks/T-256-the-bevel-tool-and-the-bevelled-block.md) — bevel chamfers listed edges by a width, with its description, worked example, help entry and samples/bevelled-block.carve
- [ ] [T-257](../tasks/T-257-scenario-cuts-the-bevel-stage.md) — scenario-cuts gains a bevel stage: the bevelled block from four views, in the wireframe and smooth with its hard rims, undone and refused, every pixel worked from the geometry
- [ ] [T-258](../tasks/T-258-d-8-s-answer-on-atomic-edits.md) — D-8 records what M-39 measured: how much of each edit is atoms and how much geometric decision, and whether a language over the atoms is worth building

## Retrospective

Written 2026-12-19, before the person's go. The rebase onto `main`, the refactor pass and the review come after it.

**How it started.** M-39 was run as wave 0 of M-14 (Bevel and finish), whose nine members all wait on it. When M-14 was asked for, M-39 had not been started. Waystone's filter, not the person, ruled to run M-39 first and leave M-14 Planned until M-39 is on `main`. M-11 and M-30 were Active. They share only the tool registration files with M-39 (`CarveServer.cs`, `HelpTool.cs` and Replay's `EveryToolStage.cs`), which only grow, so M-39 started beside them.

**As planned.**

- **Every edit is on the atoms.**
  - T-251 named the atoms in `MeshEditor`: `Blend`, `Offset`, `Place`, `AddFace`, `Rewrite`, `Split`, `RemoveFace`, `RemoveVertex` and `Commit`. T-255 added `EdgeFrom`.
  - T-253 and T-254 moved every listed edit onto them, and also decimate and the height flips, which the spec did not name.
  - `AtomsOnlyGuardTests` fails on any Core file outside `MeshEditor`, `PolygonMesh` and `EditProvenance` that builds a mesh another way. Whole-mesh builders (`CarveFile`, `Primitives`, `Prism`, `Sweep`, `Wall`) are named exceptions.
- **The byte guard held.** T-252 pinned 179 edit cases, with 24 refusals, as Carve file bytes and `EditResult` text, and showed five mutations failing them. No golden was rewritten in M-39 (RV-164's fixes added 6 more from the moved code, for decimate and displace's refine, so 185 now), and every moving member ran the scenario suites T-252 listed.
- **The one-segment bevel** (T-255) is written on the atoms alone, as `MeshBevel`, 167 lines of code. It is exposed as the `bevel` tool (T-256), with its help entry, its docs (`README.md`, `guide/tools.md`, `guide/cutting.md`) and `samples/bevelled-block.carve`. scenario-cuts gained `BevelStage` (T-257): 8 frames, every pixel worked from the geometry, and two breaks each failing it.
- **D-8's answer** (T-258): atoms are about 5% of an edit's lines, refusal text about 10% and geometric decision about 85%. The move saved 23 lines in all. The atoms caught nothing at run time; they made the bevel safe by construction. *Operations written by a consumer* stays Open, with a recommendation not to build a language over the atoms now. D-5 records that a bevel is a destructive edit. M-14's file gains a dated note and keeps every ruling it had.
- **The order held**: T-251 beside T-252, T-253 beside T-255, T-254 beside T-256, then T-257 and T-258. No rebase conflict needed escalating.
- **`cairn milestone M-39 verify`** (2026-12-19, at `f04d7704`): 8 of 8 members done and merged; 38 suites, 29 ran, 9 carried, 1 failed (`core-regression`, below); `review` waits for the go.
- **Models:**

  | Member | Model | Agents (calls) |
  |---|---|---|
  | T-251 | Opus 5.5 | 1 (48) |
  | T-252 | Sonnet 5.5 | 1 (45) |
  | T-253 | Sonnet 5.5 | 2 (39, 36): a hand-off on the person's subdivide decision |
  | T-255 | Opus 5.5 | 1 (53) |
  | T-256 | Sonnet 5.5 | 1 (47) |
  | T-254 | Sonnet 5.5 | 1 (36) |
  | T-257 | Sonnet 5.5, and Sonnet 5.5 for the frame review | 2 (65, 17): a hand-off at the call checkpoint |
  | T-258 | Opus 5.5 | 1 (32) |

  Sonnet held on every concrete member, with no rework. One agent ran 5 calls past the 60-call checkpoint.

**Not as planned.**

- **Subdivide crossed T-253's 1.5x line**: 1.75x on `arms-cage.carve` at 2 levels. The person chose one optimisation pass, then accept what it reached. It reached about 1.3x (spread about 15%), by an internal split that does not write into faces about to be rewritten, and by skipping validation on every level but the last (the old code validated only the last level).
- **A hard rim does not crease when shaded smooth.** `Shading.Corners` (`src/Carve.Core/Shading.cs`, about lines 151 to 161) splits a vertex's fan only at two hard edges, and a rim end has one. The person approved asserting what the code does ("no rim creases", plus the hard-edge list) and leaving it to M-14. T-257's first agent called this an engine need; it is Carve's own rule, and no engine-need file was written.
- **`Split` marks both pieces of an edge hard or seam**, so the bevel makes its split points as blends instead. This is passed to M-14 in D-5 and in M-14's note.
- **Mirror's edge copy now needs a `create:` rule.** On `EdgeFrom`, a copied edge takes a value only on an edge layer with a `create:` rule; `CopyEdge` gave one on every edge layer. Hard and Seams, today's only edge layers, both have one, so no golden moved; a new edge layer without one would lose mirror's copy (noted on `EdgeLayer.Create`, RV-164).
- **Rulings from Waystone's filter, not the person, for the person to confirm or overturn:**
  - running M-39 before M-14, as above;
  - T-251: `Place(vertex, position, Stencil? remade = null)`, so that subdivide's re-made points fit;
  - T-255: a 2-edge mitre is refused when its two rims reach the unbevelled edge at different distances;
  - T-255: a face whose angle at a bevelled vertex is 180 degrees or more is refused;
  - T-255: a corner triangle's edge is hard or seamed only where both rims it continues agree.
- **Departures from the spec, for the review:**
  - `EditResult.Made` stays `internal`, where T-254's spec said removed or private to `MeshEditor`. It has seven callers in five files besides `MeshEditor` (`Align`, `Displace`, `HeightFlips`, `MeshEdits` twice and `PlaneCut` twice), each wrapping a finished result.
  - `PolygonMesh.Edit` stayed public because `AttributeLayerTests` calls it; the refactor pass made it `internal` (below).
- **`core-regression`'s refine timing test (B-23) failed** in the milestone verify: 91.9 s against its 60 s bound, under load. One `--fresh` rerun passed, the whole suite in 62.3 s. B-23 already records 92 to 100 s under load on `main`, so this is not evidence that the atoms slowed refine. Refine's time was not measured against `main` on a quiet machine.
- **RV-164's code fixes** (2026-12-19): a stencil naming a new vertex lost its weights and morph deltas, and now carries them, as T-251's `### As built` allows (`d4343ec4`); the atoms-only guard was widened to `PolygonMesh.Assemble(`, `.WithVertices(` and `EditResult.Made(` outside named files (`61f91018`); 6 new edit goldens pin decimate and displace's refine (`7b96d432`); FaceSplit and tessellate check the editor's ids against their planned ids (`c6327187`); and an unchecked commit refuses a removal instead of reporting it (`0f5f1e27`).
- **The refactor pass** (2026-12-19, after this was written): `6cf41c86` removed `EditProvenance.CopyEdge` and `EdgeCopies`, `f0a4c8ca` made `PolygonMesh.Edit` `internal`, and `7cf529ae` made `Split` take its vertices and record from `SplitVertices`.

**Never verified.**

- The speed of every edit but subdivide, before and after the move.
- The 37 existing Cuts frames after T-254's rebase. They were hash-compared only against a local folder that a queued run on another machine may not have refreshed. The scenario's own checks, worked from the geometry, passed.
- The frames by pixel diff. A Sonnet subagent read the 8 bevel frames and found no defect. `bevel-left` is a front-left three-quarter, in which one end of the top-back chamfer is hidden. The person has seen only the smooth frame's crop.
- The line-count script against a hand count.

**Known and left.**

- The hard-rim crease and the `Split` marks, for M-14.
- `EditResult.Made`, still `internal`: seven callers in five files, each re-wrapping a finished result, which the guard now names. The refactor pass left it.
- Each member's `finish` left its task folder behind (`branches/task/T-251` to `T-257`), because cairn refuses `finish` from outside the worktree and the folder was the shell's working directory. They are unregistered from git. T-255's mutation script was lost with its folder; its table is in its `### As built`.

**For the next plan.**

- Check a milestone's dependencies are on `main` when it is asked for, not at its first dispatch. M-14 was asked for while M-39 had not started.
- A brief should name every byte-comparing suite up front. T-253 found eight missing from its Verify line in T-252's list.
- `finish` should be run in a way that lets it remove the folder, or cairn should leave the shell's folder and remove it.

**After the go (2026-12-19).**

- **The rebase onto `main`** (Sonnet 5.5) had no conflict: `main` had gained only planning docs. **The refactor pass** (Sonnet 5.5) removed `EditProvenance.CopyEdge`, made `PolygonMesh.Edit` internal and had `Split` call `SplitVertices`.
- **The review took three rounds.** RV-164 (three Opus 5.5 reviewers: the kernel, the bevel, the whole diff) found 19, all fixed: among them a real bug (a stencil naming a new vertex lost its weights and morph deltas), the guard widened, six new goldens for decimate and displace's refine, the planned ids checked, the bevel's width at a non-right corner pinned, ruling (2) applied at every face corner of a bevelled vertex, and the records brought into line with the code. RV-166 (one Opus 5.5) found 18 answers held and 5 wording faults, fixed in `8f28c807`. RV-167 (one Opus 5.5) found none.
- **Put to the person at the finish:** `README.md` carries the bevel example, as every tool since M-42 does, and `BevelToolTests` pins it there, against `CLAUDE.md`'s rule that README covers only install, build and what the servers are.
- **The test report** (`cairn test report --since 2d`) shows `core-regression` flaky and failing on `RefineTimingTests` alone, which B-23 already holds, and nothing else to file. That test failed again in the final verify (93.9 s under load) and passed on its one `--fresh` rerun.
- **`main` moved during the review**: M-11 landed as 0.28.0, and `finish`'s rebase stopped on T-256's registration files. A Sonnet 5.5 subagent kept both sides (65 tools); every suite passed after it. RV-168 (one Opus 5.5) checked the resolution and found nothing. A bevel on a model with M-11's relationships is not run by any suite.
