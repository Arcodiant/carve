---
description: >-
  Review of T-398
---
# RV-205 — Review of T-398

**Status:** Answered

**Reviews:** T-398

**Round:** 1

**Previous:** —

**Diff:** d5f7a45eebf1598731bfc62ff6486b86a159210d against origin/main

**Reviewer:** two fresh Claude Opus 5.5 subagents, one per part

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings, saying
     what was found and where, with an **Outcome:** line left as —; the implementer fills each
     with `fixed`, `skipped: <reason>` or `no change needed: <reason>`, then sets
     **Status:** Answered. Several reviewers in one round write into this one file, each under
     its own `## Findings: <its part>` heading in place of ## Findings; every ### under any of
     them is a finding. See the cairn skill's references/artifacts.md and orchestration.md. -->

## Findings: render pipeline

### The large targets are destroyed while the built pipeline still binds them

src/Carve.Server/RenderComposition.cs:74 (`Release` destroys) and src/Carve.Server/RenderSystem.cs:602-607 (`LetLargeGo`: `Release()`, then `renderer.Rebuild()`) (correctness against the engine docs). IGraphicsResourceManager.md's destruction contract (line 7) says the manager does not track CPU handles, that any outstanding reference is a stale handle whose next use is undefined, and "Stop drawing a resource — drop the reference — at or before the `Destroy` call". At the moment of `Destroy`, the built pipeline still holds the three textures through `DeclareRenderTarget` (Offscreen.cs:50-52). It drops them only after `Rebuild`, which per IOffscreenRenderer.md "discards the built pipeline so the next `RenderFrame` composes it afresh". The docs do not say whether that discard happens at once or when the next frame tears down the old pipeline. If it happens then, the old pipeline's teardown, or the pipeline's carried "last use" barrier tracking (RenderPipelineBuilder.md, DeclareRenderTarget), touches destroyed handles. The code comment at RenderSystem.cs:602-603 ("no frame is drawn between them") is the implementer's reasoning, not something the engine promises. A second effect: if `Rebuild` throws after `Release` has run, the pipeline keeps the destroyed targets and the next frame draws into them, while `_large` is already null, so nothing retries. Calling `renderer.Rebuild()` first and destroying second follows the documented order exactly and closes both. That means splitting `Release` into "stop composing" and "destroy", or having `LetLargeGo` destroy after the rebuild.

Answer: `RenderComposition.Hold`/`Release` became `Compose(int?)` and `DestroyUnused()`; `RenderSystem.UseLarge` rebuilds first and destroys the targets no longer composed only after, and a failed rebuild destroys nothing (the next call tries again).

**Outcome:** fixed

### A large render with an overlay leaves its label tag live, so the next build logs an engine warning

src/Carve.Server/RenderSystem.cs:480 (`surfaces.Get(RenderComposition.LabelTag(spec.Size))` for 2048 or 4096) with the rebuild at RenderSystem.cs:606 (correctness / design). IImmediateSurfaceRegistry.md:7: calling `Get` marks the tag live, and `Build` warns about every live tag that no stage claims. After `LetLargeGo` the composition no longer adds `labels-2048`, so the next build warns. This is seen in a real run, %TEMP%\carve-40100.log line 34: `Warning Empyrean.OffscreenRenderer: Immediate surface 'labels-2048' has been requested via IImmediateSurfaceRegistry.Get, but no ImmediateRenderStage in the current render pipeline claims that tag — its submissions will never drain.` Nothing actually leaks, because the large frame drains its submissions. But the engine's leak detector now fires a false alarm after every labelled, boned, captioned or uvs render at a large size, and that would hide a real leak of the same kind. Nothing in the As built or in a comment acknowledges it, and no test looks at the log. Either note it as an engine need (a way to release a tag), or keep the large sizes' immediate stages composed. Those are cheap, since only the scene targets are heavy, but each needs a target to draw on, so that option needs some thought.

