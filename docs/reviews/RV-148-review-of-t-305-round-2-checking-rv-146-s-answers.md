---
description: >-
  Review of T-305 round 2, checking RV-146's answers
---
# RV-148 — Review of T-305 round 2, checking RV-146's answers

**Status:** Answered

**Reviews:** T-305

**Round:** 2

**Previous:** RV-146

**Diff:** 42fd0624f908824de946dc7e2e26b392f586a3ea against origin/main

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

### F1: An inline script's SHA-256 is computed and never used

`Inline` (src/Carve.Server/RunScriptTool.cs:184) hashes the whole source with `Sha256(Encoding.UTF8.GetBytes(source))`, up to
1,000,000 characters a call and again for every nested source a statement runs. Nothing reads that hash. The journal skips
it (line 98, `!script.Inline`). A nested source never reaches line 424, because it returns at line 410. The top-level source's
frame gets `frame.Hash` at line 424, but `Entry` drops an `Inline` frame (line 378), so the hash is never written. Scenario: a
file whose loop runs `run_script(source: s)` 1,000 times hashes `s` 1,000 times for nothing. Passing `""` as the Hash
(and saying in the `Script` summary at line 171 that an inline script has none) removes the work and the misleading
"SHA-256 of its bytes". This is a nit. The behaviour is correct.

**Outcome:** skipped: one SHA-256 of at most 1,000,000 characters is about a millisecond a call, and `Script.Hash` stays a real hash for every script rather than a special empty value; not worth a third round.

## Summary

All five of RV-146's answers hold.

- **F1 holds.** A nested source now runs in its caller's frame (`Run`'s `caller`, line 409), so a file holding
  `run_script(source: ...)` records what the source makes under the file, and the file reruns. The new test covers it.
- **F2 holds.** A nested source has no frame of its own and does not clear `Pass`, so two sources in one run keep both
  meshes. The same test asserts `replaced:[a,b]` with no `removed`.
- **F3 holds.** `SourceKey` is `source`, so a refusal reads `made by source` (tested), and the depth chain reads
  `source > source > ...`.
- **F4 holds.** save_script's description, run_script's description ("as made"), the scripts topic and guide/scripts.md
  all name the source form.
- **F5 holds.** The scripts topic and guide/scripts.md both say a saved source's relative paths resolve against carve's
  working directory.

The fixes did not break anything I could find. I checked the points the brief raised with scratch tests (now removed),
on top of reading the whole `ScriptRun`:

- **clear() / WholeModel:** a `clear()` inside a nested source in a file makes the file whole-model, as it would written
  in the file. The file records `a` and `b`, and a rerun replaces both.
- **detach:** a `detach` in a nested source of a mesh the file's earlier run recorded is allowed through the file's
  record (`Mine`), and the mesh becomes hand-made.
- **A source nested in a top-level source:** it stays unrecorded. A file run from a top-level source is recorded, and the
  source may edit that file's mesh, as a caller may.
- **Nesting depth:** a source that runs itself through a param (`run_script(source: s, params: {s: s})`) stops at the
  8-deep limit with a readable chain. A file cycle through a source is still caught, because the file is in the chain.
- **Callers:** a `source` entry in a frame's `Callers` can only ever match the top-level source frame, and that frame is
  always an ancestor, so it never grants rights it should not.
- **Hash/Params/Hashes:** these are set once, when the caller's pass ends, so a nested source's meshes get the caller's
  hashes and params.
- **A file run twice:** a file with a nested source, run twice by its caller, follows the existing RV-114 W1 rule (the
  last pass wins), as a plain file does.

The RunScript*, SaveScript*, HelpToolTests, QuickReference and Detach tests pass (72). The only finding is the F1 nit.
