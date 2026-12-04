---
description: >-
  select gains an edge's direction and dihedral angle, and named flags (up, down, sides, vertical, horizontal, sharp) that T-299's query arguments can use
---
# T-303 — Selectors by meaning in select

**Status:** In Progress

**Pri:** P2

**Milestone:** — (off-milestone)

**Batch:** — (standalone)

**Depends on:** T-299

**Verify:** core-unit, server-unit

## Goal

An agent picks faces and edges by what they are (the faces facing up, the sides, the sharp edges, the vertical edges)
in one `select` query, without working out normals or angles itself. With T-299, the same words work in any tool's
`faces` or `edges` argument, e.g. `extrude(faces: {where: "up"}, distance: 0.2)`.

## Scope

- **Edge properties** in `MeshQuery`'s edges table (`src/Carve.Core/MeshQuery.cs`):
  - `dir.x`, `dir.y`, `dir.z`: the edge's unit direction, signed so that its largest-magnitude component is positive
    (so an edge reads the same whichever way its vertex pair runs).
  - `angle`: degrees between the normals of the edge's two faces, 0 when flat. An edge without exactly two faces has
    no angle, and any comparison on `angle` is false for it.
- **Named flags**, each exactly the comparison it stands for (the grammar has no `abs`, so each is written out). Carve
  is Y-up.
  - Faces: `up` = `normal.y > 0.9`; `down` = `normal.y < -0.9`; `sides` = `normal.y > -0.1 and normal.y < 0.1`.
  - Edges: `vertical` = `dir.y > 0.99`; `horizontal` = `dir.y > -0.01 and dir.y < 0.01` (the sign rule
    makes only the largest component positive, so `dir.y` alone may be negative); `sharp` = `angle > 30`.
  - A flag on the wrong kind is refused as an unknown name is today, listing the kind's names.
- **Texts**: `select`'s description lists the new names (re-measured under 3,686); `help {"tool":"select"}` gives
  each flag's comparison; [guide/asking-the-mesh.md](../../guide/asking-the-mesh.md) gains a line and an example.
- **Tests** (`MeshQueryTests`, and the server's `select` tests): on a `primitive` box, `up`, `down` and `sides` give
  1, 1 and 4 faces, `vertical` gives 4 edges, `horizontal` 8, `sharp` 12; on a 16-segment cylinder `sharp` gives the
  32 rim edges and none of the 16 side edges (22.5 degrees between neighbours), and `vertical` gives those 16; a
  sloped edge (a cone's side) is neither `vertical` nor `horizontal`; an open edge's `angle` comparison is false; a face flag in an edges query is refused.

## Notes

- From the discussion of 2026-12-02 comparing Carve with Forma's semantic selectors (`top`, `sides`, `sharp`, `rim`).
- Decided by the person in that discussion: the face names are `up` / `down` / `sides`, not Forma's `top` / `bottom`,
  since "top" could mean the highest faces, which differ from the faces facing up on a stepped shape.
- Decided by the person: the thresholds are fixed. To use another, write the comparison (`normal.y > 0.7`).
- Left out: Forma's `rim` (on most shapes it is `sharp and horizontal`), and any flag taking a parameter.
- Depends on T-299 for the words to reach the editing tools; the `select` half can be built before it lands.
