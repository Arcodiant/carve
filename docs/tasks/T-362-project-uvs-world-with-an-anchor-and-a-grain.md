---
description: >-
  project_uvs gains a world method that maps any face at its material's repeat from a world anchor, with a grain direction, so stone courses line up across walls and reveals and wood runs along its length; the stone corner sample
---
# T-362 — project_uvs world, with an anchor and a grain

**Status:** Open

**Pri:** P1

**Milestone:** M-37

**Batch:** — (standalone)

**Depends on:** T-360

**Verify:** core-unit, server-unit, scenario-uvs, scenario-replay

## Goal

`project_uvs` gains `world`: every face is mapped by where it is in the world, at its own material's repeat, from an
anchor, with a grain. Two walls meeting at a corner, and the reveals of a window cut through one, get stone courses at
the same heights with no per-call scale. A beam and a door get their grain along their length. The stone corner sample
lands with it.

## Scope

- **The rule (Core, `UvProjection.World`).** For each face, in the world space of the placed mesh (a part's world
  transform from `Model`; the model's space for a mesh outside a part tree):
  - `n` its world normal; `g` the grain (default `[0, -1, 0]`, down). If `|g·n| > cos 10°`, the face is end-on to the
    grain and uses the fallback `[0, 0, 1]` (so floors and ceilings, and the sill and head of a reveal, run v along +z).
  - `v̂` = `g` projected onto the face's plane, normalised; `û` the unit vector in the plane at right angles to it, its
    sign chosen so the face comes out **unflipped seen from outside** (corners counterclockwise on screen with v down, the
    rule every method already keeps).
  - Each corner's UV = `((p − anchor)·û / repeat.u, (p − anchor)·v̂ / repeat.v)`, `repeat` the face's own material's
    (`RepeatOrDefault`, so a face with no material, or a material with none, is 1 m).
  - So on every vertical face with the default grain, v = −(y − anchor.y) / repeat.v: courses are at the same heights on
    every wall, its ends and the reveals' sides. This is the property the milestone exists for; test it directly.
- **The tool.** `project_uvs` takes `method: "world"` with options `anchor` `[x, y, z]` (default `[0, 0, 0]`) and `grain`
  `[x, y, z]` (any length, not zero), on the faces given (default every live face) of the mesh or part given, as the
  other methods. `into` is refused with world ("world maps at the material's repeat; into is for the other methods"). It
  marks the mesh tiling (T-298's mark), so `check` does not warn of overlap; `unwrap` clears it as it does now. Result
  adds `anchor`, `grain` and `repeats`: `{material name or "(none)": [u, v]}` for the materials the mapped faces wear.
  A mesh that has instances, or is one, is refused in this task, naming the reason ("an instanced mesh needs each
  placement's uv_offset: not yet"); T-364 replaces that refusal.
- **Description.** project_uvs's is at **3,682 of 3,686** (measured on M-30's build, 2026-12-18). Move planar's,
  box's and cylindrical's detail into `ProjectUvsTool.Reference` (served by `help`), keeping each method's one-line
  purpose and every argument named, then add world. Leave at least 150 characters free for T-364. The worked example
  for world must **not** be the stone corner or any piece of it (the acceptance round must not be led): use one wall and
  a shelf board, for example. T-366's guard bars these words from every description and `help` text: `reveal`,
  `beam`, `old-wall` (and keep "stone" out of the text this task adds; say "courses" and "brick").
- **The sample.** `samples/stone-corner.carvescript` (LF, edited by hand) and `samples/stone-corner.carve` (what running
  it from `clear` saves, version 15), built as agreed at planning (the sketch in M-37's file): wall A along x 0..4 m with
  the window x 1.0..2.0, y 1.0..2.2; wall B along z 0.3..4 with the door opening z 2.2..3.1, 2.0 high; both 3 m high and
  0.3 m thick, meeting at the outside corner (0, 0); the door leaf a 0.9 x 2.0 x 0.05 box in the opening; the beam
  x 0.3..4, y 2.7..3.0, z 1.9..2.1. Materials `stone` from `samples/graphs/old-wall/` PNGs with repeat 1.2 and `wood` from
  `samples/graphs/planks/` with repeat 0.8, named slot by slot (T-363 switches the script to `from`). Walls by `wall`,
  door leaf and beam by `primitive`; then `project_uvs world` with anchor `[0, 0, 0]` on the walls, the default grain on
  the door leaf, `grain [1, 0, 0]` on the beam. `check` silent on every mesh. A Core or server test runs the script and
  compares the file by content, and holds: every wall vertex's v equals −y / 1.2 on every vertical wall face (to 1e-5);
  the beam's long faces' v̂ along ±x; the door leaf's broad faces' v̂ along −y.
- **Tests.** The rule worked by hand on a unit quad at several normals, including **slanted, non-axis-aligned faces**
  (a 30°-turned wall, a sloped face; M-5's RV-33 found a sign defect only those caught); the end-grain fallback at
  9° and 11°; non-square repeat; two materials on one mesh; a part placed with rotation and translation; unflipped
  winding for every face of a box; every refusal by name; one undo step; replay of a world statement (`scenario-replay`).
- **Docs.** `guide/uvs.md` gains *World projection* (anchor, grain, repeat from the material, the tiling mark), linked
  from `guide/materials.md`'s Real sizes; `guide/tools.md`'s project_uvs row (its help pointer); CLAUDE.md's Layout
  `samples/` cell names the two new sample files.

## Notes

- Decided at planning (the person, 2026-12-18): scale applies **at projection**; grain is the world direction the
  texture's **v** (down the image) runs, an argument of the call, nothing stored; the anchor is a world point; the
  sample's layout is the agreed sketch. The samples were read: planks' boards run along v, bricks' courses along u,
  so the defaults give level courses and vertical boards.
- Decided by the orchestrator, a stop if wrong: the end-grain fallback angle (10°) and fallback direction (+z). If the
  sample or a test shows them wrong, ask.
- The overlap question (open at planning) is answered by M-43's T-298 tiling mark: world marks the mesh tiling.
- This task decides the projection rule every later task and agent builds on: design-heavy; give it the strongest model
  and expect a hand-off (the retrospectives say design members of this size took two agents).
- Stop and ask: an existing frame or sample changes; the description cannot keep every argument named under the cut.
- Write down in As built: the exact u-sign rule, the `Reference` text moved, free characters left, the sample's
  part and mesh names and face groups (T-365 and T-366 build on them).
