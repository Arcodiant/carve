---
description: >-
  rotate turns vertices, edges or faces about an axis by an angle in degrees and scale scales them per axis, both about a pivot (default the selection's bounds centre), keeping every id as move does
---
# T-210 — Rotate and scale about a pivot

**Status:** Done

**Pri:** P1

**Milestone:** M-10

**Batch:** — (standalone)

**Depends on:** — (none)

**Verify:** core-unit, server-unit, scenario-replay

## Goal

An agent turns and scales part of a mesh about a pivot, picking vertices, edges and faces as `move` does, with every
id kept.

## Scope

- **Core, `MeshEdits.Rotate` and `MeshEdits.Scale`** (in `src/Carve.Core/MeshEdits.cs`, beside `Move`). They take the
  same union of vertices, edges and faces as `Move`, with each vertex counted once, and write positions only, through
  `mesh.Edit(movedVertices:)`. That keeps ids, face loops, UVs, seams, groups and weights exactly as `move` keeps them.
  - **The pivot** is a point, or by default the centre of the axis-aligned bounds of the vertices being moved. It is
    in the mesh's own space, which is the part's space in a part tree.
  - **rotate:** `axis` is `"x" | "y" | "z"` or a non-zero `[x, y, z]`, normalised. `angle` is in degrees, by the right
    hand: a positive angle turns counter-clockwise seen from the axis's tip looking at the pivot. Work it in `double`.
    **A multiple of 90° about x, y or z is exact**: sin and cos come from a table, so 90° about Z puts (1, 0, 0) on
    (0, 1, 0) bit for bit. The wheel (T-215) depends on that.
  - **scale:** `by` is one number, or `[sx, sy, sz]`, each > 0. A factor ≤ 0 is refused, and the message names
    `mirror` for flipping (decided at planning).
- **Refusals** follow `Move`'s rules, every problem named by element, the mesh unchanged: nothing listed, an unknown
  id, a pair that is not an edge, a zero or non-finite axis, an angle that is not finite or is a multiple of 360, every
  factor 1 ("nothing would change"), a factor ≤ 0, a non-finite pivot, and a result that folds a face (the bow-tie
  check `move` already has).
- **Server, `src/Carve.Server/RotateTool.cs` and `ScaleTool.cs`** (new), tools `rotate` and `scale`. They have move's
  arguments, with `by` replaced as above, plus `pivot` and `mesh`. They return move's report, `moved` included, and
  carry `PartSpaceText`. Register both in `CarveServer.AddTools` after `move`.
- **Owns `MeshToolSupport`'s new argument readers**: `Axis` (a letter or a vector) and the optional `Pivot`. T-212 uses
  them.
- **Descriptions**: each at most 3,686 characters, with one worked example on define_mesh's unit cube, run as written
  by a test. For example, the top face turned 45° about y with the default pivot, and the cube scaled by
  `[2, 1, 1]` about `[0, 0, 0]`.
- **Tests** (`tests/Carve.Core.Tests/RotateScaleTests.cs`, `tests/Carve.Server.Tests/RotateScaleToolTests.cs`):
  - by hand on the cube, and on a non-axis-aligned, concave input (an L-block turned about `[1, 1, 0]` by 30°; the
    M-5 lesson);
  - the default pivot, and quarter turns exact;
  - rotate by θ then −θ back within 1e-6; scale then 1/scale back within 1e-6;
  - ids and every layer unchanged, a morph-targeted mesh included;
  - the non-planar warning fold as move gives it;
  - every refusal, and the worked examples.
- **`README.md`**: both tools, with a worked call each.

## Notes

- **Decided at planning (2026-11-25, by the person):** axis and angle in degrees; scale > 0 only, a negative factor
  refused naming mirror. Recommended by me: the pivot defaults to the selection's bounds centre (not the origin).
- **Decided by the person (2026-11-28):** a morph target's deltas are kept as they are by default, as `move` keeps
  them; an optional parameter, `transform_targets` (boolean, default false, on both tools), turns (rotate) or scales
  (scale) the moved vertices' deltas with them.
- **Design-heavy:** the `axis` and `pivot` argument forms are a public API, which T-212 reuses and later tools will
  copy. Write them into `### As built`.
- Compare in float where the store holds float (B-1). Parse numbers culture-invariant.
- New tools: re-take the tools/list digests for the added entries only, and ask if an existing entry would change.

### As built

Built on Opus 5.5.

- **Core** (`src/Carve.Core/MeshEdits.cs`): `Rotate(mesh, vertices, edges, faces, Vector3 axis, double angle, Vector3? pivot = null, bool transformTargets = false)`
  and `Scale(mesh, vertices, edges, faces, Vector3 by, Vector3? pivot = null, bool transformTargets = false)`. `Move`,
  `Rotate` and `Scale` now share one private body, `Reposition` (the union, each vertex once; argument problems refuse
  before any edit; unknown ids named beside what `Create` refuses; a call that changes no float is refused). Move's
  messages and order are unchanged (`MoveTests`, `EditRefusalTests` pass as they were). The turn is a Rodrigues matrix
  in double (`Turn`); a multiple of 90 takes (cos, sin) from a table, so quarter turns about x, y, z are bit-exact.
- **The `axis` form (public API, for T-212 and later tools):** `"x" | "y" | "z"` (lowercase), or `[x, y, z]` of any
  non-zero finite length, normalised by Core. Reader `MeshToolSupport.Axis(name, value, errors)` returns a `Vector3?`
  (a letter becomes the unit axis; an array is read by `Vec3`); schema `MeshToolSupport.AxisSchema(description)` (a
  `oneOf` string enum / 3-number array). A zero or non-finite vector is Core's refusal on element `axis`.
- **The `pivot` form (public API):** optional `[x, y, z]` in the mesh's own space (the part's in a part tree). Reader
  `MeshToolSupport.Pivot(value, errors)`: null when absent, which Core takes as the centre of the axis-aligned bounds of
  the vertices being moved (computed in double from the float positions); schema `MeshToolSupport.Vec3Schema(description)` (also serves `size` and `centre`).
  A non-finite pivot is Core's refusal on element `pivot`.
