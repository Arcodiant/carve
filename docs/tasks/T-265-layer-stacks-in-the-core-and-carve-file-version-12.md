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

### As built

Built by Claude Opus (claude-opus-5-5).

**The file version is 14, not 12.** Versions 12 (T-283, interior and tiling) and 13 (T-289, keep and placements) were
taken on `main` after M-30 was planned. M-30 records "Carve file version 12" as a decision that is a stop if it proves
wrong, so the number is put back to the person; everything is built on one constant, `CarveFile.LayersVersion = 14`,
the next free number, with version 13's shape.

**The types** (`src/Carve.Core/MaterialLayer.cs`):

- `MaterialLayer(Name, Mask, BaseColour?, Metallic?, Roughness?, Emissive?, Occlusion?, Normal?, Mode = Mix, Opacity = 1)`.
  Each channel is a `LayerChannel(Colour?, Factor?, Graph?)`, exactly one set (a colour for `base_colour` and `emissive`,
  a factor for the others, or a `MaterialGraph`); `Normal` is a `MaterialGraph?`. Null passes through. `Problems()` names
  each field (`roughness`, `mask.map.range`).
- `BlendMode { Mix, Multiply, Add, Subtract, Difference, Min, Max }`, lowercase in the file and tools
  (`MaterialLayer.ModeName`/`ModeOf`).
- `LayerMask(Group?, Material?, Faces bool, Map?, Breakup?)`: the product of its terms, at least one, at most one of
  group/material/faces. `Breakup` is a `MaterialGraph` (`{graph, output, size}`).
- `MaskMap(Kind, Lo, Hi, Invert, Rays, Reach, Width)`, made by `MaskMap.Occlusion(rays, reach, lo, hi, invert)` or
  `MaskMap.Curvature(width, lo, hi, invert)`; the other kind's parameters are 0. Range is `0 <= lo < hi <= 1`, rays 1 to
  1024, reach and width above 0.
- `LayerStack`: immutable, equal by value. `Material.Layers` is an init property defaulting to `LayerStack.Empty`, so
  `new Material("m")` equals what it was; `Material.Problems` adds `layers[i].<field>` and a repeated layer name.
  `Material.LayerGraphs` is every graph the layers name (the base slots stay `Textures`; `HasGraph` is unchanged).

**One layer in the file** (on the material's line, after its slots, bottom to top; `mode` and `opacity` always written,
`invert` only when true, graph paths relative to the file):

```
"layers": [{"name": "dirt", "base_colour": "#3B2A1C", "roughness": 1, "mode": "multiply", "opacity": 1, "mask": {"map": {"occlusion": {"rays": 32, "reach": 0.1}, "range": [0.75, 0.98], "invert": true}, "breakup": {"graph": "graphs/breakup.texgraph", "output": "grime", "size": 1024}}}]
```

A faces mask is `"mask": {"faces": true, ...}` in the material; its ids are on the meshes.

**One layer from `get_mesh`** (and `define_material`'s `material`, through `MaterialJson.Of(m, model)`, only when the
material has layers): the same keys, graph paths absolute, `invert` always, and the face ids gathered from every mesh:

```
{"name":"paint","base_colour":"#2E5E3A","roughness":0.6,"mode":"mix","opacity":1,"mask":{"faces":{"crate":[...]},"breakup":{"graph":"D:\\...\\breakup.texgraph","output":"speckle","size":1024}}}
```

**Face masks on a mesh** live in `FaceStyle` beside groups: `FaceStyle.FaceMasks` (`(Material, Layer, Faces)` in the
order set), `FacesOfMask(material, layer)`, `WithFaceMask(material, layer, faces)` (no faces removes it) and
`WithFaceMasksWhere`. They are carried by the standard layer `StandardLayers.FaceMasks` (`"face_masks"`, after
`groups`), by `CopyFromSourceFace` as groups are, and a mask left with no face goes. `FaceStyle.KeyOf` counts them, so
flips and collapses do not join a masked face to an unmasked one. In the file, after a mesh's (or level's) `groups`:
`"face_masks": [{"material": "crate-wood", "layer": "paint", "faces": [ids]}]`. The writer writes only the face masks
of a layer that is there with a faces term, so one left behind (a material defined again, a mesh copied in) is never
written and never breaks a read.

