---
description: >-
  Review of M-35
---
# RV-114 — Review of M-35

**Status:** Answered

**Reviews:** M-35

**Round:** 1

**Previous:** —

**Diff:** f6648eec7b743afe92fa01a110ccb3e9d1bd2d20 against origin/main

**Reviewer:** four fresh reviewers, each claude-opus-5-5 (Claude Opus 5.5): the script language in Core; the Carve file version 11 and the server tools; the scenarios, samples and acceptance; and the whole diff

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings, saying
     what was found and where, with an **Outcome:** line left as —; the implementer fills each
     with `fixed`, `skipped: <reason>` or `no change needed: <reason>`, then sets
     **Status:** Answered. Several reviewers in one round write into this one file, each under
     its own `## Findings: <its part>` heading in place of ## Findings; every ### under any of
     them is a finding. See the cairn skill's references/artifacts.md and orchestration.md. -->

## Findings: the script language in Core (claude-opus-5-5)

### F1 — A long expression crashes the process: the interpreter recurses once per binary node, and the stack has no guard

**Where:** `src/Carve.Core/Scripts/ScriptInterpreter.cs:259-272` (`Binary` → `Eval(b.Left)`), with `src/Carve.Core/Scripts/ScriptReader.cs:508-518` (`LeftToRight` builds the left-deep tree in a loop, with no `Enter()`)
**Rubric:** 1. Correctness
**Severity:** Major

The reader builds `1 + 1 + ... + 1` in a loop, so it never counts depth, and it accepts any length. The interpreter then walks the left-deep tree recursively (`Eval` → `Binary` → `Eval(b.Left)`), one frame pair per operator. The run takes about 2,000 steps, far inside the 1,000,000 budget, yet `let x = 1` followed by `+ 1` 1,000 times and then `f(a: x)` ends in `Stack overflow.` and the process dies. I ran it against the branch's built `Carve.Core.dll` in a scratch console (Debug build); 500 terms still ran. A `StackOverflowException` cannot be caught, so in the server this takes down the MCP process, not just the run. Chains of `and`, `or`, `*` or `-` are the same. The fix is a depth guard: either the reader counts left-assoc depth (or refuses past a length), or `Eval` counts its own depth and refuses past a bound.

**Outcome:** fixed

How: A left-deep operator chain is evaluated in a loop from its leftmost operand (`ScriptInterpreter.Binary`), and a run nearing the end of its stack is refused at the line as a backstop; `A_long_left_chain_runs_without_reaching_the_stack` (20,000 `+ 1` and 20,000 `and true`), which crashed the test host before.

### F2 — Nested fn and built-in calls bypass the 64-deep nesting check

**Where:** `src/Carve.Core/Scripts/ScriptReader.cs:645-659` (`Primary`, the call branch: `nest++` with no `Enter()`)
**Rubric:** 1. Correctness / 5. Design decisions (D-8 *The language*, Rule: "nesting stops at 64")
**Severity:** Major

`(`, `[`, `{`, unary `-` and `not` all call `Enter()`, but a positional call's argument list does not. So `let x = abs(abs(...abs(1)...))`, 65 deep, reads without error, against D-8's "nesting stops at 64". At 50,000 deep the reader itself overflows the stack (`Stack overflow.`, probe as in F1), which kills the process. `Nesting_stops_at_64_as_the_json_reader_did` (`tests/Carve.Core.Tests/Scripts/ScriptLanguageTests.cs:247`) checks only lists. The fix is to add `Enter()`/`depth--` around the call's `Items`, plus a test of 64 and 65 nested calls.

**Outcome:** fixed

How: A positional call's arguments `Enter()` the nesting count, so 65 nested calls are refused as D-8's 64 says; `Nested_calls_count_toward_the_nesting_of_64` (64 read, 65 and 50,000 refused).

### F3 — A long `else if` chain is not counted as nesting and overflows the stack

**Where:** `src/Carve.Core/Scripts/ScriptReader.cs:289-294` (`If` recurses into `If` for `else if` with no `Enter()`); `src/Carve.Core/Scripts/ScriptInterpreter.cs:187-188` (the `Else` list is run by recursing)
**Rubric:** 1. Correctness
**Severity:** Minor

