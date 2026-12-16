---
description: >-
  The Core measures between placed parts: a ray cast through the model, the shortest distance between two parts with its nearest points, and the clearance from a part to its nearest neighbour
---
# T-335 — Measuring in the Core: world-space parts, rays, distance and clearance

**Status:** In Progress

**Pri:** P1

**Milestone:** M-11

**Batch:** — (standalone)

**Depends on:** — (none)

**Verify:** core-unit

## Goal

`Carve.Core` can measure between parts as the model places them: cast a ray and list what it hits, give the shortest
distance between two parts with the two nearest points, and give a part's clearance to its nearest neighbour. These
are the queries T-336, T-338 and T-339 build on.

## Scope

- **Placed geometry.** A new folder `src/Carve.Core/Measuring/`, engine-free. An operand is a part name (each part's
  *live* geometry, `Model.Shown`, placed by `Model.WorldTransform`, so an instance measures as its source placed
  where it is), or, in a model with no part tree, a mesh name at identity. Make `Model`'s private `Occurrence` walk
  public (or add a public `Occurrences()` beside it) rather than placing meshes a second way. Never a kept level.
- **Errors**, each naming its argument: an unknown name, an empty part (no geometry, `"part Axle_F has no
  geometry"`), the same part as both operands where two are needed.
- **A placed part's index.** Reuse `Baking/RayCaster.cs` (its BVH, `Intersect`, `Cast`) over the part's mesh placed
  in world space with `Model.Join`; do not write a second BVH. Widen `RayCaster` only where it must (for example to
  return every hit along a ray, or the face normal).
- **Ray** `Measure.Ray(model, origin, direction, reach, ignore)`: every hit, nearest first, each
  `(Part, Mesh, Face, Distance, Point, Normal, Front)`, where `Front` says the ray met the face's front side (the
  caster hits both sides). `direction` is normalised; a zero vector is refused. `ignore` lists parts to skip.
- **Distance** `Measure.Distance(model, a, b)`: the exact shortest distance between the two placed surfaces, with
  the nearest point and face on each, worked over triangle pairs (vertex-triangle and edge-edge), pruned by the
  BVHs. Touching or crossing surfaces give 0.
- **Clearance** `Measure.Clearance(model, a)`: the nearest other part with geometry, its distance and the two
  points; ties broken by part order (pre-order). A model with one part answers null.
- **Records** for each result in `Measuring/`, plain and immutable, with no server types, so T-338 serialises
  them and T-339 reads them.
- **Tests** in `tests/Carve.Core.Tests/MeasuringTests.cs` (`unit`), each worked by hand first:
  - two unit cubes 0.5 apart on x: distance 0.5, points on the facing faces;
  - a cube turned 45 degrees about y beside an upright one: the edge-to-face case, and a skew edge-edge case;
  - crossing cubes and touching cubes: 0;
  - a part under a parent with rotation and scale: the distance uses the placed vertices;
  - the rover (`samples/rover.carve`): `Wheel_FL` to `Chassis` is 0.02 (wheel inner face z = 0.62, chassis side
    z = 0.6); `Clearance(Wheel_FL)` names `Chassis` at 0.02; a ray from (0.5, 2, 0) along -y hits `Cab` at
    distance 0.6 first (Cab top y = 1.4) and then `Chassis`; the same ray with `ignore: [Cab]` meets `Chassis`
    first at 1.2;
  - every error above;
  - a break table: each new check shown failing against a deliberately wrong implementation (for example the
    nearest point taken from the vertices only), kept in the milestone's evidence folder.

## Notes

- **Decided at planning (2026-12-15), by the person:** operands are parts in world space (a mesh's name in a model
  without parts); tolerances are absolute metres; distance is surface to surface, 0 when touching or crossing.
- Design-heavy, and it decides the public records and the placed-geometry path that T-336, T-338 and T-339 build
  on: Opus, planned as two agents if it nears the call checkpoint (the API and distance, then ray and clearance).
- Write down in `### As built` the record shapes, the `RayCaster` changes, and the cost of indexing the stone
  room's 116 parts (T-339 must re-check after every edit within 100 ms, so say whether indexes need caching by mesh
  content).
- Shared with T-337 (same wave): `Model.cs`. This task only adds a public walk; T-337 threads a field through the
  constructors. A conflict keeps both sides.
- `RayCaster` is used by `bake` and `Carve.Graphs`: every bake must stay byte for byte (`core-unit` and
  `graphs-unit` hold them); ask before changing any expected bake.
- A rule the spec does not settle, or a check this would loosen, goes back to the person rather than landing.

