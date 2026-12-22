---
description: >-
  Review of T-398, round 3
---
# RV-207 — Review of T-398, round 3

**Status:** Answered

**Reviews:** T-398

**Round:** 3

**Previous:** RV-206

**Diff:** 44c62cc4f07236139df6527e82ce8e3e79997b85 against origin/main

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

### The size refusal still tells a sheet it will be shown "scaled down to 1024"

src/Carve.Server/RenderOutput.cs:35 (`SizeProblem`), pinned by tests/Carve.Server.Tests/RenderOutputTests.cs:41 (error words / docs match code). RV-205 finding 7 corrected "scaled down to 1024" in the argument text (RenderOutput.cs:24), render's description and Reference (RenderTool.cs:193, 232) and the guide, but missed the refusal text. `{"views":["front","back"],"size":2048}` gets past the tile check, because 2048 is not above `MaxTile`, and is refused by `SizeProblem` with `... give output, a .png path, to write it to a file (the answer shows it scaled down to 1024)`. If the agent then gives `output`, the answer is 2049 x 1024 (RenderOutputTests.cs:189). A six-tile sheet is 3073 x 2049, and a comparison at 2048 is 3072 x 1024. Either the clause should read like the argument text ("scaled down by size / 1024, each frame or tile at 1024"), or the clause should be dropped. The wording is right for render_glb and for a single frame.

Answer: the refusal in `RenderOutput.SizeProblem` now says `(the answer shows each frame or tile scaled down to 1024)`, as the argument text, the description and the Reference do; `RenderOutputTests` pins it. render_glb's description stays as it is, since it draws one frame.

**Outcome:** fixed

## Summary

Each RV-206 outcome holds. **Finding 1 (fixed):** `UseLarge` (src/Carve.Server/RenderSystem.cs:610-627) now reads `composition.Large` before `Compose` and puts it back when `Rebuild` throws. The next call with the same size therefore rebuilds, and the doc comment at :606 is now true. Nothing is destroyed on that path, and `_composed` is reset only after a successful rebuild. A throw from `Render` fails the request, and a throw from `Update`'s let-go is reported and retried on the next empty-queue `Update`. **Finding 2 (fixed):** `TileProblem` (src/Carve.Server/RenderOutput.cs:40-41) now speaks only for a size in `AllSizes`. A size of 3000 or 8192 with `views` or `compare` falls through to `SizeProblem`'s "is not a size", while the 4096 tile refusal still comes before the output check. Both new rows are in RenderOutputTests.cs:43-44. **Finding 3 (skipped):** the reason is sound. `IOffscreenRenderer.Rebuild` only discards the pipeline, and composition happens on the next `RenderFrame`, so none of the three paths can be driven through the tools. The *Not verified* bullet in As built now names all three accurately, including the rollback. On the exclude list for `**Diff:**`: it leaves out docs/engine-needs, docs/index.md and docs/changelog.md (`:(exclude)docs/changelog` does not match `docs/changelog.md`). None of these is touched by this diff, so the patch-id is unaffected.
