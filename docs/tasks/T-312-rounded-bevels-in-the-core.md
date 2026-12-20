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

### As built

Run on Claude Opus 5.5 (`claude-opus-5-5`), one agent.

**What is there.** `MeshBevel.Bevel(mesh, edges, width, int segments = 1)` in `src/Carve.Core/MeshBevel.cs` (278 to 448
lines) and `tests/Carve.Core.Tests/BevelTests.cs` (+15 cases, 40 to 56 with theory rows). At segments 1 no code path
changes: every T-255 and T-311 test and the T-252 edit goldens pass unchanged, and a test compares the default call's
bytes with `segments: 1`. No server, tool or user doc changed (T-315's).

**The person's ruling** (round 1, 2026-12-20, option A recommended, picked by the person; files in
`G:\My Drive\artifacts\carve\M-14\T-312\round-1\`): (1) a concave edge rounds with the same arc, the circle tangent to both
faces at the rims the short way round, which there adds material (a fillet); no new refusal. (2) A ring corner closes with
**gap stacks round a centre n-gon**, below. Two-of-three agreeing face values were not asked separately: the patch and rings
keep T-311's rule (a value only where all the vertex's faces agree), stated in the review's context and not overturned.

**The arc.** For each strip end at `v` with rim points `a` (the edge's first face, the one running lo to hi) and `b`: the
section square to the edge is the circle tangent to both faces at the rims, cut into `segments` equal angles. Its points
are carried along the edge (a parallel projection, so the coefficients hold) into the plane through `a`, `b` and a point
`K` on the edge line, and each is `Blend((1 - α - β) K + α a + β b)` with `c = 1/(1 + cos γ)`, sweep `Θ = π - γ`
(`γ` the angle between the rims seen along the edge), `α = c + s1(1 - c) - s2 c`, `β = c + s2(1 - c) - s1 c`,
`s1 = sin(Θ - φ)/sin Θ`, `s2 = sin φ/sin Θ`. A flat edge (`sin Θ` below 1e-6) gives equal steps on the chord. `K` is `v`
where no corner polygon closes `v` (a 1-edge end: the arc lies in its end face, and is put in that face's loop; a mitre or
straight-through: one curve both strips share, the lower edge's angle used), and otherwise the point on the edge level
with `a` and `b` (`v + d (p_a + p_b)/2`), which makes the arc a true circle square to the edge at a box or crate corner.

**The patch** (exactly 3 bevelled edges, 3 edges at `v`; Blender's cube corner as the reference): concentric rings of quads
in from the three arcs. Ring `L` side `s` point `m` (from corner A to B, C opposite) is at `O + R normalize(sin(πd_A/2k) Â +
sin(πd_B/2k) B̂ + sin(πd_C/2k) Ĉ)`, `d_A = k - L - m`, `d_B = L + m`, `d_C = L`, with `O` and `R` the mean of the three
arcs' centres and radii and `Â` the unit direction from `O` to corner A: on a box corner, the sphere exactly, and equal
angles on its arcs. Each band: per side `size - 2` quads along it and one quad at each corner (`size = k - 2L`); the last
ring is one point (even `k`) or a centre triangle (odd `k`: a disc with `3k` boundary edges cannot be all quads). Its
points are new: each is an affine blend of `v` and its three neighbours (Cramer's rule), so weights, targets and UVs lerp.
Per corner: k=2, 3 quads; k=3, 6 quads and a triangle; k=4, 12 quads.

**The rings** (every other corner polygon of 3 or more points): the outline is T-311's polygon with each chamfer end
replaced by its arc. Between each chamfer end and the next (the gap: their shared point, or the face sides between them),
a stack of `floor(k/2)` polygons, the first `[last segment of one arc, the gap, first segment of the next]`, each further
one the quad between the next segments in; then a centre polygon of each arc's middle point(s) (none if under 3 points).
No new vertex. Crate corner: k=2, 3 triangles and a centre triangle, all flat; k=4, 3 triangles, 3 quads, a centre
triangle. A ring polygon may be non-planar where the corner has face sides (the person's 2026-12-20 non-planar ruling).

**Layers.** Rims are the old sides' remnants, as at one segment: they take the bevelled edge's hard mark and seam at every
count. Edges between segments, inside a patch and between rings have no origin (soft, unseamed). Each segment of a chamfer
end that bounds a corner polygon takes `EdgeFrom` the same two edges as the one-segment side (hard or seamed where both
agree), so on the M-39 block the TFR patch's side between the two hard edges' rims is hard along its 3 segments. A 1-edge
end's arc segments are its end face's own sides and the mitre's arc has none, as at one segment. Strips take their two
faces' agreed values, patch and ring faces all `v`'s faces', all unmapped.

**For T-315.** `EditResult`: `NewVertices` are the one-segment points (as before), then each arc's `k - 1` points in arc
order (arcs made per bevelled edge, ascending, its lo end then its hi end, then any arc of a corner polygon not yet made),
then the patch points by vertex, ring, side. `NewFaces`: for each bevelled edge in ascending (lo, hi) order its `k` strip
quads, the first on the rim in the face that runs lo to hi; then the corner faces by ascending vertex (patch: by ring, per
side the quads along it then the corner quad, then the centre triangle; rings: per gap its stack outward-in, then the
centre). At segments 1 nothing changes. `Deleted.Vertices` and `MovedVertices` as before. Refusal added:
`segments`: `{n} is not a segment count: give a whole number from 1 to 8` (a non-integer is the tool's to refuse). Every
other refusal is unchanged; the width limit is the one-segment one (the arc lies between the rims).

**Tests** (`BevelTests`, `unit`): segments 1 bytes; the M-39 block at 3 by hand (31 vertices, 25 faces, ids, health and
closure; the TBL and BFR 1-edge ends' arcs at radius 0.1 and 30 degrees in the left and bottom faces; the TBR mitre's two
points in the plane x + z = 0.2, its edges between strips; the TFR patch's three arcs and three inner points on the sphere,
its centre triangle facing out; the turned copy); a unit cube, 12 edges at 2 and 4: face counts, closed, every point in
the cube and at 0.2 from its corner's sphere centre; the crate corner at 2 (rings, flat, by hand) and at 4; rings with face
sides (the 4-edge mouth corner at an angle, the pyramid apex with 1 edge) at 2, 3, 4, closed and turned; the panel mouth
straight through at 3; the layer rulings at 3 (hard and soft rims, 7 hard edges, seams, unmapped, strip and patch values,
weights and targets recovered from position); bytes in reversed edge order; segments 0, 9, -1 refused; `Wheel_FL`'s 32
tread-rim edges at 8 in under 1 s (second run timed), closed.

**Each check shown failing** (a mutation of `MeshBevel.cs`, `dotnet test --filter BevelTests`, reverted; script and rows in
`artifacts/T-312/`; counts are test cases):

| Mutation | Failed | Tests that failed |
|---|---|---|
| arc points at equal chord steps, not equal angles | 6 | cube, rings with face sides, layers, block, crate at 2 |
| arc's edge point never `v` | 6 | panel mouth, rings with face sides, block, wheel |
| arc's edge point always `v` | 5 | cube, layers, block, crate at 2 |
| patch weights linear, not sines | 1 | block |
| no patch: every corner rings | 3 | cube, block |
| ring centre not made | 3 | rings with face sides, crate at 2 and 4 |
| ring levels past the first not made | 2 | rings with face sides, crate at 4 |
| mitre arc not shared | 2 | panel mouth, wheel |
| 1-edge end's arc not put in its end face | 4 | rings with face sides, block |
| chamfer-end segments given no edge origin | 1 | layers |
| strip takes one face's values | 2 | face values (T-255), layers |
| strip quads wound backwards | 10 | every closure test |
| segments check removed | 3 | the three refusals |
| patch takes the lowest face's values | 1 | layers |

**Measure for D-8.** `MeshBevel.cs` +170 / -8 lines (278 to 448 with the doc comment); 153 added lines not blank or comment.
Of them 4 are atom calls (the strip `AddFace`, the corner `AddFace`, the arc `EdgeFrom`, and the one-segment `AddFace`
moved under a branch; the new points go through the existing `Blend` loop), 2 are refusal text and its condition, and
about 147 are geometric decision and plumbing (the arc coefficients and its `K`, the shared-arc keys, the patch rings and
their solve, the gap stacks). The atoms caught nothing while it was written; no atom or `Commit` refusal fired.

**Not settled, for the person** (no content corner reaches them): a mitre whose two strips meet at different dihedral
angles uses the lower edge's angle for the shared arc, so the other strip's last quads are slightly off its own cylinder;
a patch on a corner that is far from square takes the mean centre and radius, so its inner points are sphere-like, not on
one surface with all three arcs.

Not checked: no frames (Core only; T-316 draws them); the published carve MCP; a concave edge by a test (the arc is the
same formula, untested on a concave mesh).
