---
description: >-
  A Carve material is a stack of layers, each masked by selections, groups or the mesh's baked maps, and seen layer by layer
---
# M-30 — Layered materials

**Status:** Planned

**Depends on:** M-29

**One-liner:** *A Carve material is a stack of layers, each masked by selections, groups or the mesh's baked maps, and seen layer by layer*

## What this milestone delivers

A material is no longer one set of textures but a stack: each layer is a graph output or flat PBR values, laid over the ones below it through a mask.

- The layer stack in `Carve.Core`: kept through edits and undo, and saved in the Carve file.
- Tools to add, edit, reorder, remove and read back layers.
- Masks from a `select` result, a group or material, and from [M-29](M-29-graphs-on-a-mesh.md)'s mesh-input maps, combined with a graph for breakup.
- `render` shows one layer alone, or a layer's mask, so an agent sees what each contributes.
- Export flattens the stack into the material's PNGs.

Content: a crate or prop with base wood, painted planks chosen by `select`, and dirt from occlusion, as separate layers.

## Estimated size

About **6 tasks**:

1. The layer stack in the Core, the Carve file and undo.
2. Layer tools.
3. Masks from selections, groups and mesh maps.
4. Rendering a layer or mask alone, and flattening on export.
5. The layered prop and its scenario.
6. Acceptance: fresh agents layer a material and change one layer without touching the others.

## Why

[D-7](../design/D-7-texture-graphs-and-layered-surfaces.md): Painter's value to an agent is its layer stack, not its brush. Stored layers mean an edit to one never means repainting the rest.

## Open at planning

- ~~Whether a layer's mask from `select` keeps face ids, so it follows the faces through later edits, or is evaluated
  once.~~ Answered below: face ids, carried as a group is.
- ~~Blend modes beyond normal and multiply.~~ Answered below: patina's seven; overlay and screen later.
- ~~Whether the stack is per material or per mesh.~~ Answered below: per material.

**Decided at planning (2026-12-01).**

By the person, each put to them with a recommendation:

- **The stack is per material.** It lives on the model-level material, over the material's own values (the base).
  Every mesh that wears it gets the same layers, each baked on its own UVs as M-29's `<material>@<mesh>` copies are.
  A `faces` mask names its mesh.
- **A `select` mask is face ids, carried as a group is.** It is stored on the mesh and follows edits by
  `LayerRegistry`'s rule: an extrude's walls from a masked face join it, and a deleted face leaves it. Declined: the
  query re-run at each bake, and ids fixed once.
- **Blend modes are patina's seven:** `mix`, `multiply`, `add`, `subtract`, `difference`, `min` and `max`, with an
  opacity. The normal channel is always mixed and renormalised. Overlay and screen come as later blend-mode tasks,
  [T-272](../tasks/T-272-overlay-blend-mode.md) and [T-273](../tasks/T-273-screen-blend-mode.md), off-milestone.
- **Three tools:** `define_layer` adds a layer or replaces one by name (with an optional index), `move_layer`
  reorders, and `delete_layer` removes. `get_mesh` reads the stack back. `define_material` and `render` are within
  about 100 characters of the description cut, and the journal records file paths only in object arguments, so a
  layer is its own call. Declined: one `layers` tool with an op field, and a `layers` array on `define_material`.
- **The look for one layer or one mask, as sketched below.**
- **The content is a new crate,** as sketched below, built through the tools. Declined: the raised-hoop barrel, and
  the wrench.
- **The flatten size** is the largest `size` any graph in the stack names (base slots, layer channels, masks), else
  1024. There is no new argument.
- **Acceptance** is on the wrench, with two briefs in one resumed session: layer it, then change the paint only.
  The model is pinned to `claude-opus-5-5`, with carve and patina and no file tools.

By Waystone's filter, not the person, to be confirmed or overturned by them: **the crate's layout as sketched**
(corner posts left out, to be added only if the frames show the dirt too thin).

By the orchestrator, recorded in the tasks' Notes, each a stop if it proves wrong:

