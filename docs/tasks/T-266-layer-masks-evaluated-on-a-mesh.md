---
description: >-
  A layer's mask is evaluated on a mesh's UV layout from its faces, a group or material, an occlusion or curvature range and a breakup graph output, with the crate's breakup graphs in samples/graphs
---
# T-266 — Layer masks evaluated on a mesh

**Status:** In Progress

**Pri:** P1

**Milestone:** M-30

**Batch:** — (standalone)

**Depends on:** T-265

**Verify:** core-unit, graphs-unit, graphs-regression, patina-unit

## Goal

A layer's mask (T-265) is evaluated on one mesh's UV layout to a grey image, from its terms: faces, a group or
material, an occlusion or curvature range, and a breakup graph output. `samples/graphs/breakup.texgraph` gives the
crate its two breakups.

## Scope

- **Mask evaluation** (`src/Carve.Graphs`, engine-free, new files): given a `LayerMask`, a `Model`, a mesh and a size,
  it gives a grey image. Each term is evaluated and they are multiplied:
  - `faces`: 1 on the mesh's masked faces, else 0. Add a `MaskSource` for a face set beside `Group` and `Material`
    (`src/Carve.Core/Baking/BakeMasks.cs`).
  - `group` and `material` as `mesh_mask` reads them.
  - `map`: occlusion or curvature from `Carve.Core.Baking` with its parameters, then `clamp((v - lo) / (hi - lo))`,
    inverted if asked.
  - `breakup`: the graph output, evaluated as a graph slot is (`GraphSlotBake`) at the mask's size.

  It is padded 8 texels past island borders as mesh-reading slots are.
- Shape it so T-268 can compile a mask into the stack's evaluation: either as an image source a graph node reads, or
  as nodes. That is this task's choice, written down for T-268.
- **A key** for a mask, as `GraphSlotBake.Key` keys a slot: the graph files' hash, the terms, the size, and the mesh's
  surface where a term reads it. A test holds that changing any one of these changes the key.
- **Content**: `samples/graphs/breakup.texgraph`, outputs `speckle` (paint chipped to about 85% cover) and `grime`
  (soft blotches), both grey. Its PNGs are written by `tools/Patina.SampleGraphs` and held by
  `PatternSamplesTests`, as the other samples are, and it passes `check`.
- **Tests**:
  - `unit`: each term on the crate (built as T-265's sample is), worked by hand:
    - the faces term, exactly 1 on the masked planks' texels and 0 elsewhere;
    - an occlusion term of 0.75 to 0.98 inverted, 0 on the lid and 0 at mid-plank, and above 0.5 within 1 cm of a
      band (the probe below);
    - the product;
    - the faces term carried after an extrude;
    - every refusal (an unknown group or material on this mesh, a bad range, an unknown output);
    - neutral behaviour where `mesh_mask` has one.
  - `regression`: the mask at 256 and 1024, equal at every tile size.
- **README**: the breakup sample. **CLAUDE.md** Layout: `Carve.Graphs` gains mask evaluation.

## Notes

- Read M-30's **Decided at planning (2026-12-01)** in `docs/milestones/M-30-layered-materials.md` first: every
  decision there binds this task. A rule it does not settle, or a check this task would loosen, goes back to the
  person rather than landing (CLAUDE.md, *Ask, don't land*).
- Re-measure every tool description this task touches against the 3,686 cut (`HelpToolTests`): `define_material`
  and `render` are within about 100 characters of it today, so new text goes to the tool's `Reference` (`help`).
- Design-heavy for T-268: whether a mask is an image source or nodes decides how T-268 compiles a stack. Write it
  down in **As built**, with the key's fields.
- **Probe at planning (2026-12-01):** through the published carve (`bake occlusion`, 2048, 32 rays, reach 0.1) on a
  stand-in of the agreed crate (faces unwelded, one atlas cell each, a 0.6 m box with 3 x 8 cm bands):
  - on the side planks, occlusion is 0.40 at a band's edge, 0.67 at 1 cm, 0.82 at 2 cm and 0.94 at 4 cm;
  - it is exactly 1.000 from 10 cm on, and on the whole lid;
  - the bake took 1.4 s.

  Re-measure on the real sample before fixing a number. A number that differs much goes back to the person.
- T-267 runs beside this task. It validates masks at definition but evaluates nothing, so neither touches the
  other's files. `README.md` is shared: keep both sides.
