---
description: >-
  MeshBevel chamfers edges by a width on the atomic edits alone, with mitres and triangle corners at three-edged vertices and hard rims from a hard edge
---
# T-255 — A one-segment bevel in the Core, on the atoms alone

**Status:** Done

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

### As built

Run on Claude Opus 5.5 (`claude-opus-5-5`), one agent.

**What is there.** `src/Carve.Core/MeshBevel.cs` (new, public: `MeshBevel.Bevel(PolygonMesh, IEnumerable<(int A, int B)>, float)`)
and `tests/Carve.Core.Tests/BevelTests.cs` (`unit`, 31 cases). No tool, help entry or README change: nothing an agent
can reach changes, so no user doc needed to.

**How it works.** Every face corner at a vertex of a bevelled edge is replaced: by one point inside the face where both
of the corner's sides are bevelled (offset lines meet at `V + (w / sin a)(d1 + d2)`), by one split point on the
unbevelled side where one is (`w / sin a` along it), and by the two split points its neighbours made where neither is
(the third face of a 1-edge end, the bottom face at BFR). A split point is keyed by its edge and end, so the back and
right faces at a 2-edge corner share one. Each point is a `Blend` over the corner and its two neighbours (a split point is
`Stencil.Lerp(v, c, t)`), its position `Stencil.Apply` of its own stencil. Then the old vertices are removed, each
touched face is `Rewrite`n with `CornerOriginKind.Vertex` (so its UVs lerp), each chamfer is `[p1B, p1A, p2A, p2B]`
(face 1 the one running lo to hi), and at a vertex whose 3 edges are all bevelled a triangle is walked across each
face's incoming edge so each side runs opposite its chamfer's end. Split points are `Blend`s, not `Split`s: see below.

