---
description: >-
  Review of M-30
---
# RV-165 — Review of M-30

**Status:** Answered

**Reviews:** M-30

**Round:** 1

**Previous:** —

**Diff:** f477eb2568ce65fa5d35fd6e85965a79e683de69 against b467a8394554c69261358c9e7091db416ff25169

**Reviewer:** claude-opus-5-5 x4 (the Core and file; the Graphs and bake cache; the MCP tools; the whole diff)

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings, saying
     what was found and where, with an **Outcome:** line left as —; the implementer fills each
     with `fixed`, `skipped: <reason>` or `no change needed: <reason>`, then sets
     **Status:** Answered. Several reviewers in one round write into this one file, each under
     its own `## Findings: <its part>` heading in place of ## Findings; every ### under any of
     them is a finding. See the cairn skill's references/artifacts.md and orchestration.md. -->

## Findings: the Core and the Carve file (claude-opus-5-5)

### A kept level's face mask comes back when a deleted layer's name is reused
**Severity:** Minor
`Model.WithoutLayer` and `Model.WithLayer` (`src/Carve.Core/Model.cs:204-209` and `:181-183`) change face masks only through the private `WithFaceMasks` (`Model.cs:233-243`). That method walks `_meshes` and never a part's `Levels`. Its doc says the layer's face masks go ("without the layer ... and its face masks"), but a kept level keeps its copy of every mask. The writer hides this by filtering on `faceLayers` (`CarveFile.cs`, `Write`: the `faceLayers` set passed to `WriteMeshKeys` for the live mesh and for each level). That filter goes by (material, layer) name only, so the stale mask is written again once a layer of the same name with a faces term exists.
Failure scenario, all through the tools T-267 wraps:
1. `define_layer` on material `m`, layer `paint`, mask `faces` `{box: [1]}`.
2. `keep_level box 0`. Level 0 is a copy of the live mesh, so it carries `paint: [1]`.
3. `delete_layer m paint`. The live mesh loses the mask; level 0 still holds `paint: [1]` in memory.
4. `define_layer` `m`/`paint` again with mask `faces` `{box: [4]}`.

The live mesh now has `paint: [4]`, but level 0 still has `paint: [1]`. A render or bake of level 0 (`GraphBakes` bakes each level through `model.With(part, level.Mesh)`) shows paint on face 1. `save` writes `"face_masks": [{"material": "m", "layer": "paint", "faces": [1]}]` into level 0, and the read accepts it, because `CheckMasks` finds a layer `paint` with a faces term.
If the user had saved and reopened between steps 3 and 4, the version-13 file would not hold the level's mask, and step 4 would give a different model. The same calls therefore give different files depending on whether a save/open happened in between. That breaks the rule that the in-memory model is what the file holds.
Step 3 can also be `define_layer paint` with a `group` mask in place of `faces` (`WithLayer` → `WithFaceMasks(..., null)`, live meshes only), with the same result. The retrospective records this edge as untested ("Never verified"). It is still reachable through the tools.
**Outcome:** fixed

Fix: (B-29): delete_layer, define_layer and Model.WithMaterial drop kept levels' face masks; the reviewer's scenario is a test, in memory and after save and reopen.

### Face masks on kept levels have no test through the file or the layer edits
**Severity:** Minor
Version 14 adds `face_masks` to a level (`LevelKeysV14`, `CarveFile.cs:182`). The writer writes level masks (`WriteMesh` → `WriteMeshKeys(..., faceLayers)` for each level), and the reader checks them (`CheckMasks(own[j].Mesh, "meshes[i].levels[j]")`). `MaterialLayerTests` has no case with a part level. None of the round-trip test (`A_layered_model_round_trips_by_content_and_bytes_as_version_14`), the refusal table (`Refusals`) or the version-13 refusal (`A_version_13_file_does_not_take_layers`) puts a mask on a level, and no other test in `tests/` touches levels together with face masks.
Two failures this leaves uncaught:
- A regression that wrote level masks unfiltered, or read them with `LevelKeysV9`. A layered model with a kept level would then save a file that its own build refuses at `meshes[0].levels[0].face_masks`, or would drop the level's masks on read, losing data in the user's file.
- The stale-mask case in the finding above.

