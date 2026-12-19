---
description: >-
  Carve.Core names the atomic edits (a vertex blended or offset, a vertex placed, a face from a source face, an edge split into a chain, removal, a face's loop rewritten) in MeshEditor, each keeping the mesh valid and carrying every layer
---
# T-251 — The atomic edit API

**Status:** In Progress

**Pri:** P1

**Milestone:** M-39

**Batch:** — (standalone)

**Depends on:** T-210, T-211

**Verify:** core-unit

## Goal

One public API in `Carve.Core` through which a mesh edit says, in one call per element, both what it makes and where it came from, so the geometry (`PolygonMesh.Edit`) and its provenance (`EditProvenance`, T-71) are never built as two lists that must agree.

## Scope

- **Core, `src/Carve.Core/MeshEditor.cs`** (new, public): `new MeshEditor(PolygonMesh source)`, then atoms, then `Commit()`. The atoms, each one method:
  - **a vertex blended**: `int Blend(Stencil sources, Vector3 position)`: a new vertex, `VertexOrigin.Blend`;
  - **a vertex offset**: `int Offset(int source, Vector3 position)`: a new vertex, `VertexOrigin.Offset`;
  - **a vertex placed**: `void Place(int vertex, Vector3 position)`: an existing vertex moved, its move rules run (move, rotate, scale, displace and subdivide's vertex points need it; the milestone's list implies it but does not name it);
  - **a face from a source face**: `int AddFace(Face face, FaceOrigin origin)`;
  - **an edge split into a chain**: `IReadOnlyList<int> Split(int a, int b, ...)`: new vertices along a source edge, recorded as `EditProvenance.Split`, and inserted into every live face that has that edge;
  - **removal**: `RemoveFace(int face)` and `RemoveVertex(int vertex)`: tombstones, exactly what is named (the closure rule stays `MeshDelete.Closure`'s);
  - **a face's loop rewritten**: `void Rewrite(int face, Face loop, FaceOrigin origin)`: the face keeps its id.
  
  Ids are handed out in the order the atoms are called, appended after every existing slot and tombstone, as `PolygonMesh.Edit` hands them out today.
- **Commit** validates once, through `PolygonMesh.Edit`'s existing validation, and carries `LayerRegistry.Standard` (all eight layers, morph targets included) from the provenance the atoms built. It returns an `EditResult` whose `MovedVertices`, `NewVertices`, `NewFaces` and `Deleted` come from the atoms, ascending. An edit can attach its own extras (`Extruded`, `Split`) to that result, and it can remap an error by element as `MeshEdits.ToSourceFace` does today. An atom refuses at once what it can know on its own: an unknown or removed id, a vertex placed twice, a face rewritten twice, a split of a pair that is not an edge. It throws `ArgumentException`, because a refusal here is a bug in the edit, never an agent's mistake; the agent-facing refusals stay in each edit.
- **No edit moves onto it here.** `MeshEditor` is new code that nothing calls yet (M-33's shape: API first, then the switch). T-253 and T-254 move the edits.
- **Tests, `tests/Carve.Core.Tests/MeshEditorTests.cs`** (`unit`): for each atom, a commit that passes `MeshHealth` with no new problem, on a quad, a concave L-shaped face, a holed face, a mesh with tombstones and a mesh turned 37 degrees about a tilted axis (never axis-aligned only, RV-33). Every layer is carried for each atom: a test layer registered with `LayerRegistry.With` records which rule ran on which element. The ids are given in call order. Each refusal has its own test. Determinism: the same atoms twice give equal bytes through `CarveFile.Write`. Also an equivalence test for each atom: the atom's commit is byte-equal to the same change made by hand through `PolygonMesh.Edit` plus `EditProvenance`. Each check is shown failing: apply a mutation, run the test, revert, and record the result in a table in `### As built`.

## Notes

- **Design-heavy, and others build on it.** This is the public API T-253, T-254 and T-255 are written on: run it on the strongest model. Plan for a second agent if the first passes the 60-call checkpoint with verify still to run.
- **Bound by:** one tier only, element-at-a-time (decided at planning, 2026-11-28). No whole-array tier is named or stubbed.
- **Write down for T-253, T-254 and T-255** in `### As built`: each atom's signature, the order ids are handed out, what `Split` does to the faces it touches (where the chain lands in each loop and which corner the loop starts at), and how an edit attaches its extras and remaps errors. These are what byte identity rests on.
- **Stop and ask** if an atom cannot be made to give `PolygonMesh.Edit`'s output for the same change bit for bit. Also stop if `EditProvenance` needs a change that T-211's mirror did not already make. Any change to the provenance's public shape goes back to the person.
- If T-211 extended `EditProvenance` for edge layers, build on that. Do not add a second way to do it.
- No tool, no README change: nothing an agent can reach changes. Say so in `### As built`.
- Run `finish` from inside the worktree.
