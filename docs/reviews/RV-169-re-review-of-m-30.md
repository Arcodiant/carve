---
description: >-
  Re-review of M-30
---
# RV-169 — Re-review of M-30

**Status:** Answered

**Reviews:** M-30

**Round:** 2

**Previous:** RV-165

**Diff:** 42d39db7c0e400b7214bc013182c01dc06d17e80 against b467a8394554c69261358c9e7091db416ff25169

**Reviewer:** claude-opus-5-5 (one re-reviewer: every RV-165 answer, and the B-29 and B-30 diffs)

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings, saying
     what was found and where, with an **Outcome:** line left as —; the implementer fills each
     with `fixed`, `skipped: <reason>` or `no change needed: <reason>`, then sets
     **Status:** Answered. Several reviewers in one round write into this one file, each under
     its own `## Findings: <its part>` heading in place of ## Findings; every ### under any of
     them is a finding. See the cairn skill's references/artifacts.md and orchestration.md. -->

## Findings: the answers to RV-165 and the B-29/B-30 fixes (claude-opus-5-5)

### A base PNG whose width is not a power of two from 64 to 4096 now makes its layered material refuse to render or export
**Severity:** Major
This is RV-165's Graphs 5 ("Adding a layer silently shrinks a larger base PNG to 1024"). The answer applies the person's rule, but it breaks materials that worked before. `LayerFlatten.SizeOf` (`src/Carve.Graphs/LayerFlatten.cs:38-40`) now returns the largest base PNG width as it is. `define_material` takes any PNG from 1 to 4096 pixels on a side (`MaterialTexture.PngProblem`, `src/Carve.Core/Material.cs:43`), but a bake layout must be a power of two from 64 to 4096 (`BakeLayout.SizeProblem`, `src/Carve.Core/Baking/BakeLayout.cs:200-203`). Every mask with a faces, group, material or map term asks for the layout at the flatten size (`LayerMaskBake.cs:42`, `source.Layout(size)`), and the new gutter step needs it too (`LayerMaskBake.cs:67`).
Failure scenario: a material has a 1000x1000 or 2000x2000 `base_colour_texture` (a photo or scan, common), or a 32x32 tint swatch. `define_layer` adds a faces-masked paint layer, and `define_layer` gives no warning, because its layout check uses only the layer's graph sizes (`LayerTools.cs:37`). Every `render` and `export` of the material then fails with `materials['m'].layers['paint'].mask: ... size must be a power of two from 64 to 4096, not 1000`. Before B-29 this same material flattened at 1024. `check` warns, but under the UV message (`CheckTool.cs:106`: "render and export refuse 'm' on it until the UVs are right"), which sends the user to fix UVs that are fine.
A smaller power-of-two PNG has a related effect that the ruling may not have meant. With no graph in the stack, a 64-wide or 256-wide base PNG lowers the flatten, and so every layer's mask, from 1024 to 64 or 256, because `DefaultIfEmpty(1024)` applies only when there is no size at all. The rule's "else 1024" reads that way literally, but it shrinks the layers, the opposite of the finding's intent. That part is a question for the person.
The size test (`LayerFlattenTests.The_size_is_the_largest_..._or_base_png_is_wide_else_1024`) uses only a width of 2048, and no test flattens with a base PNG whose width is not a valid layout size. A fix would round the width up to the next power of two and clamp it to 64-4096 (and confirm the floor with the person).
**Outcome:** fixed

Fix: B-31, by the person's rule of 2026-12-20: the flatten size is the largest graph size or base PNG width, rounded up to a power of two, capped at 4096, and never below 1024 when no graph names a size; tested at 1000, 32, 3000, graphs at 256, and 2048 with a 512 graph; guide and README updated. define_layer now judges UVs at the material's flatten size (tested).

