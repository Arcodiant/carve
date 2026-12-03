---
description: >-
  Review of T-299, round 5: the rebase onto T-305
---
# RV-151 — Review of T-299, round 5: the rebase onto T-305

**Status:** Answered

**Reviews:** T-299

**Round:** 5

**Previous:** RV-150

**Diff:** 31a1086c104cf9501c7eacbe0618b471b42baaf7 against origin/main

**Reviewer:** claude (one fresh agent)

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings, saying
     what was found and where, with an **Outcome:** line left as —; the implementer fills each
     with `fixed`, `skipped: <reason>` or `no change needed: <reason>`, then sets
     **Status:** Answered. Several reviewers in one round write into this one file, each under
     its own `## Findings: <its part>` heading in place of ## Findings; every ### under any of
     them is a finding. See the cairn skill's references/artifacts.md and orchestration.md. -->

## Findings

None found. Checked:

- Conflict resolutions. `src/Carve.Server/SaveScriptTool.cs`: T-305's run_script sentence (`run_script(path: ..., params: {...})` ... "a source run is written with its source as one string") is as on origin/main, and T-299's added clause on the "Ids are literal" line matches the pre-rebase `95151ca5` text word for word. `guide/scripts.md`: the opening paragraph keeps T-305's "(or `source: "..."` for a source run)" and has T-299's two query sentences once, before "The worked call"; T-305's source-run paragraph is untouched; the closing "The loop this is for" line carries T-299's edit. Nothing duplicated or lost. `ScriptsTopic.cs` and `guide/tools.md` merged without conflict and hold both sides' text.
- T-305 against T-299's code. T-305 changes only `RunScriptTool.cs` (a `source` argument, inline loading, nested sources run in the file's frame) and adds no tool or `faces`/`vertices`/`edges` argument. Statements of a source run, given in the call or nested, go through the same `Invoke` (`RunScriptTool.cs:478`) as a file's, calling `run.tools[name]`: the served `JournalledTool`, so its `prepare` hook (`QueryArguments.Resolve`) still runs on each one. `run_script` itself has no id arguments, so `Widen` gives it no hook. `save_script` writes a source call's text as one string, so a query in it is kept as written.
- Tests: `dotnet test tests/Carve.Server.Tests --filter "QueryArgumentTests|SaveScript|RunScript|HelpToolTests"`: 75 passed, 0 failed (RunScriptSourceTests included).

## Summary

The rebase onto T-305 is clean. Both conflicted texts keep T-305's source-run wording and T-299's query sentences, with nothing doubled. T-305's source runs send their statements through the same `JournalledTool` path, so queries resolve in them as they do in a file run. Nothing to fix. No test runs a query inside a `source` run, but that run uses the same code path the file-run test already covers.
