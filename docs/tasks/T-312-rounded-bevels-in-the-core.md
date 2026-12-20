---
description: >-
  MeshBevel takes segments 1 to 8: more than one makes a quarter-circle round, with a quad patch where three bevelled edges meet and n-gon rings at other corners
---
# T-312 — Rounded bevels in the Core

**Status:** In Progress

**Pri:** P1

**Milestone:** M-14

**Batch:** — (standalone)

**Depends on:** T-311

**Verify:** core-unit

## Goal

`MeshBevel.Bevel(mesh, edges, width, segments)` rounds an edge with `segments` 1 to 8. With 1 it is today's chamfer, byte for byte. With more it is a circular round, still written on the atomic edits alone.

## Scope

- **Core, `src/Carve.Core/MeshBevel.cs`**: add `int segments = 1` (1 to 8; anything else is refused, as `segments`):
  - **width** stays M-39's: the distance from the old edge to each rim, in each adjacent face's plane, at right angles to the edge (the person, 2026-11-28);
  - **profile**: a circular arc tangent to both adjacent faces at the rims (a quarter circle where the faces meet at 90 degrees), cut into `segments` equal-angle steps, so the strip is `segments` quads. Every arc point is a `Blend` of the rim points and the old edge point (any point in their plane is an affine blend of them). Nothing is moved, so weights, UVs and targets lerp through T-71's rules. The weights are worked so each point lies on the arc exactly, not on a Bezier;
  - **corners, segments > 1** (the person, 2026-12-15):
    - at a vertex where **exactly 3 bevelled edges** meet and no other edge (a box corner), a patch of quads that rounds the corner. Its three sides are the three strips' ends, and its points lie on the sphere-octant-like surface between the three arcs (the construction is this task's to choose and write down; Blender's "cube corner" grid is the reference);
    - at **every other corner** (T-311's n-gon corners: an unbevelled edge at the vertex, or 2, 4 or more bevelled edges), the strips' ends are closed by **n-gon rings**, one polygon per segment level, stacked in order, documented as such;
    - a 1-edge end and a 2-edge pass-through (T-311) need no patch: the strip ends on the unbevelled edges, and its segment points become split points along them;
  - **layers**: M-39's rulings stand at every segment count (the person, 2026-12-15: *inherit always*):
    - both rims of the strip inherit the bevelled edge's hard or soft mark and its seam. The edges between segments are soft and unseamed;
    - the strip's quads and the corner patch or rings take face values where the neighbours agree, and are unmapped.

    So a soft edge rounded on a smooth mesh gives soft rims, and its neighbours shade bent. That is the ruled outcome, not a fault to fix here.
- **Refusals**: M-39's and T-311's, plus `segments` outside 1 to 8 or not a whole number. The width-too-large refusal applies unchanged (the arc lies inside the rims).
- **Tests, `tests/Carve.Core.Tests/BevelTests.cs`** (`unit`):
  - `segments: 1` gives every T-255 and T-311 result byte for byte;
  - M-39's block at segments 3, worked by hand: counts, the arc points of one edge (each at the arc's radius from its centre within 1e-5, equal angles), the 3-edge corner patch's points, the 2-edge mitre and the 1-edge ends;
  - a unit cube with all 12 edges at segments 2 and 4: 8 corner patches, closed, `MeshHealth` clean, and every patch point within the bounding box shrunk by nothing (no point outside the cube);
  - the T-311 crate corner (3 bevelled and 3 unbevelled edges) at segments 2, with n-gon rings;
  - a 4-edge pass-through at segments 3;
  - the layer rulings at segments 3: hard rims from a hard edge, soft rims from a soft one, soft between segments, weights and targets lerped, unmapped strips;
  - the turned copy within 1e-5, determinism, and every refusal;
  - time: the rover's 16-sided wheel with both tread rims at segments 8, under 1 s.

  Show each check failing on a planted mistake, in a table.
- **Measure** for D-8: `MeshBevel.cs`'s lines added here, atom calls against geometric decision and refusal text, counted as T-253 counts. Put them in `### As built`.

## Notes

- **Design-heavy**: the round and the corner patch are what T-315's tool, T-316's frames and the content rest on. Run it on the strongest model, and plan for a second agent.
- **Bound by:** the rulings above (2026-12-15: segments, no profile argument, any vertex, inherit always) and M-39's (2026-11-28). A corner or layer outcome they do not settle goes back to the person. Examples: the arc where the two faces meet at a reflex angle (a concave edge), or a patch's face values when only two of its three neighbours agree.
- **Write down for T-315** in `### As built`: the `EditResult` fields a tool reports per edge (the strip's faces in order from rim to rim, the corner patch or ring faces), and the refusal texts.
- Files owned: `MeshBevel.cs`, `BevelTests.cs`.
- Run `finish` from outside the worktree.
