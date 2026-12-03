---
description: >-
  Review of T-300
---
# RV-134 — Review of T-300

**Status:** Answered

**Reviews:** T-300

**Round:** 1

**Previous:** —

**Diff:** —

**Reviewer:** claude-opus-5-5

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings, saying
     what was found and where, with an **Outcome:** line left as —; the implementer fills each
     with `fixed`, `skipped: <reason>` or `no change needed: <reason>`, then sets
     **Status:** Answered. Several reviewers in one round write into this one file, each under
     its own `## Findings: <its part>` heading in place of ## Findings; every ### under any of
     them is a finding. See the cairn skill's references/artifacts.md and orchestration.md. -->

## Findings

### The gatehouse sample's pinned digest was not re-taken: Carve.Core.Tests fails
`samples/gatehouse.carvescript` now names `mesh: "mesh"` on every edit, but `tests/Carve.Core.Tests/Scripts/ScriptLanguageTests.cs:303` (`The_gatehouse_sample_reads_to_the_same_statements_as_before`) still pins the SHA-256 of its first 14 statements as read before the change. Run on this branch it fails (`expected 14 9F6E94A3..., actual 14 5A48B940...`). The task's notes list the pins it re-took and this one is missing; the Core suite is red until the digest is re-taken, with its comment updated to say T-300 changed the statements on purpose.

**Outcome:** fixed (digest re-taken with a T-300 comment; core-unit now lists samples/*.carvescript among its inputs, since its pass was carried past the sample change)

### An explicit `"mesh": null` is not filled in, though every tool reads it as left out
`MeshToolSupport.MeshName` uses `Absent`, which treats JSON `null` the same as a missing argument (`MeshToolSupport.cs:346`). So `{"mesh":null,...}` resolves to the model's one mesh. The fill in `src/Carve.Server/Journal.cs:55` only checks that no `mesh` key is present, so this call is journalled and written as `mesh: null`. Replayed on a model with a second mesh it is refused, which is the bug this task fixes, now coming back through a client that sends nulls for optional arguments. The check should be "no `mesh` key, or a `mesh` whose value is null", and the null entry replaced.

**Outcome:** fixed (Journal.cs treats a null mesh as left out and writes the name first; SaveScriptToolTests pins it)

### save_script's description states the fill without open's exception
`src/Carve.Server/SaveScriptTool.cs:48` says "a call that left out mesh while the model had one mesh is written with mesh: \"<name>\"" with no exception. But a whole-model `open` (mesh left out) is written as sent, and that is correct. The `scripts` topic (`ScriptsTopic.cs:43`) and `guide/scripts.md` both say "open is written as sent"; the description, which is what an agent reads first, does not. Adding "(open as sent)" keeps it accurate and stays well under 3,686 characters.

**Outcome:** fixed (the description names open as the exception)

## Summary

The fill is sound: every journalled tool taking `mesh` (except `open`) resolves a left-out mesh through `Model.Target`, and `PushLocked` passes the model it resolved against. run_script folding, undo, clear and whole-model open are unaffected.
One real break (the Core gatehouse digest pin not re-taken, suite red), one gap (`mesh: null` is written as sent) and one description inaccuracy (open's exception missing).
