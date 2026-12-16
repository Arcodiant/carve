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
