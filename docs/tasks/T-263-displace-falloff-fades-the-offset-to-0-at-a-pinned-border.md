---
description: >-
  With pin_border, each moved vertex's offset is multiplied by smoothstep(d / falloff), d the straight distance to the nearest pinned vertex
---
# T-263 — displace: falloff fades the offset to 0 at a pinned border

**Status:** Open

**Pri:** P2

**Milestone:** — (off-milestone)

**Batch:** — (standalone)

**Depends on:** — (none)

## Goal

A worn patch displaced with `pin_border` eases from its pinned border into the full offset over a distance the agent names,
in place of today's step from 0 to full depth within one `max_edge`, which shows as a sawtooth lip or a jagged chamfer.

## Scope

- `displace` takes `falloff` (metres, above 0, finite), used only with `pin_border`. In `Displacement.Displace`
  (`src/Carve.Core/Displace.cs`), keep the pinned set (the selected faces' corners that are also corners of a live
  unselected face, which the `pin_border` branch removes from `selected` today). Multiply each moved vertex's offset by
  `smoothstep(clamp(d / falloff, 0, 1))` (3t^2 - 2t^3), where d is the straight-line distance from the vertex to the
  nearest pinned vertex. Vertices further than `falloff` from it move exactly as they do without `falloff`.
- The nearest-pinned query goes through a uniform grid (or k-d tree) over the pinned positions, built in Core with no
  `System.Random` or clock. It must stay fast at about 70k selected and a few thousand pinned vertices.
- Errors, given together with the others as today: `falloff` without `pin_border` ("there is no border to fade from",
  worded like `pin_border`'s own selection error); `falloff` not finite or not above 0.
- `largest` and `moved` report the faded offsets.
- The tool (`src/Carve.Server/DisplaceTool.cs`): schema property, parsing, and a sentence in the description,
  measured again under 3,686 (`HelpToolTests`, `Displaces_tools_list_entry_is_pinned`); the help `Reference` gains the
  argument and its errors. README's `displace` paragraph names `falloff`.
- Tests (Core, `unit`): a flat slab top group with a hole (as in the Cuts `TessellateStage`), tessellated at 0.6 and
  displaced by noise with `pin_border`, `midlevel 1`, amount 0.35 and `falloff` 1.5 (in the test's units, scaled as
  Shoalward's millimetres): no triangle within `falloff` of the border is steeper than 15 degrees to its face's
  original plane; every pinned vertex is where it was; `check` is ok and the mesh is closed; every vertex further than
  `falloff` from the border has the same offset as the same call without `falloff`. The same slope test without
  `falloff` fails (it shows the step). Each refusal changes nothing.
- Content: extend `TessellateStage` in scenario-cuts with a `falloff` displace beside the plain `pin_border` one, seen
  in the same views.

## Notes

- From Shoalward's request 4 (`D:\Repos\shoalward`, "fade displace in from a pinned border"), discussed with the
  person 2026-11-29. Shoalward's own check is D-DAIS's `wear_top` group; it is not in this repo, so the stand-in slab
  above is Carve's test, and the D-DAIS run is Shoalward's.
- Straight-line distance, not along the surface: the request says straight is enough for flat patches. On a group that
  wraps a corner it fades a little less than a surface distance would.
- `pin_border` with nothing left off the border is already refused ("matches no vertex off the border"), so `falloff`
  needs no case of its own for an empty pinned set.
- Request 5 (mesh-reading graphs in `displace`) shipped as T-236; its fade, measured in UV space, depends on UV density
  and treats an inner seam as an edge, so this task is the millimetre fade for any patch.