The second is the riskiest path through the file that this milestone added.
**Outcome:** fixed

Fix: (B-29): a level's face mask is tested through the file and the layer edits.

## Findings: the Graphs and the bake cache (claude-opus-5-5)

### A base PNG that PngReader cannot read breaks render and export of a layered material with an unhandled exception, and check says nothing
**Severity:** Major
`LayerFlatten.Decoded` (src/Carve.Graphs/LayerFlatten.cs:376-389) decodes a base slot's PNG with `PngReader.Decode`. That reader refuses palette, 16-bit and interlaced PNGs with `PngReadException`, which derives from plain `Exception` (src/Patina.Graphs/Imaging/PngReader.cs:7, 76-80). `define_material` accepts any PNG whose signature and IHDR size are valid (`MaterialTexture.PngProblem`, src/Carve.Core/Material.cs:36-47), and the engine draws those PNGs today. `LayerFlatten.At`'s filter (LayerFlatten.cs:486) does not list `PngReadException`, so the exception is not wrapped as a `LayerFlattenException`. `GraphBakes.Layered` catches only `LayerFlattenException` (src/Carve.Server/GraphBakes.cs:193), and render (`SheetVersions.cs:67`) and export (`ExportTool.cs:176`) catch only `GraphSlotProblemException`.
Scenario: a material whose `base_colour_texture` is a palette PNG (a common output of pngquant and other optimisers) or a 16-bit PNG (a common Substance or Photoshop export) renders fine. When `define_layer` adds any layer touching base colour, every `render` and `export` fails with the SDK's generic tool error, which names no material, slot or cause. `check`'s `LayerWarnings` (CheckTool.cs:81-107) does not try the base PNGs, so it stays silent. No test covers a base PNG slot that PngReader refuses.
**Outcome:** fixed

Fix: (B-29): an unreadable base PNG gives a refusal naming the slot and file, caught like the others; check warns of it. The reader was not extended.

### At 4096, and on several meshes at 2048, the layered slots thrash the 512 MiB cache, so every render flattens again
**Severity:** Major
`Put` counts each entry as its PNG plus `size*size*4` decoded bytes (GraphBakes.cs:384-397). A flatten puts one entry per slot (GraphBakes.cs:181-185). The crate's `crate-wood` writes 4 slots, so at 4096 that is 4 x (67.1 MB + PNG). With noise PNGs of 30-60 MB each, one mesh comes to about 400-510 MB against `CapBytes` = 536.9 MB. With two meshes wearing the material, or a fifth slot (emissive), the total passes the cap. Eviction only spares the entry being inserted (`oldest != entry`), so the later puts evict the earlier slots of the same flatten or of the other mesh. On the next `Resolve`, `pngs.Values.Any(p => p is null)` (GraphBakes.cs:175) is true and the whole flatten runs again. Every following render does the same.
Scenario: a 4096 layered material on two meshes, or at 2048 on about five meshes (5 x 4 x roughly 27 MB is past the cap). Each `render` takes the known 148 s per mesh at 4096 and never reaches a cache hit, which is past a client's 120 s wait every time, not only the first. The one-layer views (`Viewed`) add more entries under other keys and make it worse. No test fills the cache with a layered bake.
**Outcome:** fixed

Fix: (B-29): the cache counts only the PNG bytes it holds, so a 4096 flatten's slots no longer evict one another; tested under a small cap. No size cap added.

