---
description: >-
  render takes layer {material, name} and show layer or mask, and the uvs look draws a layer's mask, so an agent sees what each layer contributes
---
# T-269 — render shows one layer alone or its mask

**Status:** Done

**Pri:** P2

**Milestone:** M-30

**Batch:** — (standalone)

**Depends on:** T-268

**Verify:** server-unit, server-regression, scenario-bakes, scenario-layered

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
  - Every pixel is worked from the geometry and the mask values the product's own `uvs` mask frame shows (not from an independent evaluation of the masks: that is held by the Graphs tests, `LayerMaskBakeTests`, and the Seen stage's dirt gap and lid).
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

### As built

Written by Claude Sonnet (claude-sonnet-5-5).

- `render` takes `layer {material, name}` and `show` `layer`|`mask`: `GraphBakes.Resolve(model, cancel, LayerView?)` cuts the flatten to one
  layer over `#808080` or to the mask (an unlit copy named `...~mask`; `#` is refused in a material name). Caption via
  `RenderTool.LayerCaption`/`MaskTerms`; refusals in `RenderTool.ReadLayer`/`LayerRefusal`; long forms in `RenderTool.LayerText`
  (render's description stays under the 3,686 limit). The `uvs` look takes `image {material, layer, mask, size}`
  (`GraphBakes.LayerImage`). Also fixed: a layered material with no graph gave its flatten PNGs a non-absolute path.
- Tests: `LayerViewRenderTests` (refusals, captions); `EditToolDefinitionTests` property list gained `layer`, `show`.
  Scenario `scenarios/Carve.Scenario.Layered` (suite `scenario-layered`): 14 frames, each layer alone and mask from the front, back and
  a close, plus the uvs masks; each of `CARVE_LAYERED_BREAK=mask-swap|mirror|layer-off-by-one` fails it.
- The person's decision (their own answer, from the frame review): the crate's dirt layer was nearly invisible (`front-dirt-alone` and the old
  dirt close showed none, `back-dirt-alone` was faint). The person chose both: (1) here, reframe the dirt close onto where the mask is strong and
  add a check that dirt alone visibly darkens; (2) in T-270, add corner posts to the crate so dirt reads (noted in T-270's Notes; the sample is not changed here).
- Dirt close now: the strongest cluster of the mask (sum of values within 0.15 m), seen from the front or back, whichever holds more
  (it is the back, mask sum 4.4, vs. one texel before). New check on close dirt: at least 10% of seen texels darker than the bare grey by 0.1;
  the on-minus-off luma check stays (-0.1). Old close measured against it: one on texel in 121 seen, so under 1% could be dark (bound from the mask,
  the old frame itself was not re-measured); the new frame measures 12.7% (0.127), on minus off luma -0.287. The 12.7% is close to the 10% line.
  The close dirt needs 3 on texels, not 1. No other check loosened.
- Frame review (subagents, Sonnet): paint alone and masks clear; the reframed dirt close shows a soft dark gradient under the ledge lining up with the
  mask, subtle but visible; no blank or misaligned frame. `uvs` dirt mask shows streaks along the strip edges.
- Person's review (round-1, 5 frames, comment): returned `commented` with no notes and no objection; the result did not say whether it was the
  person's or the filter's, so no claim is made beyond "no change asked".
- Not checked: dirt-alone is still subtle on the crate until T-270's corner posts land; T-270 must re-check the dirt views and luma check.
