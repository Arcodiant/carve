---
description: >-
  Review of T-305
---
# RV-146 — Review of T-305

**Status:** Answered

**Reviews:** T-305

**Round:** 1

**Previous:** —

**Diff:** `b057ea39eaa1528d106e554f84c6f266149a1b45` against origin/main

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

### F1: A source nested in a file script is not recorded either, so the file can no longer be rerun

`Entry` in `Finish` (src/Carve.Server/RunScriptTool.cs:375) drops every frame with `Inline` set, nested ones too. The
meshes a nested source makes are also in `claimed` (line 370), and the outer file's own frame never holds them (its
`Own` skips them as made by a frame it called, line 322). So a `.carvescript` that holds `run_script(source: ...)`
records nothing for what that source made, and the next run of the same file is refused at the nested line.
Verified with a scratch test (since removed): `outer.carvescript` =
`run_script(source: "param n = \"a\"
define_mesh(name: n, ...)")`. The first `run_script {"path":"outer.carvescript"}`
builds `a` and leaves `model.Generated` empty. The second is refused with
`line 1: run_script: source: line 2: define_mesh: 'a' was made by hand, not by this script`. A file rerun is the
feature the record exists for. The ruling of 2026-12-03 covers an inline *run* (a call). Whether it also covers a source
nested in a recorded file is not settled in the spec, the docs or the tests, so it goes back to the person
(Working rules, "Ask, don't land"). The other choice is to give a nested source's meshes to the nearest recorded caller.
No test covers a nested source inside a file. Confidence: high on the behaviour; that it is unwanted is a judgement.

**Outcome:** fixed: the filter's answer (2026-12-03, for the person to confirm): a nested source runs in its calling script's frame (`ScriptRun.Run`'s `caller`), as though its text stood in that file, so its meshes are recorded under the file and a rerun replaces them; only a source given in a call stays unrecorded. Test `A_source_statement_in_a_file_is_recorded_under_the_file_so_the_file_reruns_and_twice_keeps_both`; scripts topic and guide/scripts.md say so.

### F2: The same source run twice in one run removes what the first made

The frame key is `"inline source " + hash` (RunScriptTool.cs:182), and frames are shared by key (line 402, `Pass.Clear()`
at 410). So two `run_script(source: S, ...)` statements with the same text are one frame, and RV-114 W1's rule in
`Finish` (lines 353, 363) removes what only the first pass made. Verified with a scratch test: the call
`run_script {"source":"run_script(source: S, params: {\"n\": \"a\"})
run_script(source: S, params: {\"n\": \"b\"})"}`,
where S makes a mesh named by `n`, ends with only `b` and `"removed":["a"]`. The same two sources sent as two separate
calls keep both `a` and `b`. The rule exists to keep one record entry per script, and an inline frame is never
recorded, so for it the removal has no reason. It is also not what the docs say ("runs the text given ... as a file's
would run" reads as each run standing alone). A `save_script` replay of two such calls happens to survive only because
of the trailing `detach(meshes: [...])` it writes, and a hand-written script does not have that. Possible fix: give each
inline run its own frame (for example a counter in the key), or skip the W1 drop for `Inline` frames. No test covers it.
Confidence: high.

**Outcome:** fixed: a nested source no longer has a frame of its own, so two in one run are one pass of the calling frame and both meshes are kept (same test as F1). Only a call's source has a frame, one per run.

### F3: Refusals name an inline frame by its internal key, a 64-character hash

`Owner` (RunScriptTool.cs:339) and the cycle and nesting messages (line 517) use `Path.GetFileName(f.Path)`. For an
inline frame that is `inline source <64 hex>`. Scenario: an inline call makes `a`, then a nested `b.carvescript`
edits `a`, and the refusal reads `'a' was made by inline source 3f9c...(64 hex), not by this script`. A run nested 9
deep under a source names `inline source <hash> > x.carvescript > ...`. The failure line at 524 already special-cases
`source`, and these two places should do the same. Confidence: high from reading the code; not run.

**Outcome:** fixed: the key is now `source` (`SourceKey`), so a refusal reads `made by source` and a chain names `source`; test `A_refusal_names_a_source_as_source`.

### F4: save_script's description and run_script's still say a run_script call is written with its path

SaveScriptTool.cs:53 says "A run_script call is one statement, run_script(path: ..., params: {...}), its path from the
script's folder". RunScriptTool.cs:64 says "the list of calls gets this run_script call with its path and params".
ScriptsTopic.cs:44 says the same as SaveScriptTool.cs:53, and only the new sentence at ScriptsTopic.cs:50 mentions
`source`. After an inline run, `save_script` writes `run_script(source: "...", params: {...})`, so an agent that reads
save_script's description is told the wrong form. The rule "the user docs are kept current" applies.
Confidence: high.

**Outcome:** fixed: save_script's description, run_script's ("this run_script call as made"), the scripts topic and guide/scripts.md's first paragraph now name the source form.

### F5: A saved `run_script(source: ...)` depends on carve's working directory, unlike every other file argument

`save_script` rewrites each journalled file argument relative to the saved script's folder (SaveScriptTool `Relative`).
A relative path inside a source's text is left as written, and a nested source resolves it against carve's working
directory, not the calling script's folder (RunScriptTool.cs:514, which the new test
`A_relative_open_in_a_source_resolves_against_the_working_directory_even_nested_in_a_scripts_folder` holds).
Scenario: a session runs a source with `open(path: "slab.carve")`, saves it as `sub/all.carvescript`, and a later carve
started in another folder runs that file. The `open` misses, while a plain `open` statement in the same file would
resolve. This follows the spec's "carve's working directory", so it is a nit to record in the docs or settle with the
person, not a bug. Confidence: high on the behaviour.

**Outcome:** fixed: documented, as the spec has it, in the scripts topic and guide/scripts.md: relative paths inside a source are kept as written and a replay resolves them against carve's working directory.

## Summary

The core works: path and source are exclusive with clear errors, the 1,000,000-character limit is in place, errors name
the source's lines, the journal Hash is skipped for source runs, and a top-level inline run is unrecorded as ruled.
`RunScriptSourceTests`, `HelpToolTests` and `QuickReferenceTests` pass (22 tests). Two problems come from frame keying
and the not-recorded rule applying to *nested* sources: F1 (a file that holds a source cannot be rerun, which needs the
person's ruling) and F2 (the same source twice in one run deletes the first one's meshes). Both were confirmed with
scratch tests, now removed, and neither has a test. F3 to F5 are message, doc and portability nits.
