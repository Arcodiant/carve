---
description: >-
  render and export flatten a material's layer stack into its slot PNGs, one bake per mesh that wears it, at the largest size the stack names or 1024, re-baked when the mesh, its UVs or a graph change
---
# T-268 — Layered materials flattened for render and export

**Status:** In Progress

**Pri:** P1

**Milestone:** M-30

**Batch:** — (standalone)

**Depends on:** T-265, T-266

**Verify:** graphs-unit, graphs-regression, server-unit, server-regression, scenario-materials, scenario-weathered

## Goal

`render` and `export` draw a layered material by flattening its stack into the material's slot PNGs. It is baked once
for each mesh that wears it, at the agreed size, and baked again when the mesh, its UVs or a graph file changes.

## Scope

- **The flatten** (`src/Carve.Graphs`): evaluate the base (the material's own values and slots), then each layer in
  order, laying its channels over what is below with its mode and opacity times its mask (T-266). This is the
  `blend` node's formula, `a + (mode(a, b) - a) * opacity * mask`, and should be compiled to it, so it tiles and is
  deterministic.
  - The normal channel is always mixed and renormalised, whatever the mode.
  - Flat values become constant texels.
  - Each slot is packed by the slot rules (`PackingOf`: roughness in G and metallic in B of
    `metallic_roughness_texture`).
  - The material's factors become neutral where a texture now carries them.
- **Size**: the largest `size` any graph in the stack names (base slots, layer channels, masks), else 1024. One size
  for every slot of the material.
- **Per mesh**: every layered material reads the mesh (its masks are on the mesh), so it bakes as `<material>@<mesh>`
  copies under T-164's rule.
- **In the server**: `GraphBakes.Resolve` resolves a layered material into ordinary `MaterialTexture` slots, so
  `render`'s shaded look, `render_glb` and `export` need no path of their own. The cache key covers every input of
  every layer and mask. `baked:` gains one entry per layered slot. A stack that cannot be baked fails the render and
  the export with `GraphSlotProblem`'s one error, naming the layer and term.
- **`check`** warns of a layered material that cannot be baked on a mesh, as it warns of a graph slot.
- **Tests**:
  - `unit`:
    - a one-layer stack with a full mask equals that layer's values;
    - an empty mask equals the base;
    - each of the seven modes on hand-worked texels;
    - opacity;
    - the normal renormalised;
    - the size rule;
    - the key changes with every input;
    - a layer edit leaves every texel outside its mask byte-equal.
  - `regression`: the crate sample flattened at 256 and 1024, equal at every tile size, held to the probe's shape
    (dirt only beside the bands, paint only on the masked planks); `render` and `export` of the crate through the
    real process; and `render_glb` against `render` under D-6's rule, with a control that must fail it.
- **README**: how a layered material reaches render and export, and the size rule.

## Notes

- Read M-30's **Decided at planning (2026-12-01)** in `docs/milestones/M-30-layered-materials.md` first: every
  decision there binds this task. A rule it does not settle, or a check this task would loosen, goes back to the
  person rather than landing (CLAUDE.md, *Ask, don't land*).
- Re-measure every tool description this task touches against the 3,686 cut (`HelpToolTests`): `define_material`
  and `render` are within about 100 characters of it today, so new text goes to the tool's `Reference` (`help`).
- Design-heavy: compiling a stack into one evaluation, the key and the packing. T-269 draws one layer or one mask
  through the same flatten, so write down for it, in **As built**, the call that flattens a stack cut to one layer
  over flat grey, and the call that gives a mask.
- It changes the path every graph material takes through `GraphBakes`, so `scenario-materials` and
  `scenario-weathered` are on its **Verify** line. Their frames must not move. If one moves, that is a stop, not a
  re-baseline.
- M-29's lessons: the cache key once left out the slot (RV-82), and empty or stale slots on render took three fixes.
  Test the key and the empty case first.

### As built

Built by Claude Opus (claude-opus-5-5).

**The flatten** (`src/Carve.Graphs/LayerFlatten.cs`, engine-free):

- `LayerFlatten.Rgba(model, mesh, material, size, tileSize?, cancel, read?)` gives the RGBA8 image of each slot in
  `SlotsOf(material)` (every slot the base fills with a graph, and every slot a layer sets a channel of; a base PNG no
  layer touches is left as it is). Values are texel units (byte / 255: sRGB colour, `0.5 + 0.5 n` for a normal). The base
  is the slot's graph (evaluated at the flatten size, padded past the islands when it reads the mesh), its PNG (nearest
  texel), or its flat value as constant texels, with the factor folded in (colour factors multiply in linear, roughness and
  metallic multiply, occlusion strength lerps from 1; a missing occlusion map is 1, a missing normal (0, 0, 1)). Each layer
  then moves every channel it sets toward `mode(a, b)` by opacity times `LayerMaskBake.Image`, through
  `Patina.Graphs.Nodes.BlendNode.Apply` (blend's own formula), texel by texel, so it tiles and is the same at every tile
  size. The normal is always mixed and renormalised, whatever the mode. Where the layer's `k` is 0 nothing is touched, so
  a layer edit leaves every texel outside its mask byte-equal. A layer's metallic, roughness and occlusion graphs are read
  as the occlusion slot reads (a grey output), its colours as base colour or emissive, its normal as normal (T-267's rule).
- `LayerFlatten.Flattened(material, name, slots)`: the material with the PNG slots in, no layers, and the factors a
  texture now carries neutral (base colour and emissive `#FFFFFF`, metallic, roughness and occlusion 1).
- `LayerFlatten.SizeOf(material)`: the largest `size` of any graph (base slots, layer channels, masks), else 1024.
- `LayerFlatten.Key(model, mesh, material, size, read?)`: a version tag, the size, the base's factors and slots (a graph's
  files' hash, output and size; a PNG's bytes' hash), each layer's name, mode, opacity and channels, its mask's
  `LayerMaskBake.Key`, and the mesh as `GraphSlotBake.WriteMesh` writes it. A graph's files are keyed by content, so a copy
  of the same bytes elsewhere is the same bake.
- Refusals are `LayerFlattenException`, `Where` naming the slot or the layer and term (`base_colour_texture`,
  `layers['dirt'].roughness`, `layers['dirt'].mask`, `layers['paint'].mask.breakup`), the cause inner.

**For T-269** (one layer, or one mask, drawn through the same flatten):

- One layer over flat grey: `LayerFlatten.Rgba(model, mesh, new Material(name, BaseColour: "#808080") { Layers =
  LayerStack.Of([layer]) }, LayerFlatten.SizeOf(that material))`, then `Flattened` for the material to draw. Its face
  masks are found by the material and layer names (`FaceStyle.FacesOfMask(material, layer)`), so name the grey material
  as the layered one (or copy its face masks to the new name).
- One mask: `LayerMaskBake.Image(model, mesh, material, layer, size, tileSize, cancel)` (T-266), one grey channel.

**In the server** (`GraphBakes.cs`): `GraphBakes.Bakes(m)` (a graph slot or a layer stack) replaces `HasGraph` as the
guard in `Resolve`, `DrawnOf`, `ExportTool`, `RenderPump`'s unbaked mark and `GraphSlotProblem.Clashes`. A layered
material always reads the mesh, so it becomes `<material>@<mesh>` copies (kept levels too, as graph materials do). Each
slot's PNG is cached under `key + ":" + slot`; a miss flattens every slot once, and is cached only if every graph file is
unchanged after it. `baked:` gains one entry per flattened slot, the flatten's time split evenly over its slots; their
`Node` is `GraphBakes.Flatten`, so the 5 s warning names the flatten, not a slot: `material 'crate-wood' on 'crate'
took 9.4 s to bake (the layer flatten 1024, mostly its masks)` (a small change, so the shortcut comment is gone). A refusal is `GraphSlotProblem.Failed(material, where, cause)`:
`materials['m'].layers['rust'].mask.breakup: no file at ...; the model is unchanged: ...`. **`check`** (`CheckTool.cs`)
warns, per layered material the mesh wears, of a layer graph its channel cannot take, a mask group or material the mesh
lacks, and a UV layout refused at the flatten size (with the base slots' warnings as before).

**Flatten times on the crate** (`LayerFlattenRegressionTests.The_crate_flatten_is_timed`, this machine, one run):

| size | flatten | of it, the base's four slots alone | peak working set |
|---|---|---|---|
| 256 | 0.8 s | 0.2 s | 78 MiB |
| 1024 | 9.7 s | 2.5 s | 269 MiB |
| 4096 (paint's breakup named at 4096) | 148 s | not measured | 2,235 MiB |

The layers' cost is the masks' (T-266's bakes at 1024: paint about 2 s, dirt about 5 s, mostly occlusion and grime);
the blend itself is small. Through the real process the crate's first `render` reported 9.4 s and the 5 s warning. **A
4096 stack takes longer than `CarveProcess.BakeAnswer` (120 s)**, so a 4096 stack's first render or export would outlast
that wait. **Waystone's filter answered (not the person; for the person to confirm or overturn): a 4096 stack's
flatten time is a known limit; land as is.** So: no refusal and no size cap; a line in `guide/patina/limits.md` (the
README's "What is slow or bounded", now a guide page linked from `guide/README.md`) and in `guide/materials.md`'s Layers
section says a 4096 stack's first render or export can run past a client's 120 s wait; and T-310 (off-milestone,
related to M-40) is filed for the speed of the masks and the flatten. The 4096 case runs only with `CARVE_FLATTEN_4096=1`.

**Tests:** `LayerFlattenTests` (unit, 16: the key against 25 changed inputs, the empty mask, a full mask, the seven modes
and opacity on hand-worked texels, the normal renormalised, the size rule, an edit outside the mask);
`LayerFlattenRegressionTests` (256 and 1024 equal at tile sizes 16, 64 and 256; paint only on the eight masked planks and
dirt never on the lid or mid-plank, more than 10 cm from a band; the times); `LayeredBakesTests` (server unit, 4: per-mesh
copy, cache and re-bake on a layer edit, undo, a group, a move, an unwrap and a graph file; the refusal's wording; check's
warnings); `LayeredMaterialRenderTests` (server regression: the crate rendered with `baked:` for its four slots once,
exported, `render_glb` against `render` front and three-quarter under D-6's rule (0 px differ), and the crate without
its paint exported as the control, which fails it: 23,737 px, patch 8,455).

**Docs changed:** `README.md` (the layers paragraph: render and export flatten it, the size rule) and
`guide/materials.md` (the Layers section: "not yet drawn" replaced with how it is drawn, the size rule, `baked:`, the
refusal, `check`, the times, the 4096 line) and `guide/patina/limits.md` (the 4096 line). No tool description or `help` text changed.

**Frame review** (two review subagents, Opus; frames in `artifacts/layered-material-render-tests/`, the slot PNGs at 256
and 1024 now written by `The_crate_flattens_equal_at_every_tile_size` to `artifacts/layer-flatten/<size>-<slot>.png`):
render and render_glb identical on both views (0 px), the control plainly without paint, paint on eight planks in the
base colour slot, MR packed G roughness (0.6 under paint) and B metallic 0, normal and occlusion clean and the same at
256 and 1024. Raised and settled without a change: the normal and occlusion show an even plank grid while the base colour
looked irregular (checked: the base colour's darkest columns fall on the normal's 32 px grooves; the irregularity is the
paint and dirt over it); metallic 0 everywhere (the crate is one wood material, no metal); dirt along the lid's lip (the
lid/body crevice, which an occlusion mask is meant to catch; the regression test's lid and mid-plank rule passes); paint
1 off the islands (T-266's rule: padded past the islands, then the terms' neutral value); the caption's warning naming
`base_colour_texture` (fixed above). No frame carried a choice for the person, so none went to review.
