---
description: >-
  Collapse edges of a densely displaced region by quadric error down to a tolerance or face budget, keeping its border so neighbours stay closed
---
# T-277 — Quadric decimation with a pinned border

**Status:** Done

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
  tombstoned as `delete` does. Deterministic: ties broken by the fewest neighbours, then by id.
- Selected faces must be triangles; any other face is refused with a message naming it.
- One edit and one undo step; the report gives the faces before and after and the largest error.
- Content: a Cuts scenario stage, the M-42 fixture displaced at a fine uniform `tessellate` then decimated, in the
  wireframe and shaded. Tool description, `help` reference and `README.md` updated.
- Core tests: at a tolerance, the surface stays within it of the dense one at sample points; border vertices and
  every face outside unmoved; closed mesh; no new `check` warnings.

## Notes

Raised in a discussion with the person on 2026-12-01 as the most general route and the largest piece of work (Carve
has no decimator), so it is P3 and last. It runs into the 200,000-vertex budget on the dense pass.

### As built

Model: Sonnet 5.5 (claude-sonnet-5-5).

- `decimate` is a tool of its own (the person's ruling in D-9, 2026-12-01), `src/Carve.Core/Decimation.cs` and `src/Carve.Server/DecimateTool.cs`. Arguments `tolerance` (m) and/or `max_faces` (the selected faces left), `faces` or `group`, `mesh`, `verbosity`. Report: `decimated {faces_before, faces_after, largest_error}`, `deleted` (id lists `{count, first}` at summary, whole at full), `split: []`.
- Half-edge collapse by Garland-Heckbert error (unit-normal planes of the selected triangles, cost the squared distance of the kept end to the summed quadrics; `largest_error` its root). No vertex moves. A vertex is removable only if it is interior to the selection (no face outside it, closed fan of selected triangles) and touches no hard edge or seam. Refused per collapse: link condition (manifold), a surviving triangle flipped or collapsed to a line, u's faces differing in colour, material or groups, u's UV differing between its faces or v's between the two collapsed triangles. A corner moved onto v takes v's UV from the collapsed triangles (the carry alone would keep u's). Ties by fewest neighbours of u and v together, then lower u, then lower v id; removed vertices and faces tombstoned.
- The error bounds the distance to the planes of the collapsed triangles, not to the original surface; the core test measures the true distance at sample points (triangle centres and edge midpoints) on the fixture and holds at 0.01. A hard edge locks both its ends against removal (conservative; a flat-shaded mesh's kept hard edges lock too).
- Fixture: `TestMeshes.DetailSlab()` and `DetailField()` in Carve.Core.Tests (no sibling had landed one). The Cuts stage `DecimateStage.cs` cannot read that field (displace takes a graph or noise), so it displaces the same slab by seeded noise (amount 0.5) and decimates at 0.02; the stage's checks come from get_mesh (closed, no warnings, border and every surviving vertex unmoved, outside faces' loops kept, under a third of the faces left), the three frames only size, corners and caption.
- Wiring: tool list in `CarveServer.cs`, `EveryToolStage` (replays `decimate`; its script statement is generic), `ToolHarnessTests` count 55, `PartToolsListTests`, `VerbosityToolTests` (decimate row, its deleted lists short at summary). No help entry: the description is under the limit. Guide: `decimate` in `guide/dense-meshes.md` and `guide/meshes-colours-and-surfaces.md` (not the README); CLAUDE.md Cuts layout row.
- Verify line gained `scenario-replay` because `EveryToolStage.cs` changed.
- Checked: core, server unit, scenario-cuts and scenario-replay by `verify`. Frames: a subagent reviewed the first pass and found the relief invisible (flat-looking); I raised the amount and lowered the view and looked at the decimated wireframe and shaded frame myself: relief and thinned mesh visible, border intact, no gaps. The dense frame was not reopened. Not checked: the 200,000-vertex dense budget, the real MCP tool on a model by hand, the sliver-triangle quality (a few long thin triangles near the rim).
- Wrote `D:\tmp-t277` and `D:\tmp-t277b` (frame copies) outside the worktree; removal left to the person.
