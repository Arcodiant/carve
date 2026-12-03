---
description: >-
  Review of T-306, round 4: checking RV-142's fix
---
# RV-143 — Review of T-306, round 4: checking RV-142's fix

**Status:** Answered

**Reviews:** T-306

**Round:** 4

**Previous:** RV-142

**Diff:** 575b2c1f9ff9ce75c1cc3e7515f8fdb03ca6f7b0 against origin/main

**Reviewer:** claude-opus-5-5 (one fresh agent)

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings, saying
     what was found and where, with an **Outcome:** line left as —; the implementer fills each
     with `fixed`, `skipped: <reason>` or `no change needed: <reason>`, then sets
     **Status:** Answered. Several reviewers in one round write into this one file, each under
     its own `## Findings: <its part>` heading in place of ## Findings; every ### under any of
     them is a finding. See the cairn skill's references/artifacts.md and orchestration.md. -->

## Findings

### The guide's index does not name `section` (or `align`) for the pages that now cover them

`guide/README.md` line 15 sums up "Asking the mesh" as "`get_mesh`, `check`, `select`, `render`'s labels and sheets", naming every tool that page has a bullet for except `section`, which T-306 added there. Line 17 sums up "Cutting" as "plane cut, loop cut, knife, merge, delete, bridge, rotate, scale, mirror"; `align`, added there by T-306, is not named (nor is `move`, already left out before T-306). The RV-142 fix itself is right: `ScriptsTopic.cs` line 51 now lists undo, save, save_script, export, bake, render, render_glb, select, section, check, help and the get_ tools, the same tools in the same order as `RunScriptTool.Refused` and run_script's description (line 59), the get_ tools being exactly the five get_ keys of `Refused`.

**Outcome:** fixed

Fix: `guide/README.md` now names `section` for Asking the mesh, and `move` and `align` for Cutting.

## Summary

RV-142's fix is right (the scripts topic, `Refused` and run_script's description now name the same refused tools); the only gap left is the guide index, which does not name `section` or `align` for the pages that now cover them.
