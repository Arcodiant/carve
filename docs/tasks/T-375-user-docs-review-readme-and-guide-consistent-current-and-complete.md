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
### As built

- `README.md`: the bevel and layer paragraphs are gone (both are on their guide pages); the opening paragraph names
  the generators, `section`/`measure`, layered and graph materials, bakes, relationships and scripts.
  `BevelToolTests` now holds `bevel`'s example to `guide/cutting.md`, which writes it as `bevel {...}`, instead of
  the README.
- `guide/README.md`: every page's line says what it covers.
- `guide/building.md`: the suite list is `tests.json`'s (it lacked `core-regression`, `core-timing`,
  `parts-functions-unit`, `generators-unit`, `measure-unit`, `layers-unit`, `scenario-layered`, `scenario-room`,
  `scenario-measure`).
- `guide/dense-meshes.md`: the `verbosity` lists add `wall`, `prism`, `sweep`, `align`, `bevel`, `define_layer`,
  `move_layer`, `delete_layer`, `relate`, `unrelate`; the read-only list adds `section`, `measure`, `cast_ray`; the
  table names the samples it was measured on.
- `guide/modelling.md`: `clear` also empties relationships and morph targets.
- The flatten at 1024 is "about 10 s" on both pages that give it (9.5 and 9.7 before).
- `guide/asking-the-mesh.md`: the `manifold` and `nonmanifold` flags; `guide/uvs.md` points at `uv_offset`.
- Tracker ids (M-36, M-11, D-7, T-159, T-266, T-270, engine need 9) and the dated rulings are out of the guide.
- RV-176's three findings fixed: `select`'s `boundary` vertex flag in `guide/asking-the-mesh.md`, the layered
  crate's size and `scripts/run-layered-scenario.ps1` in `guide/materials.md` (they lived only in the README's
  removed paragraph), and the Building line of `guide/README.md`.
