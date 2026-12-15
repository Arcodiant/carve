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

### As built

By Claude Opus (claude-opus-5-5), across two agents (the first handed off at its 60-call checkpoint).

**The mask design, for T-268: the mask is an image source, not nodes.** `LayerMaskBake.Image(model, mesh, material,
layer, size, tileSize?, cancel)` (`src/Carve.Graphs/LayerMaskBake.cs`) gives one grey `BakeImage`, the product of the
layer's terms, which T-268's flatten reads as `blend`'s mask. The terms:

- `faces`: `MaskSource.Faces` and `Bake.FacesMask(layout, faces)` (`src/Carve.Core/Baking/BakeMasks.cs`, beside
  `Group` and `Material`), 1 on the faces of `FaceStyle.FacesOfMask(material, layer.Name)`, else 0, finished as
  `mesh_mask` is. A faces term with no ids on this mesh gives 0, not a refusal.
- `group` and `material`: through `MeshBakeSource.Mask`, as `mesh_mask` reads them.
- `map`: `MeshBakeSource.Occlusion` or `.Curvature` with its parameters, `clamp((v - lo) / (hi - lo))`, `1 - t` when
  inverted.
- `breakup`: evaluated at the mask's size (not the breakup's own `size`) by `GraphEvaluator`, the registry bound to
  the mesh only when the graph reads it; grey outputs only.

When any term reads the mesh the product is padded 8 texels (`Bake.Pad`); past the padding it reads the product of the
terms' neutrals. **"Neutral where `mesh_mask` has one"** is read as: past the padding a group, material or faces term
reads 1, as `mesh_mask` does (`Past_the_padding_a_term_reads_its_neutral_as_mesh_mask_does`). A breakup alone that
reads no mesh is left as evaluated (it tiles) and its key holds no mesh. Refusals are `LayerMaskException`.

**The key** (`LayerMaskBake.Key(model, mesh, material, layer, size, breakupFiles?)`): `"layer-mask"`, size, group,
material, the faces flag, the map (kind, lo, hi, invert, rays, reach, width), the breakup files' hash and output; with
a mesh-reading term, the mesh's surface through `GraphSlotBake.WriteMesh` (factored out of `GraphSlotBake.Key`, its
bytes unchanged) and the layer's face ids on the mesh. `ReadsMesh(mask, breakupFiles?)` says which.

**Content:** `samples/graphs/breakup.texgraph`, `speckle` (85.1% cover at 128 or more, crisp) and `grime` (31.2%,
soft), its PNGs written by `tools/Patina.SampleGraphs` and held by `PatternSamplesTests`; `check` by the existing
`CheckSamplesTests` sweep. The sample is described in `guide/patina/samples.md`, not README: README only points
samples at the guide pages.

**Tests:** `LayerMaskBakeTests` (unit, 7) and `LayerMaskBakeRegressionTests` (4, 256 and 1024 at every tile size).
`tests.json`: `samples/crate-layered.carve` added to `graphs-unit` and `graphs-regression` inputs. No tool description
or help text was touched.

**Measured on the real sample** (occlusion 32 rays, reach 0.1, 256 and 512 agree; middle-row planks, by distance from a
band, away from the upright corners): 0.55 mean at 0-5 mm (min 0.47), 0.64 at 5-10 mm, 0.71 at 1-1.5 cm, 0.83 at
2-2.5 cm, 0.94 at 4-4.5 cm, exactly 1.000 from 10 cm, and the mask 0 on the lid. The planning probe (0.40 at the
edge, 0.67 at 1 cm, 0.82 at 2 cm, 0.94 at 4 cm) agrees but at the edge, which is a mean over 5 mm here. Both band edges
of a plank read alike (0.91 to 0.97 mean within 2 cm of each).

**Upright corners (Waystone's filter's answer, 2026-12-15, for the person to confirm or overturn):** within 2 cm of the
box's upright corners the inverted occlusion mask falls to **0.44** within 1 cm of a band: there the air is open on two
sides, so fewer rays are blocked than on a plank's flat run. The filter's answer is that the corners stay out of the
dirt check: the full check (above 0.5 within 1 cm of a band) holds on every other texel, and only texels within 2 cm of
an upright corner are left out, named `NearAnUprightCorner` in the test. The range and threshold are unchanged. T-270's
Notes say the frame review looks at the dirt there, and corner posts go back to the person if it reads too thin.

**Mask images** (`artifacts/crate-paint-mask-512.png`, `crate-dirt-mask-512.png`, not tracked), reviewed by a subagent
by eye: paint is 0 on the lid and bands, chipped to about 85% on the planks; dirt is 0 on the lid and mid-plank and
lies along the band edges. Its findings, and what was done:

- Paint is white-with-chips in empty atlas space past the padding: that is the neutral reading above, as specified.
- Dirt's gradients are grainy: 32 occlusion rays, as the sample names; not a mask defect.
- It saw no grime in dirt: measured, it is there (dirt over the map term where that is above 0.2 has quantiles
  0 / 0.09 / 0.33 / 0.68 / 1, grime's own on the islands 0 / 0.08 / 0.33 / 0.62 / 1).
- It saw dirt on one side of each strip only: measured, both band edges read alike (above).
- Curved island borders in the atlas: the unwrap's, not this task's.

`tools/Patina.SampleGraphs --canonical` rewrites every graph with LF endings; those were restored and only `breakup`
kept.