**What the bevel needed that the atoms lacked** (the shape was this task's to design; the 2026-11-28 rulings approve it):

- **A new edge's origin.** `MeshEditor.EdgeFrom(int a, int b, IReadOnlyList<(int A, int B)> sources)`, recorded as
  `EditProvenance.EdgeFrom` / `EdgeOrigins` (new edge, lower id first, to its sources, ascending). `EdgeLayer` takes an
  optional `CreateRule` (`create:`); `LayerRules.AgreeAcrossEdges` gives a value only where every source has one and
  they are equal; `StandardLayers.Hard` and `Seams` use it. A rim has one source (its bevelled edge), a remnant of a
  split side its old side, a triangle edge the two rims it continues. The atom refuses a dead vertex, `a == b`, no
  sources, and a source that is not an edge of the mesh before the edit. Mirror's `CopyEdge` was left to T-254, which
  moved mirror onto `EdgeFrom`; the refactor pass (`6cf41c86`) then removed `CopyEdge` and `EdgeCopies`.
- **Face values where several faces agree.** `FaceOrigin.ValuesFrom` (init, copied like `Joined`). `LayerRules.AgreeAcrossFaces`
  (colour, material) and `LayerRules.SharedGroups` (groups, intersected in the first face's order) fall back to
  `CopyFromSourceFace` when it is null, so every existing edit gives the same result: core-unit, with the T-252 edit
  goldens, passes unchanged.
- **Why not `Split`.** A split records the split edge, and the edge layers give both pieces its mark. At a bevel the piece
  next to the removed vertex is no edge, and `EdgeLayer.Carried` keeps it anyway (no check that a piece is an edge), so a
  hard side would leave a hard pair naming a tombstone. Filtering pieces there could change a plane cut's bytes, so the
  bevel blends its split points and gives each remnant side `EdgeFrom` its old side instead. An engine-side gap worth a
  look for M-14: `Split` plus `RemoveVertex` leaves a stale edge mark.

**The filter's ruling** (asked with option A recommended; **Waystone's filter answered, not the person**), for the person
to confirm or overturn: A for all three. (1) A 2-edge mitre whose two rims reach the unbevelled edge at different
distances is refused. (2) A face whose angle at a bevelled vertex is 180 degrees or more is refused. (3) A corner
triangle's edge is hard or seamed only where both rims it continues are. T-311 (M-14, general corners) inherits the two
refusals; its own Notes already send them back to the person.

**For T-256.** `EditResult`: `NewVertices` (the points, ascending), `NewFaces` (the chamfers, one per bevelled edge in
ascending (lo, hi) order, then the corner triangles by ascending vertex), `Deleted.Vertices` (every vertex of a bevelled
edge), `MovedVertices` empty, no face deleted. The refusal texts (element: message):

- `width`: `{w} is not a width: give a finite distance above 0`
- `edges[k]`: `[a, b] is not an edge of the mesh; select with kind edges lists the real edges` (unknown or deleted)
- `edges[k]`: `[a, b] is listed already, at edges[j]`
- `edges[k]`: `[a, b] is on {n} face(s): bevel chamfers an edge between two faces`
- `edges[k]`: `[a, b] is on a hole's loop of faces[f]: bevel does not chamfer a hole's edge` (the implementer's default, open to loosening)
- `vertices[v]`: `has {n} edges: bevel makes a corner only at a vertex with 3 edges`
- `faces[f]`: `its corner at vertices[v] is 180 degrees or more: bevel's offsets meet only in a convex corner` (filter's ruling)
- `vertices[v]`: `the chamfers reach edge [v, c] at {d1} and {d2} from it: a mitre needs one point there` (filter's ruling; tolerance 1e-5 relative)
- `width`: `{w} is too large for edge [lo, hi]: its offsets cross or pass its end by {d}; widths below {max} fit` (one per side
  that fails; along every old side of a touched face the two end points, each linear in the width, must keep their order;
  `max` is the smallest such limit over the whole bevel)

**Measure for T-258.** `MeshBevel.cs` is 203 lines; 167 not blank or comment. Counted per line: 9 are atom calls (`new
MeshEditor`, `Blend`, `RemoveVertex`, `Rewrite`, `EdgeFrom` twice, `AddFace` twice, `Commit`); 20 are refusal text and its
condition (10 `MeshError` lines and their guards); the other ~138 are geometric decision, planning and plumbing (the
per-corner replacement, the offsets, the width limit, the chamfer and triangle loops). Beside it: `MeshEditor.cs` +18
(`EdgeFrom`), `EditProvenance.cs` +23, `LayerRegistry.cs` +41, `AttributeLayer.cs` +10. **What the atoms caught while it was
written: nothing.** No atom refusal and no `Commit` refusal fired; the two mistakes made (a hole test that matched the
outer loop's default `EdgeUse`, and a face count worked wrong in a test) were caught by the tests. The atom design did
steer it: the rule that a stencil may not name a removed vertex fixed the call order (blend, then remove), and the
stale-piece behaviour of `Split` was found by reading the carry, not by a failure.

**Tests** (`BevelTests`): the agreed block by hand (counts, all 11 new positions, ids, health, the TFR triangle, the TBR
mitre edge between two chamfers, the left and bottom faces through the 1-edge ends, chamfer and triangle ids); the
block turned 37 degrees about (1, 2, 3) equal within 1e-5 vertex by vertex, same faces; each corner case alone; colours
and groups (agree kept, disagree none, groups intersected), a shared material kept, chamfers unmapped and the front
face's lerped UVs equal to its planar map at every corner; hard and soft and seamed rims, mixed triangle edge soft and
hard-hard triangle edge hard, every mark an edge; weights and targets blended; the agree rules directly; every refusal;
edges in another order give equal Carve-file bytes; `EdgeFrom`'s refusals; and the atoms-only text check (`.Edit(`,
`PolygonMesh.Create`, `EditProvenance`, `EditResult.From`).

**Each check shown failing** (a mutation, `dotnet test --filter BevelTests`, reverted; script and rows in `artifacts/T-255/`):

| Mutation | Failed | Tests that failed |
|---|---|---|
| inner point's stencil weight wrong | 5 | agreed block, mitre, triangle, rims, weights and targets |
| mitre distance check removed | 1 | mitre at two points |
| reflex check removed | 1 | reflex corner |
| width-too-large check removed | 2 | offsets cross, split past the far end |
| width finite/positive check removed | 4 | the four bad widths |
| listed-twice check removed | 1 | listed twice |
| face count check loosened | 2 | one face, three faces |
| hole-loop check removed | 1 | hole's loop |
| valence check removed | 1 | other than three edges |
| chamfer takes one face's values | 1 | face values |
| triangle edge from one rim only | 1 | rims |
| rims given no edge origin | 1 | rims |
| chamfer mapped by position | 1 | unmapped and lerped UVs |
| neighbours rewritten unmapped | 1 | unmapped and lerped UVs |
| chamfers in input order | 3 | same bytes, face values, agreed block |
| `MeshBevel.cs` names `EditProvenance` | 1 | atoms alone |
| face agree ignores disagreement | 2 | face values, agree rules |
| groups united, not intersected | 1 | face values |
| edge agree ignores disagreement | 1 | agree rules (with bool layers a disagreement is always an absence, so only the direct rule test sees it) |

Not checked: no frames (Core only; T-257 draws it); a vertex with holes around it beyond the refusal; speed.
