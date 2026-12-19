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
