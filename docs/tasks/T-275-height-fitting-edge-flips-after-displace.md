---
description: >-
  Choose each triangle pair's diagonal by height error so ridges and valleys run along edges instead of a lattice staircase
---
# T-275 — Height-fitting edge flips after displace

**Status:** In Progress

**Pri:** P2

**Milestone:** M-42

**Batch:** — (standalone)

**Depends on:** T-274

**Verify:** core-unit, server-unit, scenario-cuts

## Goal

A feature that crosses the triangulation at an angle (a ridge, a valley, a crease) follows mesh edges after
displacement instead of zig-zagging across the lattice, with no vertex added.

## Scope

- After displacement, for each pair of selected triangles sharing an interior edge whose four corners form a convex
  quad in the face's plane, keep the diagonal whose two triangles fit the field better: sample the field inside the
  quad (at least the two diagonals' midpoints and the four candidate triangles' centres) and compare each pair of
  triangles with it. Repeat until no flip improves the fit. This is data-dependent triangulation (Dyn, Levin and
  Rippa, 1990).
- Never flip a border edge of the selection, a hard edge, a seam, or an edge between faces of different colour,
  material or group (D-9, Invariant for the border). A flip keeps both face ids (one on each new triangle) and the
  corner values (UVs) by vertex, as `EditProvenance` does for `tessellate`.
- Reached as D-9's answer puts refinement (on by default with `refine`, or an argument of its own if the person
  rules so); one edit, one undo step. Deterministic.
- Content: the Cuts stage from T-274 gains the diagonal ridge before and after flips, in the wireframe. Tool
  description, `help` reference and `README.md` updated.
- Core tests on M-42's fixture: no edge crosses the ridge where a flip could put it along the ridge; the error
  against the field is no worse than before the flips; neighbours unchanged; closed mesh.

## Notes

Raised in a discussion with the person on 2026-12-01. It is the cheap fix for the jagged edges: no vertices added,
and it works on any triangulated region.

### As built

Built by one agent on Claude Sonnet 5.5.

- **Where it lives.** `src/Carve.Core/HeightFlips.cs`, called from `Displacement.Refined` (Displace.cs) between the refine cut and the displacement: on by default with `refine`, one edit and one undo step, no argument of its own and no field on `Refinement`. The pass reads the field on the flat mesh, where a corner's rise is what displacement will give it (0 at a pinned corner), so the flipped mesh displaces to the same heights as flipping after would; the plane is the shared one, so only coplanar convex quads flip.
- **Rule.** For each interior edge shared by two triangles of the selection and its pieces whose quad is strictly convex, the other diagonal is taken when the squared error of the two triangles against the field is smaller at 7 points (both diagonals' midpoints, the four candidate triangles' centres, the quad's centre). Edges in sorted order, passes repeated until none flips (cap 64). Never flipped: a border edge of the selection, a hard edge, a seam or an edge whose corner UVs differ across it, an edge between faces of different colour, material or group, or one whose new diagonal already exists. Each face keeps its id; UVs are set by vertex after the edit (provenance `None` for the two faces), so no corner changes its value.
- **Tests.** `HeightFlipTests` (core): on the fixture no vertex is added or moved, closed, the sides unchanged, group and UV by vertex kept, the 100 x 100 grid error no worse; misfit diagonals (the other diagonal fits a 5 x 5 lattice inside the quad twice as well) drop from before to under a quarter. The Done-when is read on the field's own ridge, not the ideal line u + v = 1.25: the 64 x 64 texture puts the ridge up to a texel (0.06 m) off that line, so a geometric "along the line" test of 0.02 m disagreed with the field. A quad test: flips to the ridge's diagonal, holds for hard edge, colour, outside selection.
- **Content.** `FlipStage.cs` (Cuts): the slab tessellated at 0.25 and displaced by noise, plain and by `refine` with a tolerance too wide to split anything, so only the flips differ; same vertices, same sides, edges changed, wireframe frames from (0.8, 0.7, 1). A scenario cannot hold the fixture's diagonal-ridge field, so the ridge frames are noise. Subagent frame review: the two frames differ plainly, silhouette and border unchanged, no gaps; the after frame reads as irregular and with slivers, only weakly as ridge-following (noise has no single ridge); it reported no caption in the frame (the caption is checked by the scenario). No frame carries a choice for the person.
- **Docs.** `displace` description (one clause), `help` reference (the rule in full), README's `displace` bullet (one clause), CLAUDE.md's Cuts row.
- **Left to the person.** Flips on noise make longer, thinner triangles than the Delaunay lattice (the price of fitting the heights); a minimum-angle guard was not added since the spec does not ask for one.
