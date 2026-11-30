---
description: >-
  Review of M-35 round 2, checking RV-114's answers
---
# RV-116 — Review of M-35 round 2, checking RV-114's answers

**Status:** Answered

**Reviews:** M-35

**Round:** 2

**Previous:** RV-114

**Diff:** 85131227cc8c49d3911bf55b5d711cba3394e3ff against origin/main

**Reviewer:** one fresh reviewer, claude-opus-5-5 (Claude Opus 5.5), checking RV-114's answers

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings, saying
     what was found and where, with an **Outcome:** line left as —; the implementer fills each
     with `fixed`, `skipped: <reason>` or `no change needed: <reason>`, then sets
     **Status:** Answered. Several reviewers in one round write into this one file, each under
     its own `## Findings: <its part>` heading in place of ## Findings; every ### under any of
     them is a finding. See the cairn skill's references/artifacts.md and orchestration.md. -->

## Findings

### F1 — Server F2's fix breaks the replay of a session in which a script detached another script's mesh and the session then edited it

**Where:** `src/Carve.Server/RunScriptTool.cs:406-409` (a `detach` statement frees a name only when `Mine`), with `src/Carve.Server/RunScriptTool.cs:280` (the refusal)
**Rubric:** 1. Correctness; 5. Design decisions (D-8 *An exported script replays to the same model*, Invariant)
**Severity:** Major

Before the fix, a `detach` statement always freed its names. Now it frees only a mesh the detaching script may change. `freed` is the only way an outer replay script may change a mesh that has become hand-made inside the run, so a legal session no longer replays. Here is the session. `run_script` `{"path":"stairs.carvescript"}`. Then `run_script` `{"path":"other.carvescript"}`, where other.carvescript is `detach(meshes: ["step3"])` alone. It succeeds, and `step3` is hand-made from then on. Then a direct `move` `{"mesh":"step3","faces":[0],"by":[0,0.1,0]}`, which is legal on a hand-made mesh. `save_script` writes `run_script(path: "stairs.carvescript")`, `run_script(path: "other.carvescript")`, `move(mesh: "step3", ...)`, `detach(meshes: ["step3"])`. After `clear`, `run_script` of that file is refused with `line 3: move: 'step3' was made by hand, not by this script`. I ran this as a scratch test on `ToolHarness` at `df67d147` and then removed it. Inside the replay, other's `detach` is not `Mine` (stairs' frame lists the outer replay script, not other.carvescript, as its caller), so the name is cut loose but not freed. The outer script's `move` then fails every arm of `Own`. Before the fix the name was freed and the replay passed. `A_script_may_not_detach_another_scripts_mesh_and_then_change_it` covers only the change made by the detaching script itself. One fix that keeps both properties: treat a mesh a nested script cut loose as freed for that script's callers (its `Callers`), not for the detaching script.

**Outcome:** fixed

How: A `detach` statement that cuts loose a mesh its script may not change keeps the name in `ScriptRun.loose` with its owner and the detaching script's `Callers`. Those callers may change it after (`Own`, `Mine`, and `RunMade` so their closing `detach` is taken), as the hand edit after the nested run was in the session; the detaching script itself is still refused, so server F2 holds. `A_session_whose_script_detached_another_scripts_mesh_and_then_moved_it_replays_byte_for_byte` (the finding's session, a.carve and b.carve compared byte for byte; it failed before the fix) and `A_script_may_not_detach_another_scripts_mesh_and_then_change_it` pass.

### F2 — Server F2's refusal names `hand` as the owner of another script's mesh

