---
description: >-
  A material holds a stack of layers over its own values, each flat PBR values or graph outputs laid through a mask, kept through edits and undo, read back by get_mesh and saved as Carve file version 12, with the layered crate sample
---
# T-265 — Layer stacks in the Core and Carve file version 12

**Status:** In Progress

**Pri:** P1

**Milestone:** M-30

**Batch:** — (standalone)

**Depends on:** — (none)

**Verify:** core-unit, server-unit

## Goal

A material holds a stack of layers over its own values. Each layer is a set of channels (flat PBR values or graph
outputs), a blend mode, an opacity and a mask. The stack is kept through edits and undo, read back by `get_mesh`, and
saved and opened as Carve file version 12. `samples/crate-layered.carve` is the first file that holds one.

## Scope

- **The types** (`src/Carve.Core`, beside `Material.cs`):
  - A `MaterialLayer`: `Name`, the channels `base_colour`, `metallic`, `roughness`, `emissive`, `occlusion` (each
    absent, a flat value, or a `MaterialGraph` output) and `normal` (absent or a `MaterialGraph`), `Mode` (patina's
    `blend` modes: `mix`, `multiply`, `add`, `subtract`, `difference`, `min`, `max`), `Opacity` 0 to 1, and a `Mask`.
    A channel left out passes through what is below it.
  - A `LayerMask`: the product of its terms, at least one: one of `group`, `material` or `faces`; `map`, either
    occlusion `{rays, reach, range:[lo, hi], invert}` or curvature `{width, range, invert}`; and `breakup`
    `{graph, output, size}`. `invert` belongs to the map term alone.
  - `Material.Layers`, in order bottom to top over the material's own fields, which are the base. A material with no
    layers is exactly today's `Material`, and equal by value to one.
- **Face masks follow the faces.** A `faces` mask is stored on each mesh it names, as a face set carried through
  edits exactly as a group is (`LayerRegistry`, `CopyFromSourceFace`): an extrude's walls from a masked face join it,
  and a deleted face leaves it. It is keyed by material and layer, and goes when its layer is replaced without a
  face mask, or deleted. A `define_mesh` of that name drops it, as it drops groups.
- **Model edits** in Core that the tools call (T-267 owns the tools): add or replace a layer by name at an index,
  move a layer to an index, and delete a layer. Each is one `Model` change, so undo needs nothing new.
- **Carve file version 12**: version 11 plus `layers` on a material and the meshes' face masks. It is written only
  for a model where some material has a layer. Every other model is written byte for byte as before. Graph paths are
  relative to the file, as T-160's slots are. Reading refuses a bad layer and names where it is
  (`materials[2].layers[1].mask.map.range`), as T-145 and T-160 do.
- **`get_mesh`** lists each material's layers in its materials listing, in the shape `define_layer` takes (T-267
  writes that tool's text against this shape).
- **The sample** `samples/crate-layered.carve`: the agreed crate (the sketch in M-30's file), built in Core by a
  test as `ShapeSamplesTests` builds its samples, with `CARVE_WRITE_LAYERED_SAMPLE=1` rewriting it. Its
  `crate-wood` material has three layers:
  - the base is `graphs/planks.texgraph`;
  - `paint` is green, with a `faces` mask of two planks a side times `graphs/breakup.texgraph:speckle`;
  - `dirt` is dark brown at roughness 1, mode `multiply`, with a mask of occlusion 0.75 to 0.98 inverted times
    `graphs/breakup.texgraph:grime`.

  `breakup.texgraph` is T-266's and need not exist for this task, since nothing here reads it. The crate's UVs keep
  every face's texels apart, so it bakes (T-270 builds the same through the tools).
- **Tests** (`unit`):
  - round trip by content and bytes;
  - every model without layers written byte for byte as before (the committed samples);
  - each refusal on read;
  - a face mask carried through extrude, delete and subdivide, and dropped by `define_mesh`;
  - undo of each edit;
  - `get_mesh`'s listing.
- **README**: the Carve file versions line. **CLAUDE.md**: the Carve file line gains version 12.

## Notes

- Read M-30's **Decided at planning (2026-12-01)** in `docs/milestones/M-30-layered-materials.md` first: every
  decision there binds this task. A rule it does not settle, or a check this task would loosen, goes back to the
  person rather than landing (CLAUDE.md, *Ask, don't land*).
- Re-measure every tool description this task touches against the 3,686 cut (`HelpToolTests`): `define_material`
  and `render` are within about 100 characters of it today, so new text goes to the tool's `Reference` (`help`).
- Design-heavy, and decides what every other member builds on: the layer types, the mask shape and file version 12.
  Write down in **As built**:
  - the types and their names;
  - the JSON of one layer, as the file holds it and as `get_mesh` gives it;
  - where face masks live on a mesh;
  - the Core calls T-267 uses.
- Version 12 is the next free number (M-35 took 11, T-244). T-145 (M-32) still says 10, and its Notes already say
  to take the next free one, so nothing changes there.
- `mesh_mask` and the bake masks know only `group` and `material` today (`BakeMasks.cs`). Evaluating a `faces` mask
  is T-266's, not this task's.
