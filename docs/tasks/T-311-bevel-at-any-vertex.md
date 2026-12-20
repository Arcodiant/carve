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

### As built

Run on Claude Opus 5.5 (`claude-opus-5-5`), one agent.

**What is there.** `src/Carve.Core/MeshBevel.cs` (203 to 278 lines) and `tests/Carve.Core.Tests/BevelTests.cs` (31 to 40
cases). M-39's 3-edge refusal is gone. One file outside the owned two: `tests/Carve.Server.Tests/BevelToolTests.cs`, whose
test asserted that refusal through the tool; it now asserts the pyramid's 4-edge apex bevels. No server code and no tool
description changed (T-315's).

**The corner as built (for T-312).** At each vertex `v` of a bevelled edge:

1. **The fan.** `Fan` walks the faces round `v` from the lowest face id, crossing each face's *incoming* edge at `v`
   (the edge from the corner before `v` in its loop) into the face on its other side, until it is back at the start.
   This is M-39's triangle walk, made general. Each step keeps `(face, In, Out)`, `In` the edge crossed and `Out` the
   face's other edge at `v`.
2. **Each face's points at `v`**, as M-39 places them (unchanged code): both sides bevelled, one `Blend` inside the face
   at `v + w(d1 + d2)/sin a`; one side bevelled, a split point on the other side at `w / sin a` along it, keyed by
   `(edge, v)` so the face across that edge shares it (the two must ask the same distance: the mitre refusal); neither, the
   two split points its neighbours make, `[on the before side, on the after side]` in loop order.
3. **An unbevelled edge no chamfer ends on** (its two faces at `v` touch no bevelled edge there: 1 bevelled edge at 4 or
   more edges, 2 adjacent at 5 or more) gets its point at exactly `w` along it, made after every other point, by
   ascending `v` then ascending far end. **This is Waystone's filter's ruling** (round 1, option A recommended; the
   filter, not the person, answered) for the person to confirm or overturn. T-312's rounds inherit it.
4. **The corner polygon**: walk the fan, take each face's points *reversed* (against its loop), drop a point equal to the
   one before (a split point shared across an unbevelled edge), and close the loop. 3 or more points make one face; fewer
   make none (a 1-edge end, a mitre, a loop passing straight through). At a 3-edge vertex with 3 bevelled edges it is
   M-39's triangle in M-39's order, so every T-255 test and the T-252 edit goldens pass unchanged. A side between two
   faces' points lies across a bevelled edge (a chamfer's end) and takes `EdgeFrom` the two faces' `Out`/`In` edges (M-39's
   triangle rule, rule 3 of the filter: hard or seamed only where both agree; an unbevelled other side counts by its own
   mark). A side inside one face is that face's own side and gets no edge origin, as M-39's 1-edge end.
5. Faces added: the chamfers in ascending edge order, then the corner polygons by ascending vertex; a polygon takes the
   values all of `v`'s faces agree on and is unmapped.

**What T-312's patches replace**: at a vertex with exactly 3 bevelled edges and no other edge, the triangle of step 4
(the rounded quad patch); every other corner polygon of 3 or more points becomes an n-gon ring. The 2-point cases
(1-edge end, mitre, straight-through) are rims, not polygons.

**The person's ruling** (round 2, 2026-12-20, option A recommended, picked by the person): a corner polygon of 4 or
more points may be non-planar, and is kept as one n-gon; `check` reports it like any non-planar face. Measured: the
pentagonal pyramid's apex with 2 adjacent bevelled edges, 0.000201 off its plane at width 0.05 (it scales with the
width). No content corner (crate, panel mouth, rover rims, chassis) makes more than 3 points.

**Refusals added** (each by element):

- `vertices[v]`: `its edge [v, c] is on {n} face(s), so its faces do not close round it: bevel makes a corner only where the faces round a vertex close in one disc`
- `vertices[v]`: `its {n} faces form more than one fan round it: ...` (and `faces[f] passes through it {n} times: ...`, `its {n} faces do not close round it in one fan: ...`, guards with no test)
- `vertices[v]`: `its corner polygon of {n} points crosses itself, at any width: bevel closes a corner only with a simple polygon`.
  Seen along its Newell normal. **No largest width**: every corner point is `v + width * (a fixed vector)`, so the polygon's
  shape does not change with the width and no width fixes it. The spec asked for M-39's form here; this is why it has none.
- A split point past its edge's far end (including a step-3 point) is M-39's width refusal, unchanged: `width: {w} is too large for edge [lo, hi] ... widths below {max} fit`.

The filter's three M-39 rulings stand unchanged (unequal mitre refused, a face corner of 180 degrees or more at a bevelled vertex refused, polygon edges marked where both agree); none is replaced by M-14's rulings.

**Tests** (added): the crate corner by hand (inset cube, 12 outer edges at 0.02: 48 vertices, 50 faces, the three
diagonal points at (0.98, 0.98, 1) and its turns, the outward triangle, health clean); the panel mouth straight through
(60 vertices, 58 faces, the mitre edge between two chamfers); two bevelled edges at an angle at a 4-edge mouth corner
(triangle) and the loop edge's far end (4 edges, 1 bevelled, a step-3 point); the 5-edge pyramid apex with 1, 2 and 3
bevelled edges (step-3 points at exactly the width); the 37-degree turned copy of each within 1e-5; crate bytes in
reversed, flipped edge order; open fan, two shells at a vertex, a self-crossing polygon (a double cone whose ring winds
twice), a split point past its far end.

**Each check shown failing** (a mutation of `MeshBevel.cs`, `dotnet test --filter BevelTests`, reverted; script and rows
in `artifacts/T-311/`):

| Mutation | Failed | Tests that failed |
|---|---|---|
| step-3 point at width/2 | 3 | 5-edge (k=1, k=2), 4-edge at an angle |
| step-3 points not made | 4 | 5-edge, 4-edge at an angle, self-crossing polygon |
| disc check removed | 2 | open fan, two shells |
| open-fan check removed | 1 | open fan |
| one-fan check removed | 1 | two shells |
| crossing check removed | 1 | self-crossing polygon |
| polygon only above 3 points | 7 | crate corner, 4-edge at an angle, M-39's agreed block, triangle, face values, material, rims |
| face points not reversed | 18 | most M-39 and T-311 tests |
| polygon sides given no edge origin | 1 | rims |
| polygon side from one face only | 1 | rims |
| polygon takes the lowest face's values | 1 | face values |

Not shown failing on its own: the far-end refusal (M-39's width code, unchanged, shown in T-255's table) and the
crate's byte determinism (no order-dependent step was found to mutate).

**For T-315** (the tool, not touched here): `BevelTool` still describes the 3-edge rule, and its `corners` list pairs
`NewFaces` after the chamfers with vertices where exactly 3 listed edges meet. Now a corner polygon is also made where
fewer listed edges meet (a 4-edge vertex with 1 or 2 at an angle, a 5-edge apex), so that list can name the wrong
vertex for a face until T-315 rewrites it.

Not checked: no frames (Core only); speed; the published carve MCP (behind `main`).