**Outcome:** no change needed: the engine has no way to let a live tag go (`IImmediateSurfaceRegistry` 0.129.0 has `Get` only), so this is recorded as engine need 16 in D-1 and cited at `RenderSystem.UseLarge`; nothing is queued on the tag after its frame, so nothing leaks. Keeping a large size held across consecutive frames (finding 3) makes it once per run of large frames, not once per frame.

### Hold's same-size and swap branches are unreachable, so a large sheet reallocates its targets for every tile

src/Carve.Server/RenderComposition.cs:58-63 (`Hold`: `_large == size` returns false, and `Release()` before taking a new size) against src/Carve.Server/RenderSystem.cs:575 and 593 (design / no dead code). Since commit 01814c33, `Render` calls `LetLargeGo` after every frame and in its catch, so `_large` is always null when `Hold` is next called. Both branches can never run. Hold's doc comment ("a large size held before is let go first") and Release's describe a state that cannot occur. The cost shows in sheets. A `views` sheet of six 2048 tiles (RenderOutput.MaxTile) creates and destroys the about 235 MB of 2048 targets six times. Each tile pays two pipeline rebuilds and two full frames: the composing frame DrawOverlay takes for the tile caption (RenderSystem.cs:475-478, after `_composed = false` at 567) and the read frame. Every frame draws all four MSAA stages. Keeping the held size across consecutive frames of the same size would let these branches work as written. That means letting go only when the next request is not that size, or when the queue is empty, and RenderPump owns that knowledge. Otherwise, delete the branches and say in the comments that each large frame is composed alone. The As built's "a large render costs two rebuilds" is accurate per frame but not per sheet.

Answer: a large size is now held while frames are waiting (`Update` lets it go once the queue is empty, and a standing-size frame lets it go first), so a sheet's tiles share one composition; the unreachable branches went with `Hold`.

**Outcome:** fixed

### A failure while a large size's targets are made leaks the ones already made

src/Carve.Hosting/Offscreen.cs:15-21 (the constructor makes Resolved, then Multisampled, then Depth) with src/Carve.Server/RenderComposition.cs:78-84 (`Targets` adds to `_targets` only after the constructor returns) and 72-74 (`Release` destroys only what is in `_targets`) (correctness on the exception path). At 4096 the multisampled colour target alone is about 537 MB (4096² x 8 bytes x 4 samples), which is the allocation most likely to fail on a small GPU. If it throws, the 134 MB resolved target already made is never in `_targets`. `Release` cannot destroy it, and every retry leaks another. Before T-398 the targets were made once at the first compose, for the standing sizes only, so a partial failure there ended the process's rendering anyway. Making targets on demand makes the exception path a recurring one. Destroying what was made in a catch inside the constructor (or in `Targets`) closes it. No test drives this path, nor any other exception between `Hold` and `LetLargeGo` (RenderSystem.cs:590-593). RenderSystem has no device-free test seam, so the As built should at least say that the exception paths are unverified.

Answer: `OffscreenTarget`'s constructor destroys what it already made when a later target fails to allocate.

**Outcome:** fixed

### render_glb at 4096 and a large frame right after a render_glb are untested

