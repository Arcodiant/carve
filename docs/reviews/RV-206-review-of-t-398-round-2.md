---
description: >-
  Review of T-398, round 2
---
# RV-206 — Review of T-398, round 2

**Status:** Answered

**Reviews:** T-398

**Round:** 2

**Previous:** RV-205

**Diff:** 483694b71dde06eea87faa911b3a1cc8ec216b3c against origin/main

**Reviewer:** a fresh Claude Opus 5.5 subagent

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings, saying
     what was found and where, with an **Outcome:** line left as —; the implementer fills each
     with `fixed`, `skipped: <reason>` or `no change needed: <reason>`, then sets
     **Status:** Answered. Several reviewers in one round write into this one file, each under
     its own `## Findings: <its part>` heading in place of ## Findings; every ### under any of
     them is a finding. See the cairn skill's references/artifacts.md and orchestration.md. -->

## Findings

### A failed rebuild in UseLarge is not tried again, contrary to its comment and to RV-205's outcome

src/Carve.Server/RenderSystem.cs:610-616 with src/Carve.Server/RenderComposition.cs:58-64 (correctness / honest account). `UseLarge` calls `composition.Compose(large)` first, and that sets `_large` to the new value before `renderer.Rebuild()` runs. If `Rebuild` throws, `_large` already holds the new value, so the next `UseLarge` with the same argument gets `false` from `Compose` and returns without rebuilding. The doc comment at RenderSystem.cs:606 says "A failed rebuild destroys nothing; the next call tries again", and RV-205 finding 1's outcome says the same. Neither is true. Two effects follow:

- Composing a large size (`UseLarge(2048)` from `Render`) that fails leaves the old pipeline built without the 2048 stage. The next 2048 request skips the rebuild, and `composition.Target(2048)` (RenderSystem.cs:582 through `Targets`, RenderComposition.cs:79-88) then allocates targets that no stage declares. The request reads back a frame that was never drawn and answers it as a success.
- Letting a size go (`UseLarge(null)` from `Update`, RenderSystem.cs:148-159) that fails leaves the old pipeline drawing the large targets every frame. Later Updates do not retry, so the targets are neither let go nor destroyed until some later large render changes `_large` again.

`Rebuild` is documented only as discarding the built pipeline, so a throw there is unlikely. But the comment claims a recovery the code does not have. Fix it either by setting `_large` only once `Rebuild` has returned (for example, restore the previous value in a catch), or by correcting the comment and RV-205's outcome.

Answer: `RenderSystem.UseLarge` keeps the size composed before (`RenderComposition.Large`) and puts it back when `Rebuild` throws, then rethrows, so the next call with the same size rebuilds again; a throw inside `Render` fails that request, and one in `Update`'s let-go is reported and retried on the next `Update`.

**Outcome:** fixed

### The tile check now runs before the size is checked as a size, so a size that is not a size is refused with the wrong advice

src/Carve.Server/RenderTool.cs:443-447 (the tile check, moved for RV-205) ahead of RenderTool.cs:449 (`RenderOutput.SizeProblem`, which holds "is not a size"), with `RenderOutput.TileProblem` at src/Carve.Server/RenderOutput.cs:40-41 testing only `size > MaxTile` (correctness / error words). `{"views":["front","back"],"size":3000}` or `{"compare":true,"lod":1,"size":8192}` answers `views: size 3000 is above 2048, the largest tile of a sheet or a comparison; use a size of 2048 or less`. Before this change those calls answered `size: 3000 is not a size; use 256, 512, 1024, 2048 or 4096`. The new answer invites, for example, 2000, which is then refused as not a size. This is the same kind of misdirection RV-205 finding 6 fixed. Either run the "not a size" half of `SizeProblem` before the tile check, or have `TileProblem` apply only to sizes in `AllSizes`. tests/Carve.Server.Tests/RenderOutputTests.cs:40 tests 8192 without `views` only.

Answer: `RenderOutput.TileProblem` speaks only for a size in `RenderComposition.AllSizes`, so `views` or `compare` at 3000 or 8192 is told `size: ... is not a size` again; `RenderOutputTests` holds both.

**Outcome:** fixed

### Nothing tests the new hold-and-let-go behaviour or the allocation cleanup, and As built's Not verified does not say so

tests/Carve.Server.Tests/RenderLargeTests.cs:113-129 and 82-98 against the task's `### As built` ("A large size stays composed while frames are waiting, so a sheet's tiles share one composition ... A run of large frames costs two rebuilds") and its *Not verified* bullet (docs/tasks/T-398-larger-render-sizes-and-saving-renders-to-png.md:123-127) (tests cover Scope / honest account). The sheet test checks only the image sizes. It would pass just the same if every tile still composed, rebuilt and destroyed on its own, which is the RV-205 finding 3 behaviour the fix exists to remove. No test looks at the rebuild count, or at the `labels-<size>` warning count that would show it. The constructor cleanup in src/Carve.Hosting/Offscreen.cs:18-36 (RV-205 finding 4) and every exception path through `UseLarge` are not driven by any test. RV-205 finding 4 asked that the As built at least say these paths are unverified, and the *Not verified* bullet still names only `compare` with `output` and write failures. Add the held composition, the allocation-failure cleanup and the `UseLarge` exception paths to *Not verified*, or test them. One way to test them is a device-free test of `RenderComposition.Compose(int?)`/`DestroyUnused` with a fake `IGraphicsResourceManager`, since RenderComposition.cs is already linked into the test project (tests/Carve.Server.Tests/Carve.Server.Tests.csproj:72).

Answer: As built's *Not verified* now names the three: a sheet's tiles sharing one composition, `OffscreenTarget`'s cleanup, and the exception paths through `UseLarge`.

**Outcome:** skipped: no test added; none of the three can be provoked through the tools (the queue's timing, an allocation failure or a throwing `Rebuild`), and the engine's `IGraphicsResourceManager` and `IOffscreenRenderer` have no fake in this repo, so a test would need a seam the product does not otherwise want; the behaviour is stated where it is not verified

## Summary

Each RV-205 finding, and whether its outcome holds:

- **Targets destroyed while the pipeline still binds them:** holds for the order. `UseLarge` rebuilds, then destroys, and `Rebuild` is followed by no frame before `DestroyUnused`. Its claim that a failed rebuild is retried does not hold (finding 1 above).
- **Label tag left live:** the `no change needed` holds. The 0.129.0 `IImmediateSurfaceRegistry` has `Get` only, D-1 row 16 records the need, and `UseLarge` cites it.
- **Hold's unreachable branches and per-tile reallocation:** fixed. `SheetVersions.Render` posts every tile at once (SheetVersions.cs:72), so the queue stays non-empty between tiles and `Update` lets go only once it empties. No request is stranded, and `Update` rebuilds only when `_large` changes. The behaviour is untested (finding 3).
- **Partial allocation leaks:** fixed in `OffscreenTarget`'s constructor. The path is untested and not listed as unverified (finding 3).
- **render_glb at 4096 and after a large frame:** the partial fix and the skip hold.
- **The 4096 sheet without output told to give output:** fixed, but moving the check gave a size that is not a size the tile message (finding 2).
- **"Scaled down to 1024":** fixed in the argument text, the description, Reference and the guide.
- **`output: is empty`:** fixed.
- **No-file claim on render_glb:** fixed, with the *Not verified* bullet added.
