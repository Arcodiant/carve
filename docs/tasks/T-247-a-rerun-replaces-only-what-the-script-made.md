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
