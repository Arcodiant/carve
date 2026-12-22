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
- [ ] [T-395](../tasks/T-395-split-scenario-cuts-so-it-stays-under-two-thirds-of-its-timeout.md) — scenario-cuts is split into suites that each stay under two thirds of their timeout, the bulge stage and the dish stage each in a suite of their own, their section frames inside them

## Retrospective

Written 2026-12-21, before the person's go. The rebase onto `main`, the refactor pass and the review come after it.

**As planned.**

- **`bulge` is a tool of its own** (T-357), on `Bulge.Apply` in the Core (T-356): a membrane −Δu = 1 over each patch's
  outline, zero on the rim, profile `dome` or `smooth`, a signed `depth` or `rim_angle`, the axis by default the
  patch's area-weighted normal. It is one undo step, keeps ids, UVs and materials, and is replayed by
  `EveryToolStage`. It has a `help` entry, a `guide/meshes-colours-and-surfaces.md` bullet and a `guide/tools.md`
  row. Its description is 2,523 characters.
- **The planning tolerances held without loosening.** The dome on a round outline is within 0.224 % of |depth| of a
  spherical cap (0.5 % allowed). The disc's rim angle is 0.49 % from the analytic one (1 % allowed). The panel's rim
  angle agrees within 0.14 % between 10 mm and 2.5 mm tessellations. The deepest vertex is at the depth within
  1e-6 m, and the rim is unmoved bit for bit. 188,697 vertices take 9–10 s in Release.
- **Content:** `samples/crt-face.carve` and `samples/key-top.carve`, kept equal to `BulgeSamplesTests`, and
  `BulgeStage` and `DishStage` in scenario-cuts. Each builds its piece through the tools and compares the save with
  the sample byte for byte. After save and reopen, each checks the depth and the unmoved rim and shows the piece in frames
  worked from the geometry (seven for the CRT face, six for the key top, after RV-180), with break tables in which every deliberate break is caught.
- **The order held**: T-356, T-357, T-358, T-359, one after another, then T-393.
- **`cairn milestone M-45 verify`** (2026-12-21, at fa64ab27): every check passes but two.
  - `review` fails because the review is written after the go.
  - `core-regression` fails: `RefineTimingTests` took 69.8 s against its 60 s bound, under load. An investigation
    (Sonnet 5.5) found it is not M-45's. T-356's `SelectionBorder` change behaves identically and costs the same; the
    test passes unloaded in 40–41 s; and `main` has skipped it since 2026-12-18 under B-23 (the person's call). The
    milestone branched before that skip, and the rebase onto `main` brings it in.
  - 33 suites ran, 5 carried.
- **Models:**

  | Member | Model | Agents (calls) |
  |---|---|---|
  | T-356 | Opus 5.5 | 1 (52) |
  | T-357 | Sonnet 5.5 | 1 (48) |
  | T-358 | Sonnet 5.5 | 2 (49, then 69 + 7 resumed for a ruling): one hand-off at the call checkpoint |
  | T-359 | Sonnet 5.5 | 1 (43) |
  | T-393 | Opus 5.5 | 2 (65, 31): one hand-off, with the person's review still to come |
  | Frame check | Sonnet 5.5 | 1 (17) |
  | Timing investigation | Sonnet 5.5 | 1 (7) |

  Sonnet held on the concrete members with no rework. Where it had to choose, it asked rather than loosening a check.
  T-358's continuation ran past the checkpoint (69 calls) while chasing two root causes.

**Not as planned.**

- **T-393 was added mid-milestone** (the person, 2026-12-21). Every pixel check passed, but a fresh frame reviewer
  and then the person found that no frame showed the curvature: dark glass on dark, slopes under 11°. T-393 measured
  three remedies:
  - a glossy material: legible from a turned view, but the colour rule's sky reflection is fitted at roughness 1 only,
    so it cannot be predicted within 2 without fitting it again;
  - the `normals` look: exact, but only 3–7 levels of change;
  - a section (`plane_cut` at x = 0, seen edge-on, then `undo`): built. The person approved its frames.
- **The person ruled** on:
  - T-356's band-averaged rim-angle estimator (in place of a per-vertex fit, which read 9 % high), the closed-form
    depth from `rim_angle`, the rim held per patch, its five extra refusals and the tessellate hint;
  - T-357's sample UVs (glass or top planar into [0,0,0.5,1], the other faces box-projected into [0.5,0,1,1], so
    `check` is silent), the colours, the hard edges and the worked example on the group;
  - T-358's wireframe camera (moved, not loosened), the colour limit kept at 2 (the cause was found), lattice edges as
    every edge of a glass piece, and the checker minimums;
  - the samples rebuilt with the float-widened `max_edge` the tool receives, with B-39 filed;
  - T-359's per-pixel grazing profile in place of a silhouette a dish does not have;
  - scenario-cuts' time: T-395 recorded, left for now.
