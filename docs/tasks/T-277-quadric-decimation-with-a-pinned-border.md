---
description: >-
  Collapse edges of a densely displaced region by quadric error down to a tolerance or face budget, keeping its border so neighbours stay closed
---
# T-277 — Quadric decimation with a pinned border

**Status:** In Progress

**Pri:** P3

**Milestone:** M-42

**Batch:** — (standalone)

**Depends on:** — (none)

**Verify:** core-unit, server-unit, scenario-cuts, scenario-replay

## Goal

An agent can displace a region densely and then reduce it to the triangles its shape needs: edges are collapsed by
quadric error until a tolerance (metres) or a face budget is reached, so flat areas thin out and edges settle along
features, with the region's border and everything outside it untouched.

## Scope

- Settle with the person how it is reached (D-9: a `decimate` tool on a face selection, or a step of `displace`)
  before it lands. Arguments: `tolerance` (metres) and/or `max_faces`; `faces` or `group`.
- Garland–Heckbert quadric error on the selected triangles, collapsing each edge onto one of its endpoints
  (half-edge collapse), so UVs and other layers are kept by vertex with no interpolation. Never move or remove a
  border vertex of the selection (D-9, Invariant). Refuse a collapse that flips a triangle's normal, makes the mesh
  non-manifold, or crosses a hard edge, seam, or colour, material or group boundary. Removed vertices and faces are
  tombstoned as `delete` does. Deterministic: ties broken by id.
- Selected faces must be triangles; any other face is refused with a message naming it.
- One edit and one undo step; the report gives the faces before and after and the largest error.
- Content: a Cuts scenario stage, the M-42 fixture displaced at a fine uniform `tessellate` then decimated, in the
  wireframe and shaded. Tool description, `help` reference and `README.md` updated.
- Core tests: at a tolerance, the surface stays within it of the dense one at sample points; border vertices and
  every face outside unmoved; closed mesh; no new `check` warnings.

## Notes

Raised in a discussion with the person on 2026-12-01 as the most general route and the largest piece of work (Carve
has no decimator), so it is P3 and last. It runs into the 200,000-vertex budget on the dense pass.