### A layer's mask is neither cached nor shared, so a paint-only edit traces occlusion again, and two layers trace it twice
**Severity:** Minor
`LayerMaskBake.Image` builds a new `MeshBakeSource` on every call (LayerMaskBake.cs:39). `MeshBakeSource` caches its layout, its ray caster and its maps per instance (MeshBakeSource.cs:23-25). `LayerFlatten.Rgba` calls `Image` once per layer and has a third source of its own (LayerFlatten.cs:217, 226). `GraphBakes`' per-mesh `sources` sharing (GraphBakes.cs:91) is not used for layered materials. The mask bitmap is not cached apart from the whole flatten: the cache key covers the entire stack (LayerFlatten.Key), and only the slot PNGs are stored.
Scenario: the acceptance's brief 2, "change only the paint colour", changes the flatten key. The whole flatten runs again, including the dirt layer's occlusion trace, which the retrospective names as most of the 148 s at 4096. A stack with two occlusion-ranged layers of the same rays and reach (dirt and moss, say) builds the BVH and traces it twice. Two layered materials on one mesh trace it once each. T-310 has the speed work; this is the concrete cause to hand it: share one source per mesh and size across layers, and cache mask images by `LayerMaskBake.Key`.
**Outcome:** skipped: tracked in T-310 (layer masks and the flatten made faster), whose Notes now name this finding.

### `GraphBakes.LayerImage` says it is cached but bakes every call, including each stale retry
**Severity:** Minor
The summary says "cached as a view's bake is" (GraphBakes.cs:314), but `LayerImage` (GraphBakes.cs:315-337) never calls `Get` or `Put`: every call flattens or bakes the mask again. `SheetVersions.Uvs` calls it inside `TryOnce` (SheetVersions.cs:112-124), so each stale retry bakes it again too. The method also passes no `read`, so a graph file is hashed and loaded more than once.
Scenario: `render` `uvs` of a layer's mask at 1024 costs about 10 s on every call, even when nothing changed. At 4096 it costs 148 s or more per call, multiplied by the retries when an edit lands mid-render. The `Viewed` path for the same look is cached, so the two disagree. The catch at GraphBakes.cs:331 also unwraps `LayerFlattenException` to its inner exception, which drops `Where`, so the message loses the layer and term that `Layered` names.
**Outcome:** fixed

Fix: (B-29): LayerImage caches under Viewed's keys and keeps the layer and term in its error (and B-29 fixed the null Baked this exposed in SheetVersions.Uvs).

### Adding a layer silently shrinks a larger base PNG to 1024 by nearest sampling
**Severity:** Minor
`SizeOf` takes only graph sizes (LayerFlatten.cs:168-169), as decided at planning. A base slot that is a PNG is then resampled by nearest texel to that size (`Decoded`, LayerFlatten.cs:385), and `Flattened` puts the result in its slot.
Scenario: a material with a 2048 or 4096 base colour PNG and flat layers (no graph anywhere) flattens at 1024. The rendered and exported base colour loses half or three quarters of its resolution, with aliasing from the nearest-texel minify. Nothing warns or reports it. Slots that no layer touches keep their full PNG, so the slots of one material can differ in resolution. The planning rule did not consider PNG base slots. Either confirm the rule with the person, or let a base PNG's width enter `SizeOf`.
**Outcome:** fixed

Fix: (B-29), by the person's rule of 2026-12-19: the flatten size is the largest of every graph size and every base PNG slot's width, else 1024; guide/materials.md and README say so.

### A selection mask reads 1 past the padding, so the layer covers the whole UV gutter and bleeds into islands at low mips
**Severity:** Minor
A `faces`, `group` or `material` term is finished with `MeshMaskNode.Neutral`, which is 1 (LayerMaskBake.cs:45-50, held by `Past_the_padding_a_term_reads_its_neutral_as_mesh_mask_does`). Past the 8 padding texels, the mask is therefore 1 over all empty UV space, and the layer's colour fills the gutter.
Scenario: the crate's green paint is selected on a few planks. Every gutter texel more than 8 texels from an island becomes paint green. Once a mip's texel spans more than about 8 base texels (mip 3 and up, so in a game at distance), unpainted islands next to the gutter pick up a green tint, both in the exported `.glb` and in game. This is right for `mesh_mask` as a graph input, but as a layer weight a selection's outside should be 0. The behaviour follows the documented rule, so it is a question for the person rather than a slip.
**Outcome:** fixed

Fix: (B-29), by the person's rule of 2026-12-19: past its padding a faces, group or material term reads 0; a breakup-only mask still tiles. The crate's gutter frames moved and were approved on a frame review.

## Findings: the MCP tools (claude-opus-5-5)