### As built

Built on Claude Opus 5.5, as one agent (no hand-off needed).

- **Placed geometry.** `Model.Occurrence` is now public, and `Model.Occurrences()` (public, no arguments) returns the
  cached live walk `Combined` uses: pre-order, each part with geometry at its world transform, an instance as its
  source's, empties left out, never a kept level. `Measure` places each operand with `Model.Join([(mesh, world)])` and
  indexes it with a `RayCaster` of its own. A model without a part tree needs nothing extra: every mesh is already a
  plain part at the identity. Mirroring scales are refused by `Model.WithPart`, so no winding flip is needed.
- **Records** (`src/Carve.Core/Measuring/MeasureResults.cs`), immutable, `System.Numerics` only:
  `CastHit(string Part, string Mesh, int Face, float Distance, Vector3 Point, Vector3 Normal, bool Front)`,
  `SurfacePoint(string Part, int Face, Vector3 Point)` and `PartDistance(float Distance, SurfacePoint A, SurfacePoint B)`.
  `Clearance` returns a `PartDistance?` whose `B.Part` is the neighbour, rather than a fourth record.
- **API** (`src/Carve.Core/Measuring/Measure.cs`): `Measure.Ray(model, origin, direction, reach, ignore?)`,
  `Measure.Distance(model, a, b)` and `Measure.Clearance(model, a)`. Refusals are `ArgumentException`s whose message
  starts with the argument: `a: no part named 'Q'; the parts are ...`, `a: part Axle_F has no geometry`,
  `b: 'A' is a as well; a distance is between two different parts`, `ignore: no part named ...`,
  `direction: [0, 0, 0] has no direction; ...`. Two more that the spec does not list but that guard the boundary:
  `reach` must be above 0, and `origin` must be finite. A face met twice by one ray, on the diagonal between its own
  triangles, is listed once (same part, same face, within 1e-6 m). The normal is the hit triangle's, placed; `Front` is
  the ray running against it. Equal ray distances order by part order, then face id.
- **Distance** walks the two parts' trees together (box-to-box gap prunes against the best so far; the bigger box splits;
  the nearer child pair first) and, per triangle pair: 0 when an edge of either passes through the other; else the least
  of each corner to the other triangle (Ericson 5.1.5) and the nine edge pairs (Ericson 5.1.9). Float throughout. Of
  equal pairs, the first met is kept, so "the points on the facing faces" of two parallel faces are one valid pair, not
  a set.
- **`RayCaster` changes**, additive only: `CastAll` (every hit within reach, unsorted), `Corners(triangle)` (by the
  original triangle index, through a new inverse of the leaf order), and four `internal` tree accessors (`IsLeaf`,
  `Children`, `BoundsOf`, `TrianglesOf`) for the closest-pair walk. `Cast`, `Intersect` and the build are untouched;
  `core-unit` and `graphs-unit` pass, so every bake stays byte for byte.
- **Cost on the stone room** (116 parts, 111 drawn, 1,428 triangles; a throwaway timing test, not kept): placing and
  indexing every part takes 7 to 9 ms, one `Clearance` 7 to 9 ms (it places every part), 20 `Distance` calls 5 ms in
  all. So T-339's 20 relationships fit well within 100 ms without caching, if each relationship measures only its own two parts.
  If a relationship needs a whole-model query (a `Clearance` each), 20 of those would be about 160 ms, and the indexes
  should then be cached by mesh content and world transform.
- **Tests**: `tests/Carve.Core.Tests/MeasuringTests.cs` (`unit`, 16 cases): the spec's list, plus a corner-to-face
  case (a cube on its corner over the inside of a face, off its diagonals: an edge-to-face case alone is also found by
  the edge pairs through the face's diagonal) and a rod through a cube (crossing where no corner or edge meets, which
  the corner and edge cases alone miss).
- **Break table** (kept, with the script that plants each break, in
  `D:\Repos\carve\branches\milestone\M-11\artifacts\T-335\`): every one of 13 planted breaks fails at least one test:
  vertices only; no corner-to-triangle; no edge pairs; no edge-through-triangle; world transform ignored; ray hits not
  de-duplicated; not sorted; `ignore` not applied; front flipped; clearance ties kept last; same part allowed; empty
  part not refused; over-eager box pruning.
- **Not covered**: a mesh whose faces are all deleted (placed with no triangles) is refused by the same branch as an
  empty part, but no test builds one.
- **User docs**: nothing needed to change. No tool, argument or output reaches a user until T-338.
- No engine need.
