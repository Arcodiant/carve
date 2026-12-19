---
description: >-
  Every mesh edit's output on a corpus of fixtures is pinned as Carve file bytes and its EditResult, a unit-tier guard that the move onto the atoms keeps byte for byte
---
# T-252 — Edit goldens: today's output of every edit pinned

**Status:** In Progress

**Pri:** P1

**Milestone:** M-39

**Batch:** — (standalone)

**Depends on:** T-210, T-211

**Verify:** core-unit

## Goal

A guard, committed before any edit moves, that fails if any mesh edit's output changes by one bit. It covers the mesh with every layer, and the ids and errors the edit reports.

## Scope

- **Corpus, `tests/Carve.Core.Tests/EditGoldens/`**: an `EditGoldenCases.cs` table of cases. A case is a fixture mesh, one edit call in `Carve.Core` with its arguments, and a name. The edits: move (vertices, edges, faces), rotate, scale, extrude (straight, inset, holed), displace, subdivide (1 to 3 levels), plane cut (with and without caps), loop cut, knife, tessellate, merge faces, bridge, delete and mirror. Each succeeds on at least two fixtures, and each refusal path that `EditResult.Refused` reports is pinned once.
- **Fixtures**, built in code or read from `samples/`: a quad and a box; a concave L face; a holed plate; a mesh with tombstones (after a delete); one carrying every layer (colours, materials, groups, weights, hard edges, seams, UVs including a `-0` UV at an edge midpoint as RV-62's, and morph targets); and the same mesh turned 37 degrees about a tilted axis. Add `samples/gatehouse.carve` and `samples/arm.carve` for scale.
- **What is pinned**, per case: the edited mesh written by `CarveFile.Write` in a one-mesh model, and the `EditResult` (moved, new vertices, new faces, deleted, extruded, split, errors) as canonical text. Both go in `EditGoldens/<case>.carve` and `<case>.result.txt`, committed. They are written by a test run with `CARVE_WRITE_EDIT_GOLDENS=1` from today's code. Otherwise the test compares byte for byte and names the first differing byte or line.
- **Shown failing**: apply a mutation, run the test, revert, and put the results in a table in `### As built`. Mutations: a float sum reordered in extrude's ring, the `-0` midpoint summed from 0, a wall's corner order rotated, the lerp rule's divisor dropped, and a refusal's text changed.
- **Search for every byte-comparing check** that draws through the edits (sample pins, `get_mesh` digests, tools/list, `.glb` pins, scenario byte compares). List them by suite in `### As built`, because T-253 and T-254 must keep all of them, not only this one.

## Notes

- **Bound by:** the byte guard is Core goldens plus every scenario suite in T-253's and T-254's verify, with no separate hand hash run of every scenario (decided by the person at planning, 2026-11-28).
- The goldens are written from `main` as it stands, **before** T-253 lands. If T-253 or T-254 has landed when this one starts, stop and ask.
- Rewriting a golden is loosening a check: it is never done by T-253 or T-254. A golden that must change goes back to the person.
- Keep it `unit`: the whole corpus in about a second per test, at most. If `arm.carve` subdivided at 3 levels is slower than that, drop the level and say so.
- Not design-heavy: a careful table. No README change, because nothing an agent can reach changes.
- Run `finish` from inside the worktree.
