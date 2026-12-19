---
description: >-
  MeshSolidify gives a mesh an even wall by a thickness and an offset from -1 (inward) to 1 (outward), with rims at its open edges, written on the atomic edits
---
# T-313 — Solidify in the Core

**Status:** In Progress

**Pri:** P1

**Milestone:** M-14

**Batch:** — (standalone)

**Depends on:** T-254

**Verify:** core-unit

## Goal

`MeshSolidify.Solidify(mesh, thickness, offset)` turns a surface into a wall of even thickness: a sheet becomes a plate, an open strip a mudguard, and a closed box a hollow box. It is written on M-39's atomic edits alone.

## Scope

- **Core, `src/Carve.Core/MeshSolidify.cs`** (new, public): `EditResult Solidify(PolygonMesh mesh, float thickness, float offset)`, over the whole mesh (the person, 2026-12-15):
  - **thickness** > 0, in metres: the distance between the two shells;
  - **offset**, -1 to 1: where the wall lies against the original surface. -1 builds wholly inward (against the face normals, so the original surface stays the outside), 1 wholly outward, 0 centred;
  - **even**: each shell's faces lie in planes parallel to the originals, each moved along its own normal by exactly its share of the thickness, as `extrude` places a cap. A vertex goes where its faces' moved planes meet (the least-squares point where more than three meet, or where they are near parallel). Write the rule down;
  - **ids** (D-1): every original vertex and face keeps its id. With `offset` other than -1 the original shell moves, and the moved vertex keeps its id and its corner UVs (T-71's decision 3). Appended after: the second shell's vertices, in vertex order; its faces, in face order, wound the other way; then one rim quad per open edge, in edge order. A closed mesh has no rims and becomes two shells (hollow);
  - **layers** (the person, 2026-12-15, *copy + hard lip*):
    - each second-shell face copies its source face's colour, material, groups and corner UVs (corner for corner, in reversed order);
    - a rim quad takes its face's colour, material and groups, and is unmapped;
    - the second shell copies the original's hard marks and seams, edge for edge;
    - both long edges of every rim (where it meets each shell) are hard;
    - weights and morph targets follow T-71's rules: a second-shell vertex is an `Offset` of its source.
- **Refusals**, each by element, the mesh unchanged:
  - thickness not finite, or 0 or less;
  - offset not finite, or outside -1 to 1;
  - a face with holes (`faces[n]`; the implementer's default, open to loosening);
  - a non-manifold edge (`edges [a, b]`);
  - a thickness that would fold a shell (a moved face's area changing sign, or a vertex's planes too near parallel), naming the element and the largest thickness that fits.
- **Tests, `tests/Carve.Core.Tests/SolidifyTests.cs`** (`unit`):
  - a single quad at thickness 0.1 and offsets -1, 0 and 1, worked by hand: a closed box of 8 vertices and 6 faces, each face's position, the rims hard, `MeshHealth` clean;
  - the mudguard strip (the arc of T-314's sample: radius 0.46, 15 to 165 degrees in 8 quads, z -0.11 to 0.18) at thickness 0.03 and offset 1: every inner and outer point at its radius within 1e-5, closed, 4 rim runs;
  - a unit cube at thickness 0.1 and offset -1: hollow, 16 vertices, 12 faces, two shells, inner faces at 0.1 from the outer;
  - a bent L-strip whose crease is 90 degrees: the wall even on both legs (each face's plane distance exactly the thickness);
  - the layer rulings: colours, groups and materials copied, UVs copied reversed, rims unmapped and hard, hard marks and seams copied, weights and targets carried;
  - every refusal, the turned copy within 1e-5, and determinism;
  - **the atoms-only rule**, as T-255's: a test fails if `MeshSolidify.cs` names `PolygonMesh.Edit`, `PolygonMesh.Create`, `EditProvenance` or `EditResult.From`.

  Show each check failing on a planted mistake, in a table.
- **Measure** for D-8: its lines, atom calls against geometric decision and refusal text, in `### As built`.

## Notes

- **Design-heavy**: a new edit, and the first M-14 one on the atoms. Run it on the strongest model.
- **Bound by:** the rulings above (2026-12-15). A case they do not settle goes back to the person. Examples: a vertex where the moved planes do not meet in a point, or a closed mesh at offset 0.
- **Write down for T-314** in `### As built`: the `EditResult` fields (the second shell's vertex and face blocks, the rims) and the refusal texts.
- Files owned: `MeshSolidify.cs`, `SolidifyTests.cs`. If the atoms need an addition (as T-255 added edge origins), it goes in `MeshEditor.cs` or `EditProvenance.cs`. T-311 and T-312 do not touch those, and a conflict that only adds keeps both sides.
- Runs beside T-311: separate files.
- Run `finish` from outside the worktree.

### As built

Run on Sonnet 5.5 (`claude-sonnet-5-5`), one agent (the Notes asked for the strongest model; the call was the dispatcher's).

**What is there.** `src/Carve.Core/MeshSolidify.cs` (new, public: `MeshSolidify.Solidify(PolygonMesh, float thickness, float offset)`) and `tests/Carve.Core.Tests/SolidifyTests.cs` (`unit`, 22 cases). No tool, help entry or README change: nothing an agent can reach changes. **One atom added**: `MeshEditor.MarkEdge(a, b)`, recorded as `EditProvenance.Mark` / `EdgeMarks`; an `EdgeLayer<T>` with the optional `marked:` value gives every marked edge of the edited mesh that value after its other rules (`Hard` gives `true`, `Seams` has none). It is the only way to make an existing edge hard whatever it was (`EdgeFrom` only agrees what its sources have); no existing edit calls it, so every edit golden is untouched.

**The rule (placement).** Along each face's own normal the wall spans `(offset-1)/2*thickness` (second shell) to `(offset+1)/2*thickness` (the original shell, ids kept). Each shell's faces lie in the original plane moved by that share. A vertex moves by `P*share`, `P = N+ * (sum of the distinct unit normals)`, `N = sum n nT` over the distinct normals (within 1e-6 of equal is one plane), `N+` the pseudo-inverse by a 3x3 Jacobi eigen-decomposition (eigenvalues under 1e-9 dropped). One plane: `n`; two: their meeting line; three: their point; more: least squares. So a mitre stands `share / cos(half the angle)` out: the mudguard's interior corners stand 0.46 + 0.03/cos(9.375 degrees) from the axis, not 0.49; its second shell stays at 0.46 exactly and every moved face is exactly 0.03 from its original plane. A closed mesh at offset 0 is not special (the original shell stands +t/2 out, the second shell -t/2 in); offset 1 on a closed mesh puts the original shell outermost and the cavity at the old surface.

**Ids and `EditResult`** (for T-314). Original vertices and faces keep their ids. `MovedVertices`: the originals moved (empty at offset -1). `NewVertices`: the second shell, one per vertex some live face uses, in vertex order (a vertex no face uses gets no copy). `NewFaces`: the second shell's faces in face order (`[c0, c(n-1), ..., c1]` of the mapped corners), then one rim per open edge in ascending `(lo, hi)` order, `[a, a', b', b]` with a to b as the face runs it. So for `n` live faces: shell faces are `NewFaces[0..n)`, rims the rest. A closed mesh has no rims. `Deleted` is empty. Second-shell vertex `k` is `NewVertices[k]`; copy of face `f` is `NewFaces[index of f among the live faces]`.

**Refusals** (element: message; mesh unchanged, all found at one stage reported together; stages: numbers and structure, then planes, then folds):
- `thickness`: `{t} is not a thickness: give a finite distance above 0`
- `offset`: `{o} is not an offset: give a number from -1 (inward) to 1 (outward)`
- `faces`: `the mesh has no faces to give a wall`
- `faces[n]`: `has holes: solidify does not wall a face with holes`
- `edges[a-b]`: `is on {k} faces[ that wind the same way along it]: solidify walls an edge on one face or on two that agree`
- `faces[n]`: `has no area, so no side to thicken`
- `vertices[n]`: `its faces' planes are too near parallel to meet at a corner of the wall, which would run far off: no thickness fits here` (the weakest direction of `N` under 1e-4, about 0.8 degrees between two planes)
- `faces[n]`: `a thickness of {t} folds the wall here (an edge of it would turn back on itself): the largest thickness that fits is {x}`: a moved edge whose direction reverses (dot with the original at most 1e-6 of its squared length), in either shell; every folded face is named; `x` is found by 40 bisections and rounded down to 4 figures (a unit cube at offset -1 gives 0.4999, true limit 0.5). Shortcut: assumes the wall folds once going up from 0.

**Departures from the spec, for the person to confirm.** (1) The second shell's vertices are a one-term `Blend` of their source, not an `Offset`: `LayerRules.BlendWeights` gives an `Offset` vertex no weights (an extrude's ring), so a rigged mesh's inner shell would be unweighted, while the spec's tests say weights are carried. A one-term blend carries weights and morph deltas exactly. (2) `MeshHealth` calls the cavity of a hollow closed mesh `inside-out` (it does not nest shells): the hollow cube's only problem, asserted in its test; T-314 should expect it from `check`. No engine need.

**Tests** (22): a quad at offsets -1, 0, 1 (positions, loops, ids, 8 hard edges, volume 0.1, `MeshHealth` empty); the mudguard (36 vertices, 34 faces, radii and plane distances, 8+8+1+1 rims, health empty); unit cube hollow at 0.1/-1 (16 vertices, 12 faces, inner 0.1 in, volume 0.488); the bent strip at offset 0 (every face of both shells exactly 0.05 off its plane, the crease vertex at (0.95, 0, 0.05)); layers (colour, material, groups, reversed UVs, unmapped rims, hard and seam copies, lips, weights, targets); a soft edge stays soft; the turned copy within 1e-5; equal bytes twice; each refusal; the atoms-only rule.

**Planted mistakes** (each run, then reverted):

| mistake planted | tests that failed |
|---|---|
| shell shares swapped (outer uses `offset-1`) | 9: quad x3, cube, bent strip, mudguard, layers... |
| rim lips not marked | 4 (quad x3, layers) |
| second shell not reversed | 4 (quad x3, cube) |
| a vertex moved by its first plane only | 5 (bent strip, cube, fold, mudguard...) |
| fold never detected | 1 (the fold refusal) |
| rim given corner values (`Position`) | 1 (layers) |
| second shell's edges not copied (`EdgeFrom` removed) | 2 (soft edge, layers) |
| `PolygonMesh.Create` named in `MeshSolidify.cs` | 1 (the atoms-only rule) |

**Measure for D-8.** `Solidify`: 94 non-blank, non-comment lines; 9 are atom calls (`new MeshEditor`, `Place`, `Blend`, `AddFace` x2, `EdgeFrom`, `MarkEdge` x2, `Commit`), about 15 are refusal text and its bookkeeping, the rest (about 70) geometric decision (the layout of shares, the fold test, the loop mapping). Its helpers `Mitre` (the planes rule, 36 lines) and `RoundDown` are pure geometry. The atoms caught nothing while writing it (no atom refusal fired), but the layers did: the first run showed the missing weights above.

**Not checked.** No capture review (Core only, no frames). `MarkEdge` has no test of its own beside the solidify ones (its refusals of a dead vertex and `a == b` are untested). Speed.
