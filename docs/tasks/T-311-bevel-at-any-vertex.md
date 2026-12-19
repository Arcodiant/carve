---
description: >-
  MeshBevel bevels at a vertex with any number of edges, any of them bevelled: each unbevelled edge gets a point slid along it by the width and the corner closes with an n-gon
---
# T-311 — Bevel at any vertex

**Status:** In Progress

**Pri:** P1

**Milestone:** M-14

**Batch:** — (standalone)

**Depends on:** T-257

**Verify:** core-unit

## Goal

M-39's one-segment bevel (`MeshBevel`, T-255) works at a vertex with any number of edges, any number of them bevelled. Then the crate's corners (6 edges, 3 bevelled), its panel mouths (4 edges, 2 bevelled) and the rover's 4-edge vertices can be bevelled.

## Scope

- **Core, `src/Carve.Core/MeshBevel.cs`**: drop M-39's refusal of a vertex with other than 3 edges. The rule at any vertex `v` with `k >= 1` of its edges bevelled (the person, 2026-12-15, M-14 planning):
  - walk the faces round `v` in order. The bevelled edges cut that fan into sectors, one per pair of consecutive bevelled edges (with `k = 1`, one sector holding every other edge);
  - **each unbevelled edge** of `v` gets a split point slid along it from `v`. The distance is set so the point lies at `width` from each bevelled edge whose chamfer ends on it, in that face's plane, at right angles to the bevelled edge. With one bevelled edge, it is M-39's 1-edge end;
  - **each face** round `v` that has a bevelled edge at `v` gets its offset corner as M-39 places it: a blend inside the face, at `width` from each bevelled edge it touches;
  - **the corner** closes with one polygon through the new points round `v`, in fan order (at `k = 3` with no unbevelled edge it is M-39's triangle, and at `k = 2` with no unbevelled edge it is M-39's mitre, so those cases give the same bytes as before). A corner polygon of fewer than 3 distinct points is no face (a 1-edge end has none, as in M-39).
  - M-39's rules stand otherwise: no vertex moves, every new vertex is a `Blend` or an edge `Split`, the old vertex is removed, and the layer rulings are T-255's (face values where the neighbours agree, chamfers and corner polygons unmapped, rims inherit the edge's mark).
- **Refusals**: M-39's, less the 3-edge one. Add, each by element:
  - a vertex whose fan is not a single disc (an open fan or a non-manifold vertex) with a bevelled edge at it, as `vertices[n]`, saying why;
  - a split point that would pass the far end of its unbevelled edge, or a corner polygon that would cross itself, with the largest width that fits (M-39's form).
- **Tests, `tests/Carve.Core.Tests/BevelTests.cs`** (`unit`), added beside T-255's:
  - the crate corner worked by hand: a unit cube inset 0.12 on every face (`extrude` distance 0, as `CrateBuild` step 3), its 12 outer edges bevelled at 0.02. Counts, every new position at one corner, the corner polygon's loop, and `MeshHealth` clean;
  - a 4-edge vertex with 2 bevelled edges straight through it (the panel mouth: the inset cube recessed 0.08, the mouth loop of one face at 0.01), and with 2 bevelled edges meeting at an angle;
  - a 5-edge vertex with 1, 2 and 3 of its edges bevelled;
  - the turned copy (37 degrees about a tilted axis) of each, within 1e-5;
  - M-39's goldens: every T-255 test still passes unchanged, and T-252's edit goldens are unchanged;
  - each new refusal;
  - determinism (edge order does not change the bytes).

  Show each check failing on a planted mistake, in a table.

## Notes

- **Design-heavy.** It sets the corner rule that T-312's rounds build on. Run it on the strongest model, and plan for a second agent.
- **Bound by:** the person's rulings of 2026-12-15 (any vertex, n-gon corner at segments 1) and M-39's rulings of 2026-11-28 as they stand. A corner the rule above does not settle goes back to the person, not into the code. Examples: a sector whose faces are not convex at `v`, or an unbevelled edge lying between two bevelled edges in one face's plane (the crate's inset diagonal) where the two chamfers' offsets ask for different distances along it.
- **Write down for T-312** in `### As built`: the corner construction as built (the order of the new points, which face each blend is inside), and which cases T-312's patches replace.
- Files owned: `MeshBevel.cs`, `BevelTests.cs`. Nothing in the server: the tool's description is T-315's.
- Run `finish` from outside the worktree.
