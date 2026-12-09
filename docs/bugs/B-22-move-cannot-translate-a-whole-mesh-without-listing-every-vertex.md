---
description: >-
  Found by T-287's round (Sonnet 5.5): prism and sweep build at the origin or along the path, and wall is centred on z = 0, so placing a generated mesh elsewhere needs move, which refuses an empty selection ('nothing to move: list at least one vertex, edge or face'). A whole mesh moves only by listing every vertex id. The agent built round 1's pieces by choosing outlines and paths in place, so it was not blocked. Question for the person: a way to move, rotate or scale a whole mesh (an 'all' selection, or a mesh-level translate), or leave as is.
---
# B-22 — move cannot translate a whole mesh without listing every vertex

**Status:** In Progress

**Severity:** Major

**Milestone:** — (off-milestone)

**Verify:** server-unit

**Changelog:** `move`, `rotate` and `scale` now say in their descriptions, and in the refusal of a call that lists nothing, that `vertices` `{"where":"all"}` takes the whole mesh, so a generated mesh is placed without listing every vertex id.

## Symptom

`move`, `rotate` and `scale` refuse a call that lists no vertex, edge or face ("nothing to move: list at least one vertex, edge or face"), so placing a whole mesh made by `prism`, `sweep` or `wall` seemed to need every vertex id written out.

## Cause

By the time this was worked, the capability was already there: T-299 (landed after T-287's round found this) lets any `vertices`, `edges` or `faces` argument take a select query, and select's grammar has `all`, so `move {"mesh":"b","vertices":{"where":"all"},"by":[5,0,3]}` moves the whole named mesh, and rotate and scale take it the same way (`align` also places a whole mesh by its bounds). A probe test on the unchanged code passed. What was left was that nothing told an agent so: the three descriptions said only that at least one of vertices, edges and faces is required, and the refusal of an empty call (`MeshEdits.Reposition`) named only listing ids.

## Fix

The person chose (2026-12-09) to close this on T-299 and point at the query. The refusal in `MeshEdits.Reposition` now ends `, or give vertices {"where":"all"} for the whole mesh`; move's description says `vertices {"where":"all"}` moves the whole mesh, and rotate and scale's shared sentence (`RotateTool.Shared`) that it takes the whole mesh. `guide/cutting.md` says the same in a bullet of its own, before `align`'s, with an example. No behaviour changed: an empty call is still refused.

## Verified by

- `QueryArgumentTests.B22_a_whole_named_mesh_moves_turns_and_scales_by_the_all_query`: two prisms; the holed one (16 vertices) moved, turned and scaled by name with `{"where":"all"}`, every vertex taken, its bounds' minimum at (5, 0, 3) after the move, the other prism unmoved; an empty move still refused and naming the query.
- `RotateScaleTests` holds the refusal's new words exactly; `HelpToolTests` holds the descriptions under the 3,686-character cut; `QuickReferenceTests` the docs.
- No frame: nothing drawn changed.