An `else if` is parsed as an `Else` holding one `IfStatement`, by recursion, and the interpreter runs it by recursion too. A chain of 100 runs; a chain of 100,000 ends in `Stack overflow.` (probe as in F1). Such a script is far-fetched, but the outcome is the same uncatchable process crash as F1. One shared depth guard, or parsing `else if` in a loop, fixes both.

**Outcome:** fixed

How: An `else if` chain is read in a loop and built from its end, run in a loop, and walked in a loop by run_script's tool-call scan; `A_long_else_if_chain_reads_and_runs_without_reaching_the_stack` (Core) and `A_long_else_if_chain_runs_through_run_script` (server), 100,000 arms, both of which crashed before.

### F4 — The step budget does not bound memory: doubling a string or list exhausts it in a handful of steps

**Where:** `src/Carve.Core/Scripts/ScriptInterpreter.cs:287-290` (`+` on strings and lists), `:343-344` (`push`)
**Rubric:** 1. Correctness
**Severity:** Minor

A step costs the same whatever the size of the value it builds. Take `let l = "ab"`, then a loop `for i in 0..N { l = l + l }`. At N = 20 it runs in 110 steps and builds a 2,097,152-character string (probed). At N = 30 it asks for about 2 GB in about 160 steps, and lists behave the same through `[.. ll.Items, .. rl.Items]`. What escapes then is an `OutOfMemoryException` or `OverflowException`, not a `Failure`, so `Run`'s `catch (Failure)` (`:42`) does not turn it into `line L: ...`. In the same way, `push` in a loop copies the whole list on each pass, so the time a run takes is quadratic within one budget. The fix is a cap on a string's or list's length, refused by line, or charging steps by the size of the value built.

**Outcome:** fixed

