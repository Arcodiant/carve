---
description: >-
  Review of T-306, round 3: the rebase onto M-43
---
# RV-142 — Review of T-306, round 3: the rebase onto M-43

**Status:** Answered

**Reviews:** T-306

**Round:** 3

**Previous:** RV-141

**Diff:** d0c0b17dc65f9a96e8d800cf8395052dc15e42e3 against origin/main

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

### The scripts help topic does not name section among the refused tools

`src/Carve.Server/ScriptsTopic.cs:51` (`help {"topic":"scripts"}`) lists the tools a script refuses as "undo, save, save_script, export, bake, render, render_glb, select, check, help and the get_ tools", but `RunScriptTool.Refused` and run_script's description (`src/Carve.Server/RunScriptTool.cs:30`, `:59`) now refuse `section` too. The topic is the reference run_script points to, so it should name `section` after `select` as the description does. This was missed by T-306 itself, not caused by the rebase: M-43 did not touch the file.

**Outcome:** fixed

Fix: `section` added after `select` in the scripts topic's list of refused tools (`src/Carve.Server/ScriptsTopic.cs:51`).

## Summary

The four conflict resolutions are correct: CarveServer serves all 60 tools once (M-43's wall, prism and sweep plus align and section), EveryToolStage has align in ModelChanging (called after the post) and section in NotModelChanging, the count is 60, and VerbosityToolTests keeps the M-43 rows with align added and section among the Readers. The clean merges (guide/tools.md, RunScriptTool, JournalToolTests, PartToolsListTests, QuickReferenceTests, HelpTool's entries) carry both sides, and the Tier=unit tests pass (1383) and the Replay scenario builds. One finding: the scripts help topic's list of refused tools leaves out section.
