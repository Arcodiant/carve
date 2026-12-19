---
description: >-
  RV-165 fixes in the layer tools, docs and scenarios
---
# B-30 — RV-165 fixes in the layer tools, docs and scenarios

**Status:** In Progress

**Severity:** Major

**Milestone:** M-30

**Verify:** server-unit, scenario-layered, scenario-replay

## Symptom

The findings of [RV-165](../reviews/RV-165-review-of-m-30.md) in the layer tools' text and checks, the docs
and the scenarios: the second, third, fourth and sixth under *the MCP tools*, and the first, second, third, sixth and
seventh under *the whole diff*.

## Cause

The review findings came from T-267, T-269 and T-270 landing in order: T-270 rebuilt the crate after T-267 wrote its example, no test held the example to the sample, and several parsers, refusals and the subfolder script path were never exercised. CLAUDE.md was rewritten whole with CRLF by T-269.

## Fix

Done by Sonnet (claude-sonnet-5-5).

- Tools 2 (no guide page for render layer/show and the uvs layer image): fixed; guide/materials.md Layers section, guide/asking-the-mesh.md (the page tools.md points render to) and the tools.md row's link.
- Tools 3 (render's image argument omits the layer form): fixed in ImageArgumentText (a separate small hunk in RenderTool.cs); it is a schema description, not the tool description, so render's 3,686 cut is unchanged (HelpToolTests pass).
- Tools 4 (faces mask covering no faces of the material): fixed; define_layer warns per mesh (empty term, or none of its faces wear the material), the layer is kept; test A_faces_mask_that_covers_none_of_the_materials_faces_warns_and_is_kept.
- Tools 6 (untested risky paths): fixed; refusal rows for mask.foo, a breakup that is not an object, and every map refusal; the layer-with-weights and uvs image refusals in LayerViewRenderTests (image without material takes the graph form, so image.material is not reachable); a subfolder script test for the nested mask.breakup.graph (../planks.texgraph).
- Whole 1 (worked example paints bottom and lid): fixed; the example in LayerTools.cs and guide/materials.md uses [106,110,114,118,124,128,136,140] with the speckle breakup; the test holds faces, breakup, colour and roughness to the sample.
- Whole 2 (CLAUDE.md CRLF and stray CR): fixed; LF restored, git diff against the merge base shows only M-30's changes.
- Whole 3 (Layout stale): fixed; Layered row as built, LayerFlatten, crate-planks.texgraph, Carve.LayeredLoad.Tests, Carve.LayersAcceptance.Tests (layers-unit), the layers-round and layered-scenario scripts.
- Whole 6 (LayerViewsStage compares render with render): fixed in wording (stage docstring, csproj comment, T-269's as built, CLAUDE.md row); no code change.
- Whole 7 (replay "first replaced"): fixed; EveryToolStage now replaces paint by name with an index, so scenario-replay covers both.
## Verified by

Sonnet (claude-sonnet-5-5): cairn bug B-30 verify (server-unit, scenario-layered, scenario-replay and the rest); LayerViewRenderTests (regression tier) run alone, passing.