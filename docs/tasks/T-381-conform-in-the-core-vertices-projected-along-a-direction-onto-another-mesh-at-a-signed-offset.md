---
description: >-
  Conform.Apply in Carve.Core projects a mesh's selected vertices along a direction onto another placed mesh, at a signed offset along the target's shading normal within a maximum distance, refusing with the model unchanged when any vertex misses unless misses are allowed
---
# T-381 — Conform in the Core: vertices projected along a direction onto another mesh at a signed offset

**Status:** Open

**Pri:** P1

**Milestone:** M-50

**Batch:** — (standalone)

**Depends on:** — (none)

**Verify:** core-unit

## Goal

`Carve.Core` can lay a mesh's selected vertices onto another mesh along a direction, at a stated signed gap above
its surface, where the two meshes sit in the model. A vertex that finds no surface is named. Unless misses are
allowed, such a call changes nothing.

## Scope

- **`Conform`** in `src/Carve.Core/Conform.cs` (a new file). Its entry point is `Conform.Apply(Model model, string mesh,
  IReadOnlyCollection<int> vertices, ConformOptions options)`.
  - It returns the moved mesh's new geometry as the other edits do (`EditResult`, with `moved`).
  - It also returns `Misses` (ascending vertex ids) and `Gap` (the smallest and largest offset actually achieved,
    measured as below).
  - Name the result and options types as fits the Core. Write them under `### As built`.
- **Options.**
  - `Target`: the mesh or part projected onto.
  - `Direction`: a vector, in `mesh`'s own local space, like every coordinate argument (`PartTexts.PartSpace`).
  - `Nearest`: a bool. T-382 builds it; here it is refused as "not yet". Exactly one of `Direction` and `Nearest`
    is given.
  - `MaxDistance`: world metres, over 0.
  - `Offset`: signed world metres.
  - `AllowMisses`: a bool, default false.
- **Where things are.** Both meshes are taken as the model places them. This is `Measure`'s rule: the live geometry
  of each part (`Model.Shown`), placed by `Model.WorldTransform`. A model without a part tree has every mesh at the
  identity.
  - `mesh` must be a part with geometry and not an instance. This is the rule `move` follows. Moving an owner moves
    its instances, as every edit does.
  - `target` may be an instance. It must have geometry and must not be `mesh` itself.
  - The direction goes to world space by `mesh`'s placement and is normalised.
  - Each moved vertex goes back to `mesh`'s local space by the inverse placement. Use double where a round trip
    would lose more than 1e-7 m.
- **The hit, along a direction.** Take the line through the vertex's world position along the direction. Use it
  both ways (ruled 2026-12-20).
  - The hit is the nearest one either way at a distance of at most `MaxDistance`. Forward wins a tie.
  - Both sides of a face count.
  - Reuse `Carve.Core.Baking.RayCaster` (`CastAll`). Do not write a second ray-triangle test.
  - A vertex with no such hit is a miss.
- **The normal at the hit** is the target's shading normal there (ruled 2026-12-20).
  - On a face with corner normals (`Shading.FaceHasCornerNormals`), it is the corner normals from
    `Shading.CornersOf`, interpolated by barycentric weights across the triangle that was hit, then normalised. Hard
    edges are respected because `Shading` already splits there.
  - On a flat face, it is the face normal.
  - It goes to world space by the target's inverse-transpose and is normalised.
  - If M-51 later changes how corner normals are made, this follows it with no change here. Say so in a comment.
- **The new position** is `hit + Offset × normal`, in world space. A positive offset is on the side the normal
  points (the outside of a closed target).
- **Misses.**
  - With `AllowMisses` false, any miss refuses the whole call. The message names every missed vertex as
    `vertices[i]`, ascending. If there are more than 10, it gives the count and the first 10. Nothing changes.
  - With `AllowMisses` true, the hits move, the misses stay bit for bit, and `Misses` lists them.
  - A call where every vertex misses is refused even with `AllowMisses`.
