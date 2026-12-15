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

### Hand-off

Written by Claude Sonnet (claude-sonnet-5-5) at the checkpoint (about 60 tool calls); not finished.

**Done and committed (server, commit `T-269: render shows one layer alone or its mask`):**

- `render` `layer {material, name}` and `show` `layer`|`mask`: `GraphBakes.Resolve(model, cancel, LayerView?)` cuts the
  flatten to one layer over `#808080` or to the mask (an unlit copy named `...~mask`, built by `PbrMaterials.Build` as the
  layout material, textured by the mask PNG). Caption line via `RenderTool.LayerCaption`/`MaskTerms`. Refusals listed in
  `RenderTool.ReadLayer`/`LayerRefusal`. `uvs` look: `image {material, layer, mask, size}` (`GraphBakes.LayerImage`,
  `SheetVersions.Uvs`). Fix on the way: a layered material with no graph (flat channels only) gave its flatten PNGs a
  non-absolute path, which `Model.WithMaterial` refused.
- Tool text: render's description 3,609 -> 3,637 of the 3,686 limit (one clause added, the EMPTY sentence shortened;
  the long forms are in `RenderTool.LayerText`, part of the Reference). `HelpToolTests` and `RenderDefinitionTests` passed.
- Test `tests/Carve.Server.Tests/LayerViewRenderTests.cs` (regression): the refusals, the three draws' captions. Passed.

**Done, not yet committed or checked in a full verify:** the scenario `scenarios/Carve.Scenario.Layered` (joins
`Carve.slnx`; suite `scenario-layered` in `tests.json`, added to this file's Verify line; stage `LayerViewsStage.cs`,
list `LayeredStages.cs`). It runs clean here (`pwsh scripts/run-scenario.ps1 layered`, frames in
`artifacts/scenarios/layered/5/frames`: 14 frames, `layered-{front,back,close-paint,close-dirt}-{paint,dirt}-{alone,mask}`
and `layered-uvs-{paint,dirt}-mask`), and each of `CARVE_LAYERED_BREAK=mask-swap|mirror|layer-off-by-one` fails it (9, 11, 13 checks).
Checks: mask frame pixel R vs the uvs texel (mean distance <= 0.12; on minus off >= 0.6 paint, 0.2 dirt); paint alone
green where its mask is 1; dirt alone darker where its mask is on. Dirt's mask is sparse (48 of 864 sample texels above
0.15), so its "on" is above 0.3 and a dirt close holds one on texel (need 1 in a close, 3 in front/back, paint 8): my own
choices, mentioned for the review.

**Left:**

1. `cairn task T-269 verify` (server-unit, server-regression, scenario-bakes, scenario-layered); fix what it shows.
2. Frame review: a subagent opens every frame in `artifacts/scenarios/layered/<last>/frames` (contrast: dirt masks will be
   nearly black by nature; check they are not blank), report per frame; fix defects. Then `mcp__waystone__review` with a
   narrowed set (front/back/close paint alone, a paint mask, the dirt mask, a uvs mask) under
   `G:\My Drive\artifacts\carve\M-30\T-269\round-1`, saying the look is agreed and what is judged. NO frames opened by me yet.
3. Docs: `README.md` (`render`'s `layer` and `show`), `guide/` render page and `guide/tools.md` row, CLAUDE.md Layout row
   for `scenarios/Carve.Scenario.Layered`.
4. `### As built` (name Sonnet), `cairn lint`, `cairn task T-269 finish` from the worktree.

**Surprising:** `#` is refused in a material name by `Model.WithMaterial`, so the mask copy's marker is `~mask` (a copy has
an `@`, which no material name holds). `Peek`/`Drawn` are keyed by model, so a layer view and a plain render of one model
replace each other's cached resolve (correct, one re-resolve; no stale frame).

#### Hand-off update (Sonnet 5.5, second session)

Rebased: already on origin/milestone/M-30. Docs done (README, guide/tools.md row, CLAUDE.md Layout row). verify failed only on
`EditToolDefinitionTests` (exact `render` property list); added `layer`, `show` to it, passes alone; full verify not re-run.
Frame review of run 5 (two subagents, 14 frames): paint alone/mask, back-dirt-mask, uvs masks, close-paint: clear.
DEFECT: `front-dirt-alone` and `close-dirt-dirt-alone` show no visible dirt (the mask is sparse: thin strips under the lips;
front close catches only a corner ramp at ~0.4-0.5); `back-dirt-alone` smudges are faint; `front-dirt-mask` marginal. The
"on above 0.3 / one texel in a close" checks pass while the layer is invisible, so they are too lenient. Not sent to the person.
Milestone line 73 allows adding corner posts to the dirt mask "only if the frames show the dirt too thin": a sample/plan change
(T-270's sample) for the person to decide, or reframing the dirt close onto a vertical island edge plus a luminance-drop check
on dirt-alone. Not done; waystone review not sent.