How: The person's ruling (2026-11-29), `ScriptInterpreter.ValueCap` = 1,000,000: a string past 1,000,000 characters or a list past 1,000,000 items (`+`, `push`) is refused at the line, keeping nothing; a tool's argument is also held to 1,000,000 characters of JSON and 64 deep (the JSON reader's limit; a list holding itself twice over otherwise doubled its JSON past memory) — that part is this answer's, not the person's; recorded in D-8 *The language*, the scripts topic and the README; `A_string_or_list_past_the_value_cap_is_refused_at_its_line`, `A_value_a_tool_could_not_read_is_refused_at_its_line`. Not changed: `push` or `+` in a loop still copies, so time within one budget stays quadratic (bounded now by the cap).

### F5 — `ScriptReader.Read` is left with no production caller, and its refusal now says something false

**Where:** `src/Carve.Core/Scripts/ScriptReader.cs:40-67`, `:53` and `:60`
**Rubric:** 3. No scope creep (code that can go)
**Severity:** Nit

T-243 kept `Read` "for `RunScriptTool`" until T-246 moved `run_script` onto the interpreter. After T-246 its only callers are tests: Core's `ScriptReaderTests`, `ScriptLanguageTests`, `ScriptInterpreterTests` and `ScriptWriterTests`, plus `SaveScriptToolTests` and `ScriptAcceptanceTests`. Its refusal, `this build runs only tool calls whose values are JSON, not a let`, is no longer true of the build, since `run_script` runs lets. There are two fixes. One is to fold the tests onto `Parse` and the interpreter (the M-34 text-for-text check already exists as `An_M34_script_makes_the_same_calls_with_the_same_argument_text`) and delete `Read` and `Json`. The other is to keep `Read` and reword its message so it names the flat-statement subset rather than "this build".

**Outcome:** fixed

How: Kept `Read` and reworded its refusals to `Read takes only M-34's flat statements, tool calls whose values are JSON, ...`; `Read_gives_the_flat_statements_only_of_a_script_of_json_tool_calls` asserts the new text.

## Findings: the Carve file version 11 and the server tools (claude-opus-5-5)

### F1 — save_script's closing detach breaks the replay of a session that began with a whole-model open

**Where:** `src/Carve.Server/SaveScriptTool.cs:82`, with `src/Carve.Server/DetachTool.cs:57` and `src/Carve.Server/RunScriptTool.cs:365`
**Rubric:** Correctness
**Severity:** Major

`HandMade` names every live mesh that no run recorded. That includes the hand-made meshes a whole-model `open` brought in. In the replay, that `open` restarts the batch (`RunScriptTool.cs:365` clears every frame's `Made` and skips `Own`), so those meshes are never in `Made`. `detach` accepts only names in `model.Generated` or in `RunMade` (frames' `Made` plus `freed`), so it refuses them. The scenario: save `start.carve` holding the hand-made `landing` and `cube`. In a new session, `open(path: "start.carve")`, then `move` the `cube`, then `save_script(path: "s.carvescript")`. The file ends `detach(meshes: ["landing", "cube"])`. `run_script(path: "s.carvescript")` fails at that line with `'landing' is not a generated mesh: no script run made it`, so the export no longer replays. D-8's export-and-replay invariant is broken. scenario-replay's `open move detach` passes only because the one hand mesh there is moved after the open, which puts it in `Made`. Neither the tests nor the scenarios have an untouched mesh after an open.

**Outcome:** fixed

How: Waystone's filter's answer (2026-11-29), for the person to confirm or overturn, narrowed where its premise did not hold. The store keeps the model the journal starts from (its whole-model `open`'s or `clear`'s), and `save_script`'s closing `detach` leaves out a hand-made mesh of that model which no later step changed (the same mesh object). One a later step changed is still named. The filter said an edited mesh is hand-made on replay too, but it is not: in the replay the editing statement is the run's, so the run records the mesh, and the `detach` is what makes it hand-made again. With the rule as the filter worded it, test (b) replays with `landing` recorded under the replay script, and the existing `open move detach` replay would break the same way. `A_session_begun_with_an_open_replays_to_the_same_model_and_record` covers (a) open, a new hand mesh, the opened `landing` untouched, and (b) open, `landing` moved by hand. Each saves, exports, clears, replays and compares the saved files byte for byte. (a) failed with the review's refusal before the fix; both pass. `Open_of_a_file_in_a_sibling_folder_is_written_relative_to_the_script` had pinned the old, unreplayable `detach`. The `save_script` description, `help scripts` and D-8's T-247 note say so. The README states no general rule here, so it needs no change.

### F2 — a script can detach another script's mesh and then change or delete it, getting round the ownership rule

**Where:** `src/Carve.Server/RunScriptTool.cs:373`, with `src/Carve.Server/DetachTool.cs:57`
**Rubric:** Correctness / Design decisions (ownership ruling)
**Severity:** Major

`Own` compares only mesh references, so a `detach` statement passes it whatever the record says. `detach` accepts any name in `model.Generated`, including meshes recorded under another script. `Host.Call` then adds each detached name to `freed`, and `Own` waves through every later change to a name in `freed` (`if (freed.Contains(m.Name)) continue;`). The scenario: run `stairs.carvescript`, then run `other.carvescript` holding `detach(meshes: ["step3"])` and then `delete_mesh(mesh: "step3")`, or a `move` of it. It succeeds. The milestone's ruling says such a statement "is refused, naming the line and the owner". One fix that keeps replay: inside a run that is not whole-model, let `detach` take only names in `RunMade`.

**Outcome:** fixed

How: A `detach` statement frees a mesh (lets the run change it after) only if the script may change it under the ownership rule (`ScriptRun.Mine`), so another script's mesh detached and then deleted or changed is refused at that line; `A_script_may_not_detach_another_scripts_mesh_and_then_change_it`. The refusal names the owner as `hand`, since the detach has already dropped its record.

### F3 — a whole-model rerun drops hand edits to its own meshes without the warning

**Where:** `src/Carve.Server/RunScriptTool.cs:285`
**Rubric:** Correctness
**Severity:** Minor

`Edited` is worked out when the frame starts (line 332), before the script's `clear()`. `Finish` then looks up the earlier entry in the model after the run, `Recorded(model, frame.Path)`, and a `clear()` or whole-model `open` has already emptied that record. So `Replaced`, `Removed` and `Lost` stay empty. The scenario: run `clear.carvescript` (`clear()` then `define_mesh(name: "a", ...)`), `move` `a` by hand, then run it again. The edit is overwritten and the result has no `warnings` and no `replaced`. The ruling says a lost hand edit is overwritten with a warning naming the mesh. No test reruns a whole-model script after a hand edit.

**Outcome:** fixed

How: When a clear or whole-model open emptied the record, `Finish` reads the frame's replaced meshes from the record the run began with, so `replaced` and the lost-edit warning are given; `A_whole_model_rerun_warns_of_the_hand_edit_it_overwrites`.

### F4 — save_script reads the journal and the model separately

**Where:** `src/Carve.Server/SaveScriptTool.cs:74` and `:82`
**Rubric:** Correctness (concurrency on `ModelStore`)
**Severity:** Minor

The statements come from `store.Journal` (line 74). The closing detach comes from a later, separate read of `store.Current.Model` (line 82). If another call pushes a step between the two reads, the file holds the old journal with a detach list for a newer model. The detach can then name a mesh that no statement makes, or leave one out, and the replay fails or records too much. Both should come from one snapshot, read under the store's lock.

**Outcome:** fixed

How: Save_script takes the journal and the model in one read under the store's write lock (`ModelStore.JournalAndModel`). No test: a race between two reads cannot be made to fail deterministically.

### F5 — open's out_of_date also shows on a piece open, and there it reports the session's record

**Where:** `src/Carve.Server/OpenTool.cs:118`
**Rubric:** Correctness
**Severity:** Nit

`OutOfDate(opened.Model)` runs for `open` with `mesh` too. `OpenPiece` keeps the current model's record and drops the file's, so a piece open lists stale scripts from the session, not from the file. The description (and the ruling) say only a whole-model open adds `out_of_date`. Guard it with `name is null`.

**Outcome:** fixed

How: Out_of_date only on a whole-model open (`name is null`); `A_piece_open_names_nothing_out_of_date`.

### F6 — ReadGraphSlot's doc comment now sits on ReadRun

**Where:** `src/Carve.Core/CarveFile.cs:880`
**Rubric:** Correctness (code hygiene)
**Severity:** Nit

`ReadRun` was inserted between `ReadGraphSlot`'s `<summary>` and the method. `ReadRun` now carries two summaries, the graph slot's first, and `ReadGraphSlot` carries none. Move line 880 down to just above `ReadGraphSlot`.

**Outcome:** fixed

How: The graph slot's `<summary>` moved back above `ReadGraphSlot`; no test (a doc comment).

## Findings: the scenarios, samples and acceptance (claude-opus-5-5)

### F1 — The replay fails a correct round that meets the post_3 refusal first

**Where:** `tests/Carve.ModelScriptAcceptance.Tests/ModelScriptAcceptanceTests.cs:110-111`
**Rubric:** 1. Correctness
**Severity:** Major

`firstRun` is the index of the first `mcp__carve__run_script` call, refused or not, and only `delete_mesh` calls before it are repeated. The planted fault exists so that an agent will meet it: `open start.carve`, `run_script` (refused, `'post_3' was made by hand`), `delete_mesh post_3`, `run_script`, `save`. For that session `deletes` is empty. The replay's `run_script` is then refused on the round's `start.carve`, and `Say` (line 189) fails the check, even though `fence.carve` is right. Neither round took this path because both read `help scripts` first (T-250's follow-on 1). Once that help example is made neutral, the expected path fails this check. Ruling A says "before its first run_script". A refused run changes nothing, so the code most likely means "before its first run_script that was not an error". This is the person's to confirm. The code does not decide that question; it just counts the refused call.

**Outcome:** fixed

How: the person's ruling (2026-11-29), recorded in T-250's `### As built`. The replay repeats each `delete_mesh` made before the first `run_script` whose result was not an error, read from the transcript's `tool_result`s. The reference round now takes the refuse, `delete_mesh post_3`, rerun path (F4). `run-model-script-negatives.ps1` failed the reference on the replay before the fix and passes it after.

### F2 — No suite runs Carve.ModelScriptAcceptance.Tests, so the start.carve guard never runs

**Where:** `tests.json:141-143` (with `tests.json:127`); `tests/Carve.ModelScriptAcceptance.Tests/ReferenceRound.cs:38-44`
**Rubric:** 6. Tests are placed
**Severity:** Major

The project is listed only as a `dotnet-closure` *input* of `server-unit`. That suite's `run` is `dotnet test tests/Carve.Server.Tests/...` alone, and no other suite names the project. `The_committed_start_file_is_what_the_scripted_calls_make` is the always-on fact that T-249's As built calls the guard on `scripts/script-round/start.carve`, and no `cairn verify` or `cairn test run` executes it. A change to `save`'s output (a field, the version) leaves the committed fixture stale and nothing fails. Compare `weathering-unit` (`tests.json:76`), which runs its acceptance project's `unit` facts. This project needs a suite of its own, such as `model-script-unit`, or a run line that includes it.

**Outcome:** fixed

How: a `model-script-unit` suite in `tests.json` (`unit` tier, `Tier!=regression`, its closure and `scripts/script-round/*` as inputs), as `weathering-unit` runs its acceptance project. M-34's `Carve.ScriptAcceptance.Tests` has no always-on fact, so no suite. Before, no suite ran the project. Now it runs 3 facts: `The_committed_start_file_is_what_the_scripted_calls_make` and the two builder facts, which do nothing without their variable. The 9 round facts are skipped.

### F3 — The negatives count a break as caught when any check fails

**Where:** `scripts/run-model-script-negatives.ps1:69`
**Rubric:** 2. Tests cover the Scope
**Severity:** Minor

`$ok` is `Code != 0 and failed.Count > 0` for every break. T-249's table names the checks each break must fail (gate changed: replay and gate hash; params missing: replay and version 11/record), but the script never compares against that list. Almost every break also fails the replay check, so a dedicated check that stopped working would still show `Caught yes` and exit 0. For example, if `The_gate_is_the_start_files_by_content_hash` always passed, break 2 would still be caught by the replay alone. The script should hold each break's expected failed checks and compare `$failed` against them.

**Outcome:** fixed

How: each break names the checks it must fail, from T-249's table, and is caught only when exactly those fail. The table gains an `Expected` column. All ten copies come out as named.

### F4 — The reference round never takes the delete_mesh path that ruling A added

**Where:** `tests/Carve.ModelScriptAcceptance.Tests/ReferenceRound.cs:93-99`; `scripts/run-model-script-negatives.ps1:77-112`
**Rubric:** 2. Tests cover the Scope
**Severity:** Minor

The reference mends `start.carve` with a file write, so its transcript holds no `delete_mesh`, and `deletes` is empty in the reference and in all six copies. Both real rounds took the `delete_mesh` path instead. The code that repeats deletes (`ModelScriptAcceptanceTests.cs:110-119`) has no reference or broken copy behind it. If `e.Path("mesh")` read the wrong key, or the window were wrong (F1), `run-model-script-negatives.ps1` would still pass. Two additions would cover it: a reference variant that uses `delete_mesh`, and a break with a `delete_mesh` after the first run.

**Outcome:** fixed

How: the reference round mends with `delete_mesh post_3` after the refusal, so every copy repeats a delete. A copy with a `delete_mesh` of `gate` after the saves must pass, which guards against a window that is too wide. Before F1's fix the reference failed the replay. Both pass now.

### F5 — No check holds the round's run conditions (model pinned, carve as the only MCP server)

**Where:** `tests/Carve.ModelScriptAcceptance.Tests/ModelScriptAcceptanceTests.cs:138`; `scripts/prepare-script-round.ps1:40`
**Rubric:** 1. Correctness
**Severity:** Minor

`prepare-script-round.ps1` sets `--model`, `--strict-mcp-config` and `--tools "Read,Write,Edit"`, but no check reads the result back. The path check skips every `mcp__` call, so a `mcp__blender__*` or `mcp__patina__*` call passes. Nothing reads the init event's `model`. A round run by hand on the wrong model, or without `--strict-mcp-config`, passes all 11 checks. T-250 confirmed the model by reading the init event. Weathering's check (1) (`tests/Carve.WeatheringAcceptance.Tests`) is the precedent: it asserts the pinned model and that every call outside the allowed servers was refused.

**Outcome:** fixed

How: `The_round_ran_on_its_pinned_model_with_carve_its_only_MCP_server` checks every init event names the model the round's `run-session.cmd` pins and lists carve alone in `mcp_servers`, and that no call goes to an `mcp__` tool other than carve's. The reference transcript's init event carries both. Two new breaks (an `mcp__blender__` call, another model) fail exactly this check. It was not run on round 1's or round 2's transcripts, which are not on disk.

### F6 — AtomicStage's model checks read only the cube, which no script touches any more

**Where:** `scenarios/Carve.Scenario.Replay/AtomicStage.cs:33`, `:47`, `:61`
**Rubric:** 2. Tests cover the Scope
**Severity:** Minor

Since T-247 each script makes and changes its own mesh `b` (`Head`), so `get_mesh cube` after a run cannot differ from `model`. All three checks pass even if a run keeps a partial `b`. Lines 33 and 47 are backed by a saved-file comparison (`Same(file, ...)`). In the refused-statement loop (`:58-63`), though, the journal is the only real guard. T-247's As built says "the one-undo and nothing-kept checks are unchanged", but in effect they were weakened. Two fixes would restore them: assert that `get_mesh b` is an error, or compare a saved file in the loop as lines 34 and 48 do.

**Outcome:** fixed

How: in the refused-statement loop, each run now saves and compares the file with the one before, as lines 34 and 48 do. A kept part of `b` would show in it. The check passes, but it was not shown failing, since no fault was planted in run_script.

### F7 — The landing's grey +X face workaround is not tied to a tracked item

**Where:** `scenarios/Carve.Scenario.Stairs/StairsWorld.cs:23-24`
**Rubric:** 7. Tracker hygiene
**Severity:** Nit

The comment and T-248's As built name an "engine/rule need": `ColourRule.Lit` predicts a coloured +X face 2-3 too dark at three quarters. They cite no bug. B-8 (`docs/bugs/B-8-colourrule-predicts-low-albedo-faces-too-dark.md`, Open) looks like the same fault. Without a link, nobody will know to colour the sixth face again (`Stages.cs:17` hardcodes faces `{0,1,2,3,4}`) once B-8 is fixed. The comment should cite B-8, or a new bug should be filed and cited.

**Outcome:** fixed

How: `LandingGreyFace`'s comment cites B-8 and says to colour the face again, and add it to `Stages`' coloured faces, once B-8 is fixed.

### F8 — The record-path check fails a correct round given with forward slashes or a relative path

**Where:** `tests/Carve.ModelScriptAcceptance.Tests/ModelScriptAcceptanceTests.cs:34`
**Rubric:** 1. Correctness
**Severity:** Nit

The check compares `Path.GetFullPath(run.Script)` with `In("fence.carvescript")`, which is `Path.Combine(Round, ...)` and is never full-pathed or normalised. With `CARVE_MODEL_SCRIPT_RUN=D:/tmp/round-1`, one side has backslashes and the other has `/`, and `OrdinalIgnoreCase` treats them as different. A relative round fails the same way. The negatives script passes `Resolve-Path` output, so it never hits this. Wrapping both sides in `Path.GetFullPath` fixes it.

**Outcome:** fixed

How: `In` full-paths its result, so both sides are normalised. A copy of the reference given with `/` separators failed the version-11/record check before the fix and passes after.

### F9 — The stairs scenario's version-11 check can go

**Where:** `scenarios/Carve.Scenario.Stairs/Stages.cs:114`
**Rubric:** 3. No scope creep
**Severity:** Nit

Line 113 already byte-compares the saved file with `samples/stairs.carve`, which is version 11, so the `Contains("\"carve\": 11")` check cannot fail on its own.

**Outcome:** fixed

How: the check that the text holds `"carve": 11` is gone. The byte compare with the version-11 `samples/stairs.carve` on the line before it holds it.

## Findings: the whole diff (claude-opus-5-5)

### W1 — The same script run twice in one run never removes what its second run dropped, so an exported rerun session replays to a different model

**Where:** `src/Carve.Server/RunScriptTool.cs:328` (the frame is shared by path) and `src/Carve.Server/RunScriptTool.cs:285` (removal only against the record from before the run)
**Rubric:** 1 Correctness; 5 Design decisions (D-8 *An exported script replays to the same model*, Invariant; M-35's "a rerun of the same path replaces its own meshes")
**Severity:** Major

A script run twice in one run shares one `Frame`, so `Made` builds up across both runs. `Finish` removes only the meshes in the record that existed before the outer run started. The second inner run therefore never removes what the first inner run made and the second did not make again. The README's own flow shows it. In a session, `run_script` `{"path":"stairs.carvescript"}` gives step1 to step8. Then `{"path":"stairs.carvescript","params":{"steps":4}}` removes step5 to step8, so the model holds 4 steps. `save_script` writes both `run_script` lines and no `detach`, since every mesh is recorded. Now `clear`, then `run_script` the exported file. The outer run's nested frame S makes step1 to step8, then makes step1 to step4 again. At `Finish`, `Recorded(model, S.Path)` is null on the cleared model, so nothing is removed. The result is 8 steps, recorded with `params` steps = 4. The session's model had 4 steps. The same thing happens directly when one script holds `run_script(... steps: 8)` and then `run_script(... steps: 4)`. No test runs a script twice in one run (`RerunToolTests`, `RunScriptLanguageTests` and the replay stages were searched). scenario-stairs runs 4, 8 and 12 in rising order, so it never shrinks.

**Outcome:** fixed

How: Each frame keeps what its latest run made (`Frame.Pass`, cleared when the same path runs again in the run); at `Finish` what only an earlier run of it made is removed and left out of the record; `A_script_run_twice_in_one_run_keeps_what_its_last_run_made` (8 then 4 steps in one run leaves step1 to step4, recorded).

### W2 — delete_mesh of a mesh made by a nested script is refused in the replay, though the same call was fine in the session

**Where:** `src/Carve.Server/RunScriptTool.cs:262` (`after is not null` limits "the caller owns what it ran" to changes); `src/Carve.Server/DeleteMeshTool.cs:15`; `docs/design/D-8-scripts-the-call-journal-and-atomic-edits.md:171`
**Rubric:** 1 Correctness; 5 Design decisions (D-8 *An exported script replays to the same model*, Invariant)
**Severity:** Major

T-261's `delete_mesh` and T-247's caller-owns rule do not meet. In a session, `run_script` `{"path":"stairs.carvescript"}` makes step1 to step8. A direct `delete_mesh` `{"mesh":"step3"}` then succeeds and drops step3 from the record, which the README says it does (README.md:141). `save_script` writes `run_script(path: "stairs.carvescript")` and `delete_mesh(mesh: "step3")`, with no `detach`. In the replay, `Own` sees step3 removed (`after` is null), so the caller-owns `continue` is skipped. The outer frame did not make step3, and the record holds no entry for the outer script. The replay is refused with `line 2: delete_mesh: 'step3' was made by stairs.carvescript, not by this script`. D-8:171 gives the reason for the caller-owns rule: a hand edit after a run is a statement of the replay script. That reason applies equally to a hand delete. T-250's acceptance check replays only the `delete_mesh` calls made before the first `run_script` (`tests/Carve.ModelScriptAcceptance.Tests/ModelScriptAcceptanceTests.cs:108`). EveryToolStage deletes only a hand-made mesh (`scenarios/Carve.Scenario.Replay/EveryToolStage.cs:123`). So no test catches this.

**Outcome:** fixed

How: The caller owns deletes as well as changes of what a script it ran made (D-8 *The caller owns what it ran* says so now, with this as the reason); `A_script_may_delete_a_mesh_a_script_it_ran_made`.

### W3 — The README's lists of tools that take verbosity leave out detach and delete_mesh

**Where:** `README.md:193`
**Rubric:** Project working rule: the README is kept current (CLAUDE.md, *The README is kept current*)
**Severity:** Minor

README.md:178–180 and 193–198 together claim to list every tool that takes `verbosity`. Both new tools take it: `DetachTool.cs` and `DeleteMeshTool.cs` build their schemas with `WithVerbosity`, and `VerbosityToolTests` covers `delete_mesh`. Neither list names them, so a reader of the README cannot learn that `detach` and `delete_mesh` answer `{"ok":true}` at `silent`.

**Outcome:** fixed

How: README.md's second verbosity list names `detach` and `delete_mesh`; no test (README text).

## Summary

Round 1 of M-35's review, at `9efc8cc6` (after the rebase onto `origin/main` and the refactor pass). The diff (about 70 files, 5,900 lines) was split by area, since the members overlap in `RunScriptTool` and the record: the language in `src/Carve.Core/Scripts/`; the file format and `src/Carve.Server/`; the scenarios, samples and acceptance; and one pass over the whole diff for what falls between them. All four reviewers ran on Opus 5.5, as strong as the implementers. The Core reviewer confirmed its stack and memory findings by running scripts on a built `Carve.Core.dll`; the others read the code.