### render's layer look checks the layer on one model and bakes another, and crashes when the layer has gone
**Severity:** Minor
`RenderTool.cs:460` refuses an unknown layer against the snapshot `current` taken at the start of the call. The bake then runs on a different model: `SheetVersions.cs:65` resolves `store.Current.Model`, again on every retry the `Baked` loop makes. `GraphBakes.cs:201` (`Viewed`) indexes `m.Layers[m.Layers.IndexOf(v.Layer)]` with no check. Only `GraphSlotProblemException` is caught (`SheetVersions.cs:67`).

Failure scenario: an agent sends `render {"layer":{"material":"crate-wood","name":"dirt"}}` and, in the same turn, `delete_layer {"material":"crate-wood","name":"dirt"}` or an `undo` of the `define_layer`. Claude Code can run tool calls in parallel, and the first flatten takes about 9.7 s at 1024. The edit lands during the bake, `IndexOf` returns -1, and `render` fails with an unhandled `ArgumentOutOfRangeException`. The agent should get the refusal that names the layers instead. The caption has the same split: `LayerCaption(current.Model, …)` describes the old stack under a frame drawn from the new one.

The `uvs` path does not have this problem, because its `Check` runs `LayerRefusal` on each try's own snapshot (`RenderTool.cs` ~783). No test makes an edit land during a layer render.
**Outcome:** fixed

Fix: (B-29): the layer view refuses cleanly when the model baked lacks the layer, never indexing with -1; tested. Left: an edited (not deleted) layer can still be captioned from the first snapshot, noted in B-29.

### No guide page explains render's `layer`/`show` or the uvs layer image
**Severity:** Minor
T-269 added `layer {material, name}`, `show: layer|mask` and the `uvs` look's `image {material, layer, mask, size}`. `guide/tools.md:67` only adds `layer` and `show` to render's argument list, and the row points to `asking-the-mesh.md`, which has no change in this diff. `guide/materials.md`'s new Layers section covers the flatten but never says how to see one layer or its mask. Only `README.md` describes it, and the working rule keeps the README to install, build and what the servers are; the `guide/` page of the area is the one that must say it.

Failure scenario: a person or agent reading the Materials guide to debug a stack does not learn that `render` can draw one layer alone or its mask. That look is the milestone's main way to see what each layer contributes. The milestone's `### As built` for T-269 does not mention the docs.
**Outcome:** fixed

Fix: (B-30): guide/materials.md and guide/asking-the-mesh.md describe layer/show and the uvs layer image; tools.md links it.

### render's `image` argument description omits the layer form
**Severity:** Minor
`ImageArgumentText` (`RenderTool.cs:303`) still says `image` is "A PNG path, or a graph output {graph, output, size}". The third form, `{material, layer, mask, size}`, appears only in `layer`'s argument text (`RenderTool.cs:611`) and in `help {"tool":"render"}`. `ReadLayerImage` picks that form by the presence of `material`.

Failure scenario: an agent that wants a mask in the layout reads the `image` property, finds two forms, and passes a graph `{graph, output}`, or calls `render {"mode":"uvs","layer":{...}}`, which is refused. The description of the argument it actually uses misleads it.
**Outcome:** fixed

Fix: (B-30): the image argument's schema text gives the {material, layer, mask, size} form.

### A faces mask that covers none of the material's faces is stored with no warning
**Severity:** Minor
The `define_layer` description (`LayerTools.cs:55`) says it "warns of each mesh wearing the material that cannot feed the mask". `LayerReply.Warnings` (`LayerTools.cs:28-43`) checks only the group, the material term and the UV layout. Nothing looks at a `faces` term.

Failure scenario 1: `mask: {"faces":{"crate":[]}}`, for example a `select` that matched nothing, is accepted. `ParseMask` builds a dictionary, so the `faces` term is set and the "at least one term" rule passes. The layer is stored and shows nowhere, with `warnings: []`.

Failure scenario 2: `faces` lists ids on a mesh, or on faces of that mesh, that do not wear the material (for example the agent selected plank faces that wear `crate-paint` rather than `crate-wood`). The layer again shows nowhere, silently, while the analogous `mask.material` and `mask.group` cases do warn. The agent only finds out by rendering, which can take seconds to minutes. Neither case is tested.
**Outcome:** fixed