- **Other refusals.** Each throws `ArgumentException` with a message that starts with the argument's name. Each
  changes nothing.
  - An unknown mesh or target, `target == mesh`, `mesh` an instance, either without geometry.
  - An empty selection, an unknown vertex id.
  - A zero or non-finite direction.
  - `MaxDistance` ≤ 0 or non-finite, `Offset` non-finite.
  - Both or neither of `Direction` and `Nearest`.
  - A result where a face would cross itself (a bow-tie). Use the same whole-call check `move` uses, and reuse its
    code.
- **Kept.**
  - Vertex and face ids, counts, UVs, colours, materials, groups, shading and hard edges, and morph targets'
    deltas (as `move` keeps them).
  - Every vertex not selected, bit for bit.
  - The target, bit for bit.
- **Tests:** `tests/Carve.Core.Tests/ConformTests.cs`, unit tier, each under about 1 s. Work every expected number
  by hand in the test, never from the code under test.
  - **A flat quad target** at y = 0, with a 4 × 4 grid above it, along −y at offsets 0.0002, 0 and −0.001. Every
    vertex at y = offset exactly (within 1e-7). The x and z of each vertex unchanged.
  - **Both ways along the line.** A vertex 1 mm below the target surface lands on it, forward or back. A tie goes
    forward.
  - **A smooth sphere target** (`Primitives` sphere, smooth). Vertices projected toward its centre:
    - each lands at the interpolated shading normal × offset from its hit, worked in the test from `Shading.Corners`
      and the barycentric weights;
    - at a fine tessellation, the true distance to the sphere surface is the offset within 1e-6.
  - **The same sphere flat-shaded.** The offset follows the face normal, worked by hand.
  - **A hard edge on the target** (a box smooth with its edges marked hard). A vertex hitting each side gets that
    side's normal.
  - **Placed parts.** The moved part translated, rotated 30° about an axis that is not x, y or z, and scaled 2. The
    target part rotated and scaled non-uniformly.
    - The world gap is the offset in metres.
    - The direction is read in the moved part's own space.
    - An instance target works. An instance as `mesh` is refused.
  - **Misses.** A strip overhanging a small target's edge.
    - Refused: every miss named, ascending. The model is unchanged, compared by `CarveFile.Write` bytes before and
      after.
    - With `AllowMisses`: the hits move, the misses stay bit for bit and are listed.
    - Every vertex missing is refused either way.
    - A hit just past `MaxDistance` is a miss. One just inside is a hit.
  - **Every refusal** in the list above, with its message's leading argument name.
  - **Rotated and concave inputs, not only axis-aligned ones** (the M-5 and M-41 lesson): a target rotated off every
    axis, and an L-shaped target where the line meets two faces.
  - **Kept.** UVs, colours, groups, the target's bytes, the unselected vertices.
  - **Breaks.** For each check above, break the expectation once by hand (for example, offset taken along the
    direction rather than the normal, the face normal used on a smooth target, the line taken forward only, the
    placement ignored). Show it fail, and give the table under `### As built`. A check that cannot fail is not a
    check.

## Notes

- **Ruled by the person at planning (2026-12-20):**
  - the offset follows the target's shading normal;
  - the line is used both ways, nearest hit;
  - partial projection only by the opt-in `AllowMisses`, with misses named;
  - world placement, with the direction in the moved mesh's local space and distances in world metres;
  - no subdivision. T-382 adds the sag report.
- **This task is design-heavy and sets the API** T-382, T-383 and the scenario stages build on. Use Opus. Expect a
  hand-off at the call checkpoint: write the API under `### As built` early, before the tests are complete.
- A rule this scope does not settle goes back to the person rather than landing. That includes any tolerance
  looser than the ones above, a refusal not listed here, and a different reading of "miss". So does a tolerance that
  cannot hold: stop and say so.
- **Shared files.** This task owns `Conform.cs` and `ConformTests.cs`. T-382 extends both after it lands, and nothing
  runs beside it. If a small `Shading` or `Measure` helper must be made `internal` or shared, do it here and say so.
- **No Carve file change.** Conform moves vertices only. Nothing new is stored.
- **Write under `### As built`, for T-382 and T-383:**
  - the signatures (`Apply`, options, result);
  - every refusal's message pattern;
  - how a hit's normal is interpolated (the triangle and weights);
  - the break table.