tests/Carve.Server.Tests/RenderLargeTests.cs:129-145 (tests cover the Scope). render_glb is driven only at 2048, and on a fresh process, so the glb and the large path never interleave with a standing render in the same process. The Scope names both tools at the new sizes. 4096 is the size whose targets are freshly allocated and dropped, and for render it is covered (the theory at line 57, scenario-cube's `CheckLargeFrontAsync(driver, 4096)` at CubeScenario.cs:140), but for render_glb it is not. The risk is small, because RenderPump's glb branch (RenderPump.cs:86-96) calls the same `scene.Render`. Adding 4096 to the glb test as a theory row, followed by a plain standing `render_glb` byte-compared with one taken before, would cover the interleaving the after-large test (line 82) covers for render.

Answer: fixed in part: `RenderLargeTests.Render_glb_writes_a_large_frame_that_agrees_with_render_s` now holds a standing `render_glb` frame byte-equal before and after the large ones. skipped: render_glb at 4096, since it takes the same `RenderSystem.Render` path as render at 4096 (tested), the glb only changing what is in the scene.

**Outcome:** fixed

## Findings: tool surface, tests and docs

### A sheet or comparison at 4096 without output is told to give output, then refused for it

src/Carve.Server/RenderTool.cs:443-446 and 470-471 (correctness / design). In render's main path `RenderOutput.SizeProblem` returns early through `Refuse` when size is above 1024 with no `output`, and `TileProblem` for `views`/`compare` is only added to `problems` later. So `{"views":["front","back"],"size":4096}` answers `size: 4096 is above 1024 ...; give output, a .png path, ...`. If the agent follows that advice, the next call is refused with `views: size 4096 is above 2048, the largest tile ...`. The first refusal points the agent toward a call that cannot succeed. The tile check should come first, or both problems should be listed together, as the uvs path already does for its problems (RenderTool.cs:799-806). RenderOutputTests.cs:43-44 test the tile refusal only with `output` given, so this order is not tested.

Answer: in `RenderTool.Run` the tile check (`views` or `compare` above 2048) is made before the size check that asks for output; `RenderOutputTests` holds both refusals without output.

**Outcome:** fixed

### "Scaled down to 1024" does not describe a sheet's or a comparison's inline image

src/Carve.Server/RenderOutput.cs:24 (`ArgumentText`: "the answer then shows the frame scaled down to 1024"), RenderTool.cs:197 ("when the answer shows it at 1024"), RenderTool.cs:224 (Reference), guide/asking-the-mesh.md:13 (docs match code). `Answer` divides by `size / 1024`, so the *tile* is shown at 1024 and the image is not. Six tiles at 2048 are shown at 3073 x 2049, and a `compare` at 2048 (gutter 0, RenderTool.cs:694) at 3072 x 1024. The behaviour is reasonable, since a standing 1024 sheet is already about that size inline. But the description, the argument text and the guide all say the answer is 1024. Only the caption's `shown here scaled down to WxH` gives the true size. One clause in the Reference and the guide ("a sheet is shown with each tile at 1024") would fix it.

Answer: the argument text, render's description and Reference, `RenderOutput`'s summary and `guide/asking-the-mesh.md` say the image is scaled down by size / 1024, so each frame or tile is 1024, with the sheet and comparison sizes in the Reference; render_glb's (one frame) was right.

**Outcome:** fixed

### `output: is empty` has no subject

src/Carve.Server/RenderOutput.cs:53-54, pinned by tests/Carve.Server.Tests/RenderOutputTests.cs:47 (error words). Stripping `"<tool>: path "` from ToolPaths' `"<tool>: path is empty; ..."` leaves `output: is empty; give a file path ending in .png`. Every other `output:` error names the value (`output: "shot.jpg" ends in ...`). Other argument errors in render read `<arg>: <value> is ...` or `<arg>: <statement>`, and none starts with a bare verb. `output: the path is empty; ...` or `output: "" is empty; ...` would read like its neighbours.

Answer: an empty output reads `output: the path is empty; give a file path ending in .png, or leave output out`.

**Outcome:** fixed

### As built claims "with no file written" on both tools; render_glb's refusals do not check it

tests/Carve.Server.Tests/RenderOutputTests.cs:63-70 against the task's `### As built` (Tests: "every size and output refusal on both tools before the engine and with no file written") (tests cover Scope / honest account). The render theory asserts `Assert.Empty(Directory.GetFiles(Root, ...))` at line 56. The render_glb theory asserts only that the error is not `no file at`, so nothing there checks that no file was written. Also, no test drives `compare` with `output` to success, so that `RenderOutput.Answer` call (RenderTool.cs:693) is covered only by the shared helper's tests. The As built line should be narrowed, or the render_glb theory should take the same `Assert.Empty`.

Answer: render_glb's refusal tests now assert no file is written; As built gains a *Not verified* bullet naming `compare` with `output` (no test writes its file) and writes failing other than on a folder.

**Outcome:** fixed

## Summary

Nine findings: seven fixed, one fixed in part (the other part skipped with a reason), one needing no change but recorded as engine need 16. A second round (RV-206) reviews the fixes.