Fix: (B-30): define_layer warns, per mesh, of a faces term that is empty or names faces not wearing the material; tested.

### delete_layer says it removes the layer's face masks, but kept levels keep theirs and a reused name brings them back
**Severity:** Minor
The `delete_layer` description (`LayerTools.cs:343`) says "Removes a layer from a material's stack, with its face masks". `Model.WithoutLayer` and `WithLayer` clear masks only on model meshes. A part's kept level (`keep_level`) keeps its `FacesOfMask` entry, and `GraphBakes.Resolve` reads level meshes' masks (`GraphBakes.cs:243`).

Failure scenario: a mesh with a kept level wears a material with a faces-masked layer `paint`. The agent calls `delete_layer paint`, then later `define_layer paint` with a faces term on the live mesh. `render {part, level}` now draws the old level ids as painted, and those ids may name different faces on the level's topology. T-267's As built and the retrospective record this edge as untested, and no item tracks it.
**Outcome:** fixed

Fix: (B-29): as Core 1.

### Risky paths in the layer tools and the layer view have no tests
**Severity:** Minor
`LayerToolTests.Each_refusal_names_its_argument_and_changes_nothing` has no case for:
- `ParseMap`'s own refusals (`LayerTools.cs:251-295`): both `occlusion` and `curvature` given, neither given, a non-whole `rays`, `invert` not a boolean, a `range` that is not two numbers, and unknown keys in `map` or `mask` (`mask.foo`).
- A `breakup` that is not an object.

`LayerViewRenderTests` has no case for:
- `layer` with `weights`.
- Any `uvs` layer-image refusal: `image.material`, `image.layer`, `image.mask`, an `image.size` outside 1 to 4096, an unknown field, or the `layer:` to `image:` rewording of an unknown layer at `RenderTool.cs` ~785.

The script round trip (`A_saved_script_runs_again_to_the_same_layers_and_masks`) saves the script beside the graph, so the relative path written into the nested `mask.breakup.graph` is the bare file name. Saving to a subfolder (`sub/layers.carvescript`, which needs `../planks.texgraph`) is not exercised for the nested path. The new recursive `Replace` in `SaveScriptTool.cs:144` and the run back from that folder would both be hit by that case.

Failure scenario: a regression in any of these parsers or in the nested rewrite passes `server-unit`. For example, a later refactor of `Replace` that drops the recursion writes `"mask":"../planks.texgraph"`; with the script beside the graph that `run_script` failure would be caught, but a wrong relative prefix would not.
**Outcome:** fixed

Fix: (B-30): tests for mask.map's refusals, unknown mask keys, layer with weights, the uvs image refusals and the nested breakup path in a script saved in a subfolder. An image without material is read as a graph image, so image.material alone cannot be refused.

## Findings: the whole diff (claude-opus-5-5)

### define_layer's worked example and the guide paint the crate's bottom and lid, not its planks
**Severity:** Major
This is a mismatch between two members. T-267 wrote the worked example against the crate as T-265 built it. T-270 then rebuilt the crate (corner posts, every sharp edge a seam, metre-true UVs) and rewrote `samples/crate-layered.carve`. The face ids changed, but the example was not updated.
- The example is in `src/Carve.Server/LayerTools.cs:59` (the `define_layer` description) and again in `guide/materials.md:21`. Both give `"mask":{"faces":{"crate":[50,52,56,60,64,70,74,78]}}` and call it "the crate's green paint on eight planks".
- The sample's paint mask is now `[106,110,114,118,124,128,136,140]`.
- On the current sample, faces 50, 52, 56, 60, 64 and 70 have centres at y = 0 (the underside), and faces 74 and 78 at y = 0.6 (the lid).

Failure scenario: an agent opens the sample and runs the example as the guide says ("replaces the paint"). The paint moves off the planks onto the underside and the lid. It also loses its `speckle` breakup, because the example has no breakup term and a faces term replaces the whole layer.

