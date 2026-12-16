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

### As built

Built on Claude Opus 5.5, as one agent (no hand-off needed).

- **Where.** `src/Carve.Core/Measuring/MeasureGap.cs`, a second half of `Measure` (now `partial`), on T-335's placed parts
  and trees; `Distance`'s operand checks moved into a shared `Pair` (same messages). `Measure.Contact` = 1e-6 m is public.
- **Records** (`MeasureResults.cs`): `PartGap(float Gap, SurfacePoint A, SurfacePoint B)` (A's point where A is now, so
  `B.Point - A.Point` = Gap x the unit axis); `Crossing(SurfacePoint A, SurfacePoint B, float Depth)` (one point on both
  faces); `PartOverlap(int Crossings, IReadOnlyList<Crossing> Pairs, Crossing? Deepest, bool? AInsideB, bool? BInsideA)`,
  pairs distinct by face pair, ordered by A's face then B's, the first 20 listed; a null inside is "not tested (open)".
- **API.** `Measure.Gap(model, a, b, string axis)` (`+x -x +y -y +z -z`, else `axis: 'up' is not one of +x -x +y -y +z -z;
  give one of those or a vector`), `Measure.Gap(model, a, b, Vector3 axis)` (zero refused as `axis: [0, 0, 0] has no
  direction; ...`), both `PartGap?`; `Measure.GapToGround(model, a)` a `float`; `Measure.Overlap(model, a, b)`.
- **Gap.** A triangle pair's touch time is the least of A's corners cast along the axis at B, B's corners cast back at A
  and the nine edge pairs swept (Cramer's rule on `p + u ea + s d = q + w eb`); the two trees are walked pairwise, pruned
  by the interval of s over which the swept boxes meet. A touch up to 1e-6 m behind counts as 0. Crossing (below) moves A
  back by (A's far extent - B's near extent + 1 m) along the axis and subtracts, as the spec suggests.
- **"Already crossing"** for gap is: a crossing face pair, or a vertex or triangle centre of one part strictly inside
  (over 1e-6 m from the surface, winding number >= 0.5) the other where that one is closed. The second clause is needed
  for a cube sunk into one of the same footprint, where no face pierces another (see the question below).
- **Overlap.** Triangle against triangle, pruned by box overlap of the two trees. A pair crosses when an edge of one
  passes through the other and its depth is over 1e-6 m; the depth is how far each triangle reaches past the other's
  plane on its shorter side, the lesser of the two, so coplanar and edge-only contact are 0. Inside: the container must
  be closed (every edge shared by two faces running opposite ways; a closed but inconsistently wound mesh counts as open,
  since a winding number means nothing there); then each vertex and triangle centre is on the surface (decides nothing),
  inside or outside by the generalised winding number (van Oosterom and Strackee); inside = no crossing pair and no point
  strictly outside. Two identical coincident parts are inside each other.
- **Where the exact answer differed from a hand guess.** The cube sunk 0.01 into a wider box, along +y (backing off
  downwards): I guessed -0.01; it is -1.99, since A must pass right through B. The Cab, touching the Chassis, has gap 0
  along +y too (the least s >= 0 at which they touch is 0), where a hand guess says "never meets"; pinned in a test as the
  spec's literal rule. Corner rays alone give 1.08579 for the turned cubes, the edge sweep 0.58579.
- **Cost on the stone room** (throwaway timing test, not kept): 20 x (`Gap` along -y + `Overlap`) between each of 20 parts
  and its nearest neighbour takes 26 to 39 ms (8 of the gaps null). Most is placing and indexing each operand afresh and
  the brute-force winding number (points x triangles). Within T-339's 100 ms, but a third of it; caching placed parts by
  mesh and transform is the lever if T-339 is tight.
- **Tests**: `tests/Carve.Core.Tests/MeasuringGapOverlapTests.cs` (`unit`, 10 cases): the spec's list, plus the sunk cube
  of the same footprint, face and edge contact between cubes, a small cube resting on the closed box's floor, and one
  within a turned cube's bounds but outside it.
- **Break table** (kept, with its script, in `D:\Repos\carve\branches\milestone\M-11\artifacts\T-336\`): 7 planted breaks,
  each failing at least one test: vertex rays only; contact counted as crossing; containment by bounds; an open container
  tested; a crossing gap not backed off; inside points not seen as crossing; a touch within tolerance behind dropped.
- **For the person (not landed as a rule):** a cube sunk 0.01 into one of the same footprint has no piercing face pair
  (its sides lie in the other's sides), so `Overlap` reports 0 crossings and neither inside, though their volumes overlap;
  `clear_of` (T-339) built on `Overlap` alone would call them clear. `Gap` does see it as crossing. Also: a part wholly
  inside a closed one counts as crossing for `Gap` (negative, by how far it must move to leave), not as a positive gap to
  the inner wall.
- **User docs**: nothing needed to change; no tool reaches a user until T-338.
- No engine need.
