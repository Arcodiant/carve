---
description: >-
  A rerun of a script replaces the meshes it made and leaves the rest alone, warns on lost hand edits, detach frees a mesh, and open names stale ones
---
# T-247 — A rerun replaces only what the script made

**Status:** In Progress

**Pri:** P1

**Milestone:** M-35

**Batch:** — (standalone)

**Depends on:** T-244, T-246

**Verify:** core-unit, server-unit, scenario-replay

**Perf:** skip: Carve declares no heavy suites

## Goal

Running `stairs.carvescript` at 12 steps on a model that holds its 8-step stairs and a hand-made `landing` leaves the landing exactly as it was and gives twelve steps. Each rule below is the person's, from 2026-11-28.

## Scope

- **Every run writes T-244's record**: the script's path, its SHA-256, the merged params, and the meshes this run created (T-246's set), each with its content hash. A nested run records its own meshes under its own path; the outer run records only its direct statements' meshes.
- **Ownership.** A statement that changes or deletes a mesh this run did not create is refused, naming the line and the owner. Examples: `line 12: define_mesh: 'post_3' was made by hand, not by this script`, or `... was made by fence.carvescript`. Detect it by comparing each mesh before and after each statement, never per tool, so a new tool is covered. Meshes recorded for **this** script's path by an earlier run count as this run's.
- **A rerun** of a path the record already holds may redefine its earlier meshes. At the end, the earlier meshes the rerun did not make again are removed, and its entry in the record is replaced. If a part still points at a removed mesh, ask the person before choosing a behaviour.
- **Hand edits** (overwrite and warn): a recorded mesh whose content hash no longer matches is still replaced. The result warns, naming each mesh whose hand edits were lost, folded as M-23 folds warnings. `undo` takes the whole rerun back.
- **`detach`**, a new tool: `meshes` (names). It cuts each mesh loose from its script's record, so it is hand-made from then on. It is one undo step, journalled, and may be a statement. A name that is not generated is refused. After a detach, a rerun that would make that mesh is refused under the ownership rule.
- **Whole-model scripts**: a script whose statements include `clear()` or a whole-model `open(...)` replaces everything, as M-34's do, and records every mesh it made after that point.
- **`open`** (run only, and open notes it): when a run in the opened file's record names a script that is missing, or whose bytes no longer match the recorded hash, `open`'s result names the script and its meshes as out of date. It reruns nothing.
- **`run_script`'s result** also gives the generated meshes it replaced and removed. Keep the description at 3,686 characters or less by moving text into `help {"topic":"scripts"}`.
- **scenario-replay**: `detach` joins `EveryToolStage`'s model-changing list and the every-tool script.
- **Tests** (`unit`, `ToolHarness`):
  - the landing survives 8 to 12 to 4 steps;
  - a hand-edited step is overwritten, with the warning;
  - a detached step survives, and a rerun that would make it is refused;
  - another script's mesh and a hand-made mesh are each refused, by line;
  - a nested pair rerun;
  - whole-model scripts;
  - a save, open and rerun round trip through a version 11 file;
  - open's note when the script is missing and when it has changed;
  - undo of a rerun;
  - a failed rerun keeps the old record.
  Add a break table in `### As built`.
- **`README.md`**: reruns, ownership, `detach` and open's note.

## Notes

- **Design-heavy**: the ownership rule is what M-36's part functions extend. Opus. Write the rule as built in D-8's *A generated part records where it came from* and *A hand edit to a generated part*. Set the latter to **Settled · Rule**, quoting the person's ruling. This task owns those two sections.
- Reads T-244 and T-246's `### As built`.
- **Pins** (the person may re-take): the tool count 48 to 49 (`detach`), the tools/list digest, the `scripts` help topic, and `run_script` and `open`'s descriptions. Name each one re-taken. Any other baseline that moves: ask.
- Hand off at about 60 tool calls. Plan for a second agent. Rebase (never merge) onto `origin/milestone/M-35`. Run `finish` from inside the worktree and leave the folder.

### Hand-off

First agent, Opus 5.5 (`claude-opus-5-5`), stopped at the 60-call checkpoint. The code and its tests are committed; server-unit (1,223) and core-unit (1,766) pass locally. `verify` has not been run.

**Done.**
- `RunScriptTool.ScriptRun`: a `Frame` per script path in a run (`Made`, `Edited`, `Callers`, `Hashes`, `WholeModel`). `Own` compares every mesh before and after each statement (by reference, never by tool), and refuses `line L: <tool>: '<mesh>' was made by hand|<file>.carvescript, not by this script`. A mesh recorded for the same path by an earlier run counts as the run's own. A clear or whole-model open (`ModelStore.BatchRestarts`, new) makes the script whole-model from that point. `Finish` runs inside the batch: it removes the earlier meshes not made again (`Model.WithoutMeshes`, new in Core, which also drops their own parts), replaces each path's entry in place, takes claimed meshes out of other entries, and drops empty entries. The result gains `replaced`, `removed` and `warnings` (`LostLines`: one per mesh at full, else folded, `e.g.` past three).
- **Two rulings, both recorded here for As built.** (1) The person's (Waystone review, 2026-11-29, picked "Refuse"): a rerun that would remove a mesh another part is an instance or child of is refused, naming the part, and keeps nothing. (2) **The filter's, not the person's** (2026-11-29, "Caller owns"): an outer script may change a mesh made by a script it ran (a nested `run_script`, at any depth) earlier in the same run. The mesh stays recorded under the inner script, at the hash the inner script left it, so the change reads as a hand edit. Reason: the strict reading breaks D-8's export-and-replay invariant (a hand edit after a run is a statement of the replay script). The filter asked that D-8 record it beside the generated-part sections, with that reason.
- `DetachTool` (`detach {meshes}`), registered; `open` gains `out_of_date: [{script, state: missing|changed, meshes}]` on a whole-model open.
- Tests: `tests/Carve.Server.Tests/RerunToolTests.cs` (10 tests, the spec's list plus the part refusal and the filter's replay test). Changed for the ownership rule, each marked `T-247`: `RunScriptToolTests` (gatehouse byte check now detaches all meshes before save; "adds to it" makes its own mesh `b`; the failing-statement theory runs on its own mesh `b`, lines shifted by one), `RunScriptLanguageTests` (face budget: no move of the hand cube; the last case is now the ownership refusal), `VerbosityToolTests` (run_script row: `clear` in place of `move`; a new `detach` row). Pin re-taken: the tool count 48 to 49 in `ToolHarnessTests`.

**Left.**
- scenario-replay: `detach` into `EveryToolStage`'s model-changing list and the every-tool script; check scenario-gatehouse is unaffected (it runs `run_script`; a save after it now writes a version 11 file, so look for a byte comparison there).
- `run_script`'s description: name ownership, reruns, `replaced`/`removed`/`warnings` (re-measure, 3,686 max; move text into `help {"topic":"scripts"}` / `ScriptsTopic`). `open`'s description: one sentence on `out_of_date`. `HelpTool.Entries` may want a `detach` entry if every tool has one (check `HelpToolTests`).
- README: reruns, ownership, `detach`, open's note.
- D-8: rewrite *A generated part records where it came from* and *A hand edit to a generated part* (Settled · Rule, quoting the person), and add the caller-owns rule (the filter's) with its reason.
- `### As built` with the break table; `cairn task T-247 verify`, `cairn lint`, `finish`.

**Known limits, not decided.** A script run twice in one run (e.g. in a loop) shares one frame and records its last params. Option files for the first agent's two questions are in `artifacts/T-247-ask/` (ignored).

**Second agent, Opus 5.5 (`claude-opus-5-5`): stopped on a question the spec does not settle.**

Done:
- `detach` as a statement may now cut loose a mesh the same run made (it was refused, "not yet generated", so an exported `run_script(...)` then `detach(...)` could not replay). `ModelStore.RunMade` (set by `ScriptRun.Start` for the run) gives `DetachTool` the run's made meshes, and the host takes each detached name out of every frame, so `Finish` neither records nor removes it. Test: `RerunToolTests.Detach_in_a_run_cuts_loose_a_mesh_the_same_run_made`. `RerunToolTests` 11/11 pass.
- scenario-replay: `detach` is in `EveryToolStage.ModelChanging` and the session. The nested run's inner script no longer groups a face of the hand-made `plate` (that is now refused by the ownership rule); it makes its own quads `nested` and `loose`, groups a face of `nested`, and the session then detaches `loose`.

**The question (blocks scenario-replay and scenario-gatehouse).** Every run writes the record (Scope), and a whole-model script, or one run on an empty model, records every mesh it makes. So the script `save_script` exports from a session that made meshes by hand, replayed, records those meshes under the replay script's own path, and the session's file never had that entry. D-8's invariant (*An exported script replays to the same model*, bit for bit) then fails. Seen in a hand run of scenario-replay (`artifacts/scenarios/replay/1`): `b.carve` matches `a.carve` up to byte 66,972, where B's `generated` gains `"script": "../scripts/every-tool.carvescript"` ahead of the inner script's entry. The `replay`, `numbers`, `paths` and `breaks` (both controls) checks all fail on it. scenario-gatehouse's `replayed.carve against samples/gatehouse.carve` (GatehouseScenario.cs:180) will fail the same way. The first agent's unit-test change for the gatehouse bytes (detach every mesh before the save) is this same workaround, and it should be confirmed or undone with the answer. Options:
  1. **`save_script` ends the exported script with `detach(meshes: [...])`**, naming the meshes the model holds that no run recorded. The replay then gives the same meshes and the same record, and the invariant stands as written. It changes what `save_script` writes, though not its format. The gatehouse sample stays a hand-written script, so its replay check would detach too, or `samples/gatehouse.carve` would be re-taken as a version 11 file.
  2. **The invariant covers the meshes, not the record.** The checks compare B with A after the replay script's own entry is detached, or with `generated` left out. This loosens D-8's invariant and the replay checks.
  3. **A run of an exported session script records nothing of its own.** It needs a mark in the script that the spec does not have.