**Where:** `src/Carve.Server/RunScriptTool.cs:280-281` with `:408` (the detach drops the name from every frame's `Made` before `Owner` reads them)
**Rubric:** 5. Design decisions (the ownership ruling: refused "naming the line and the owner")
**Severity:** Nit

RV-114's answer says this itself: in `A_script_may_not_detach_another_scripts_mesh_and_then_change_it`, the refusal reads `line 2: delete_mesh: 'step3' was made by hand, not by this script`. But `step3` was made by `stairs.carvescript`, and the agent is told to look in the wrong place. The test asserts only the prefix up to `was made by`, so the wrong owner goes unchecked. Keep the owner of each name cut loose but not freed, and give it in the refusal.

**Outcome:** fixed

How: `Owner` reads a loose name's owner as kept at the detach, so the refusal reads `line 2: delete_mesh: 'step3' was made by stairs.carvescript, not by this script`; `A_script_may_not_detach_another_scripts_mesh_and_then_change_it` now asserts the whole message up to `not by this script`, and failed before the fix.

### F3 — Core F4's tool-argument cap refuses meshes that the person's caps and the face budget allow

**Where:** `src/Carve.Core/Scripts/ScriptInterpreter.cs:145` and `:264` (1,000,000 characters of JSON per argument); D-8 *The language*, **Budgets**
**Rubric:** 5. Design decisions (the person's ruling on Core F4: a cap on string and list length); 1. Correctness
**Severity:** Minor

The person capped a list at 1,000,000 items. The fixer's own cap holds any one argument to 1,000,000 characters of JSON. A computed number is written as shortest round-trip text, often 17 to 19 characters, so a computed vertex costs about 65 characters. That puts a ceiling of about 15,000 computed vertices on one `define_mesh`, far below the list cap and the 250,000-face budget. A list at the list cap can never reach a tool at all. Here is a failing case, run on Core at `df67d147` in a scratch console outside the repo. A loop `v = push(v, [sin(i), cos(i), sin(i + 1)])` for `i in 0..20000`, then `f = push(f, [i, i + 1, i + 2])` for `i in 0..19998` (19,998 faces), then `define_mesh(name: "strip", vertices: v, faces: f)`. It took 499,989 steps and was refused: `line 9: the value of 'vertices' is past what a tool is given: its JSON would nest more than 64 deep or be longer than 1,000,000 characters`. The doubling this guards against (`l = [l, l]`) could be bounded in another way that leaves flat values alone. One option is a cap sized to the list cap, for example 1,000,000 items' worth of JSON. Another is to charge a nested list's total size when it is built. Either way the person should rule on it, because it is a fourth limit their ruling did not make. The 64-deep half matches what a direct call's JSON reader already refuses, so it holds.

**Outcome:** fixed

How: the person's ruling, 2026-11-30: raise it. `ScriptInterpreter.JsonCap` = 100,000,000 characters per tool argument; the string and list cap (`ValueCap`, 1,000,000) and the 64-deep limit are unchanged. Worked from the budgets: the largest argument a mesh the caps allow needs is a vertex list at the list cap, 1,000,000 vertices (250,000 quads, no shared corner), each `[x, y, z]` of three computed numbers at most 24 characters as shortest round-trip text, 78 characters with brackets and commas, 80 with the comma before the next: 80,000,000; its faces need under a tenth of that. 100,000,000 is the round figure above it. D-8 *The language* (marked as the person's ruling), the scripts help topic and the README give the new figure. `A_computed_mesh_the_face_budget_and_list_cap_allow_reaches_its_tool` (the finding's 20,000-vertex, 19,998-face strip; failed at `line 9` before) and `A_value_past_the_raised_json_cap_is_refused_at_its_line` (200 strings of 524,288 characters, refused at line 9); the doubling case in `A_value_a_tool_could_not_read_is_refused_at_its_line` now doubles 31 times to pass the raised cap.

### F4 — Server F1's answer does not cover a session that begins with a run_script whose script opens a whole model: a hand edit of an opened mesh does not replay

**Where:** `src/Carve.Server/RunScriptTool.cs:398` (only the frame whose statement restarted the batch becomes `WholeModel`) and `:280`; `src/Carve.Server/SaveScriptTool.cs` `HandMade`
**Rubric:** 1. Correctness; 5. Design decisions (D-8 *An exported script replays to the same model*)
**Severity:** Minor

This is not caused by the fixes. It is the server F1 scenario reached through a nested open, and RV-114's answer covers only a session-level open. Save `start.carve` holding a hand-made `landing`, then `clear`. Run `w.carvescript`, which is `open(path: "start.carve")` alone. Then a direct `move` `{"mesh":"landing","faces":[0],"by":[0,0.1,0]}`. `save_script` writes `run_script(path: "w.carvescript")`, `move(mesh: "landing", ...)`, `detach(meshes: ["landing"])`. After `clear`, its replay is refused with `line 2: move: 'landing' was made by hand, not by this script` (scratch test on `ToolHarness`, since removed). The outer replay frame is not `WholeModel` because the open was the nested script's. So the outer frame may not change the hand-made `landing` that the session changed by hand. The untouched case does replay: `_base` is the run's final model, so `HandMade` leaves `landing` out. One fix: treat the outer frames as whole-model when a nested statement restarts the batch, since the restart replaced the model for the whole run.

**Outcome:** skipped: filed as B-20 by the person's ruling, off-milestone

How: [B-20](../bugs/B-20-a-hand-edit-of-a-mesh-a-nested-script-s-open-brought-in-does-not-replay.md), Severity Minor, holds the finding's failing case and the suggested fix.

## Summary

I checked each of RV-114's 24 answers against `git diff 939a482b..df67d147`. 22 hold. Server F2's fix breaks a replay (F1 above) and names the wrong owner (F2). Core F4's ruled part holds, but the fixer's added JSON cap goes past the ruling (F3). F4 above is a gap beside server F1's answer, not a regression.

Confirmed by running tests at `df67d147`, all passing: Core's `Scripts` tests (227), which hold the new facts for Core F1 to F5. Server tests `RerunToolTests`, `SaveScriptToolTests` and `RunScriptLanguageTests` (46), covering server F1 to F3 and F5, W1 and W2. `HelpToolTests` (10), which holds every description, including the changed `save_script` one, at 3,686 or less. The new `model-script-unit` suite's run line (3 passed, 9 skipped, as scenarios F2's answer says). F1, F3 and F4 above were each confirmed with a scratch probe, removed before the commit. I did not run `run-model-script-negatives.ps1` (it needs a prepared round) or the scenarios, so scenarios F1 and F3 to F6 are confirmed by reading.

Confirmed by reading, including that each new test would fail without its fix:
- Core F1 and F3: the loops in `Binary`, `If` and `ToolCalls` take the same steps as the recursion did. Equality does not recurse into lists, so the stack backstop in `Step` suffices.
- Core F2: `Enter()`/`depth--` are now around a call's arguments.
- Core F5: the reworded text.
- Server F1's narrowed rule: the reasoning is right. In the replay the editing step is the outer frame's, so it is recorded and the closing `detach` is needed. `_base` is kept through undo and batches.
- Server F4: the lock in `JournalAndModel`.
- Server F6, scenarios F7 and F9, W3: by reading.
- W1: `Pass` mirrors `Made` everywhere `Made` changes.
- W2: `Entry` drops a deleted name from the record.
- Docs: D-8, the README, `help scripts` and the `save_script` description match the code for every fix.
