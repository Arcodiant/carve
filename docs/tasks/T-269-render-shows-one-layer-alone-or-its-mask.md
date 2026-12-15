---
description: >-
  render takes layer {material, name} and show layer or mask, and the uvs look draws a layer's mask, so an agent sees what each layer contributes
---
# T-269 — render shows one layer alone or its mask

**Status:** In Progress

**Pri:** P2

**Milestone:** M-30

**Batch:** — (standalone)

**Depends on:** T-268

**Verify:** server-unit, server-regression, scenario-bakes

## Goal

An agent sees what one layer contributes. `render` takes `layer: {material, name}` with `show` `layer` (the default)
or `mask`, and the `uvs` look's `image` takes `{material, layer, mask: true, size}`, as sketched and agreed at planning.

## Scope

- **`show: "layer"`**: faces wearing the material are drawn with that layer alone, its mask over flat mid-grey
  (#808080, roughness 1, metallic 0). Every other material is drawn as normal. The caption reads
  `crate-wood/paint (layer 2 of 3) alone over grey; mask: <terms>`.
- **`show: "mask"`**: the material's faces drawn unlit in the mask's grey (white is 1). The caption names the terms.
- **`uvs` look**: `image: {material, layer, mask: true, size}` draws the mask under the layout, as T-165 draws a graph
  output. `mask: false` draws the layer alone.
- Both go through T-268's flatten, cut to one layer or one mask, and are cached by the same key.
- **Errors**:
  - an unknown material or layer (the names are listed);
  - `show` without `layer`;
  - `layer` with mode `wireframe`, `normals` or `checker`, or with `weights`.
- **Text**: `render`'s description has no room. Add one clause and move a matching amount of text to its
  `Reference`, then re-measure.
- **Frames**:
  - Create `scenarios/Carve.Scenario.Layered` (suite `scenario-layered`) with its first stage,
    `LayerViewsStage.cs`: it opens `samples/crate-layered.carve` with the graphs beside it and draws each layer
    alone and each mask, from `front`, `back` and close on a band (zoom 4), plus the `uvs` mask of `dirt`.
  - Every pixel is worked from the geometry and the flattened texels, as the Weathered scenario does.
  - Each positive check is shown failing on a break made on the scenario side (`CARVE_LAYERED_BREAK`: `mask-swap`,
    `mirror`, `layer-off-by-one`).
  - Add a `uvs` mask frame to the Bakes scenario's `GraphImageStage.cs` only if no Layered frame covers it.
- **README**: `render`'s `layer` and `show`.

## Notes

- Read M-30's **Decided at planning (2026-12-01)** in `docs/milestones/M-30-layered-materials.md` first: every
  decision there binds this task. A rule it does not settle, or a check this task would loosen, goes back to the
  person rather than landing (CLAUDE.md, *Ask, don't land*).
- Re-measure every tool description this task touches against the 3,686 cut (`HelpToolTests`): `define_material`
  and `render` are within about 100 characters of it today, so new text goes to the tool's `Reference` (`help`).
- The look is agreed (M-30's sketch). A change to it goes back to the person.
- It draws new frames. Plan the frame review as its own agent, which opens every frame and the goldens, and have the
  person approve the set before it lands.
- It creates `scenario-layered` in `tests.json` and `Carve.slnx`, and owns the scenario project until T-270, which
  adds its stages through a `LayeredStages.cs` list (a later stage adds its file and one line there).
- This task creates suite `scenario-layered`; add it to this file's `**Verify:**` line in the commit that adds it to
  `tests.json`, as T-167 did.