- Carve file version 12 (11 is M-35's). T-145's stale "version 10" is already noted there.
- A mask is the product of its terms. `invert` belongs to the map term alone. A map term maps `[lo, hi]` to 0..1,
  clamped.
- A layered material always bakes per mesh, since its masks read the mesh.
- The flatten is compiled to `blend`'s formula, so it tiles and is deterministic. Whether a mask is an image source
  or nodes is T-266's choice.

Checked at planning (2026-12-01):

- **The crate's occlusion**, through the published carve (`clear`, `define_mesh`, `set_uvs`, `bake occlusion` at
  2048, 32 rays, reach 0.1). The stand-in had faces unwelded and one atlas cell each: a 0.6 m box, four plank faces a
  side, and bands 3 cm proud and 8 cm tall. On the side planks occlusion reads:
  - 0.40 at a band's edge;
  - 0.67 at 1 cm, 0.82 at 2 cm and 0.94 at 4 cm;
  - exactly 1.000 from 10 cm on, and on the whole lid.

  The bake took 1.4 s. Dirt from occlusion therefore lands as strips along the bands and nowhere else.
- **Description room**, read from the published carve's `tools/list`: `define_material` and `render` are near the
  3,686 cut and `set_material` has room. These are estimates from the served text, not `HelpToolTests`' figures.
- **The journal**: `JournalCall.Find` walks object properties, not array elements (`src/Carve.Server/Journal.cs`).
- **No Active container touches materials**: BA-1 (the update check) is the only active one.

Not checked:
- the crate built through the tools, welded and unwrapped;
- curvature on it;
- any flatten time;
- a 4096 stack;
- whether `subdivide` keeps parent face ids for a face mask (T-265 tests it).

**The layer and mask look, as agreed:**

```
render {layer:{material:"crate-wood", name:"paint"}}          mode shaded
+--------------------------------------------+
|           _______________________          |  faces wearing crate-wood: the
|          / grey |PAINT| grey  /|           |  layer's own channels where its
|         /______|_____|______/  |           |  mask is 1, flat mid-grey
|         | grey |PAINT|PAINT|grey|          |  (#808080, roughness 1) where
|         |      |     |     |   |/          |  it is 0; other materials as
|         |______|_____|_____|___/           |  normal
+--------------------------------------------+
 caption: crate-wood/paint (layer 2 of 3) alone over grey;
          mask: faces of crate x speckle.texgraph:mask

render {layer:{material:"crate-wood", name:"dirt"}, show:"mask"}
 same view; crate-wood's faces unlit, mask white = 1 .. black = 0
 caption: mask of crate-wood/dirt: occlusion 0.6..0.95 inverted x grime:breakup

render {mode:"uvs", mesh:"crate", image:{material:"crate-wood", layer:"dirt", mask:true, size:512}}
 M-29's layout look with that mask under it
```

**The layer call, as agreed:**

```
define_layer {
  material: "crate-wood", name: "paint", index: 1,
  base_colour: "#2E5E3A" | {graph, output, size},
  roughness: 0.6, metallic, normal, emissive, occlusion
      (each flat or a graph output; left out = passes through),
  mode: "mix", opacity: 1,
  mask: {
    faces: [12,13,20], mesh: "crate"   | group | material,
    map: {curvature|occlusion, its params, range: [0.6, 0.95]},
    breakup: {graph, output},
    invert: false
  }                 // terms multiplied; at least one
}
move_layer   {material, name, index}
delete_layer {material, name}
```

T-265 and T-267 settle the exact shape, within it. A face mask is written `faces: {<mesh>: [ids]}`, and `invert`
sits on the map term.

**The crate, as agreed (by the filter):**

```
  front (+z), side view            top (+y)
 +--------------------------+     +----+----+----+----+
 |==========band===========|8cm  |    |    |    |    |
 |      |######|      |#####|     |lid |lid |lid |lid |
 |plank |PAINT |plank |PAINT|     |    |    |    |    |
 |      |######|      |#####|     |    |    |    |    |
 |~~~~~~|~dirt~|~~~~~~|~~~~~|<-   +----+----+----+----+
 |==========band===========|8cm    planks 0.15 x 0.6 m
 +--------------------------+     bands 3 cm proud
   4 planks 0.15 wide, 0.6 tall    dirt ~4 cm beside bands

 layers, bottom to top:
   0 base  wood: planks.texgraph
   1 paint green, mask: faces (2 planks/side, from select)
             x breakup.texgraph:speckle, mode mix
   2 dirt  dark brown, rough 1, mask: occlusion 0.75..0.98
             inverted x breakup.texgraph:grime, mode multiply
```