### Once a layered stack's PNGs pass the cache cap, every render flattens again
**Severity:** Minor
RV-165's Graphs 2 is answered for the scenarios it named: counting only PNG bytes lets one 4096 flatten, or two meshes, fit. The cause of the thrash is still there, though. `Layered` re-flattens a mesh when any one of its slots is missing (`GraphBakes.cs:178`), and `Put` evicts the oldest entries (`GraphBakes.cs:418`), which are the slots of the mesh flattened earlier in the same `Resolve`.
Failure scenario: a 4096 layered material with four slots of 30-60 MB PNGs (RV-165's estimate) on three meshes (120-240 MB per mesh, past 512 MiB at the upper end), or a 2048 material on about ten meshes. Each `Resolve` puts the later meshes' slots and evicts the first mesh's. On the next `render` that mesh misses, is flattened again (148 s at 4096) and evicts the next mesh's slots. No render ever reaches a full cache hit, and nothing warns that the cache is the cause. No test fills the cache past the cap with more than one layered mesh. A fix could keep a flatten's slots together (count and evict them as one entry), or warn when one `Resolve`'s puts exceed the cap.
**Outcome:** fixed

Fix: B-31: a flatten's slots are one cache entry, kept or evicted together; the bake warns when one call's flatten exceeds the cap. No cap or refusal added. Tested in LayeredBakesTests.

### `LayerImage`'s cache, and the null `Baked` it returns on a hit, have no unit test
**Severity:** Minor
B-29 made `GraphBakes.LayerImage` cache under `Viewed`'s keys (`GraphBakes.cs:339-353`) and return a null `Baked` on a hit. That null crashed `SheetVersions.Uvs` until `if (bake is not null)` was added (`SheetVersions.cs:118`). Only scenario-layered caught it. In `server-unit` and the regression tier, no test calls `LayerImage` twice with the same key, and none renders a `uvs` layer image after a `layer` view with the same size and mask. In `LayerViewRenderTests` the mask view runs at the layer's own flatten size and the uvs image at 256, so the keys differ.
Failure scenario: a later change restores `baked.Add(bake!)`, breaks the key sharing (for example, `Key` starts hashing `DoubleSided`, which `Viewed` sets and `LayerImage`'s `shown` lacks), or stops `Put` from running. `server-unit` still passes. The first case crashes every second uvs layer render with a `NullReferenceException`; the other two quietly bring back RV-165's uncached 10-148 s bake. A test that calls `LayerImage` twice (asserting a null `Baked` the second time and one cache entry) and then renders the uvs image twice through the tool would hold all three.
**Outcome:** fixed

Fix: B-31: server-unit tests of a LayerImage cache hit (null Baked, one entry), the key shared with the 3D layer view, and SheetVersions.Uvs drawing a hit.

### A uvs layer image of a layer with no channels is refused as a broken mask
**Severity:** Minor
A layer with only a mask and no channel is accepted (`LayerFlatten.Rgba` skips it, `LayerFlatten.cs:112`). For `image {material, layer, mask: false}`, the B-29 version of `LayerImage` takes `slots[0]` of an empty `SlotsOf(shown)` (`GraphBakes.cs:346`). That throws `ArgumentOutOfRangeException`. Because it is an `ArgumentException`, `GraphSlotProblem.IsCause` catches it, and it is reported as `image: layers['n'].mask: Index was out of range...; define the material again with a graph that bakes`.
Failure scenario: `define_layer {"material":"m","name":"n","mask":{"group":"g"}}`, then `render {"mode":"uvs","mesh":"strip","image":{"material":"m","layer":"n","mask":false}}`. The agent is told the mask is broken and is sent to redefine a graph, when the layer simply has nothing to draw. Before B-29 the same call crashed with `InvalidOperationException`, so this is a reworded failure, not a fixed one. It should draw flat grey, as the 3D `layer` view does for such a layer (`Viewed` → `Layered` with no slots), or refuse by naming the cause.
**Outcome:** fixed

Fix: B-31: image {mask:false} on a layer with no channels refuses, naming the layer and saying it has nothing to draw alone; mask:true still draws its mask. Tested.

## Summary

One Opus 5.5 re-reviewer checked all 21 RV-165 answers against the code and read the B-29 and B-30 fixes in full. 20 answers hold; Graphs 5 (the flatten size) does not, and is the Major finding here.

- Core 1 (kept level's face mask returns on a reused name): holds. `WithFaceMasks` drops levels' masks, and the reviewer's scenario is tested in memory and through save and reopen.
- Core 2 (level face masks untested through the file and edits): holds. Round trip, delete/redefine, group replace and `WithMaterial` are all tested.
- Graphs 1 (unreadable base PNG): holds. A `PngReadException` is wrapped with the slot and file, check warns, and 16-bit and interlaced cases are tested.
- Graphs 2 (cache thrash at 4096): holds for the named scenarios (PNG-only count, tested under a small cap). Past the cap it still thrashes: new Minor above.
- Graphs 3 (mask neither cached nor shared): the skip is sound. T-310's Notes name the cause and the fix.
- Graphs 4 (`LayerImage` uncached): holds. It shares `Viewed`'s keys, passes `read` and keeps the term in its error. The cache path has no unit test: new Minor above.
- Graphs 5 (base PNG shrunk to 1024): does not hold. The rule is in code, guide and README, but a width that is not a power of two from 64 to 4096 now breaks the flatten: Major above.
- Graphs 6 (selection mask 1 past padding): holds. Code, guide and the T-266 test say 0 past the padding for faces, group and material; a breakup-only mask tiles. One stale comment remains at `LayerFlattenTests.cs:88` ("reads its neutral 1").
- Tools 1 (layer view on one model, bake of another): holds. `Resolve` and `LayerImage` refuse a gone layer, and a test fails without the fix. The caption split is recorded as left in B-29.
- Tools 2 (no guide page for layer/show): holds. `materials.md` Layers, `asking-the-mesh.md`, and the `tools.md` link to `#layers` (the heading exists).
- Tools 3 (`image` text omits the layer form): holds. `ImageArgumentText` gives `{material, layer, mask, size}`.
- Tools 4 (faces mask covering none of the material): holds. Warns per mesh for an empty term and for faces on another material; tested.
- Tools 5 (`delete_layer` leaves level masks): holds, by the same fix as Core 1.
- Tools 6 (untested risky paths): holds. Map and mask refusals, weights, uvs image refusals and the subfolder breakup path are tested; the `image.material` reason is sound.
- Whole 1 (worked example paints bottom and lid): holds. Faces [106..140] with the speckle breakup in the tool and the guide; the test pins them to the sample.
- Whole 2 (CLAUDE.md CRLF): holds. The index is LF with no CR, and the diff against `origin/main` is +10/-4. `origin/main` has since changed lines 68 and 162 too, so `finish` will need the usual keep-both-sides merge.
- Whole 3 (Layout stale): holds. The Layered row as built, `LayerFlatten`, `crate-planks`, both test projects and the round scripts are named.
- Whole 4 (narrowed mid-plank sets): holds. `< 0.17` is stricter than the ruled 10 cm and its comment says so; `< 0.15` is exactly 10 cm from the posts' 0.25 walls.
- Whole 5 (crate-planks wrap exemption): holds. Only the u-wrap assert is skipped; the v wrap is checked.
- Whole 6 (LayerViewsStage claims): holds. The stage docstring, csproj, T-269 and the CLAUDE.md row now say the mask values come from the product's own uvs frame.
- Whole 7 (replay "first replaced"): holds. paint is replaced by name with `index` 1, which moves it, so scenario-replay exercises both replace and index.
