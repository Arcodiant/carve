---
description: >-
  User docs review: README and guide consistent, current and complete
---
# T-375 — User docs review: README and guide consistent, current and complete

**Status:** In Progress

**Pri:** P2

**Milestone:** — (off-milestone)

**Batch:** — (standalone)

**Depends on:** — (none)

**Verify:** server-unit

## Goal

`README.md` and `guide/` read as one set of user docs: what they say matches the served tools, `tests.json` and the
samples, the pages agree with each other, and nothing a user or agent can reach is missing from them.

## Scope

- `README.md`: back to what the servers are, install, build and test, and links (the working rule); the bevel and
  layer detail it grew lives on the guide pages already.
- `guide/README.md`: each page's line names what the page covers (wall/prism/sweep, bevel, measure and cast_ray,
  relationships and scene export, layers).
- `guide/building.md`: the suite list matches `tests.json`.
- `guide/dense-meshes.md`: the `verbosity` lists match the tools that take it, and the read-only list names every
  tool that takes none.
- `guide/modelling.md`: what `clear` empties, as its description says.
- `guide/materials.md`, `guide/patina/limits.md`: one figure for the flatten at 1024.
- `guide/asking-the-mesh.md`: the `nonmanifold` and `manifold` flags.
- Tracker ids and internal rulings dropped from user-facing text where they say nothing to a user.

## Notes
