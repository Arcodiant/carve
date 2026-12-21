---
description: >-
  Conform.Apply also projects each vertex to the nearest point of the target's surface, and reports the deepest sag of the conformed edges and faces against the offset surface, warning when one sinks past the target
---
# T-382 — Conform to the nearest surface point, and the sag between conformed vertices

**Status:** Open

**Pri:** P1

**Milestone:** M-50

**Batch:** — (standalone)

**Depends on:** T-381

**Verify:** core-unit

## Goal

`Conform.Apply` takes each selected vertex to the nearest point of the target's surface as well as along a
direction. Every conform reports how far its straight edges and faces sag between the conformed vertices, so an
agent knows when a strip needs more vertices to follow the curve.

## Scope

- **Nearest mode** in `src/Carve.Core/Conform.cs`, on T-381's API. Read its `### As built` first.
  - With `Nearest` true, each vertex's hit is the nearest point of the placed target's surface to the vertex's
    world position.
  - A hit must be within `MaxDistance`, or the vertex is a miss. Misses follow T-381's rules.
  - Ties go to the lowest face id, then the lowest triangle.
  - The normal at the hit is T-381's shading normal, interpolated at the nearest point's barycentric weights. The
    nearest point may lie on an edge or a corner.
  - The new position is `hit + Offset × normal`, as along a direction.
  - Reuse the bounding tree `Measure` builds for distances (`MeasureGap`, the placed part's index). Pruning must
    keep the search under about 10 ms for 1,000 vertices on the CRT face's glass (about 700 faces). If no tree can
    be reused cleanly, add one beside `RayCaster` in `Carve.Core.Baking` and say so.
- **Sag**, reported by every conform, in either mode.
  - **What is sampled.** Every edge of `mesh` whose two ends were both conformed in this call, at its midpoint. Every
    live face whose corners were all conformed in this call, at its centroid: the mean of its corners.
  - **Each sample's sag** is the offset minus the sample's signed distance to the placed target surface. The signed
    distance is to the nearest surface point, positive on the side its shading normal points.
  - **The result's `Sag`** is the largest sag over the samples and where it is (`edge [a, b]` or `face f`). It is
    0 or less when the surface curves away, which is the common convex case for a negative offset.
  - **A warning** when any sample's signed distance is below 0: it lies behind the target surface. The warning names
    the worst sample and the count, and says to add vertices first (`tessellate` with a `max_edge`, or `loop_cut`),
    then conform again.
  - Sag is measured on what the call is about to write. With misses allowed, edges with a missed end are not
    sampled.
- **Tests,** in `tests/Carve.Core.Tests/ConformTests.cs`, unit tier.
  - **Nearest on a flat target.** A tilted grid above a flat quad lands on the plane at the offset, each vertex
    straight below itself along the plane's normal.
  - **Nearest on a smooth sphere** at a fine tessellation. Each vertex lands at the offset along the interpolated
    normal at the nearest point, worked in the test. The true distance to the sphere is the offset within 1e-6.
  - **Nearest on a box's convex edge and corner** (flat). A vertex out past the corner lands on the corner. The tie
    rule holds.
  - **Placed parts:** the nearest point works in world space (rotated and scaled parts, as in T-381).
  - **Misses by `MaxDistance`** in nearest mode, just in and just out.
  - **Sag worked by hand** on a sphere of radius R at offset o. An edge of chord L between two conformed vertices
    has midpoint distance √((R+o)² − L²/4) − R from the sphere. Hold the reported sag to o minus that within 1e-7.
    Hold that against the probe's numbers on the CRT face's dome (R ≈ 2.8145 m, L = 0.05: about 0.111 mm).
  - **The warning:**
    - a coarse strip (100 mm edges) on that sphere at offset 0.0002 warns and names the worst edge;
    - at 10 mm edges it does not warn.
  - **Breaks**, each shown failing, in a table under `### As built`. For example: the centroid left out, distance
    taken unsigned, the nearest point's normal taken as the face normal on a smooth target.
- **Timing.** The nearest search on 1,000 vertices against the glass, if it is unit tier, stays well under 1 s. A
  timed budget goes to `core-timing` (Release, alone), never to `core-unit`.

## Notes

- **Ruled by the person at planning (2026-12-20):**
  - no subdivision. The sag is reported, with a warning past the surface, naming `tessellate` and `loop_cut`;
  - nearest mode is one of the two modes, exactly one given;
  - the offset follows the shading normal.
- **Design-heavy, and the result fields are a public API.** T-383 serves them. The nearest search and the sag
  definition are decisions others build on: use Opus.
- A different sag definition, a tolerance looser than above, or a sampling rule not listed here goes back to the
  person.
- **Shared files.** This task extends T-381's `Conform.cs` and `ConformTests.cs`. Nothing runs beside it.
- **Write under `### As built`, for T-383:**
  - the result's `Sag` shape;
  - the warning's exact text;
  - the nearest mode's tie rule;
  - the timings measured.