**Order:**

| Wave | Task | Weight | Depends on | Owns (no sibling in its wave touches) |
|---|---|---|---|---|
| 1 | T-265 the stack, file version 12, the crate sample | design-heavy (format) | — | `Material.cs` and the new layer types, `CarveFile.cs`, `FaceStyle`/`LayerRegistry`, `GetMeshTool.cs`, `samples/crate-layered.carve` |
| 2 | T-266 masks evaluated, breakup graphs | design-heavy (feeds T-268) | T-265 | new files in `src/Carve.Graphs`, `BakeMasks.cs`, `samples/graphs/breakup*`, `tools/Patina.SampleGraphs` |
| 2 | T-267 the three layer tools | public API (decided) | T-265 | `LayerTools.cs`, `Program` registration, `HelpTool.Entries`, `EveryToolStage.cs` |
| 3 | T-268 the flatten in render and export | design-heavy | T-265, T-266 | new flatten files in `src/Carve.Graphs`, `GraphBakes.cs`, `CheckTool.cs` |
| 4 | T-269 one layer or mask in render (+ frame review) | frames | T-268 | `RenderTool.cs`, new `scenarios/Carve.Scenario.Layered` |
| 5 | T-270 the crate through the tools and its scenario (three agents) | content, frames | T-267, T-269 | the Layered scenario's stages, its load tests and script |
| 6 | T-271 acceptance | rounds | T-270 | its round folders, prompts and checks |

Content comes with its mechanic:
- T-265 writes the crate sample with its stack;
- T-266 adds the breakup graphs and evaluates the crate's masks;
- T-267's worked examples are the crate's paint layer;
- T-268 flattens and draws the crate;
- T-269 frames its layers and masks;
- T-270 is the person's look at the whole.

Lines shared by tasks that only add are settled by keeping both sides: `README.md`, `Carve.slnx`, `tests.json`, and
CLAUDE.md's Layout and Carve file line.

Frames: T-269 and T-270 draw new frames. Each plans its frame review as its own agent, and the person approves each
set before it lands. Nothing here adds sound or motion, so there is no listening or real-time pass. The milestone is
reached from a plain launch of `carve` (and `patina` for graphs), through their MCP tools. No engine need was found.

## Required tasks

- [ ] [T-265](../tasks/T-265-layer-stacks-in-the-core-and-carve-file-version-12.md) — A material holds a stack of layers over its own values, each flat PBR values or graph outputs laid through a mask, kept through edits and undo, read back by get_mesh and saved as Carve file version 12, with the layered crate sample
- [ ] [T-266](../tasks/T-266-layer-masks-evaluated-on-a-mesh.md) — A layer's mask is evaluated on a mesh's UV layout from its faces, a group or material, an occlusion or curvature range and a breakup graph output, with the crate's breakup graphs in samples/graphs
- [ ] [T-267](../tasks/T-267-define-layer-move-layer-and-delete-layer.md) — Three new carve tools add or replace, reorder and remove a material's layers, each one undo step and one script statement, with worked examples on the layered crate
- [ ] [T-268](../tasks/T-268-layered-materials-flattened-for-render-and-export.md) — render and export flatten a material's layer stack into its slot PNGs, one bake per mesh that wears it, at the largest size the stack names or 1024, re-baked when the mesh, its UVs or a graph change
- [ ] [T-269](../tasks/T-269-render-shows-one-layer-alone-or-its-mask.md) — render takes layer {material, name} and show layer or mask, and the uvs look draws a layer's mask, so an agent sees what each layer contributes
- [ ] [T-270](../tasks/T-270-the-layered-crate-built-through-the-tools-and-its-scenario.md) — samples/crate-layered.carve built through the tools: wood, painted planks chosen by select and dirt from occlusion as three layers, in suite scenario-layered with one layer edited and the others shown unchanged
- [ ] [T-271](../tasks/T-271-layered-materials-acceptance-run.md) — Fresh agents layer the wrench's material from the tool descriptions alone, then change one layer without touching the others

## Retrospective
