---
description: >-
  Carve.Core names the atomic edits (a vertex blended or offset, a vertex placed, a face from a source face, an edge split into a chain, removal, a face's loop rewritten) in MeshEditor, each keeping the mesh valid and carrying every layer
---
# T-251 — The atomic edit API

**Status:** Done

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

### As built

Run on Claude Opus 5.5 (`claude-opus-5-5`), one agent.

**What is there.** `src/Carve.Core/MeshEditor.cs` (new, public, called by nothing yet) and
`tests/Carve.Core.Tests/MeshEditorTests.cs` (`unit`, 248 cases). One change outside it: `EditResult.Made` (internal)
takes an optional `extruded` list, so `Commit` can hand an extrude's records back; every existing caller is unchanged.
`EditProvenance` is untouched. No tool, argument, help entry or README changes: nothing an agent can reach changes, so
no user doc needed to.

**The filter's ruling on `Place`.** The spec's `Place(int vertex, Vector3 position)` cannot carry subdivide's vertex
points, which are existing vertices re-made with a `VertexOrigin.Blend` (`Subdivision.cs`, `provenance.Vertex(i,
Blend(stencil))`), so the weights and morph-target move rules re-blend them. Put to review with option A recommended;
**Waystone's filter answered, not the person**: A, `Place(int vertex, Vector3 position, Stencil? remade = null)`. With no
stencil it is a plain move (no origin; the move rules keep); with one it records `VertexOrigin.Blend(remade)` for that
id. Placing twice is refused either way, and so is a stencil naming an unknown or removed vertex. For the person to
confirm or overturn. If T-253 finds the remade form still cannot keep subdivide byte-identical, that goes to the person.

**For T-253, T-254 and T-255: the contract byte identity rests on.**

- `new MeshEditor(PolygonMesh source, LayerRegistry? layers = null)`: `layers` defaults to `LayerRegistry.Standard`
  (only the tests pass another).
- `int Blend(Stencil sources, Vector3 position)`: new vertex, `VertexOrigin.Blend(sources)`.
- `int Offset(int source, Vector3 position)`: new vertex, `VertexOrigin.Offset(source)`.
- `void Place(int vertex, Vector3 position, Stencil? remade = null)`: a vertex of the source mesh moved (and re-made).
- `int AddFace(Face face, FaceOrigin origin)`: new face; its ids are ids in the edited mesh, so it may use new vertices.
- `void Rewrite(int face, Face loop, FaceOrigin origin)`: a live face's loops replaced, id kept, `origin` recorded.
- `IReadOnlyList<int> Split(int a, int b, IReadOnlyList<(Stencil Sources, Vector3 Position)> chain)`: returns the
  chain's ids from `a`.
- `void RemoveFace(int face)`, `void RemoveVertex(int vertex)`: tombstones, exactly these, source elements only.
- `EditResult Commit(IReadOnlyList<ExtrudedFace>? extruded = null, IReadOnlyList<SplitFace>? split = null,
  Func<MeshError, MeshError>? remap = null)`.

**Ids** are handed out in call order: every new vertex (`Blend`, `Offset`, and each vertex of a `Split` chain in chain
order, from `a`) takes `source.Vertices.Count + (new vertices so far)`; every `AddFace` takes `source.Faces.Count + (new
faces so far)`. Tombstone slots count, as in `PolygonMesh.Edit`. So an edit that today appends edge vertices before
interior ones (FaceSplit, tessellate) calls its `Split`s first, then its `Blend`s.

**What `Split` does to the faces.** The pair must be an edge (consecutive, either way round, in an outer loop or a hole)
of a face live in the editor now: source faces as already rewritten or split, and faces added. The chain is put into
every such face by `FaceSplit.Insert`, the same code FaceSplit and tessellate use: walking each loop from its own first
corner, after corner `p` of edge `p`-`q` comes the chain in `p`-to-`q` order. The loop's first corner never changes.
A source face with no origin yet gets `FaceOrigin(f, CornerOriginKind.Vertex)` (FaceSplit's); a face that has one
(rewritten, or added) keeps it. The split is recorded with `EditProvenance.Split(a, b, chain)`, which stores it from
the lower id. A second split of the same pair is refused (it is no longer an edge). Each chain vertex is a `Blend` of
its stencil: a cut gives `Stencil.Lerp(lo, hi, t)`, subdivide its edge-point stencil.

**Commit** runs `source.Edit(moved, reshaped, added vertices, added faces, removed vertices, removed faces)` once and
carries the layers onto its mesh from the provenance the atoms built. `MovedVertices` are the placed ids,
`NewVertices` and `NewFaces` the appended ranges, `Deleted` the removed ids (`DeletedElements.None` when nothing was
removed, the same instance every other edit reports), all ascending. **Extras**: an extrude passes its `ExtrudedFace`
records and a cut its `SplitFace` list to `Commit`. **Errors**: on refusal each of `Edit`'s errors goes through `remap`
(as an extrude's `ToSourceFace`); an edit with refusals of its own puts them in front, as today
(`EditResult.Refused([.. own, .. commit.Errors])`, internal to Core).

**Refusals** (`ArgumentException`, at the atom): an id out of range; a source tombstone or an element removed in this
editor; `Place`, `Split`'s ends, `RemoveVertex` and `RemoveFace` on an element the editor made; a vertex placed twice; a
face rewritten twice; a split of a pair that is no edge, or with an empty chain; a face with an unknown or removed
corner; an origin (or `Joined`) face that is not a live source face. A stencil may name a new vertex (a corner layer
follows it through its origin; since RV-164 the vertex layers read the value it was made with, which they had
skipped), but not a removed one, so a bevel blends from a vertex before it removes it.

**Not settled here, for T-254**: mirror's `EditProvenance.CopyEdge` has no atom. Mirror still needs it; adding an atom
for it is T-254's call.

**Tests.** Fixtures: a quad, a concave L, a holed face and a mesh with a vertex and a face tombstone, each with a quad
neighbour on edge L1-L2 and every standard layer set (colour, material, groups, weights, a hard edge, UVs on every
face, two seams, a morph target), each also turned 37 degrees about (1, 2, 3). Nine scenarios (blend, offset, add face
with corner stencils, place, place remade, split, split of the shared edge from its higher end, remove, rewrite) on all
eight: no new `MeshHealth` problem; byte-equal through `CarveFile.Write` to the same change by hand through
`PolygonMesh.Edit` plus `EditProvenance` and `LayerRegistry.Standard.Carry`; the same bytes twice. A recording registry
(`Standard` plus a vertex, edge, face and corner layer that log their rules) shows which rule ran on which element per
atom; call order and results on the tombstone mesh; extras, removals and remap on `Commit`; one test per refusal.

**Each check shown failing** (mutation of `MeshEditor.cs`, `dotnet test --filter MeshEditorTests`, reverted; script and
raw rows in `artifacts/T-251/`):

| Mutation | Result | Tests that failed |
|---|---|---|
| Split inserts the chain in one direction only | 18 failed | health, equivalence, rule log, ids, determinism |
| Split inserts the chain into no face | 19 failed | equivalence, rule log, ids, split-already refusal |
| Split gives touched faces no Vertex origin | 18 failed | equivalence, rule log |
| Place drops the remade origin | 10 failed | remade-differs, equivalence, rule log |
| Commit carries Standard, not the given layers | 8 failed | rule log |
| new vertex id off by one | 126 failed | health, equivalence, rule log, ids, determinism |
| positions drift per call | 80 failed | equivalence, determinism |
| MovedVertices empty | 1 failed | ids |
| Deleted always None | 1 failed | extras and removals |
| remap ignored | 1 failed | remap |
| placed-twice check removed | 1 failed | placed twice |
| rewritten-twice check removed | 1 failed | rewritten twice |
| not-an-edge check removed | 2 failed | not an edge, split already |
| removed vertex not refused | 2 failed | tombstone source, removed source |
| removed face not refused | 2 failed | tombstone face, rewrite of removed face |
| vertex id range not checked | 4 failed | unknown source, unknown corner, unknown remade source, unknown place |
| face id range not checked | 1 failed | unknown face |
| origin face not checked | 1 failed | tombstone origin |
| empty chain accepted | 1 failed | empty chain |
| Place/Remove accept a new vertex | 2 failed | place new, remove new |
| RemoveFace accepts a new face | 1 failed | remove new face |
| remade stencil's sources not checked | 1 failed | unknown remade source |

`RemoveVertex_refuses_an_unknown_vertex` is held by two checks (the range and the source-vertex check); each mutation
alone leaves it passing, so it was not shown failing on its own.
