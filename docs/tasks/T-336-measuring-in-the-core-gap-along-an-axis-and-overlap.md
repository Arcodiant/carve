---
description: >-
  The Core measures how far one part moves along an axis before it touches another (negative when they already cross) and whether two parts cross or one lies inside the other
---
# T-336 — Measuring in the Core: gap along an axis and overlap

**Status:** In Progress

**Pri:** P1

**Milestone:** M-11

**Batch:** — (standalone)

**Depends on:** T-335

**Verify:** core-unit

## Goal

On T-335's placed parts, the Core answers two more questions exactly: how far part A moves along an axis before it
touches part B, and whether A and B cross or one lies inside the other. These underlie `rests_on` and `clear_of`.

## Scope

- In `src/Carve.Core/Measuring/`, beside T-335's queries and on its placed-part indexes.
- **Gap** `Measure.Gap(model, a, b, axis)`. `axis` is one of `+x -x +y -y +z -z`, or a vector (normalised; zero
  refused).
  - Separated: the smallest s >= 0 for which A moved by s along the axis touches B. It is worked exactly over
    A's vertices cast along the axis at B, B's vertices cast against it at A, and edge-edge sweeps. Vertex rays
    alone miss edge-on-edge contact; a test holds that case.
  - Crossing (they already cross): negative, the distance A must move *against* the axis until it no longer
    crosses B. One exact way: move A back by more than both parts' extent along the axis, take the gap, and
    subtract.
  - Null when A moving along the axis never meets B (their shadows along it do not overlap).
  - Also returns the contact point on each part.
- **Gap to the ground** `Measure.GapToGround(model, a)`: the height of A's lowest placed vertex above the plane
  y = 0 (negative below it). This is what `rests_on` with no `on` uses (T-339).
- **Overlap** `Measure.Overlap(model, a, b)`:
  - **Crossing face pairs**: triangle-triangle intersection, pruned by BVH against BVH. It reports a count, the
    first 20 pairs as (part, face) ids, and the deepest crossing found.
  - **Contact is not crossing.** Coplanar or edge-only touching (the Cab sitting on the Chassis) does not count.
    Surfaces cross only where one pierces the other by more than 1e-6 m.
  - **Containment**: `AInsideB` and `BInsideA`, each tested only when the would-be container is a closed mesh (D-1),
    by the generalised winding number of one of the other's vertices, robust on a shared face. When the container
    is open, the result says `not tested (open)`; it is never reported as false.
- **Tests** in `tests/Carve.Core.Tests/MeasuringGapOverlapTests.cs` (`unit`), each worked by hand first:
  - two unit cubes 0.5 apart on x (A at the lower x): gap 0.5 along +x, null along -x and along +y;
  - a cube sunk 0.01 into another along -y: gap -0.01 along -y;
  - two cubes turned 45 degrees meeting edge to edge;
  - the rover: `Cab` to `Chassis` along -y is 0 (Cab bottom y = 0.8, Chassis top y = 0.8), and so is `Mast`;
    `GapToGround(Wheel_FL)` is 0; `Overlap(Cab, Chassis)` has no crossing pairs (contact only);
    `Overlap(Wheel_FL, Chassis)` has none;
  - a small cube wholly inside a closed box: `AInsideB` true, no pairs; inside an open box (one face deleted):
    `not tested (open)`;
  - a break table in the milestone's evidence folder: each check shown failing against a wrong implementation
    (vertex rays only, contact counted as crossing, containment by bounds).

## Notes

- **Decided at planning (2026-12-15), by the person:**
  - gap is negative when already overlapping, by how far A must back off, and null when A would never meet B;
  - surfaces are always tested for crossing, and inside is tested only where the container is closed; for an
    open container the result says containment was not tested;
  - tolerances are absolute metres.
- The 1e-6 m piercing threshold and "contact is not crossing" are the planner's, from M-9's ruling that coplanar
  contacts between parts are judged by facing. If a case seems to need another threshold, ask the person; do not
  derive one.
- Design-heavy, and it decides what `rests_on` and `clear_of` mean in practice: Opus. It shares T-335's files and
  runs after it.
- Write down in `### As built` the record shapes, the cost on the stone room (T-339's 100 ms budget), and every
  case where the exact answer differed from a hand guess.
- A rule the spec does not settle, or a check this would loosen, goes back to the person rather than landing.
