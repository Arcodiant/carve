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
