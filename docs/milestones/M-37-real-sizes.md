---
description: >-
  A material states its texture's physical size, and a world projection maps any face at that scale with an anchor and a grain direction
---
# M-37 — Real sizes

**Status:** Planned

**Depends on:** M-29

**One-liner:** *A material states its texture's physical size, and a world projection maps any face at that scale with an anchor and a grain direction*

## What this milestone delivers

A texture has a size in the world, and a face is mapped at that size without the agent working out a scale for each call.

- A material states its texture's physical size, for example one repeat to 2.4 m. It is set once, on the material.
- `project_uvs` gains a `world` mode that maps any face at its material's scale.
- An anchor (such as y = 0 for walls), so stone courses line up across adjacent walls and into a window's reveals.
- A grain direction for a face, a group or a part, so beams, door boards and ceiling boards run the right way.
- A patina graph states its physical size, `export` writes it beside the PNGs, and `define_material` takes an export folder and fills every slot and the size from it in one call.

Content: two walls meeting at a corner with a window between them, their courses continuous across the corner and the reveal; a beam and a door with their grain along their length.

## Estimated size

About **5 tasks**:

1. The physical size on a material and in the Carve file (a new file version).
2. `project_uvs world`, with the anchor.
3. Grain direction.
4. The size in a patina graph and its export, and `define_material` from an export folder.
5. The corner sample, its scenario, and acceptance: fresh agents texture a room without a seam in the courses.

## Why

The stone-room project's feature request (2026-11-22, items 2 and 8). Its script worked out every UV scale and offset by hand so that the stone would be one size everywhere.

## Open at planning

- ~~[D-7](../design/D-7-texture-graphs-and-layered-surfaces.md) says every graph parameter is relative to the image. A physical size is new metadata on a graph, not a parameter; confirm that reading with the person.~~ Confirmed below.
- ~~How this sits with [M-29](M-29-graphs-on-a-mesh.md), where a slot names a graph output directly: the size then comes from the graph, with no export folder.~~ Answered below: read live from the graph.
- ~~Shared UVs against anchored UVs (D-8, Open): an anchored part cannot be an instance.~~ D-8 has since settled it (M-36): instances share UVs and each placement's `uv_offset`, which this milestone's anchor computes.
- ~~The unit is metres, as the model's is. Does the size differ in u and v?~~ Answered below: metres, one number or [u, v].
- ~~The UV-overlap warning on a tiling material ([M-23](M-23-quiet-on-dense-meshes.md)'s intent flags) should be settled before this, or every world projection warns.~~ Settled by M-43's T-298 `tiling` mark: a world projection marks its mesh tiling.
- ~~This milestone adds a Carve file version. So do M-29, M-35 and M-38: none of them runs beside another.~~ Version 15, after M-30's 14; see the order below.

**Decided at planning (2026-12-18).**

By the person, each put to them with a recommendation:

- **The size takes effect at projection.** `project_uvs world` reads each face's material and writes UVs in repeats
  (metres / repeat). Render, export, bakes and layer masks do not read the size; a changed size needs a new projection.
  Declined: metre UVs divided by the size at every render and export.
- **A material's `repeat`** is metres per repeat, one number or `[u, v]`; a material without one counts as 1 m, so a world
  projection on it gives the metre UVs `wall`, `prism` and `sweep` give today. Carve file version 15 writes it only when
  set. Declined: refusing a world projection without a size; square only.
- **A graph's size is metadata, not a parameter** (D-7's rule stands): a top-level `repeat` in `.texgraph` format
  version 3. patina's `export` writes `material.json` (`{repeat, slots}`) beside the PNGs; `define_material` takes
  `from: <folder>` and fills every slot and the repeat from it, explicit fields winning. An M-29 graph slot gives its
  graph's repeat live, when projected. Declined: copying the graph's repeat into the material at define time.
- **The anchor is a world point** (default `[0, 0, 0]`): world UVs are a function of world position alone, so v (course
  height, from y) agrees on every face. On an owner with instances the owner is projected once and each placement's
  `uv_offset` set from its translation; v always lines up, u only for placements with no turn, and the result lists the
  rest. Declined: refusing instanced parts.
- **Grain is the world direction the texture's v (down the image) runs**, an argument of the call on the faces, mesh or
  part it names, nothing stored. The default is down (-y) on walls (level courses, vertical boards) and +z on floors and
  ceilings. The samples were read for this: planks' boards run along v, bricks' courses along u. Declined: grain naming
  u; grain stored in the model.