- **Causes found rather than tolerated** (T-358):
  - the rim frame's 1.5 px miss was the wireframe's deliberate edge lift (`LineLift`), now modelled;
  - two slab pixels 3 off were the colour model's single view vector, now worked per point.
- **T-357's recorded call sequence was wrong**: `primitive`'s box is not Core's `Primitives.Box`, so the stages build
  the box with `define_mesh`. T-358 corrected the note.
- **The milestone verify was stopped twice by my own background time limit** before it could finish, and its output
  was lost to a `tail` pipe. The third run wrote to a log.

**Never verified.**

- **No tool was run by hand on a real model.** `bulge` was used only through the tests and the scenario, and never on
  several patches in one frame, an explicit `axis`, or the `smooth` profile in a frame.
- **Export of a bulged mesh** through the engine's loader. Only the suites as they stand cover export.
- **The `CARVE_CUTS_BREAK` breaks were never run on the server by hand.** The in-process break tables cover them.
- **The NullReferenceExceptions in `RenderSystem` from `MeshReport.Create` after `clear`** appear in scenario-cuts'
  stderr, three of them around the Bulge and Dish stages. They were not traced. M-43 saw the same after `clear` in
  scenario-shapes.
- **The test report** for the span was incomplete: the queue's records timed out, so it showed only this machine's
  unit suites. Nothing was filed from it.
- **The person's own look covered the section frames and the round-1 set** (the ten earlier frames, rejected for
  legibility). A fresh agent checked the ten for defects and found none.

**Known and left.**

- [B-39](../bugs/B-39-tool-numbers-such-as-tessellate-s-max-edge-are-read-as-floats-not-doubles.md): tool numbers such as `tessellate`'s `max_edge` are read as floats, so the samples are built with
  `(double)(float)` values. The fix reads doubles and rebuilds them.
- [T-395](../tasks/T-395-split-scenario-cuts-so-it-stays-under-two-thirds-of-its-timeout.md) (P3, off-milestone):
  scenario-cuts takes 130 s quiet and up to 236 s loaded, against 300 s. Split it.
- A glossy CRT face would be truer content, but it needs the colour rule's specular fitted at low roughness first.
- T-356's panel and smooth tests take about 2 s each in Debug, past the `unit` rule's "about 1 s".

**For the next plan.**

- **Ask whether each frame can be read by a person, at planning.** M-45's sketch fixed sizes and colours that made a
  4 mm bulge invisible. Judge each frame's legibility by numbers (the spread across the curved face against a flat
  control) in the stage's own task, not in a member added afterwards.
- **Plan the fresh frame review as a step**, as T-358's notes asked, rather than leaving it to the end.
- **A milestone verify runs far past ten minutes.** Run it in the background with a two-hour limit and its output in
  a log.
- **A member's recorded call sequence is checked by the stage that reproduces it**, so T-357's mistake was caught
  one member late. Have a sample's task reproduce it through the tools itself.