Why no test caught it: `LayerToolTests.The_worked_examples_run_as_written_on_the_layered_crate` (`tests/Carve.Server.Tests/LayerToolTests.cs:47`) only asserts that the mask holds 8 faces. It should assert the faces equal the sample's paint faces, or at least that they are middle-row planks.
**Outcome:** fixed

Fix: (B-30): the worked example and guide use faces [106,110,114,118,124,128,136,140] with the speckle breakup; LayerToolTests pins them to the sample.

### CLAUDE.md converted to CRLF, with a stray CR that splits the Layout table
**Severity:** Minor
Commit 50f79127 (T-269) rewrote all of `CLAUDE.md` with CRLF line ends: 357 lines, one of them LF only. The Weathered row now ends `\r\r\n`. So `git diff origin/main...HEAD -- CLAUDE.md` shows 357+/356−, although only 11 lines really change (`--ignore-cr-at-eol`).

Failure scenarios:
- **Merge conflicts.** The milestone itself says CLAUDE.md's Layout and Carve file lines are "settled by keeping both sides". Any parallel milestone that edits CLAUDE.md will conflict on the whole file when it merges after this one.
- **Broken table.** CommonMark reads the lone CR as a blank line. That ends the Layout table at the Layered row, and every row after it (`spikes/`, `tools/`, `samples/`, `tests/...`, the scripts) renders as a paragraph, not a table. The loaded CLAUDE.md shows that blank line.

Fix: restore LF line ends before landing.
**Outcome:** fixed

Fix: (B-30): CLAUDE.md is LF again with no stray carriage return; its diff against main is 10 additions and 4 deletions.

### CLAUDE.md Layout is stale for scenario-layered and lacks the milestone's new projects and scripts
**Severity:** Minor
The `scenarios/Carve.Scenario.Layered` row (CLAUDE.md:108) still describes T-269's version: the sample "opened", one stage (`LayerViewsStage.cs`) and three breaks.

What the row leaves out:
- T-270's `BuildStage`, `SeenStage`, `SavedStage` and `EditStage`.
- That the build is compared with `samples/crate-layered.carve` byte for byte.
- `scripts/run-layered-scenario.ps1` and the checks in `tests/Carve.LayeredLoad.Tests`.
- The breaks `paint-everywhere`, `dirt-inverted`, `order-ignored` and `edit-leaks`.

Never named anywhere in CLAUDE.md:
- `tests/Carve.LayeredLoad.Tests` and `tests/Carve.LayersAcceptance.Tests` (suite `layers-unit`).
- `scripts/prepare-layers-round.ps1`, `scripts/run-layers-negatives.ps1` and `scripts/layers-round/`.
- `LayerFlatten` (the `src/Carve.Graphs` row names only `LayerMaskBake`).
- `crate-planks.texgraph`.

Failure scenario: T-310 (flatten speed) or T-272/T-273 (blend modes) are planned from this Layout. The planner sees scenario-layered as a viewer of a committed sample, not a build compared with the sample byte for byte. A change to the crate content or the flatten then breaks `scenario-layered`'s Build stage and `MaterialLayerTests` unexpectedly. The acceptance negatives script, which shows that T-271's checks can fail, cannot be found from CLAUDE.md.
**Outcome:** fixed

Fix: (B-30): the Layout describes the Layered scenario as built, LayerFlatten, crate-planks, both new test projects and the round scripts.

### Two mid-plank "no dirt" sets narrowed without a ruling; the comment overstates the margin
**Severity:** Minor
After T-270 added the corner posts, two tests narrowed the texel set they hold to "no dirt mid-plank":
- `tests/Carve.Graphs.Tests/LayerFlattenRegressionTests.cs:62-63` adds `along < 0.17f` to `midPlank`.
- `tests/Carve.Graphs.Tests/LayerMaskBakeTests.cs` limits the `mid` set to `Along(...) < 0.15f`.

The only record is "Stale-test fix" in T-270's As built. The filter's ruling in the Retrospective covers re-aiming the near-band corner set; it does not cover narrowing the mid sets. CLAUDE.md's "Ask, don't land" applies to narrowing a check's target.

