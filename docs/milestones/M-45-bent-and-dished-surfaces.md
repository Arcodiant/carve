---
description: >-
  Bend or bulge a selection by a signed depth or angle with its rim fixed, for convex glass and dished key tops
---
# M-45 — Bent and dished surfaces

**Status:** Active

**Depends on:** M-41

**One-liner:** *Bend or bulge a selection by a signed depth or angle with its rim fixed, for convex glass and dished key tops*

## What this milestone delivers

A direct modelling edit for curved surfaces whose dimensions are easy to state and change, such as a convex CRT face
or a shallow dish on a key top.

- An edit that takes a selection, a local axis, a signed depth or bend angle, a falloff and an optional pinned
  boundary.
- UV coordinates and material assignments are kept.
- Later, possibly: a small control lattice for asymmetric shapes.

Content: a tessellated panel whose centre moves 4 mm outward with its rim fixed, and a key top dished 0.7 mm inward.
After save and reopen, the depths are as requested and the boundary vertices have not moved.

## Why

From the VT-82 terminal build's feature request, filed as
[carve#3](https://github.com/Arcodiant/carve/issues/3) (2026-12-18). Today [M-41](M-41-wear-on-hard-surfaces.md)'s
`tessellate` and `displace` with `pin_border` can approximate these shapes with a graph, but the depth is not given
directly, so it is harder to state and revise.

## Open at planning

- Whether this is a new edit or a mode of `displace` with an analytic profile in place of a graph.
- The falloff shapes offered, and how the depth is measured (along the axis, or along each vertex's normal).
- Whether a selection with too few vertices to bend is refused, or tessellated first.

**Decided at planning (2026-12-18).** The person ruled on each of these.

- **A new tool, `bulge`**, not a `displace` mode. `displace`'s description is at about 3,530 of its 3,686
  characters.
- **The shape is solved over the outline, along one axis.**
  - The axis defaults to the patch's area-weighted normal.
  - Height comes from a membrane solved over the selection's own outline (−Δu = 1, zero on the rim), so any outline
    is smooth, with no creases.
  - Depth is exact at the deepest vertex.
  - **The rim is always fixed**, so the request's optional pinned boundary is not an argument.
- **The profiles** are `dome` and `smooth`.
  - `dome` meets the rim at an angle, and on a round outline is a spherical cap: every vertex within **0.5 % of
    |depth|** (the planning probe gave 0.25 %).
  - `smooth` meets the rim flat.
- **`depth` or `rim_angle`**, exactly one.
  - `rim_angle` is the slope of the ideal, continuous surface where it leaves the rim, not of the mesh's own rim
    triangles. Those read 4.16° at a 10 mm tessellation and 4.31° at 2.5 mm on the panel.
  - `rim_angle` is refused with `smooth`.
  - The planner set the 1 % rim-angle tolerances in T-356 from the probe; they go back to the person if they cannot
    hold.
- **Several patches** in one selection are each solved on their own, with the same depth.
- **Too coarse.** A patch with no vertex off its rim is refused, naming `tessellate`. One with fewer than 4 edges
  across its outline is bulged with a warning naming `tessellate` and a max_edge.
- **Content**: two samples, `samples/crt-face.carve` and `samples/key-top.carve`. There is no fresh-agent acceptance
  round.
- **The wireframe rule.** The new stages' lattice edges may use M-41's 3/4-coverage allowance from TessellateStage.
  Other edges keep the plain rule.

**The agreed sketch** (scenario-cuts, a stage for each piece):

```
A) CRT face: 0.30 x 0.225 x 0.02 m slab, dark grey, +x side orange; +z face in group 'glass', planar UVs.
   tessellate glass max_edge 0.01 -> bulge glass depth 0.004 dome -> set_shading smooth, box edges hard.

   side view (from +x, z to the right, exaggerated):
        rim          centre +4mm         rim
         |      _.-''''''''''-._        |
         |  .-'                  '-.    |
   z=0.01+-'------------------------'-+   <- rim fixed
         |          slab              |
   z=-0.01+---------------------------+

B) Key top: 0.018 x 0.008 x 0.018 m box, light grey, -z side blue; +y face in group 'top', planar UVs.
   tessellate top max_edge 0.001 -> bulge top depth -0.0007 dome.

   section through the centre (exaggerated):
   y=0.008 +--.__                __.--+  <- rim fixed
           |     ''--.______.--''     |  centre -0.7mm
           |                          |
   y=0     +--------------------------+

Frames for each: (1) shaded three-quarter, (2) grazing side view on the profile, (3) wireframe,
(4) checker (UVs kept), (5) close on the rim. Every pixel worked from the geometry; shaded frames
held to the 25-luma contrast floor. Then save, reopen, and check depth and the unmoved rim.
```

**Order.** The tasks run one after another; none run side by side.

1. T-356: the Core edit and solver. It is design-heavy and sets the API.
2. T-357: the tool, help, guide, replay and the two samples.
3. T-358: the CRT face stage, which owns the shared stage helpers.
4. T-359: the key top stage, on those helpers.

The milestone is reached from a plain launch through `bulge`, `help {"tool":"bulge"}` and the guide. Carve makes
no sound and no motion here, so there is no listening or real-time pass.

## Required tasks

- [ ] [T-356](../tasks/T-356-bulge-in-the-core-a-membrane-shape-over-a-selection-with-its-rim-fixed.md) — Bulge.Apply in Carve.Core moves a face selection along one axis by a membrane solved over its outline, zero on the rim, with profile dome or smooth and a signed depth or rim angle, keeping ids, UVs and materials
- [ ] [T-357](../tasks/T-357-the-bulge-tool.md) — bulge {faces|group, depth|rim_angle, profile, axis} bends or dishes a selection with its rim fixed, in one undo step, with its help entry, guide section and the CRT face and key top samples
- [ ] [T-358](../tasks/T-358-the-bulged-crt-face-in-the-cuts-scenario.md) — scenario-cuts builds the CRT face through the tools, bulges its glass 4 mm, checks the depth and the fixed rim after save and reopen, and shows it in five frames worked from the geometry
- [ ] [T-359](../tasks/T-359-the-dished-key-top-in-the-cuts-scenario.md) — scenario-cuts builds the key top through the tools, dishes it 0.7 mm, checks the depth and the fixed rim after save and reopen, and shows it in five frames worked from the geometry
- [ ] [T-393](../tasks/T-393-make-the-bulge-and-the-dish-legible-in-the-cuts-frames.md) — The CRT face's bulge and the key top's dish are made visible in scenario-cuts' frames, by a glossy highlight, a normals frame or a clearer profile, each worked from the geometry

## Retrospective