- **The content is the stone corner as sketched below,** stone from `old-wall` at 1.2 m and wood from `planks` at 0.8 m.
- **Acceptance**: a start file of the untextured corner, the model pinned to `claude-opus-5-5`, carve and patina, no file
  tools, no plant.

By the orchestrator, recorded in the tasks' Notes, each a stop if it proves wrong:

- The end-grain fallback: a face within 10 degrees of the grain uses +z.
- A turned placement's offset comes from its translation alone, listed under `turned`.
- `from` on a folder with no `material.json` fills slots by patina's role file names; a graph slot's repeat is read from
  the base_colour slot's graph.
- The acceptance guard bars `reveal`, `beam` and `old-wall` from every description and `help` text (checked unused on
  M-30's branch); `corner` and `stone` are already in the served text and are not guarded.

Checked at planning: `define_material`'s description is 3,678 and `project_uvs`'s 3,682 of the 3,686 cut (M-30's build,
2026-12-18), so T-360 and T-362 move text into `help` before adding any. Not checked: how the journal records a folder
path in a string argument (T-363 reads it first).

The agreed sketch (plan from above, x right, z down the page; walls 3 m high and 0.3 m thick; outside is up and left):

```
PLAN (top), outside is up-left

  z=0  +======================+ x=4
       |  wall A   [ window ]  |  A: x 0..4, z 0..0.3
  0.3  +==+====================+     window x 1.0..2.0, y 1.0..2.2
       |  |
       |B |   beam (inside, along x)
       |  |   y 2.7..3.0, z 1.9..2.1
  2.0  |  |=========================  x 0.3..4
       |  |
  2.2  |  ]  door opening z 2.2..3.1
       |  ]  leaf: box 0.9 x 2.0 x 0.05,
  3.1  |  ]  boards vertical (grain -y)
       |  |
  4.0  +--+   B: x 0..0.3, z 0.3..4

ELEVATION of A's outer face (from -z)
  y=3  +----------------------------+
       |                            |
  2.2  |      +--------+            |
       |      | window |  reveals:  |
  1.0  |      +--------+  4 faces   |
  y=0  +----------------------------+
      x=0    1.0      2.0          4

Courses: v from world y (anchor y=0) on every
face: both outer faces, A's end face at x=0,
the four reveals, B's door jambs.
```

**Order.** M-37 starts only once M-30 (Carve file version 14, and `define_material`'s layer text) has finished onto
`main`. M-38 also adds a file version and does not run beside it. M-39 and M-11 touch other files; check their live
branches at start, as usual.

| Wave | Tasks | Why together |
|---|---|---|
| 1 | T-360, T-361 | carve's material and file; patina's graph and export. No shared file |
| 2 | T-362 | the projection rule, the tool and the sample, on T-360 |
| 3 | T-363, T-364, T-365 | `from` and the repeat lookup; the instance path and the stone room; the scenario. Each owns its files |
| 4 | T-366 | the acceptance round, on all of them |

## Required tasks

- [ ] [T-360](../tasks/T-360-a-material-s-repeat-in-the-core-and-carve-file-version-15.md) — A material states its texture's physical size, repeat in metres (one number or [u, v]), set by define_material, read back by get_mesh and saved as Carve file version 15
- [ ] [T-361](../tasks/T-361-a-texture-graph-s-repeat-written-by-patina-s-export.md) — A .texgraph states its physical size as a top-level repeat (format version 3), patina's define_graph, get_graph and export carry it, and export writes material.json beside the PNGs
- [ ] [T-362](../tasks/T-362-project-uvs-world-with-an-anchor-and-a-grain.md) — project_uvs gains a world method that maps any face at its material's repeat from a world anchor, with a grain direction, so stone courses line up across walls and reveals and wood runs along its length; the stone corner sample
- [ ] [T-363](../tasks/T-363-define-material-from-a-patina-export-folder.md) — define_material takes from, a patina export folder, and fills every slot and the repeat from it in one call; a graph slot's repeat reaches a world projection
- [ ] [T-364](../tasks/T-364-world-projection-on-instanced-parts-sets-each-placement-s-uv-offset.md) — project_uvs world on a mesh with instances projects it once and sets each placement's uv_offset from the anchor, and the stone room's floor tiles lose their hand-worked offsets
- [ ] [T-365](../tasks/T-365-the-stone-corner-scenario.md) — scenario-corner: the stone corner built through the tools and seen from outside, inside and close on the corner and the window reveal, every course worked from the geometry and the texels
- [ ] [T-366](../tasks/T-366-real-sizes-acceptance-round.md) — Fresh agents texture the stone corner from the tool descriptions alone, with courses unbroken round the corner and into the reveals and the wood along its length

## Retrospective