The regression test's comment is also wrong:
- It says "over 10 cm from a corner post (posts at 0.27 and out)".
- The posts' inner walls stand at 0.25 (`Fractions` 0.05/0.6 of the 0.6 m box; `LayerMaskBakeTests` says 0.25 too).
- So `< 0.17` keeps texels only 8 cm from a post, not 10.

Failure scenario: a later change lets dirt spread 8 to 10 cm from a post across the middle of a plank (a longer occlusion `reach`, or a mask-range change). That passes both tests, while the comment claims it is held. A person reviewing the ruling trail finds no ruling for these two narrowings.
**Outcome:** fixed

Fix: (B-29): the < 0.17 set was ruled by the person (T-270, more than 10 cm from a post) and is stricter than the ruling; its comment now says so (about 8 cm from a post's face). The < 0.15 set follows the same ruling, recorded in B-29. Neither number changed.

### crate-planks' normal is exempt from both wrap checks, though the reason given covers only u
**Severity:** Minor
`tests/Patina.Graphs.Tests/PatternSamplesTests.cs:120` returns early for `crate-planks`' normal. That skips both asserts: the u wrap and the v wrap.

The reason given only applies to u. The groove comes from `gradient` `axis: u`, `repeat: 16`, so it sits on the u wrap. Nothing in the graph puts a feature on the v wrap.

T-270's As built says "no existing check was loosened". The milestone lists the exemption under "Known and left", with no ruling.

Failure scenario: an edit to `crate-planks.texgraph` makes the normal's v wrap seam, for example a grain noise whose cells do not tile in v. `TheCommittedPngEqualsTheGraph` regenerates and passes, and the exempt wrap test passes, so the crate shows a horizontal seam at its v wrap with no test failing.

Fix: skip only the `wrapX` assert for this output.
**Outcome:** fixed

Fix: (B-29): the exemption covers only the u wrap; the v wrap is checked again and passes (PatternSamplesTests 70/70).

### LayerViewsStage checks render against render, not against masks worked independently
**Severity:** Minor
Both the CLAUDE.md row and the `LayerViewsStage` docstring say the layer and mask frames are worked from "the geometry and the flattened texels". In fact, `LayerViewsStage.cs:97-101` reads each mask's expected values from the product's own `render mode=uvs image {layer, mask:true}` frame. It then holds the product's `render layer/show` frames to those values.

So any fault in how the mask is evaluated passes this stage, as long as both draw paths share it (they share `LayerMaskBake` and the server's cache): a wrong occlusion range, a breakup sampled at the wrong offset, or `invert` ignored. The breaks `mask-swap` and `layer-off-by-one` only swap the scenario's own expectations, so they show the comparison is not vacuous, not that the masks are right.

Mask correctness on the crate is held elsewhere: `LayerMaskBakeTests` (graphs-unit), and the Seen stage's dirt gap and lid. This stage should not claim more than it checks, or it should take its expected values from an independent source.
**Outcome:** fixed

Fix: (B-30), in wording: the stage, its project, T-269's As built and CLAUDE.md say the mask values come from the product's own uvs frame and that the flatten's correctness is held by the Graphs tests and the Seen stage.

### Replay stage comment claims a replaced layer, but none is replaced
**Severity:** Nit
`scenarios/Carve.Scenario.Replay/EveryToolStage.cs:74` says "the first replaced". No `define_layer` call reuses an existing name, and none passes `index`. As a result, journalling and replaying a replacing `define_layer`, and `define_layer` with `index`, are not exercised by `scenario-replay`, though the comment says they are.
**Outcome:** fixed

Fix: (B-30): the replay stage now replaces paint with index 1, so scenario-replay covers replace and index; the comment matches.

## Summary

Split by area, four Opus 5.5 reviewers in parallel, because the diff (92 files, +7,547) spans a file format, a
deterministic bake with a content-keyed cache, five public tools and a scenario, written by seven agents: the Core and
the Carve file; the Graphs (mask bake, flatten) and the server's bake cache; the MCP tools and their docs; and one
pass over the whole diff for the seams between members, the scenarios, tests, content and docs. 21 findings: 3 Major,
17 Minor, 1 Nit.