- **Morph targets (the person, 2026-11-28):** `transform_targets` (boolean, default false) on both tools. Default: deltas
  kept as `move` keeps them. True: each moved vertex's delta is mapped by the linear part (R·d, or s∘d); unmoved
  vertices' deltas are kept.
- **Refusal elements:** `vertices, edges, faces`, `vertices[n]`, `edges[a-b]`, `faces[n]`, `axis`, `angle` (non-finite,
  a multiple of 360 including 0, or a turn that moves no vertex), `by` (every factor 1, or a scale that moves no vertex),
  `by[k]` (a factor ≤ 0 naming mirror, or non-finite; a single number is read as three equal factors, so a bad one is
  named three times), `pivot`, and the bow-tie refusal from `mesh.Edit`.
- **Server:** `RotateTool.cs`, `ScaleTool.cs`, registered after `move` in `CarveServer.AddTools`. Descriptions fit
  under 3,686 (no help entry needed); each worked example (top face 45° about y; cube by `[2,1,1]` about the origin) is
  run by `RotateScaleToolTests`. Journalled through `MeshToolSupport.Create<T>` as every mesh tool is.
- **Tests:** `tests/Carve.Core.Tests/RotateScaleTests.cs`, `tests/Carve.Server.Tests/RotateScaleToolTests.cs`; rows added
  to `VerbosityToolTests.Tools`, `PartToolsListTests` part-space list, `ToolHarnessTests` count 50 → 52 after the rebase
  onto T-209's `primitive` and T-211's `mirror`. Replay: `rotate` and `scale` in `EveryToolStage.ModelChanging`,
  one call each on the cube after its move; `scenario-replay` added to `Verify`.
- **README:** `rotate` and `scale` bullets with a worked call each beside `delete`, and both added to the `verbosity`
  and `moved` lists.
- The tools/list digests were retired (PartToolsListTests' note, T-197), so none was re-taken.
- **Reading taken on `scale`'s single number:** `by: 0` (or any single number ≤ 0) is read as three equal factors and
  refused once per axis, naming `by[0]`, `by[1]` and `by[2]`, each with the `mirror` pointer. Kept as built.
- Rebased onto `origin/milestone/M-10` (T-209, T-211): the clashes in `CarveServer.AddTools`, README, `EveryToolStage`,
  `PartToolsListTests` and the `ToolHarnessTests` count were unions of both lists; `rotate` and `scale` sit after
  `move`, before `mirror`. `verify` passed after the rebase. Built and finished on Opus 5.5 across two sessions.
