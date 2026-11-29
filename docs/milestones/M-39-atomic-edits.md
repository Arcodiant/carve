---
description: >-
  Every mesh edit is a sequence of a small set of atomic operations in the kernel, proved by a bevel written on them alone
---
# M-39 — Atomic edits

**Status:** Planned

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
