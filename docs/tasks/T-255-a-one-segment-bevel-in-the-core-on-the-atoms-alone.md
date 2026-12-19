---
description: >-
  MeshBevel chamfers edges by a width on the atomic edits alone, with mitres and triangle corners at three-edged vertices and hard rims from a hard edge
---
# T-255 — A one-segment bevel in the Core, on the atoms alone

**Status:** In Progress

**Pri:** P1

**Milestone:** M-39

**Batch:** — (standalone)

**Depends on:** T-251

**Verify:** core-unit

## Goal

`MeshBevel.Bevel(mesh, edges, width)` in `Carve.Core` chamfers the listed edges with one segment. It is written on `MeshEditor`'s atoms and nothing else, which is M-39's test of whether an operation is shorter and safer that way.

## Scope

- **Core, `src/Carve.Core/MeshBevel.cs`** (new, public): `EditResult Bevel(PolygonMesh mesh, IEnumerable<(int A, int B)> edges, float width)`. The geometry:
  - **width** is the distance from the old edge, in each adjacent face's plane, at right angles to the edge;
  - each bevelled edge becomes a quad chamfer between its two faces;
  - **corners**, only at a vertex with exactly 3 edges, of which 1, 2 or 3 are bevelled. With **1**, the chamfer's ends are split points on the two other edges, and the third face's loop is rewritten through them. With **2**, the two chamfers meet in a mitre, from a point inside their shared face to a split point on the unbevelled edge. With **3**, a triangle patch joins the three chamfers.
  - **No vertex is moved.** Every new vertex is a `Blend` or an edge `Split` of its sources, and the old vertex is removed, so weights, UVs and morph targets lerp through the existing rules and T-71's decision 3 (a moved vertex keeps its UVs) stands.
- **Layers on the new faces, as ruled** (2026-11-28, the person):
  - **face values**: a chamfer takes colour, material and each group only where both of its faces agree (the same colour, the same material, a group both are in); a corner triangle only where all three agree; otherwise the default (none);
  - **UVs**: a chamfer and a corner triangle are unmapped (`CornerOriginKind.None`); the neighbouring faces keep their own lerped corner UVs;
  - **hard edges and seams**: both rim edges of a chamfer inherit the bevelled edge's mark (hard gives hard rims, soft gives soft; a seam gives seamed rims); a corner triangle's edges follow the rims they continue; the old edge's mark goes with its pair.
  
  These need two things the provenance cannot say today: a new edge's origin (a source edge) for the two edge layers, and a face's values taken where several faces agree. Add them to `EditProvenance` and `MeshEditor` as atoms or options, and add their rules to `LayerRules` and `StandardLayers`. The rulings above approve the change; its shape is this task's to design, written down in `### As built`. No existing edit may give a different result with them: the edit goldens (T-252) stay unchanged.
- **Refusals**, each named by element in the way the cuts name theirs:
  - an unknown or deleted edge, or one listed twice;
  - an edge on only one face, or on more than two;
  - an edge on a hole's loop;
  - a vertex of a bevelled edge with other than 3 edges (`vertices[n]`, saying how many);
  - a width that is not finite or is 0 or less;
  - a width too large for an edge: a split point would pass the far end of its edge, or two offsets would cross. Say by how much, and the largest width that fits.
  
  Refusing an edge on a hole's loop is the implementer's default (refuse what the spec does not settle), open to loosening.
- **Tests, `tests/Carve.Core.Tests/BevelTests.cs`** (`unit`):
  - the agreed block (1.0 x 0.6 x 0.6, x -0.5..0.5, y 0..0.6, z -0.3..0.3; width 0.1 on top-front, top-right, top-back and front-right vertical) worked by hand: vertex and face counts, every new position, `MeshHealth` clean, the 3-edge corner at top-front-right, the 2-edge corner at top-back-right, and the 1-edge ends at top-front-left, top-back-left and bottom-front-right;
  - the same block turned 37 degrees about a tilted axis, equal to the turned result within 1e-5;
  - each corner case alone on a box;
  - each layer ruling: colours that disagree give none and colours that agree are kept, groups are intersected, the chamfer is unmapped and the neighbours' UVs lerp, hard gives hard rims, soft gives soft, a seam gives seamed rims, weights blend, and targets blend;
  - every refusal;
  - determinism (edges in a different order give equal bytes);
  - **the atoms-only rule**: a test fails if `MeshBevel.cs` names `PolygonMesh.Edit`, `PolygonMesh.Create`, `EditProvenance` or `EditResult.From`.
  
  Show each check failing on a planted mistake, in a table.
- **Measure** for T-258: `MeshBevel.cs`'s lines, those that are atom calls against geometric decision and refusal text, counted as T-253 counts. Also say what the atoms caught while you wrote it, an error that would have reached the mesh otherwise.

## Notes

- **Design-heavy**: the first operation on the atoms, and the evidence D-8's answer rests on. Run it on the strongest model, and plan for a second agent.
- **Bound by:** the rulings above and the agreed block, all from planning on 2026-11-28. Segments, profiles, smoothing by angle, and the crate and rover are M-14's. A corner or layer outcome the rulings do not settle goes back to the person: for example a mitre's point when the two faces meet at a reflex angle, or a chamfer between faces of two different materials whose UVs a check then flags.
- Files owned: `MeshBevel.cs`, `BevelTests.cs`, and the additions to `EditProvenance.cs`, `MeshEditor.cs`, `LayerRules` and `StandardLayers` (in `LayerRegistry.cs` and `AttributeLayer.cs`). T-253 and T-254 may touch `MeshEditor.cs` beside it. A conflict that only adds keeps both sides.
- **Write down for T-256**: the refusal texts, and the `EditResult` fields a tool reports (new vertices and faces, deleted, the chamfer and corner faces per edge). Then T-256 can say them in the tool's answer.
- No tool here, and no README change. Run `finish` from inside the worktree.