**The Core calls T-267 uses** (each one `Model` change; through `ModelStore.Change(tool, m => (m.WithLayer(...,
out var p), p), out problem)`, undo needs nothing new):

- `Model.WithLayer(material, layer, int? index, IReadOnlyDictionary<string, IReadOnlyList<int>>? faces, out problem)`:
  adds (at `index`, default top) or replaces by name (in place unless `index` moves it). With a faces term, `faces`
  replaces every mesh's mask for it and null keeps the ones it had (so a paint-only change need not resend ids); without
  one, its masks go. Problems start with the argument: `material:`, `index:`, `mask.faces:`, `mask.faces.<mesh>:`, or a
  layer field (`roughness:`, `mask.map.range:`).
- `Model.WithLayerMoved(material, name, index, out problem)` and `Model.WithoutLayer(material, name, out problem)` (its
  face masks go too); `name:` problems list the layers.

**Reading** refuses a bad layer at its path (`materials[0].layers[2].mask.map.range`, `...mode`, `...mask.faces`), and
a face mask naming a missing material or layer, or a layer with no faces term (`meshes[0].face_masks[0].layer`). A
version 13 file with `layers` or `face_masks` is refused at the key.

**The sample** `samples/crate-layered.carve` is built by `MaterialLayerTests.CrateModel()` (rewrite with
`CARVE_WRITE_LAYERED_SAMPLE=1`): a 0.6 m box on the ground, loop cut at quarters on x and z and at 8 cm from top and
bottom on y, the top and bottom rows of side faces extruded 3 cm as two bands, then unwrapped (every face its own
texels: `BakeLayout` at 1024 has no error). The x and z cuts cross the lid, so the lid is a 4 x 4 grid, not four
strips as sketched. Every face wears `crate-wood` (base: `graphs/planks.texgraph` base_colour, roughness, normal,
occlusion at 1024); `paint` (#2E5E3A, roughness 0.6, mix) is masked by faces (the middle row's 2nd and 4th planks of
each side, 8 faces) times `breakup.texgraph:speckle`; `dirt` (#3B2A1C, roughness 1, multiply) by occlusion 32 rays,
reach 0.1, 0.75 to 0.98 inverted times `breakup.texgraph:grime`.

**Other changes:** `GeneratedFileTests`' "every sample is version 2 to 10" list leaves out `crate-layered.carve` as
it leaves out stairs and stone-room (the byte-for-byte guard over every committed file still reads it). The version
lists in `CarveFileTests` and `SaveOpenToolTests` gain 14, their "future" version becomes 15; the registry order test
gains `face_masks`.

**Docs:** CLAUDE.md's Carve file line gains version 14 and the samples row `crate-layered.carve`; `CarveFile`'s remarks
describe version 14; `get_mesh`'s `Reference` (help) describes `layers` (its description is unchanged). README has no
Carve file versions line to change (searched), so no README change.

**Waystone's filter answered the two open questions** (the filter's answers, not the person's; for the person to
confirm or overturn), and the second pass, also by Claude Opus (claude-opus-5-5), built them:

1. **The Carve file version is 14.** 12 and 13 were taken on main (T-283, T-289), so `CarveFile.LayersVersion = 14`
   stands. CLAUDE.md's Carve file line already reads version 14 (version 13 plus a material's `layers` and a mesh's
   `face_masks`); README has no Carve file versions line (searched again, and `guide/` has none either), so no change.
   The task's title and file name still read 12.
2. **`define_material` on an existing material keeps its layer stack.** `ModelStore.DefineMaterial` replaces only the
   material's own fields (the base) and carries the old `Layers` across, so the meshes' face masks stay with layers that
   still exist and stay consistent; a layer is removed with `delete_layer` (T-267). Its reply's `material` is now the
   stored one through `MaterialJson.Of(m, model)`, so it shows the kept `layers`. `Model.WithMaterial` in Core still
   replaces whole (bakes, export and scripts rely on that). The rule is in `define_material`'s `Reference` (help), not its
   description, which is near the 3,686 cut. Test: `LayerStackTests.Define_material_on_a_layered_material_replaces_the_base_and_keeps_the_layers_and_undo_restores_it`.

**Not done, for T-267:** kept levels' face masks are carried with the level but not rewritten by the layer edits (the
writer drops stale ones).
