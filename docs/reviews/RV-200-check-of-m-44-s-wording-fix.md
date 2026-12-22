---
description: >-
  Check of M-44's wording fix
---
# RV-200 — Check of M-44's wording fix

**Status:** Answered

**Reviews:** M-44

**Round:** 6

**Previous:** RV-199

**Diff:** e6645ddd57c0267af0b6dc54417e8312ea989c5e against 831f84f3ff0f09b81645f03f2fdf0820b6a47910

**Criteria:** 89b0e566ee3f09f54b102c42ade0a6fe4406f4db (with D-6)

**Reviewer:** claude-opus-5-5

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD` with
     the tracker's docs/ left out (reviews.diff_patch_id computes it). Criteria: filled at reserve,
     a fingerprint of the reviewed item's acceptance criteria and the design decisions they cite;
     leave it as it is. Reviewer: the model or agent that reviewed. The reviewer writes one ### per
     finding under ## Findings, saying what was found and where, with an **Outcome:** line left as
     —; the implementer fills each with `fixed`, `skipped: <reason>`, `no change needed: <reason>`
     or `deferred to <ID> (owner: <who>): <reason>`, then sets **Status:** Answered. Several
     reviewers in one round write into this one file, each under its own `## Findings: <its part>`
     heading in place of ## Findings; every ### under any of them is a finding. See the cairn
     skill's references/artifacts.md and orchestration.md. -->

## Findings

## Summary

Read `git show dbe079e7`, which answers RV-199's one finding by calling `render compare`'s three images tiles in `RenderTool.LodText` (two places) and in `guide/parts.md` (three places). The word is the one `render`'s help already uses for one image of a combined sheet ("one image of 2 to 6 tiles", "sheet tile", "Every tile of a sheet"), and the compare text still says "no gap", which keeps it apart from the 2-pixel gap of a views sheet. "frame" is left only for the camera's view ("only what falls inside the frame is counted"), as the commit message says. `git grep -n -i "panel" -- src/Carve.Server guide` finds only code that is not served: a doc comment in `RenderQueue.cs`, the local `panels` in `RenderTool.cs` and a doc comment in `Silhouettes.cs`. A grep for frames or panels near compare in `src` and `guide` finds only code. `git show --stat dbe079e7` and `git diff dbe079e7~1 dbe079e7 --ignore-cr-at-eol --stat` agree: 2 files, 3 lines changed, so no line endings changed. `dotnet test tests/Carve.Server.Tests --filter "RenderTool|HelpTool|QuickReference"`: 15 passed, 0 failed. No findings.
